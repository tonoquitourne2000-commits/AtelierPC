using AtelierPC.Core.Execution;
using AtelierPC.Core.Parsing;

namespace AtelierPC.Core.Tests;

public static class ParsingTests
{
    // Sorties réelles d'un Windows en français.
    const string RegDwordFr = "\r\nHKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Services\\mountmgr\r\n    NoAutoMount    REG_DWORD    0x1\r\n\r\n";
    const string RegStringFr = "\r\nHKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows Photo Viewer\\Capabilities\\FileAssociations\r\n    .jpg    REG_SZ    PhotoViewer.FileAssoc.Tiff\r\n";

    public static void RegDword_IsParsed() => Assert.Equal(1u, WindowsOutputParsers.ParseRegDword(RegDwordFr, "NoAutoMount"));
    public static void RegDword_OtherName_IsNull() => Assert.Null(WindowsOutputParsers.ParseRegDword(RegDwordFr, "SanPolicy"));
    public static void RegDword_Hex() => Assert.Equal(255u, WindowsOutputParsers.ParseRegDword("    TaskbarAl    REG_DWORD    0xff", "TaskbarAl"));
    public static void RegString_IsParsed() => Assert.Equal("PhotoViewer.FileAssoc.Tiff", WindowsOutputParsers.ParseRegString(RegStringFr, ".jpg"));
    public static void RegString_WrongType_IsNull() => Assert.Null(WindowsOutputParsers.ParseRegString(RegDwordFr, "NoAutoMount"));

    public static void Trim_Windows11()
    {
        var (ntfs, refs) = WindowsOutputParsers.ParseTrim("NTFS DisableDeleteNotify = 0  (Désactivé)\r\nReFS DisableDeleteNotify = 1  (Activé)\r\n");
        Assert.Equal(false, ntfs);
        Assert.Equal(true, refs);
    }

    public static void Trim_OldWindows_SingleLine()
    {
        var (ntfs, refs) = WindowsOutputParsers.ParseTrim("DisableDeleteNotify = 1\r\n");
        Assert.Equal(true, ntfs);
        Assert.Null(refs);
    }

    public static void ActiveScheme_French()
    {
        var g = WindowsOutputParsers.ParseActiveScheme("GUID du mode de gestion de l’alimentation : 381b4222-f694-41f0-9685-ff5bb260df2e  (Utilisation normale)");
        Assert.Equal(new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), g);
    }

    public static void PowerQuery_ReturnsAcAndDc()
    {
        const string text = """
            GUID du mode de gestion de l’alimentation : 381b4222-f694-41f0-9685-ff5bb260df2e  (Utilisation normale)
              GUID du sous-groupe : 238c9fa8-0aad-41ed-83f4-97be242c8f20  (Veille)
                GUID du paramètre d’alimentation : 29f6c1db-86da-48c5-9fdb-f2b67b1f44da  (Mettre en veille après)
                  Paramètre minimal possible : 0x00000000
                  Paramètre maximal possible : 0xffffffff
                  Incrément de paramètre possible : 0x00000001
                  Unités de paramètre possibles : Secondes
                Index du paramètre d’alimentation secteur actuel : 0x00000708
                Index du paramètre d’alimentation sur batterie actuel : 0x00000384
            """;
        var r = WindowsOutputParsers.ParseAcDcIndices(text);
        Assert.Equal((1800u, 900u), r!.Value);
    }

    public static void PowerQuery_Garbage_IsNull() => Assert.Null(WindowsOutputParsers.ParseAcDcIndices("Paramètre non valide"));

    public static void ServiceState_French()
    {
        Assert.Equal(true, WindowsOutputParsers.ParseServiceRunning("NOM_SERVICE: Spooler\r\n        TYPE               : 110  WIN32_OWN_PROCESS\r\n        ÉTAT              : 4  RUNNING\r\n"));
        Assert.Equal(false, WindowsOutputParsers.ParseServiceRunning("        ÉTAT              : 1  STOPPED"));
        Assert.Null(WindowsOutputParsers.ParseServiceRunning("Le service spécifié n’existe pas"));
    }

    public static void BootMenuPolicy()
    {
        Assert.Equal("Legacy", WindowsOutputParsers.ParseBootMenuPolicy("identificateur          {current}\r\nbootmenupolicy          Legacy\r\n"));
        Assert.Equal("Standard", WindowsOutputParsers.ParseBootMenuPolicy("identificateur          {current}\r\n"));
    }

    public static void ScriptProtocol_AllMessages()
    {
        Assert.Equal(new ScriptMessage.Step("Recherche"), ScriptMessage.Parse("@@STEP|Recherche"));
        Assert.Equal(new ScriptMessage.Progress(42.5, "Téléchargement 1/3"), ScriptMessage.Parse("@@PROGRESS|42,5|Téléchargement 1/3"));
        Assert.Equal(new ScriptMessage.Progress(100, null), ScriptMessage.Parse("@@PROGRESS|180"));
        Assert.Equal(new ScriptMessage.Warning("Attention | barre"), ScriptMessage.Parse("@@WARN|Attention | barre"));
        Assert.Equal(new ScriptMessage.Result("OK", true, "3 mises à jour | installées"), ScriptMessage.Parse("@@RESULT|OK|REBOOT|3 mises à jour | installées"));
        Assert.Equal(new ScriptMessage.Json("{\"a\":1}"), ScriptMessage.Parse("@@JSON|{\"a\":1}"));
        Assert.Equal(new ScriptMessage.Plain("texte"), ScriptMessage.Parse("texte"));
        Assert.Equal(new ScriptMessage.Plain("@@RESULT|BIZARRE|X|y"), ScriptMessage.Parse("@@RESULT|BIZARRE|X|y"));
        Assert.Equal(new ScriptMessage.Plain("@@PROGRESS|abc"), ScriptMessage.Parse("@@PROGRESS|abc"));
    }

    public static void Percent_Dism() => Assert.Equal(42.5, PercentParser.TryParse("[=========                 42.5%                          ]"));
    public static void Percent_Sfc_French() => Assert.Equal(10.0, PercentParser.TryParse("Vérification 10% terminée."));
    public static void Percent_FrenchDecimal() => Assert.Equal(62.0, PercentParser.TryParse("[====  62,0 %  ]"));
    public static void Percent_None() => Assert.Null(PercentParser.TryParse("Opération réussie."));
    public static void Percent_OutOfRange_Ignored() => Assert.Null(PercentParser.TryParse("Croissance de 250%"));
    public static void BareProgress()
    {
        Assert.True(PercentParser.IsBareProgress("[=====  42.0%  ]"));
        Assert.False(PercentParser.IsBareProgress("Vérification 10% terminée."));
    }

    public static void Cleaner_KeepsLastCarriageReturnSegment()
    {
        var c = new OutputCleaner();
        Assert.Equal("Terminé", c.Clean("10%\r20%\rTerminé").Single());
    }

    public static void Cleaner_RemovesAnsiBlocksAndSpinners()
    {
        var c = new OutputCleaner();
        Assert.Equal("Téléchargement", c.Clean("\u001b[32mTéléchargement\u001b[0m").Single());
        Assert.Equal(0, c.Clean("  -  ").Count());
        Assert.Equal(0, c.Clean(" \\ ").Count());
        Assert.Equal("42 %", c.Clean("███▒▒ 42 %").Single());
    }

    public static void Cleaner_RemovesDuplicatesAndSizeProgress()
    {
        var c = new OutputCleaner();
        Assert.Equal(1, c.Clean("Installation réussie").Count());
        Assert.Equal(0, c.Clean("Installation réussie").Count());
        Assert.Equal(0, c.Clean("  12.5 MB / 80.1 MB").Count());
        Assert.Equal(0, c.Clean("1,00 Ko / 3,00 Ko").Count());
    }

    public static void ExitCodes_Winget()
    {
        Assert.Equal(Model.ActionStatus.Reussi, ExitCodes.WingetPackage(0, "X").Status);
        Assert.Equal(Model.ActionStatus.Reussi, ExitCodes.WingetPackage(unchecked((int)0x8A150061), "X").Status);
        Assert.Equal(Model.ActionStatus.Reussi, ExitCodes.WingetPackage(unchecked((int)0x8A15002B), "X").Status);
        Assert.True(ExitCodes.WingetPackage(unchecked((int)0x8A150109), "X").RebootRequired);
        Assert.Equal(Model.ActionStatus.Echec, ExitCodes.WingetPackage(unchecked((int)0x8A150014), "X").Status);
        Assert.Contains("0x8A15FFFF", ExitCodes.WingetPackage(unchecked((int)0x8A15FFFF), "X").Message);
        Assert.Equal(Model.ActionStatus.Reussi, ExitCodes.WingetUpgradeAll(unchecked((int)0x8A15002B)).Status);
        Assert.Equal(Model.ActionStatus.ReussiAvecAvertissements, ExitCodes.WingetUpgradeAll(1).Status);
    }

    public static void ExitCodes_GenericAndDism()
    {
        Assert.True(ExitCodes.Generic(3010, "X").RebootRequired);
        Assert.Equal(Model.ActionStatus.Echec, ExitCodes.Generic(5, "X").Status);
        Assert.True(ExitCodes.Dism(3010, "X").RebootRequired);
        Assert.Equal(Model.ActionStatus.ReussiAvecAvertissements, ExitCodes.Sfc(1).Status);
    }
}
