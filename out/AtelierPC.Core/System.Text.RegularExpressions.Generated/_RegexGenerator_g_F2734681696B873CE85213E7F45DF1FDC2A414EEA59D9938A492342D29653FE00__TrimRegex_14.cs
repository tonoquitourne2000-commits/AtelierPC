using System.CodeDom.Compiler;
using System.Collections;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__TrimRegex_14 : Regex
{
	private sealed class RunnerFactory : RegexRunnerFactory
	{
		private sealed class Runner : RegexRunner
		{
			protected override void Scan(ReadOnlySpan<char> inputSpan)
			{
				while (TryFindNextPossibleStartingPosition(inputSpan) && !TryMatchAtCurrentPosition(inputSpan) && runtextpos != inputSpan.Length)
				{
					runtextpos++;
					if (_003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
				}
			}

			private bool TryFindNextPossibleStartingPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				if (num <= inputSpan.Length - 21)
				{
					int num2 = inputSpan.Slice(num).IndexOfNonAsciiOrAny_3029F8E1372CC7789BE8764BBEFE2BE8C1853D28EE90600EA16B53A2056B024B();
					if (num2 >= 0)
					{
						runtextpos = num + num2;
						return true;
					}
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
				int pos = 0;
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				num3 = 0;
				while (true)
				{
					_003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.StackPush(ref runstack, ref pos, Crawlpos(), num);
					num3++;
					int start2 = num;
					if (!span.IsEmpty)
					{
						switch (span[0])
						{
						case 'N':
						case 'n':
							if ((uint)span.Length < 4u || !span.Slice(1).StartsWith("tfs", StringComparison.OrdinalIgnoreCase))
							{
								break;
							}
							num += 4;
							span = inputSpan.Slice(num);
							goto IL_00d9;
						case 'R':
						case 'r':
							if ((uint)span.Length < 4u || !span.Slice(1).StartsWith("efs", StringComparison.OrdinalIgnoreCase))
							{
								break;
							}
							num += 4;
							span = inputSpan.Slice(num);
							goto IL_00d9;
						}
					}
					goto IL_00eb;
					IL_0129:
					int i;
					for (i = 0; (uint)i < (uint)span.Length && char.IsWhiteSpace(span[i]); i++)
					{
					}
					span = span.Slice(i);
					num += i;
					if ((uint)span.Length >= 19u && span.StartsWith("disabledeletenotify", StringComparison.OrdinalIgnoreCase))
					{
						int j;
						for (j = 19; (uint)j < (uint)span.Length && char.IsWhiteSpace(span[j]); j++)
						{
						}
						span = span.Slice(j);
						num += j;
						if (!span.IsEmpty && span[0] == '=')
						{
							int k;
							for (k = 1; (uint)k < (uint)span.Length && char.IsWhiteSpace(span[k]); k++)
							{
							}
							span = span.Slice(k);
							num += k;
							num2 = num;
							if (!span.IsEmpty && char.IsDigit(span[0]))
							{
								break;
							}
						}
					}
					goto IL_00eb;
					IL_00d9:
					Capture(1, start2, num);
					if (num3 == 0)
					{
						continue;
					}
					goto IL_0129;
					IL_00eb:
					if (--num3 < 0)
					{
						UncaptureUntil(0);
						return false;
					}
					num = runstack[--pos];
					UncaptureUntil(runstack[--pos]);
					span = inputSpan.Slice(num);
					goto IL_0129;
				}
				num++;
				span = inputSpan.Slice(num);
				Capture(2, num2, num);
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

	internal static readonly _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__TrimRegex_14 Instance = new _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__TrimRegex_14();

	private _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__TrimRegex_14()
	{
		pattern = "(?<fs>NTFS|ReFS)?\\s*DisableDeleteNotify\\s*=\\s*(?<v>\\d)";
		roptions = RegexOptions.IgnoreCase;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		CapNames = new Hashtable
		{
			{ "0", 0 },
			{ "fs", 1 },
			{ "v", 2 }
		};
		capslist = new string[3] { "0", "fs", "v" };
		capsize = 3;
	}
}
