using System;
using System.Collections.Generic;

namespace AtelierPC.Core.Execution;

public sealed record ProcessOutcome(int ExitCode, IReadOnlyList<string> Lines, bool TimedOut = false, bool Simulated = false)
{
	public string Text => string.Join(Environment.NewLine, Lines);
}
