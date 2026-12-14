using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using AtelierPC.Core.Actions;

namespace AtelierPC.Services;

public static class LocalFiles
{
    public static readonly Dictionary<string, string[]> Configs = new Dictionary<string, string[]>
    {
        ["VLC"] = new string[2] { "vlc\\vlcrc", "vlc\\vlc-qt-interface.ini" },
        ["Notepad++"] = new string[2] { "Notepad++\\config.xml", "Notepad++\\stylers.xml" },
        ["VS Code"] = new string[2] { "Code\\User\\settings.json", "Code\\User\\keybindings.json" },
        ["OBS Studio"] = new string[2] { "obs-studio\\global.ini", "obs-studio\\user.ini" },
        ["Audacity"] = new string[1] { "audacity\\audacity.cfg" },
        ["LibreOffice"] = new string[1] { "LibreOffice\\4\\user\\registrymodifications.xcu" },
        ["FileZilla"] = new string[1] { "FileZilla\\layout.xml" }
    };

    public static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    private static string Hosts => Path.Combine(Environment.SystemDirectory, "drivers", "etc", "hosts");

    private static string Safe(string root, string relative)
    {
        string text = root;
        foreach (string item in new string[1] { "" }.Concat(relative.Split('\\')))
        {
            text = Path.Combine(text, item);
            if ((Directory.Exists(text) || File.Exists(text)) && File.GetAttributes(text).HasFlag(FileAttributes.ReparsePoint))
            {
                throw new IOException("Lien ignoré · " + relative);
            }
        }
        return text;
    }

    public static int Copy(string folder, string[] names, bool restore, CancellationToken token)
    {
        string root = (restore ? folder : Roaming);
        string root2 = (restore ? Roaming : folder);
        string root3 = Path.Combine(Roaming, "AtelierPC", "Avant-" + Guid.NewGuid().ToString("N"));
        int num = 0;
        foreach (string item in names.SelectMany((string name) => Configs[name]))
        {
            token.ThrowIfCancellationRequested();
            string text = Safe(root, item);
            string text2 = Safe(root2, item);
            if (File.Exists(text))
            {
                if (new FileInfo(text).Length > 16777216)
                {
                    throw new IOException("Fichier trop volumineux.");
                }
                if (restore && File.Exists(text2))
                {
                    string text3 = Safe(root3, item);
                    Directory.CreateDirectory(Path.GetDirectoryName(text3));
                    File.Copy(text2, text3);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(text2));
                string text4 = text2 + "." + Guid.NewGuid().ToString("N");
                File.Copy(text, text4);
                File.Move(text4, text2, restore);
                num++;
            }
        }
        if (num == 0)
        {
            throw new IOException("Aucun fichier de préférences compatible dans la source.");
        }
        return num;
    }

    public static string ReadHosts()
    {
        return Encoding.Latin1.GetString(File.ReadAllBytes(Hosts));
    }

    public static void UpdateHosts(string? domains)
    {
        if (File.GetAttributes(Hosts).HasFlag(FileAttributes.ReparsePoint))
        {
            throw new IOException("Fichier hosts redirigé.");
        }
        FileStream file = new FileStream(Hosts, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
        try
        {
            if (file.Length > 16000000)
            {
                throw new IOException("Fichier hosts trop volumineux.");
            }
            byte[] array = new byte[(int)file.Length];
            file.ReadExactly(array);
            if (((ReadOnlySpan<byte>)array).Contains((byte)0))
            {
                throw new IOException("Encodage hosts incompatible.");
            }
            byte[] bytes = Encoding.Latin1.GetBytes(ToolRules.Rewrite(Encoding.Latin1.GetString(array), domains));
            if (bytes.SequenceEqual(array))
            {
                return;
            }
            using (FileStream fileStream = new FileStream(Hosts + ".AtelierPC-" + Guid.NewGuid().ToString("N") + ".bak", FileMode.CreateNew))
            {
                fileStream.Write(array);
            }
            try
            {
                Write(bytes);
            }
            catch
            {
                Write(array);
                throw;
            }
        }
        finally
        {
            if (file != null)
            {
                ((IDisposable)file).Dispose();
            }
        }
        void Write(byte[] data)
        {
            file.Position = 0L;
            file.Write(data);
            file.SetLength(data.Length);
            file.Flush(flushToDisk: true);
        }
    }
}
