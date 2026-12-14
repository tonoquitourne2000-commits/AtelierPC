using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__VersionPattern_0 : Regex
{
	private sealed class RunnerFactory : RegexRunnerFactory
	{
		private sealed class Runner : RegexRunner
		{
			protected override void Scan(ReadOnlySpan<char> inputSpan)
			{
				if (TryFindNextPossibleStartingPosition(inputSpan) && !TryMatchAtCurrentPosition(inputSpan))
				{
					runtextpos = inputSpan.Length;
				}
			}

			private bool TryFindNextPossibleStartingPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				if (num <= inputSpan.Length - 4 && num == 0)
				{
					return true;
				}
				runtextpos = inputSpan.Length;
				return false;
			}

			private bool TryMatchAtCurrentPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				int start = num;
				int num2 = 0;
				int num3 = 0;
				ReadOnlySpan<char> readOnlySpan = inputSpan.Slice(num);
				if (num != 0)
				{
					UncaptureUntil(0);
					return false;
				}
				num2 = num;
				if ((uint)readOnlySpan.Length < 2u || !char.IsDigit(readOnlySpan[0]) || !char.IsDigit(readOnlySpan[1]))
				{
					UncaptureUntil(0);
					return false;
				}
				num += 2;
				readOnlySpan = inputSpan.Slice(num);
				Capture(1, num2, num);
				if (readOnlySpan.IsEmpty || (readOnlySpan[0] | 0x20) != 104)
				{
					UncaptureUntil(0);
					return false;
				}
				num++;
				readOnlySpan = inputSpan.Slice(num);
				num3 = num;
				if (readOnlySpan.IsEmpty || !char.IsBetween(readOnlySpan[0], '1', '2'))
				{
					UncaptureUntil(0);
					return false;
				}
				num++;
				readOnlySpan = inputSpan.Slice(num);
				Capture(2, num3, num);
				if (num < inputSpan.Length - 1 || ((uint)num < (uint)inputSpan.Length && inputSpan[num] != '\n'))
				{
					UncaptureUntil(0);
					return false;
				}
				runtextpos = num;
				Capture(0, start, num);
				return true;
				[MethodImpl(MethodImplOptions.AggressiveInlining)]
				void UncaptureUntil(int capturePosition)
				{
					while (Crawlpos() > capturePosition)
					{
						Uncapture();
					}
				}
			}
		}

		protected override RegexRunner CreateInstance()
		{
			return new Runner();
		}
	}

	internal static readonly _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__VersionPattern_0 Instance = new _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__VersionPattern_0();

	private _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__VersionPattern_0()
	{
		pattern = "^(\\d{2})H([12])$";
		roptions = RegexOptions.IgnoreCase;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 3;
	}
}
