using System.Collections.Generic;

namespace AtelierPC.Views;

public class ProfileStore
{
    public string Default { get; set; } = "Standard FH";

    public Dictionary<string, string[]> Profiles { get; set; } = new Dictionary<string, string[]>
    {
        ["Standard FH"] = new string[4] { "Mozilla.Firefox.fr", "VideoLAN.VLC", "7zip.7zip", "Adobe.Acrobat.Reader.64-bit" },
        ["PC Gamer"] = new string[8] { "Valve.Steam", "EpicGames.EpicGamesLauncher", "Discord.Discord", "GOG.Galaxy", "ElectronicArts.EADesktop", "Ubisoft.Connect", "Mozilla.Firefox.fr", "VideoLAN.VLC" },
        ["Bureautique"] = new string[5] { "Mozilla.Firefox.fr", "TheDocumentFoundation.LibreOffice", "Mozilla.Thunderbird", "Adobe.Acrobat.Reader.64-bit", "7zip.7zip" },
        ["Diagnostic atelier"] = new string[5] { "CrystalDewWorld.CrystalDiskInfo", "CrystalDewWorld.CrystalDiskMark", "CPUID.CPU-Z", "TechPowerUp.GPU-Z", "REALiX.HWiNFO" }
    };
}
