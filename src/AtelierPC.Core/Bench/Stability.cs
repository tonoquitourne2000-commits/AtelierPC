using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace AtelierPC.Core.Bench;

/// <summary>
/// Charges de stabilité vérifiées : chaque calcul du processeur, chaque mot de mémoire et chaque résultat
/// de la carte graphique est comparé à la valeur attendue. Une différence est une vraie erreur matérielle
/// (ou un surcadencement instable), et non une estimation.
/// Les compteurs sont lus en direct par l'interface (champs publics, mis à jour par Interlocked).
/// </summary>
public sealed class Stability
{
    /// <summary>Plafond de charge en % imposé par la surveillance thermique.</summary>
    public volatile int Ceiling = 100;
    public long Cycles;
    public long Passes;
    public long Errors;
    public long CheckedBytes;
    public long Frames;
    public volatile string LastError = "";
    public volatile string Phase = "";

    /// <summary>Résultat attendu de 10 000 itérations de <see cref="Mix"/> à partir de 1.</summary>
    public const uint CpuReference = 3602313876u;

    /// <summary>Taille d'un bloc de test mémoire : 1 Mio (262 144 mots de 32 bits).</summary>
    public const int WordsPerBlock = 262_144;

    /// <summary>Motifs de test de la mémoire, dans l'ordre des cases de l'interface.</summary>
    public static readonly string[] PatternNames = { "Alterné (0101…)", "Pseudo-aléatoire", "Bit baladeur à 1", "Bit baladeur à 0", "Inversions", "Accès permutés" };

    /// <summary>
    /// Quantité de mémoire à tester (Mio) : « 25% », « 50% », « Maximum » ou un nombre de Mio.
    /// Garde toujours au moins 2 Gio et 10 % de la mémoire libre pour Windows.
    /// </summary>
    public static int MemoryMiB(long availableMiB, string amount)
    {
        long max = Math.Min(availableMiB * 9 / 10, availableMiB - 2048);
        long wanted;
        if (amount == "Maximum") wanted = max;
        else if (amount.EndsWith('%') && int.TryParse(amount[..^1], out var pct) && pct is >= 1 and <= 90)
            wanted = Math.Min(max, availableMiB * pct / 100);
        else wanted = int.TryParse(amount, out var mib) ? mib : 0;

        if (wanted < 16 || wanted > max)
            throw new ArgumentException("Mémoire libre insuffisante ou quantité invalide (AtelierPC laisse toujours 2 Gio et 10 % à Windows).");
        return checked((int)wanted);
    }

    /// <summary>Mélange entier (bijection sur 32 bits) : sert de calcul vérifiable et de générateur de motifs.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static uint Mix(uint x)
    {
        x ^= x >> 16;
        x *= 0x7FEB352D;
        x ^= x >> 15;
        x *= 0x846CA68B;
        return x ^ (x >> 16);
    }

    public void Check(uint expected, uint actual, long offset, bool stop)
    {
        if (actual == expected) return;
        Interlocked.Increment(ref Errors);
        LastError = $"Décalage {offset} octets · attendu {expected:X8} · lu {actual:X8}";
        if (stop) throw new InvalidDataException(LastError);
    }

    /// <summary>Charge un fil processeur à <paramref name="load"/> % (cycles de 100 ms) avec un calcul vérifié.</summary>
    public void Cpu(int load, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            int active = Math.Min(load, Ceiling);
            var sw = Stopwatch.StartNew();
            do
            {
                uint x = 1;
                for (int i = 0; i < 10_000; i++) x = Mix(x);
                Check(CpuReference, x, 0, stop: true);
                Interlocked.Increment(ref Cycles);
            }
            while (sw.ElapsedMilliseconds < active && !token.IsCancellationRequested);
            if (active < 100) token.WaitHandle.WaitOne(100 - active);
        }
    }

    /// <summary>
    /// Test de la mémoire sur <paramref name="mib"/> Mio : écriture d'un motif puis relecture.
    /// <paramref name="passes"/> = 0 : en boucle jusqu'à l'arrêt.
    /// </summary>
    public void Memory(int mib, int passes, int load, int[] modes, bool stop, CancellationToken token)
    {
        if (mib < 1 || modes.Length == 0) throw new ArgumentException("Choisissez au moins un motif de test mémoire.");
        Phase = "Réservation de la mémoire";
        var blocks = new uint[mib][];
        for (int i = 0; i < mib; i++)
        {
            token.ThrowIfCancellationRequested();
            blocks[i] = new uint[WordsPerBlock];
        }

        var sw = Stopwatch.StartNew();
        for (int pass = 0; passes == 0 || pass < passes; pass++)
        {
            foreach (int mode in modes)
            {
                // Les motifs « bit baladeur » font 32 tours (un par bit), les autres un seul.
                int rounds = mode is 2 or 3 ? 32 : 1;
                for (int bit = 0; bit < rounds; bit++)
                {
                    uint seed = Mix((uint)(pass + 123));
                    // Phases : 0 écriture, 1 vérification (+ inversion pour le motif 4), 2 vérification inverse en ordre décroissant.
                    for (int phase = 0; phase < (mode == 4 ? 3 : 2); phase++)
                    {
                        Phase = $"Passe {pass + 1} · {PatternNames[mode]}{(rounds > 1 ? $" · bit {bit}" : "")} · {(phase == 0 ? "écriture" : "vérification")}";
                        for (int m = 0; m < mib; m++)
                        {
                            token.ThrowIfCancellationRequested();
                            int b = phase == 2 ? mib - 1 - m : m;
                            uint[] block = blocks[b];
                            for (int n = 0; n < WordsPerBlock; n++)
                            {
                                int index = mode == 5 ? (int)((n * (seed | 1) + seed) & (WordsPerBlock - 1)) : phase == 2 ? WordsPerBlock - 1 - n : n;
                                long word = (long)b * WordsPerBlock + index;
                                uint value = mode switch
                                {
                                    0 => (index & 1) == 0 ? 0xAAAAAAAAu : 0x55555555u,
                                    2 => 1u << bit,
                                    3 => ~(1u << bit),
                                    _ => Mix((uint)word ^ Mix((uint)b + seed)),
                                };
                                if (phase == 0)
                                {
                                    block[index] = value;
                                    continue;
                                }
                                Check(phase == 2 ? ~value : value, block[index], word * 4, stop);
                                if (mode == 4 && phase == 1) block[index] = ~value;
                            }
                            if (phase != 0) Interlocked.Add(ref CheckedBytes, WordsPerBlock * 4L);

                            // Respect de la charge demandée (et du plafond thermique).
                            int active = Math.Min(load, Ceiling);
                            if (active < 100 && sw.ElapsedMilliseconds >= active)
                            {
                                token.WaitHandle.WaitOne(100 - active);
                                sw.Restart();
                            }
                        }
                    }
                }
            }
            Interlocked.Increment(ref Passes);
        }
    }
}
