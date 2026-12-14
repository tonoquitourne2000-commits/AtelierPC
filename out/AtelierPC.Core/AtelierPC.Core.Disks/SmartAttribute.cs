namespace AtelierPC.Core.Disks;

public sealed record SmartAttribute(int Id, string Name, string FrenchName, int Value, int Worst, int Threshold, long Raw, string RawText, bool Prefailure, string? WhenFailed)
{
	public bool BelowThreshold
	{
		get
		{
			if (Threshold > 0 && Value > 0)
			{
				return Value <= Threshold;
			}
			return false;
		}
	}
}
