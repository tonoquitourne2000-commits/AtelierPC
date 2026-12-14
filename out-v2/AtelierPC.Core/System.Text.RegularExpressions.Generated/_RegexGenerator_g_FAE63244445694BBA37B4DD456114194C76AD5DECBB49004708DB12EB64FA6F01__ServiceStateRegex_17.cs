using System.CodeDom.Compiler;
using System.Collections;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__ServiceStateRegex_17 : Regex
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
					if (_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
				}
			}

			private bool TryFindNextPossibleStartingPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				if (num <= inputSpan.Length - 8)
				{
					ReadOnlySpan<char> readOnlySpan = inputSpan.Slice(num);
					int num2;
					for (num2 = 0; num2 < readOnlySpan.Length - 7; num2++)
					{
						int num3 = readOnlySpan.Slice(num2).IndexOfAnyDigit();
						if (num3 < 0)
						{
							break;
						}
						num2 += num3;
						if ((uint)(num2 + 1) >= (uint)readOnlySpan.Length)
						{
							break;
						}
						if (char.IsWhiteSpace(readOnlySpan[num2 + 1]))
						{
							runtextpos = num + num2;
							return true;
						}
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
				int num4 = 0;
				int capturePosition = 0;
				int num5 = 0;
				int num6 = 0;
				int num7 = 0;
				int num8 = 0;
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				if (!_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.IsPreWordCharBoundary(inputSpan, num))
				{
					UncaptureUntil(0);
					return false;
				}
				num7 = num;
				if (span.IsEmpty || !char.IsDigit(span[0]))
				{
					UncaptureUntil(0);
					return false;
				}
				num++;
				span = inputSpan.Slice(num);
				Capture(1, num7, num);
				int i;
				for (i = 0; (uint)i < (uint)span.Length && char.IsWhiteSpace(span[i]); i++)
				{
				}
				if (i == 0)
				{
					UncaptureUntil(0);
					return false;
				}
				span = span.Slice(i);
				num += i;
				num8 = num;
				num5 = num;
				num4 = Crawlpos();
				if (span.StartsWith("ST"))
				{
					num6 = num;
					capturePosition = Crawlpos();
					if (!span.Slice(2).StartsWith("OPPED"))
					{
						goto IL_0119;
					}
					num3 = 0;
					num += 7;
					span = inputSpan.Slice(num);
					goto IL_01ba;
				}
				goto IL_01c1;
				IL_01c1:
				num = num5;
				span = inputSpan.Slice(num);
				UncaptureUntil(num4);
				if (!span.StartsWith("RUNNING"))
				{
					goto IL_01fe;
				}
				num2 = 1;
				num += 7;
				span = inputSpan.Slice(num);
				goto IL_0315;
				IL_01ba:
				num2 = 0;
				goto IL_0315;
				IL_0315:
				while (true)
				{
					Capture(2, num8, num);
					if (!_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.IsPostWordCharBoundary(inputSpan, num))
					{
						if (_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_hasTimeout)
						{
							CheckTimeout();
						}
						switch (num2)
						{
						case 0:
							break;
						case 1:
							goto IL_01fe;
						case 2:
							goto IL_023c;
						case 3:
							UncaptureUntil(0);
							return false;
						default:
							continue;
						}
						break;
					}
					runtextpos = num;
					Capture(0, start, num);
					return true;
				}
				if (_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_hasTimeout)
				{
					CheckTimeout();
				}
				switch (num3)
				{
				case 0:
					break;
				case 1:
					goto IL_015a;
				default:
					goto IL_01ba;
				case 2:
					goto IL_01c1;
				}
				goto IL_0119;
				IL_0119:
				num = num6;
				span = inputSpan.Slice(num);
				UncaptureUntil(capturePosition);
				if (!span.Slice(2).StartsWith("ART_PENDING"))
				{
					goto IL_015a;
				}
				num3 = 1;
				num += 13;
				span = inputSpan.Slice(num);
				goto IL_01ba;
				IL_01fe:
				num = num5;
				span = inputSpan.Slice(num);
				UncaptureUntil(num4);
				if (!span.StartsWith("CONTINUE_PENDING"))
				{
					goto IL_023c;
				}
				num2 = 2;
				num += 16;
				span = inputSpan.Slice(num);
				goto IL_0315;
				IL_015a:
				num = num6;
				span = inputSpan.Slice(num);
				UncaptureUntil(capturePosition);
				if (span.Slice(2).StartsWith("OP_PENDING"))
				{
					num3 = 2;
					num += 12;
					span = inputSpan.Slice(num);
					goto IL_01ba;
				}
				goto IL_01c1;
				IL_023c:
				num = num5;
				span = inputSpan.Slice(num);
				UncaptureUntil(num4);
				if (!span.StartsWith("PAUSE"))
				{
					UncaptureUntil(0);
					return false;
				}
				if ((uint)span.Length < 6u)
				{
					UncaptureUntil(0);
					return false;
				}
				switch (span[5])
				{
				case '_':
					if (!span.Slice(6).StartsWith("PENDING"))
					{
						UncaptureUntil(0);
						return false;
					}
					num += 13;
					span = inputSpan.Slice(num);
					break;
				case 'D':
					num += 6;
					span = inputSpan.Slice(num);
					break;
				default:
					UncaptureUntil(0);
					return false;
				}
				num2 = 3;
				goto IL_0315;
				[MethodImpl(MethodImplOptions.AggressiveInlining)]
				void UncaptureUntil(int num9)
				{
					while (Crawlpos() > num9)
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

	internal static readonly _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__ServiceStateRegex_17 Instance = new _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__ServiceStateRegex_17();

	private _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__ServiceStateRegex_17()
	{
		pattern = "\\b(?<n>\\d)\\s+(?<s>STOPPED|START_PENDING|STOP_PENDING|RUNNING|CONTINUE_PENDING|PAUSE_PENDING|PAUSED)\\b";
		roptions = RegexOptions.None;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		CapNames = new Hashtable
		{
			{ "0", 0 },
			{ "n", 1 },
			{ "s", 2 }
		};
		capslist = new string[3] { "0", "n", "s" };
		capsize = 3;
	}
}
