using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace AtelierPC.Core.Actions;

public static class TempCleaner
{
	public sealed record Outcome(long FreedBytes, int DeletedFiles, int SkippedFiles);

	public static Outcome Clean(string directory, bool simulate, CancellationToken token, IEnumerable<string>? excluded = null)
	{
		if (!Directory.Exists(directory))
		{
			return new Outcome(0L, 0, 0);
		}
		long freed = 0L;
		int deleted = 0;
		int skipped = 0;
		HashSet<string> excluded2 = new HashSet<string>((excluded ?? Enumerable.Empty<string>()).Where((string p) => !string.IsNullOrWhiteSpace(p)).Select(Normalize), StringComparer.OrdinalIgnoreCase);
		CleanDirectory(new DirectoryInfo(directory), isRoot: true, simulate, token, excluded2, ref freed, ref deleted, ref skipped);
		return new Outcome(freed, deleted, skipped);
	}

	private static string Normalize(string p)
	{
		return Path.GetFullPath(p).TrimEnd(new char[2]
		{
			Path.DirectorySeparatorChar,
			Path.AltDirectorySeparatorChar
		});
	}

	private static void CleanDirectory(DirectoryInfo dir, bool isRoot, bool simulate, CancellationToken token, HashSet<string> excluded, ref long freed, ref int deleted, ref int skipped)
	{
		if (excluded.Contains(Normalize(dir.FullName)))
		{
			return;
		}
		token.ThrowIfCancellationRequested();
		FileSystemInfo[] fileSystemInfos;
		try
		{
			fileSystemInfos = dir.GetFileSystemInfos();
		}
		catch (Exception ex) when ((ex is UnauthorizedAccessException || ex is IOException) ? true : false)
		{
			skipped++;
			return;
		}
		FileSystemInfo[] array = fileSystemInfos;
		foreach (FileSystemInfo fileSystemInfo in array)
		{
			token.ThrowIfCancellationRequested();
			bool flag = fileSystemInfo.Attributes.HasFlag(FileAttributes.ReparsePoint);
			if (fileSystemInfo is DirectoryInfo directoryInfo)
			{
				if (flag)
				{
					if (!simulate)
					{
						try
						{
							directoryInfo.Delete(recursive: false);
							deleted++;
						}
						catch
						{
							skipped++;
						}
					}
				}
				else
				{
					CleanDirectory(directoryInfo, isRoot: false, simulate, token, excluded, ref freed, ref deleted, ref skipped);
				}
			}
			else
			{
				if (!(fileSystemInfo is FileInfo fileInfo))
				{
					continue;
				}
				long num = (flag ? 0 : SafeLength(fileInfo));
				if (simulate)
				{
					freed += num;
					deleted++;
					continue;
				}
				try
				{
					if (fileInfo.IsReadOnly)
					{
						fileInfo.IsReadOnly = false;
					}
					fileInfo.Delete();
					freed += num;
					deleted++;
				}
				catch (Exception ex2) when ((ex2 is IOException || ex2 is UnauthorizedAccessException) ? true : false)
				{
					skipped++;
				}
			}
		}
		if (isRoot || simulate)
		{
			return;
		}
		try
		{
			dir.Delete(recursive: false);
		}
		catch (Exception ex3) when ((ex3 is IOException || ex3 is UnauthorizedAccessException) ? true : false)
		{
		}
	}

	private static long SafeLength(FileInfo f)
	{
		try
		{
			return f.Length;
		}
		catch
		{
			return 0L;
		}
	}

	public static string FormatBytes(long bytes)
	{
		if (bytes >= 1048576)
		{
			if (bytes >= 1073741824)
			{
				return $"{(double)bytes / 1073741824.0:0.0} Go";
			}
			return $"{(double)bytes / 1048576.0:0} Mo";
		}
		if (bytes >= 1024)
		{
			return $"{(double)bytes / 1024.0:0} Ko";
		}
		return $"{bytes} octets";
	}
}
