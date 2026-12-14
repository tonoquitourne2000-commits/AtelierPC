namespace AtelierPC.ViewModels;

public sealed record LiveLogLine(string Time, string Text, string Kind, string Action = "");
