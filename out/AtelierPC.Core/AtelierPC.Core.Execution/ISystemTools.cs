namespace AtelierPC.Core.Execution;

public interface ISystemTools
{
	string WindowsDir { get; }

	string TempDir { get; }

	string Sys32(string exe);

	string? FindWinget();

	string? FindDefenderCli();
}
