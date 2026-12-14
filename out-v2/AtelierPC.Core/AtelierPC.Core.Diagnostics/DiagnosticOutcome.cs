using System.Collections.Generic;
using AtelierPC.Core.Disks;
using AtelierPC.Core.Reports;

namespace AtelierPC.Core.Diagnostics;

public sealed record DiagnosticOutcome(DiagnosticData Data, IReadOnlyList<CheckItem> Checks, PcScoreResult Score, IReadOnlyList<DiskHealthEntry> Disks);
