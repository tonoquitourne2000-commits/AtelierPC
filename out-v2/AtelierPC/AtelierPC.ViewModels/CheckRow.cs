using AtelierPC.Core.Reports;

namespace AtelierPC.ViewModels;

public sealed class CheckRow
{
	public string Category { get; }

	public string Title { get; }

	public string Detail { get; }

	public string? Advice { get; }

	public bool HasAdvice => !string.IsNullOrWhiteSpace(Advice);

	public string StatusLabel { get; }

	public string Kind { get; }

	public CheckRow(CheckItem c)
	{
		Category = c.Category;
		Title = c.Title;
		Detail = c.Detail;
		Advice = c.Advice;
		StatusLabel = c.StatusLabel;
		Kind = c.Status switch
		{
			CheckStatus.Ok => "ok", 
			CheckStatus.Attention => "warn", 
			CheckStatus.Probleme => "error", 
			_ => "info", 
		};
	}
}
