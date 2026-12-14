using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.7010")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__ProductKeyRegex_11 : Regex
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
				if (num <= inputSpan.Length - 29)
				{
					ReadOnlySpan<char> readOnlySpan = inputSpan.Slice(num);
					int num2;
					for (num2 = 0; num2 < readOnlySpan.Length - 28; num2++)
					{
						int num3 = readOnlySpan.Slice(num2 + 5).IndexOf('-');
						if (num3 < 0)
						{
							break;
						}
						num2 += num3;
						if (char.IsAsciiLetterOrDigit(readOnlySpan[num2]) && char.IsAsciiLetterOrDigit(readOnlySpan[num2 + 1]))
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
				ReadOnlySpan<char> readOnlySpan = inputSpan.Slice(num);
				if (!_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.IsPreWordCharBoundary(inputSpan, num))
				{
					return false;
				}
				if ((uint)readOnlySpan.Length < 5u || !char.IsAsciiLetterOrDigit(readOnlySpan[0]) || !char.IsAsciiLetterOrDigit(readOnlySpan[1]) || !char.IsAsciiLetterOrDigit(readOnlySpan[2]) || !char.IsAsciiLetterOrDigit(readOnlySpan[3]) || !char.IsAsciiLetterOrDigit(readOnlySpan[4]))
				{
					return false;
				}
				num += 5;
				readOnlySpan = inputSpan.Slice(num);
				for (int i = 0; i < 4; i++)
				{
					if ((uint)readOnlySpan.Length < 6u || readOnlySpan[0] != '-' || !char.IsAsciiLetterOrDigit(readOnlySpan[1]) || !char.IsAsciiLetterOrDigit(readOnlySpan[2]) || !char.IsAsciiLetterOrDigit(readOnlySpan[3]) || !char.IsAsciiLetterOrDigit(readOnlySpan[4]) || !char.IsAsciiLetterOrDigit(readOnlySpan[5]))
					{
						return false;
					}
					num += 6;
					readOnlySpan = inputSpan.Slice(num);
				}
				if (!_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.IsPostWordCharBoundary(inputSpan, num))
				{
					return false;
				}
				runtextpos = num;
				Capture(0, start, num);
				return true;
			}
		}

		protected override RegexRunner CreateInstance()
		{
			return new Runner();
		}
	}

	internal static readonly _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__ProductKeyRegex_11 Instance = new _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__ProductKeyRegex_11();

	private _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__ProductKeyRegex_11()
	{
		pattern = "\\b[A-Za-z0-9]{5}(?:-[A-Za-z0-9]{5}){4}\\b";
		roptions = RegexOptions.None;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EFAE63244445694BBA37B4DD456114194C76AD5DECBB49004708DB12EB64FA6F01__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 1;
	}
}
