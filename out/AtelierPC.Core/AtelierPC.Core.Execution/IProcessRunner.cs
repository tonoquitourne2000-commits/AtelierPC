using System;
using System.Threading;
using System.Threading.Tasks;

namespace AtelierPC.Core.Execution;

public interface IProcessRunner
{
	Task<ProcessOutcome> RunAsync(ProcessSpec spec, Action<string>? onLine, CancellationToken cancellationToken);
}
