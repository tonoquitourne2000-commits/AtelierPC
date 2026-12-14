namespace AtelierPC.Core.Execution;

public interface IScriptHost
{
	string PowerShellPath { get; }

	string Directory { get; }

	string GetScriptPath(string scriptName);
}
