namespace AtelierPC.Core.Actions;

public sealed record DesktopIcon(string Name, string Id, bool HiddenByDefault)
{
    public static readonly DesktopIcon[] All = new DesktopIcon[5]
    {
        new DesktopIcon("Ce PC", "{20D04FE0-3AEA-1069-A2D8-08002B30309D}", HiddenByDefault: true),
        new DesktopIcon("Corbeille", "{645FF040-5081-101B-9F08-00AA002F954E}", HiddenByDefault: false),
        new DesktopIcon("Fichiers de l’utilisateur", "{59031A47-3F72-44A7-89C5-5595FE6B30EE}", HiddenByDefault: true),
        new DesktopIcon("Réseau", "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}", HiddenByDefault: true),
        new DesktopIcon("Panneau de configuration", "{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}", HiddenByDefault: true)
    };

    public string State(object? value, bool hideAll)
    {
        if ((value ?? ((object)(HiddenByDefault ? 1 : 0))) is int num)
        {
            switch (num)
            {
            case 0:
                if (hideAll)
                {
                    return "Masquée (bureau entier)";
                }
                return "Visible";
            case 1:
                return "Masquée";
            }
        }
        return "Non disponible";
    }
}
