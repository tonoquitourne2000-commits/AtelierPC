using System;
using System.IO;
using Microsoft.Win32.SafeHandles;

namespace AtelierPC.Core.Disks;

public sealed class PhysicalDiskReader : IBlockReader, IDisposable
{
	private readonly SafeFileHandle _handle;

	public long Length { get; }

	public PhysicalDiskReader(string path, long length)
	{
		_handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, FileOptions.None, 0L);
		Length = length;
	}

	public static string PathFor(int diskNumber)
	{
		return $"\\\\.\\PhysicalDrive{diskNumber}";
	}

	public int Read(Span<byte> buffer, long offset)
	{
		return RandomAccess.Read(_handle, buffer, offset);
	}

	public void Dispose()
	{
		_handle.Dispose();
	}
}
