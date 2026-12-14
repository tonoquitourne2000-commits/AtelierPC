using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.13.2411")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__SizeProgressRegex_8 : Regex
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
				if (num <= inputSpan.Length - 5 && num == 0)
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
				ReadOnlySpan<char> readOnlySpan = inputSpan.Slice(num);
				if (num != 0)
				{
					return false;
				}
				num2 = num;
				int i;
				for (i = 0; (uint)i < (uint)readOnlySpan.Length; i++)
				{
					char c;
					if (!(((c = readOnlySpan[i]) < '\u0080') ? (("\0\0倀Ͽ\0\0\0\0"[(int)c >> 4] & (1 << (c & 0xF))) != 0) : RegexRunner.CharInClass(c, "\0\u0004\u0001,-./\t")))
					{
						break;
					}
				}
				if (i == 0)
				{
					return false;
				}
				readOnlySpan = readOnlySpan.Slice(i);
				num += i;
				num3 = num;
				num2++;
				while (true)
				{
					int j;
					for (j = 0; (uint)j < (uint)readOnlySpan.Length && char.IsWhiteSpace(readOnlySpan[j]); j++)
					{
					}
					readOnlySpan = readOnlySpan.Slice(j);
					num += j;
					char c;
					if (!readOnlySpan.IsEmpty && (((c = readOnlySpan[0]) < '\u0080') ? (("\0\0\0\0⢀\u0010⢀\u0010"[(int)c >> 4] & (1 << (c & 0xF))) != 0) : RegexRunner.CharInClass(c, "\0\u0012\0GHKLMNTUghklmntuKÅ")))
					{
						readOnlySpan = readOnlySpan.Slice(1);
						num++;
					}
					if (!readOnlySpan.IsEmpty && (readOnlySpan[0] | 0x20) == 105)
					{
						readOnlySpan = readOnlySpan.Slice(1);
						num++;
					}
					ulong num8;
					if (!readOnlySpan.IsEmpty && (long)((ulong)(-9222246134800187392L << (int)(num8 = (uint)(readOnlySpan[0] - 66))) & (num8 - 64)) < 0L)
					{
						int k;
						for (k = 1; (uint)k < (uint)readOnlySpan.Length && char.IsWhiteSpace(readOnlySpan[k]); k++)
						{
						}
						readOnlySpan = readOnlySpan.Slice(k);
						num += k;
						if (!readOnlySpan.IsEmpty && readOnlySpan[0] == '/')
						{
							num++;
							readOnlySpan = inputSpan.Slice(num);
							num4 = num;
							int l;
							for (l = 0; (uint)l < (uint)readOnlySpan.Length && char.IsWhiteSpace(readOnlySpan[l]); l++)
							{
							}
							readOnlySpan = readOnlySpan.Slice(l);
							num += l;
							num5 = num;
							while (true)
							{
								num6 = num;
								int m;
								for (m = 0; (uint)m < (uint)readOnlySpan.Length; m++)
								{
									if (!(((c = readOnlySpan[m]) < '\u0080') ? (("\0\0倀Ͽ\0\0\0\0"[(int)c >> 4] & (1 << (c & 0xF))) != 0) : RegexRunner.CharInClass(c, "\0\u0004\u0001,-./\t")))
									{
										break;
									}
								}
								if (m != 0)
								{
									readOnlySpan = readOnlySpan.Slice(m);
									num += m;
									num7 = num;
									num6++;
									while (true)
									{
										int n;
										for (n = 0; (uint)n < (uint)readOnlySpan.Length && char.IsWhiteSpace(readOnlySpan[n]); n++)
										{
										}
										readOnlySpan = readOnlySpan.Slice(n);
										num += n;
										if (!readOnlySpan.IsEmpty && (((c = readOnlySpan[0]) < '\u0080') ? (("\0\0\0\0⢀\u0010⢀\u0010"[(int)c >> 4] & (1 << (c & 0xF))) != 0) : RegexRunner.CharInClass(c, "\0\u0012\0GHKLMNTUghklmntuKÅ")))
										{
											readOnlySpan = readOnlySpan.Slice(1);
											num++;
										}
										if (!readOnlySpan.IsEmpty && (readOnlySpan[0] | 0x20) == 105)
										{
											readOnlySpan = readOnlySpan.Slice(1);
											num++;
										}
										if (readOnlySpan.IsEmpty || (long)((ulong)(-9222246134800187392L << (int)(num8 = (uint)(readOnlySpan[0] - 66))) & (num8 - 64)) >= 0L || 2 < readOnlySpan.Length || (1 < readOnlySpan.Length && readOnlySpan[1] != '\n'))
										{
											if (_003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.s_hasTimeout)
											{
												CheckTimeout();
											}
											if (num6 >= num7)
											{
												break;
											}
											num = --num7;
											readOnlySpan = inputSpan.Slice(num);
											continue;
										}
										Capture(0, start, runtextpos = num + 1);
										return true;
									}
								}
								if (_003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.s_hasTimeout)
								{
									CheckTimeout();
								}
								if (num4 >= num5)
								{
									break;
								}
								num = --num5;
								readOnlySpan = inputSpan.Slice(num);
							}
						}
					}
					if (_003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
					if (num2 >= num3)
					{
						break;
					}
					num = --num3;
					readOnlySpan = inputSpan.Slice(num);
				}
				return false;
			}
		}

		protected override RegexRunner CreateInstance()
		{
			return new Runner();
		}
	}

	internal static readonly _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__SizeProgressRegex_8 Instance = new _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__SizeProgressRegex_8();

	private _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__SizeProgressRegex_8()
	{
		pattern = "^[\\d.,]+\\s*[KMGT]?i?[Bo]\\s*/\\s*[\\d.,]+\\s*[KMGT]?i?[Bo]$";
		roptions = RegexOptions.IgnoreCase;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF2734681696B873CE85213E7F45DF1FDC2A414EEA59D9938A492342D29653FE00__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 1;
	}
}
