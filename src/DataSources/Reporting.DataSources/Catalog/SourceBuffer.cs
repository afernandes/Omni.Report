namespace Reporting.DataSources;

/// <summary>Bounded input for providers that need the complete payload. The caller owns both streams.</summary>
public static class SourceBuffer
{
    /// <summary>Reads at most one byte past the limit, even for a non-seekable or decompressed stream.</summary>
    public static async Task<MemoryStream> ReadAsync(Stream input, int maxBytes, Func<Exception> overflow,
        CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(overflow);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);
        var buffer = new MemoryStream();
        var chunk = new byte[Math.Min(maxBytes, 16384)];
        try
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                var length = (int)Math.Min(chunk.Length, maxBytes - buffer.Length + 1);
                var count = await input.ReadAsync(chunk.AsMemory(0, length), token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if (count == 0) break;
                if (count > maxBytes - buffer.Length) throw overflow();
                buffer.Write(chunk, 0, count);
            }
            buffer.Position = 0;
            return buffer;
        }
        catch
        {
            buffer.Dispose();
            throw;
        }
    }
}
