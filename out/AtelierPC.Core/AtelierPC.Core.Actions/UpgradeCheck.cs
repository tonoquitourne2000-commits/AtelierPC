using System.Collections.Generic;
using AtelierPC.Core.Diagnostics;
using AtelierPC.Core.Reports;

namespace AtelierPC.Core.Actions;

public sealed record UpgradeCheck(Win11Info Info, IReadOnlyList<CheckItem> Checks, bool Compatible, string Path);
