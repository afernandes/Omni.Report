using System.Runtime.CompilerServices;
using System.Text;
using Reporting.Data;

namespace Reporting.DataSources.Csv;

internal sealed class CsvParser(DelimitedTextOptions options)
{
    private const int MaxColumns = 512;
    private const int MaxRecordCharacters = 1024 * 1024;
    private readonly List<string?> _fields = [];
    private readonly StringBuilder _field = new();
    private bool _quoted;
    private bool _closed;
    private bool _previousCr;
    private int _length;
    private int _line = 1;
    private int _start = 1;

    internal async IAsyncEnumerable<(int Line, string?[] Values)> ReadAsync(Stream stream, int? byteLimit,
        [EnumeratorCancellation] CancellationToken token)
    {
        if (options.Delimiter is '\r' or '\n' or '\0' || options.Quote is '\r' or '\n' or '\0'
            || options.Delimiter == options.Quote)
        {
            throw new DelimitedTextException(1, "Invalid delimiter or quote.");
        }
        var encoding = options.EncodingName switch
        {
            "utf-8" => new UTF8Encoding(false, true),
            "utf-16" => new UnicodeEncoding(false, false, true),
            "iso-8859-1" => Encoding.Latin1,
            "windows-1252" => CodePagesEncodingProvider.Instance.GetEncoding(1252)!,
            _ => throw new DelimitedTextException(1, "Unsupported encoding.")
        };
        var decoder = encoding.GetDecoder();
        var bytes = new byte[4096];
        var chars = new char[encoding.GetMaxCharCount(bytes.Length)];
        long remaining = byteLimit ?? long.MaxValue;
        var first = true;
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var size = remaining >= bytes.Length ? bytes.Length : (int)remaining + 1;
            var count = await stream.ReadAsync(bytes.AsMemory(0, size), token).ConfigureAwait(false);
            remaining -= count;
            if (remaining < 0) throw new DelimitedTextException(_start, "Sample byte limit exceeded.");
            int decoded;
            try
            {
                decoded = decoder.GetChars(bytes, 0, count, chars, 0, flush: count == 0);
            }
            catch (DecoderFallbackException)
            {
                throw new DelimitedTextException(_start, "Invalid file encoding.");
            }
            for (var i = 0; i < decoded; i++)
            {
                var c = chars[i];
                if (first)
                {
                    first = false;
                    if (c == '\uFEFF') continue;
                }
                var start = _start;
                if (Consume(c)) yield return (start, TakeRow());
            }
            if (count == 0) break;
        }
        if (_quoted) throw new DelimitedTextException(_start, "Unclosed quoted field.");
        if (_length > 0) yield return (_start, TakeRow());
    }

    private bool Consume(char c)
    {
        var continuation = _previousCr && c == '\n';
        _previousCr = c == '\r';
        if (continuation && !_quoted) return false;
        if (c == '\0') throw new DelimitedTextException(_start, "Invalid file encoding.");
        if (c is '\r' or '\n')
        {
            if (!continuation) _line++;
            if (!_quoted)
            {
                if (_length > 0) return true;
                _start = _line;
                return false;
            }
        }
        if (++_length > MaxRecordCharacters) throw new DelimitedTextException(_start, "Record too large.");
        if (c == options.Quote)
        {
            if (_quoted)
            {
                _quoted = false;
                _closed = true;
            }
            else
            {
                if (_closed) _field.Append(c);
                else if (_field.Length != 0) throw new DelimitedTextException(_start, "Unexpected quote.");
                _closed = false;
                _quoted = true;
            }
        }
        else if (!_quoted && c == options.Delimiter)
        {
            StoreField();
        }
        else
        {
            if (_closed) throw new DelimitedTextException(_start, "Unexpected character after quote.");
            _field.Append(c);
        }
        return false;
    }

    private void StoreField()
    {
        if (_fields.Count >= MaxColumns) throw new DelimitedTextException(_start, "Too many columns.");
        _fields.Add(_field.Length == 0 && !_closed ? null : _field.ToString());
        _closed = false;
        _field.Clear();
    }

    private string?[] TakeRow()
    {
        StoreField();
        var values = _fields.ToArray();
        _fields.Clear();
        _start = _line;
        _length = 0;
        return values;
    }
}
