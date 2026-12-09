using System.Text.RegularExpressions;

namespace AtelierPC.Core.Tests;

/// <summary>
/// Vérifications des ressources XAML de l'interface (sans WPF) : une clé définie dans deux
/// dictionnaires fusionnés est remplacée silencieusement par le dernier, ce qui a déjà fait
/// planter l'application au démarrage (un style utilisé à la place d'une couleur).
/// </summary>
public static class UiResourceTests
{
    private static string Themes => Path.Combine(FileTests.FindRepoRoot(), "src", "AtelierPC", "Themes");

    private static Dictionary<string, List<string>> KeysByFile()
    {
        var map = new Dictionary<string, List<string>>();
        foreach (var f in Directory.GetFiles(Themes, "*.xaml"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "x:Key=\"([^\"]+)\""))
            {
                if (!map.TryGetValue(m.Groups[1].Value, out var l)) map[m.Groups[1].Value] = l = new List<string>();
                l.Add(Path.GetFileName(f));
            }
        return map;
    }

    public static void ResourceKeys_AreUniqueAcrossDictionaries()
    {
        foreach (var (key, files) in KeysByFile())
        {
            // Seule exception : chaque couleur existe une fois dans Dark.xaml ET une fois dans Light.xaml.
            var others = files.Where(f => f is not ("Dark.xaml" or "Light.xaml")).ToList();
            Assert.True(others.Count == 0 || files.Count == 1, $"Clé « {key} » définie dans plusieurs dictionnaires : {string.Join(", ", files)}");
            Assert.True(files.Count(f => f == "Dark.xaml") <= 1 && files.Count(f => f == "Light.xaml") <= 1, $"Clé « {key} » en double");
        }
    }

    public static void DarkAndLightThemes_DefineTheSameColors()
    {
        var keys = KeysByFile();
        var dark = keys.Where(k => k.Value.Contains("Dark.xaml")).Select(k => k.Key).ToHashSet();
        var light = keys.Where(k => k.Value.Contains("Light.xaml")).Select(k => k.Key).ToHashSet();
        Assert.True(dark.SetEquals(light), $"Différences : {string.Join(", ", dark.Except(light).Concat(light.Except(dark)))}");
    }

    public static void ColorProperties_NeverReferenceStyles()
    {
        var keys = KeysByFile();
        var themeColors = keys.Where(k => k.Value.Contains("Dark.xaml")).Select(k => k.Key).ToHashSet();
        var styles = new HashSet<string>();
        foreach (var f in Directory.GetFiles(Themes, "*.xaml"))
            foreach (Match m in Regex.Matches(File.ReadAllText(f), "<Style x:Key=\"([^\"]+)\"")) styles.Add(m.Groups[1].Value);

        var root = Path.Combine(FileTests.FindRepoRoot(), "src", "AtelierPC");
        var colorProps = new[] { "Foreground", "Background", "BorderBrush", "Fill", "Stroke" };
        foreach (var f in Directory.GetFiles(root, "*.xaml", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(f);
            foreach (var p in colorProps)
            {
                foreach (Match m in Regex.Matches(text, p + "=\"\\{(?:Static|Dynamic)Resource ([^}]+)\\}\""))
                    Assert.False(styles.Contains(m.Groups[1].Value), $"{Path.GetFileName(f)} : {p} pointe vers le style « {m.Groups[1].Value} »");
                foreach (Match m in Regex.Matches(text, "Property=\"" + p + "\" Value=\"\\{(?:Static|Dynamic)Resource ([^}]+)\\}\""))
                    Assert.False(styles.Contains(m.Groups[1].Value), $"{Path.GetFileName(f)} : {p} pointe vers le style « {m.Groups[1].Value} »");
            }
            foreach (Match m in Regex.Matches(text, "Style=\"\\{(?:Static|Dynamic)Resource ([^}]+)\\}\""))
                Assert.False(themeColors.Contains(m.Groups[1].Value), $"{Path.GetFileName(f)} : Style pointe vers la couleur « {m.Groups[1].Value} »");
        }
    }

    /// <summary>
    /// Toute ressource utilisée dans un fichier XAML doit exister (thèmes, App.xaml ou ressources locales du fichier) :
    /// une StaticResource introuvable fait planter la page à son ouverture.
    /// </summary>
    public static void ResourceReferences_AllExist()
    {
        var root = Path.Combine(FileTests.FindRepoRoot(), "src", "AtelierPC");
        var global = KeysByFile().Keys.ToHashSet();
        foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(root, "App.xaml")), "x:Key=\"([^\"]+)\"")) global.Add(m.Groups[1].Value);
        foreach (var f in Directory.GetFiles(root, "*.xaml", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(f);
            var local = Regex.Matches(text, "x:Key=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
            foreach (Match m in Regex.Matches(text, "\\{(?:Static|Dynamic)Resource ([^},\\s]+)"))
            {
                var key = m.Groups[1].Value;
                Assert.True(global.Contains(key) || local.Contains(key), $"{Path.GetFileName(f)} : ressource « {key} » introuvable");
            }
        }
    }

    /// <summary>Chaque fichier XAML est un XML bien formé.</summary>
    public static void XamlFiles_AreWellFormed()
    {
        var root = Path.Combine(FileTests.FindRepoRoot(), "src", "AtelierPC");
        foreach (var f in Directory.GetFiles(root, "*.xaml", SearchOption.AllDirectories))
        {
            try { System.Xml.Linq.XDocument.Load(f); }
            catch (System.Xml.XmlException ex) { throw new AssertException($"{Path.GetFileName(f)} : XML invalide ({ex.Message})"); }
        }
    }
}
