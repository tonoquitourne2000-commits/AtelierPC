using System.CodeDom.Compiler;
using System.Collections;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__HexIndexRegex_16 : Regex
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
				if (num <= inputSpan.Length - 11)
				{
					int num2 = inputSpan.Slice(num).IndexOf(':');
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
				int num4 = 0;
				int num5 = 0;
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				if (span.IsEmpty || span[0] != ':')
				{
					UncaptureUntil(0);
					return false;
				}
				int i;
				for (i = 1; (uint)i < (uint)span.Length && char.IsWhiteSpace(span[i]); i++)
				{
				}
				span = span.Slice(i);
				num += i;
				if (!span.StartsWith("0x"))
				{
					UncaptureUntil(0);
					return false;
				}
				num += 2;
				span = inputSpan.Slice(num);
				num2 = num;
				if ((uint)span.Length < 8u || !char.IsAsciiHexDigit(span[0]) || !char.IsAsciiHexDigit(span[1]) || !char.IsAsciiHexDigit(span[2]) || !char.IsAsciiHexDigit(span[3]) || !char.IsAsciiHexDigit(span[4]) || !char.IsAsciiHexDigit(span[5]) || !char.IsAsciiHexDigit(span[6]) || !char.IsAsciiHexDigit(span[7]))
				{
					UncaptureUntil(0);
					return false;
				}
				num += 8;
				span = inputSpan.Slice(num);
				Capture(1, num2, num);
				num4 = num;
				int j;
				for (j = 0; (uint)j < (uint)span.Length && char.IsWhiteSpace(span[j]); j++)
				{
				}
				span = span.Slice(j);
				num += j;
				num5 = num;
				while (true)
				{
					num3 = Crawlpos();
					if ((uint)num >= (uint)inputSpan.Length || inputSpan[num] == '\n')
					{
						break;
					}
					UncaptureUntil(num3);
					if (_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
					if (num4 >= num5)
					{
						UncaptureUntil(0);
						return false;
					}
					num = --num5;
					span = inputSpan.Slice(num);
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

	internal static readonly _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__HexIndexRegex_16 Instance = new _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__HexIndexRegex_16();

	private _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__HexIndexRegex_16()
	{
		pattern = ":\\s*0x(?<v>[0-9a-fA-F]{8})\\s*$";
		roptions = RegexOptions.Multiline;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		CapNames = new Hashtable
		{
			{ "0", 0 },
			{ "v", 1 }
		};
		capslist = new string[2] { "0", "v" };
		capsize = 2;
	}
}
