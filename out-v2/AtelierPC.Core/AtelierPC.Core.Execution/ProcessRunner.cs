using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace AtelierPC.Core.Execution;

public sealed class ProcessRunner : IProcessRunner
{
	static ProcessRunner()
	{
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
	}

	public static Encoding ResolveEncoding(OutputEncoding encoding)
	{
		return encoding switch
		{
			OutputEncoding.Utf8 => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), 
			OutputEncoding.Utf16 => Encoding.Unicode, 
			_ => GetOemEncoding(), 
		};
	}

	private static Encoding GetOemEncoding()
	{
		try
		{
			int oEMCodePage = CultureInfo.CurrentCulture.TextInfo.OEMCodePage;
			return Encoding.GetEncoding((oEMCodePage > 0) ? oEMCodePage : 850);
		}
		catch
		{
			return Encoding.GetEncoding(850);
		}
	}

	public async Task<ProcessOutcome> RunAsync(ProcessSpec spec, Action<string>? onLine, CancellationToken cancellationToken)
	{
		if (spec.Detached)
		{
			return StartDetached(spec);
		}
		ProcessStartInfo processStartInfo = new ProcessStartInfo(spec.FileName)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			RedirectStandardInput = (spec.SecretStdin != null),
			StandardOutputEncoding = ResolveEncoding(spec.Encoding),
			StandardErrorEncoding = ResolveEncoding(spec.Encoding)
		};
		foreach (string argument in spec.Arguments)
		{
			processStartInfo.ArgumentList.Add(argument);
		}
		List<string> lines = new List<string>();
		OutputCleaner cleaner = new OutputCleaner();
		object gate = new object();
		using (Process process = new Process
		{
			StartInfo = processStartInfo
		})
		{
			try
			{
				if (!process.Start())
				{
					throw new InvalidOperationException("Impossible de lancer " + spec.FileName + ".");
				}
			}
			catch (Win32Exception ex)
			{
				throw new InvalidOperationException("Impossible de lancer " + Path.GetFileName(spec.FileName) + " : " + ex.Message, ex);
			}
			Task stdout = PumpAsync(process.StandardOutput, Handle);
			Task stderr = PumpAsync(process.StandardError, Handle);
			if (spec.SecretStdin != null)
			{
				try
				{
					await process.StandardInput.WriteLineAsync(spec.SecretStdin.AsMemory(), cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
					process.StandardInput.Close();
				}
				catch (IOException)
				{
				}
			}
			TimeSpan? timeout = spec.Timeout;
			CancellationTokenSource cancellationTokenSource;
			if (timeout.HasValue)
			{
				TimeSpan valueOrDefault = timeout.GetValueOrDefault();
				cancellationTokenSource = new CancellationTokenSource(valueOrDefault);
			}
			else
			{
				cancellationTokenSource = new CancellationTokenSource();
			}
			using CancellationTokenSource timeoutCts = cancellationTokenSource;
			using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
			try
			{
				await process.WaitForExitAsync(linked.Token).ConfigureAwait(continueOnCapturedContext: false);
			}
			catch (OperationCanceledException)
			{
				TryKill(process);
				await DrainAsync(stdout, stderr).ConfigureAwait(continueOnCapturedContext: false);
				if (cancellationToken.IsCancellationRequested)
				{
					throw;
				}
				lock (gate)
				{
					return new ProcessOutcome(-1, lines.ToList(), TimedOut: true);
				}
			}
			await DrainAsync(stdout, stderr).ConfigureAwait(continueOnCapturedContext: false);
			lock (gate)
			{
				return new ProcessOutcome(process.ExitCode, lines.ToList());
			}
		}
		void Handle(string raw)
		{
			lock (gate)
			{
				foreach (string item in cleaner.Clean(raw))
				{
					lines.Add(item);
					onLine?.Invoke(item);
				}
			}
		}
	}

	private static ProcessOutcome StartDetached(ProcessSpec spec)
	{
		ProcessStartInfo processStartInfo = new ProcessStartInfo(spec.FileName)
		{
			UseShellExecute = false
		};
		foreach (string argument in spec.Arguments)
		{
			processStartInfo.ArgumentList.Add(argument);
		}
		using (Process.Start(processStartInfo) ?? throw new InvalidOperationException("Impossible de lancer " + spec.FileName + "."))
		{
			return new ProcessOutcome(0, Array.Empty<string>());
		}
	}

	private static async Task DrainAsync(Task a, Task b)
	{
		InlineArray2<Task> buffer = default;
		buffer[0] = a;
		buffer[1] = b;
		await Task.WhenAny(Task.WhenAll(buffer), Task.Delay(TimeSpan.FromSeconds(5L))).ConfigureAwait(continueOnCapturedContext: false);
	}

	internal static async Task PumpAsync(TextReader reader, Action<string> onSegment)
	{
		char[] buffer = new char[4096];
		StringBuilder current = new StringBuilder();
		try
		{
			int num;
			while ((num = await reader.ReadAsync(buffer.AsMemory()).ConfigureAwait(continueOnCapturedContext: false)) > 0)
			{
				for (int i = 0; i < num; i++)
				{
					char c = buffer[i];
					if ((c == '\n' || c == '\r') ? true : false)
					{
						if (current.Length > 0)
						{
							onSegment(current.ToString());
							current.Clear();
						}
					}
					else
					{
						current.Append(c);
					}
				}
			}
		}
		catch (ObjectDisposedException)
		{
		}
		catch (IOException)
		{
		}
		if (current.Length > 0)
		{
			onSegment(current.ToString());
		}
	}

	private static void TryKill(Process p)
	{
		try
		{
			if (!p.HasExited)
			{
				p.Kill(entireProcessTree: true);
			}
		}
		catch
		{
		}
	}
}
