namespace AtelierPC.Core.Reports;

public sealed record CheckItem(string Category, string Title, CheckStatus Status, string Detail, string? Advice = null)
{
	public string StatusLabel => HtmlReport.Label(Status);
}
