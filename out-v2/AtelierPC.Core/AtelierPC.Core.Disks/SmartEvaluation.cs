using System.Collections.Generic;

namespace AtelierPC.Core.Disks;

public sealed record SmartEvaluation(DiskHealth Health, int? LifePercent, double? TerabytesWritten, IReadOnlyList<string> Reasons, IReadOnlyList<string> Advice)
{
	public string HealthLabel => SmartEvaluator.Label(Health);
}
