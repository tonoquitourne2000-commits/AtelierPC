using System;

namespace AtelierPC.Core.Disks;

public interface IBlockReader : IDisposable
{
	long Length { get; }

	int Read(Span<byte> buffer, long offset);
}
