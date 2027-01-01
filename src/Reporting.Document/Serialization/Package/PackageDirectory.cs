using System.Buffers.Binary;

namespace Reporting.Layout.Internal;

/// <summary>Bound central-directory work before ZipArchive creates objects for untrusted entries.
/// REPDOC uses a single disk, classic ZIP, no archive comment and no encrypted entries.</summary>
internal static class PackageDirectory
{
    internal static int Inspect(Stream input, RepDocLimits limits)
    {
        if (input.Length > limits.MaxBytes) throw new InvalidDataException("Document exceeds the configured byte limit.");
        Span<byte> end = stackalloc byte[22];
        if (input.Length < end.Length) throw new InvalidDataException("Incomplete package.");
        input.Position = input.Length - end.Length;
        input.ReadExactly(end);
        int count = BinaryPrimitives.ReadUInt16LittleEndian(end[10..]);
        long size = BinaryPrimitives.ReadUInt32LittleEndian(end[12..]);
        long offset = BinaryPrimitives.ReadUInt32LittleEndian(end[16..]);
        if (BinaryPrimitives.ReadUInt32LittleEndian(end) != 0x06054b50 ||
            BinaryPrimitives.ReadUInt32LittleEndian(end[4..]) != 0 ||
            BinaryPrimitives.ReadUInt16LittleEndian(end[8..]) != count ||
            BinaryPrimitives.ReadUInt16LittleEndian(end[20..]) != 0 ||
            count < 3 || count > 3L * limits.MaxPages + 3 || count == ushort.MaxValue || size > count * 128L ||
            offset + size != input.Length - end.Length)
        {
            throw new InvalidDataException("Invalid document directory.");
        }

        input.Position = offset;
        byte[] directory = new byte[(int)size];
        input.ReadExactly(directory);
        ReadOnlySpan<byte> entries = directory;
        for (int i = 0; i < count; i++)
        {
            if (entries.Length < 46 || BinaryPrimitives.ReadUInt32LittleEndian(entries) != 0x02014b50 ||
                (BinaryPrimitives.ReadUInt16LittleEndian(entries[8..]) & ~0x080e) != 0 ||
                BinaryPrimitives.ReadUInt16LittleEndian(entries[10..]) is not (0 or 8) ||
                BinaryPrimitives.ReadUInt16LittleEndian(entries[34..]) != 0 ||
                BinaryPrimitives.ReadUInt32LittleEndian(entries[42..]) >= offset)
            {
                throw new InvalidDataException("Unsupported ZIP entry.");
            }
            int length = 46 + BinaryPrimitives.ReadUInt16LittleEndian(entries[28..])
                + BinaryPrimitives.ReadUInt16LittleEndian(entries[30..])
                + BinaryPrimitives.ReadUInt16LittleEndian(entries[32..]);
            if (length > entries.Length) throw new InvalidDataException("Incomplete directory entry.");
            entries = entries[length..];
        }
        if (!entries.IsEmpty) throw new InvalidDataException("Unexpected directory content.");
        return count - 3;
    }
}
