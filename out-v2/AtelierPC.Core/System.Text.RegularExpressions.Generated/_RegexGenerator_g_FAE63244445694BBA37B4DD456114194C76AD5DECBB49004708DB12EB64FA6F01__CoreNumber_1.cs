using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__CoreNumber_1 : Regex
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
				if (num <= inputSpan.Length - 7 && num == 0)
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
				int num4 = 0;
				int num5 = 0;
				int num6 = 0;
				int num7 = 0;
				int num8 = 0;
				int num9 = 0;
				int num10 = 0;
				int pos = 0;
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				if (num != 0)
				{
					UncaptureUntil(0);
					return false;
				}
				num10 = 0;
				while (true)
				{
					_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.StackPush(ref runstack, ref pos, Crawlpos(), num);
					num10++;
					if ((uint)span.Length < 4u || !span.StartsWith("cpu ", StringComparison.OrdinalIgnoreCase))
					{
						goto IL_008a;
					}
					num += 4;
					span = inputSpan.Slice(num);
					if (num10 == 0)
					{
						continue;
					}
					goto IL_00ca;
					IL_008a:
					if (--num10 < 0)
					{
						break;
					}
					num = runstack[--pos];
					UncaptureUntil(runstack[--pos]);
					span = inputSpan.Slice(num);
					goto IL_00ca;
					IL_00ca:
					if ((uint)span.Length >= 6u && span.StartsWith("core #", StringComparison.OrdinalIgnoreCase))
					{
						num += 6;
						span = inputSpan.Slice(num);
						num2 = num;
						num6 = num;
						int i;
						for (i = 0; (uint)i < (uint)span.Length && char.IsDigit(span[i]); i++)
						{
						}
						if (i != 0)
						{
							span = span.Slice(i);
							num += i;
							num7 = num;
							num6++;
							while (true)
							{
								num4 = Crawlpos();
								Capture(1, num2, num);
								num3 = num;
								num8 = num;
								int num11 = span.IndexOf('\n');
								if (num11 < 0)
								{
									num11 = span.Length;
								}
								span = span.Slice(num11);
								num += num11;
								num9 = num;
								while (true)
								{
									num5 = Crawlpos();
									Capture(2, num3, num);
									if (num < inputSpan.Length - 1 || ((uint)num < (uint)inputSpan.Length && inputSpan[num] != '\n'))
									{
										UncaptureUntil(num5);
										if (_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_hasTimeout)
										{
											CheckTimeout();
										}
										if (num8 >= num9)
										{
											break;
										}
										num = --num9;
										span = inputSpan.Slice(num);
										continue;
									}
									runtextpos = num;
									Capture(0, start, num);
									return true;
								}
								UncaptureUntil(num4);
								if (_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_hasTimeout)
								{
									CheckTimeout();
								}
								if (num6 >= num7)
								{
									break;
								}
								num = --num7;
								span = inputSpan.Slice(num);
							}
						}
					}
					goto IL_008a;
				}
				UncaptureUntil(0);
				return false;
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

	internal static readonly _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__CoreNumber_1 Instance = new _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__CoreNumber_1();

	private _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__CoreNumber_1()
	{
		pattern = "^(?:CPU )?Core #(\\d+)(.*)$";
		roptions = RegexOptions.IgnoreCase;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 3;
	}
}
