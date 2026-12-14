using System;
using System.Collections.Generic;
using System.Linq;

namespace AtelierPC.Core.Config;

public sealed class AppSettings
{
	public const int CurrentVersion = 3;

	public static readonly IReadOnlyDictionary<string, (string Id, string OldName, string NewName)> FrenchPackages = new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase)
	{
		["Mozilla.Firefox"] = ("Mozilla.Firefox.fr", "Mozilla Firefox", "Mozilla Firefox (français)"),
		["Mozilla.Firefox.ESR"] = ("Mozilla.Firefox.ESR.fr", "Mozilla Firefox ESR", "Mozilla Firefox ESR (français)"),
		["Mozilla.Thunderbird"] = ("Mozilla.Thunderbird.fr", "Mozilla Thunderbird", "Mozilla Thunderbird (français)")
	};

	public int Version { get; set; }

	public BrandSettings Brand { get; set; } = new BrandSettings();

	public List<SoftwareItem> Software { get; set; } = new List<SoftwareItem>();

	public OfficeSettings Office { get; set; } = new OfficeSettings();

	public WindowsSettings Windows { get; set; } = new WindowsSettings();

	public static List<OfficeProduct> DefaultOfficeProducts()
	{
		return new List<OfficeProduct>
		{
			new OfficeProduct
			{
				Label = "Microsoft 365 Personnel / Famille (abonnement, activation par compte Microsoft)",
				ProductId = "O365HomePremRetail",
				Channel = "Current",
				RequiresKey = false
			},
			new OfficeProduct
			{
				Label = "Microsoft 365 Business Standard / Apps for business (abonnement professionnel)",
				ProductId = "O365BusinessRetail",
				Channel = "Current",
				RequiresKey = false
			},
			new OfficeProduct
			{
				Label = "Office Famille 2024 (achat unique, activation par compte Microsoft)",
				ProductId = "Home2024Retail",
				Channel = "Current",
				RequiresKey = false
			},
			new OfficeProduct
			{
				Label = "Office Famille et Petite Entreprise 2024 (achat unique, activation par compte Microsoft)",
				ProductId = "HomeBusiness2024Retail",
				Channel = "Current",
				RequiresKey = false
			},
			new OfficeProduct
			{
				Label = "Office LTSC Professionnel Plus 2024 (licence en volume, clé requise)",
				ProductId = "ProPlus2024Volume",
				Channel = "PerpetualVL2024",
				RequiresKey = true
			},
			new OfficeProduct
			{
				Label = "Office LTSC Standard 2024 (licence en volume, clé requise)",
				ProductId = "Standard2024Volume",
				Channel = "PerpetualVL2024",
				RequiresKey = true
			}
		};
	}

	public bool Migrate()
	{
		if (Version >= 3)
		{
			return false;
		}
		OfficeSettings officeSettings;
		if (Office == null)
		{
			officeSettings = (Office = new OfficeSettings());
		}
		officeSettings = Office;
		if (officeSettings.Products == null)
		{
			List<OfficeProduct> list = (officeSettings.Products = new List<OfficeProduct>());
		}
		if (Version < 2)
		{
			List<OfficeProduct> collection = (from d in DefaultOfficeProducts()
				where !d.KeyNeeded && !Office.Products.Any((OfficeProduct p) => string.Equals(p?.ProductId, d.ProductId, StringComparison.OrdinalIgnoreCase))
				select d).ToList();
			Office.Products.InsertRange(0, collection);
		}
		if (Version < 3)
		{
			if (Software == null)
			{
				List<SoftwareItem> list3 = (Software = new List<SoftwareItem>());
			}
			foreach (SoftwareItem item in Software.Where((SoftwareItem i) => i != null))
			{
				if (FrenchPackages.TryGetValue(item.WingetId ?? string.Empty, out (string, string, string) value))
				{
					(item.WingetId, _, _) = value;
					if (string.Equals(item.Name, value.Item2, StringComparison.OrdinalIgnoreCase))
					{
						item.Name = value.Item3;
					}
				}
			}
		}
		if (Windows == null)
		{
			WindowsSettings windowsSettings = (Windows = new WindowsSettings());
		}
		Version = 3;
		return true;
	}

	public static AppSettings CreateDefault()
	{
		return new AppSettings
		{
			Version = 3,
			Software = 
			{
				new SoftwareItem
				{
					Name = "Mozilla Firefox (français)",
					WingetId = "Mozilla.Firefox.fr"
				},
				new SoftwareItem
				{
					Name = "VLC media player",
					WingetId = "VideoLAN.VLC"
				},
				new SoftwareItem
				{
					Name = "7-Zip",
					WingetId = "7zip.7zip"
				}
			},
			Office = new OfficeSettings
			{
				Products = DefaultOfficeProducts()
			}
		};
	}

	public List<string> Normalize()
	{
		List<string> list = new List<string>();
		BrandSettings brandSettings;
		if (Brand == null)
		{
			brandSettings = (Brand = new BrandSettings());
		}
		if (Software == null)
		{
			List<SoftwareItem> list2 = (Software = new List<SoftwareItem>());
		}
		OfficeSettings officeSettings;
		if (Office == null)
		{
			officeSettings = (Office = new OfficeSettings());
		}
		officeSettings = Office;
		if (officeSettings.Products == null)
		{
			List<OfficeProduct> list4 = (officeSettings.Products = new List<OfficeProduct>());
		}
		int count = Software.Count;
		Software = (from g in Software.Where((SoftwareItem s) => s != null && !string.IsNullOrWhiteSpace(s.Name) && IsValidWingetId(s.WingetId)).GroupBy((SoftwareItem s) => s.WingetId, StringComparer.OrdinalIgnoreCase)
			select g.First()).ToList();
		if (Software.Count != count)
		{
			list.Add("Certains logiciels du catalogue étaient incomplets, invalides ou en double : ils ont été ignorés.");
		}
		count = Office.Products.Count;
		Office.Products = Office.Products.Where((OfficeProduct p) => p != null && !string.IsNullOrWhiteSpace(p.Label) && IsSafeToken(p.ProductId) && IsSafeToken(p.Channel)).ToList();
		if (Office.Products.Count != count)
		{
			list.Add("Certains produits Office étaient incomplets : ils ont été ignorés.");
		}
		string architecture = Office.Architecture;
		if ((!(architecture == "32") && !(architecture == "64")) || 1 == 0)
		{
			Office.Architecture = "64";
			list.Add("Architecture Office invalide : 64 bits utilisé.");
		}
		if (!IsSafeToken(Office.Language))
		{
			Office.Language = "fr-fr";
			list.Add("Langue Office invalide : fr-fr utilisé.");
		}
		if (string.IsNullOrWhiteSpace(Office.SetupPath))
		{
			Office.SetupPath = "OfficeODT\\setup.exe";
		}
		if (Windows == null)
		{
			WindowsSettings windowsSettings = (Windows = new WindowsSettings());
		}
		if (!IsWindowsVersion(Windows.TargetVersion))
		{
			Windows.TargetVersion = "26H2";
			list.Add("Version de Windows visée invalide : 26H2 utilisée.");
		}
		if (string.IsNullOrWhiteSpace(Brand.AppName))
		{
			Brand.AppName = "AtelierPC";
		}
		brandSettings = Brand;
		if (brandSettings.Company == null)
		{
			architecture = (brandSettings.Company = string.Empty);
		}
		return list;
	}

	public static bool IsValidWingetId(string? id)
	{
		if (!string.IsNullOrWhiteSpace(id) && id.Length <= 128)
		{
			return id.All((char c) =>
			{
				bool flag = char.IsAsciiLetterOrDigit(c);
				if (!flag)
				{
					bool flag2;
					switch (c)
					{
					case '+':
					case '-':
					case '.':
					case '_':
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					flag = flag2;
				}
				return flag;
			});
		}
		return false;
	}

	public static bool IsWindowsVersion(string? v)
	{
		bool flag = v != null && v.Length == 4 && char.IsAsciiDigit(v[0]) && char.IsAsciiDigit(v[1]);
		if (flag)
		{
			char c = v[2];
			bool flag2 = ((c == 'H' || c == 'h') ? true : false);
			flag = flag2;
		}
		bool flag3 = flag;
		if (flag3)
		{
			char c = v[3];
			bool flag2 = ((c == '1' || c == '2') ? true : false);
			flag3 = flag2;
		}
		return flag3;
	}

	public static bool IsSafeToken(string? s)
	{
		if (!string.IsNullOrWhiteSpace(s) && s.Length <= 64)
		{
			return s.All((char c) =>
			{
				bool flag = char.IsAsciiLetterOrDigit(c);
				if (!flag)
				{
					bool flag2 = ((c == '-' || c == '.' || c == '_') ? true : false);
					flag = flag2;
				}
				return flag;
			});
		}
		return false;
	}
}
