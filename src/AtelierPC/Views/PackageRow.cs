using AtelierPC.Core.Config;
using AtelierPC.ViewModels;

namespace AtelierPC.Views;

public class PackageRow(PackageInfo info) : ObservableObject
{
    private bool selected;

    private string version = "";

    private string status = "";

    public SoftwareItem Item { get; } = new SoftwareItem
    {
        Name = info.Name,
        WingetId = info.WingetId,
        Default = false
    };

    public string Category => info.Category;

    public string Detail => Category + " · " + Item.WingetId;

    public bool Selected
    {
        get
        {
            return selected;
        }
        set
        {
            Set(ref selected, value, "Selected");
        }
    }

    public string Version
    {
        get
        {
            return version;
        }
        set
        {
            Set(ref version, value, "Version");
        }
    }

    public string? FailedVerb { get; set; }

    public string Status
    {
        get
        {
            return status;
        }
        set
        {
            Set(ref status, value, "Status");
        }
    }
}
