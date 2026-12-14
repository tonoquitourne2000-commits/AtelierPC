using System.CodeDom.Compiler;
using System.Collections;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__RegValueRegex_13 : Regex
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
				if (num <= inputSpan.Length - 10)
				{
					if (num <= 0 || inputSpan[num - 1] == '\n')
					{
						goto IL_005a;
					}
					int num2 = inputSpan.Slice(num).IndexOf('\n');
					if ((uint)num2 <= inputSpan.Length - num - 1)
					{
						num += num2 + 1;
						if (num <= inputSpan.Length - 10)
						{
							goto IL_005a;
						}
					}
				}
				runtextpos = inputSpan.Length;
				return false;
				IL_005a:
				return true;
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
				int num11 = 0;
				int num12 = 0;
				int num13 = 0;
				int num14 = 0;
				int num15 = 0;
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				if (num > 0 && inputSpan[num - 1] != '\n')
				{
					UncaptureUntil(0);
					return false;
				}
				num8 = num;
				int i;
				for (i = 0; (uint)i < (uint)span.Length && char.IsWhiteSpace(span[i]); i++)
				{
				}
				span = span.Slice(i);
				num += i;
				num9 = num;
				while (true)
				{
					num5 = Crawlpos();
					num2 = num;
					if (!span.IsEmpty && span[0] != '\n')
					{
						num++;
						span = inputSpan.Slice(num);
						num15 = num;
						while (true)
						{
							num14 = Crawlpos();
							Capture(1, num2, num);
							int j;
							for (j = 0; (uint)j < (uint)span.Length && char.IsWhiteSpace(span[j]); j++)
							{
							}
							if (j >= 2)
							{
								span = span.Slice(j);
								num += j;
								num3 = num;
								if (span.StartsWith("REG_"))
								{
									int num16 = span.Slice(4).IndexOfAnyExcept(_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_ascii_FEFFFF8700000000);
									if (num16 < 0)
									{
										num16 = span.Length - 4;
									}
									if (num16 != 0)
									{
										span = span.Slice(num16);
										num += num16;
										num += 4;
										span = inputSpan.Slice(num);
										Capture(2, num3, num);
										num10 = num;
										int k;
										for (k = 0; (uint)k < (uint)span.Length && char.IsWhiteSpace(span[k]); k++)
										{
										}
										if (k >= 2)
										{
											span = span.Slice(k);
											num += k;
											num11 = num;
											num10 += 2;
											while (true)
											{
												num6 = Crawlpos();
												num4 = num;
												num12 = num;
												int num17 = span.IndexOf('\n');
												if (num17 < 0)
												{
													num17 = span.Length;
												}
												span = span.Slice(num17);
												num += num17;
												num13 = num;
												while (true)
												{
													num7 = Crawlpos();
													Capture(3, num4, num);
													if ((uint)num < (uint)inputSpan.Length && inputSpan[num] != '\n')
													{
														UncaptureUntil(num7);
														if (_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_hasTimeout)
														{
															CheckTimeout();
														}
														if (num12 >= num13)
														{
															break;
														}
														num = --num13;
														span = inputSpan.Slice(num);
														continue;
													}
													runtextpos = num;
													Capture(0, start, num);
													return true;
												}
												UncaptureUntil(num6);
												if (_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_hasTimeout)
												{
													CheckTimeout();
												}
												if (num10 >= num11)
												{
													break;
												}
												num = --num11;
												span = inputSpan.Slice(num);
											}
										}
									}
								}
							}
							UncaptureUntil(num14);
							if (_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_hasTimeout)
							{
								CheckTimeout();
							}
							num = num15;
							span = inputSpan.Slice(num);
							if (span.IsEmpty || span[0] == '\n')
							{
								break;
							}
							num++;
							span = inputSpan.Slice(num);
							num15 = num;
						}
					}
					UncaptureUntil(num5);
					if (_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
					if (num8 >= num9 || (num9 = inputSpan.Slice(num8, num9 - num8).LastIndexOfAnyExcept('\n')) < 0)
					{
						break;
					}
					num9 += num8;
					num = num9;
					span = inputSpan.Slice(num);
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

	internal static readonly _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__RegValueRegex_13 Instance = new _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__RegValueRegex_13();

	private _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__RegValueRegex_13()
	{
		pattern = "^\\s*(?<name>.+?)\\s{2,}(?<type>REG_[A-Z_]+)\\s{2,}(?<value>.*)$";
		roptions = RegexOptions.Multiline;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		CapNames = new Hashtable
		{
			{ "0", 0 },
			{ "name", 1 },
			{ "type", 2 },
			{ "value", 3 }
		};
		capslist = new string[4] { "0", "name", "type", "value" };
		capsize = 4;
	}
}
