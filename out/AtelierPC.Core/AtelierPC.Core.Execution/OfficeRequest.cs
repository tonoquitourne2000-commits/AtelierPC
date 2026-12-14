using System.Linq;

namespace AtelierPC.Core.Execution;

public sealed class OfficeRequest
{
	public required int ProductIndex { get; init; }

	public required bool ActivateOnly { get; init; }

	public string? Key { get; init; }

	public static string? NormalizeKey(string? raw)
	{
		if (raw == null)
		{
			return null;
		}
		string compact = new string(raw.Where((char c) => !char.IsWhiteSpace(c) && c != '-').ToArray()).ToUpperInvariant();
		if (compact.Length != 25 || !compact.All(char.IsAsciiLetterOrDigit))
		{
			return null;
		}
		return string.Join('-', from i in Enumerable.Range(0, 5)
			select compact.Substring(i * 5, 5));
	}
}
