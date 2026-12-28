namespace Reporting.Barcode;

internal static class Pdf417TextCompactor
{
    private const string Mixed = "0123456789&\r\t,:#-.$/+%*=^";
    private const string Punctuation = ";<>@[\\]_\x60~!\r\t,:\n-.$/\"|*()?{}'";

    internal static bool Supports(byte value) => value is 9 or 10 or 13 or >= 32 and <= 126;

    internal static void Append(ReadOnlySpan<byte> bytes, List<int> words)
    {
        if (words.Count != 0) words.Add(900);
        int pending = -1;
        var mode = Mode.Upper;
        for (int i = 0; i < bytes.Length; i++)
        {
            byte value = bytes[i];
            char c = (char)value;
            if (!Supports(value)) throw new ArgumentException("Text mode requires printable ASCII, tab, CR or LF.");
            int index = Mixed.IndexOf(c);
            if (c == ' ') Push(26);
            else if (char.IsAsciiLetterLower(c))
            {
                if (mode != Mode.Lower) Push(27);
                mode = Mode.Lower;
                Push(c - 'a');
            }
            else if (char.IsAsciiLetterUpper(c))
            {
                if (mode == Mode.Mixed)
                {
                    Push(28);
                    mode = Mode.Upper;
                }
                else if (mode == Mode.Lower)
                {
                    if (i + 2 < bytes.Length && char.IsAsciiLetterUpper((char)bytes[i + 1]) &&
                        char.IsAsciiLetterUpper((char)bytes[i + 2]))
                    {
                        Push(28); // Lower to Mixed, then Mixed to Upper.
                        Push(28);
                        mode = Mode.Upper;
                    }
                    else Push(27);
                }
                Push(c - 'A');
            }
            else if (index >= 0)
            {
                if (mode != Mode.Mixed) Push(28);
                mode = Mode.Mixed;
                Push(index);
            }
            else
            {
                Push(29);
                Push(Punctuation.IndexOf(c));
            }
        }
        if (pending >= 0) Push(29);

        void Push(int code)
        {
            if (pending < 0) pending = code;
            else
            {
                words.Add(30 * pending + code);
                pending = -1;
            }
        }
    }

    private enum Mode { Upper, Lower, Mixed }
}
