namespace Reporting.Barcode.Gs1;

/// <summary>Finds a shortest B/C encoding. Each edge consumes one token or a pair of digits.</summary>
internal static class Gs1Code128
{
    internal static BarcodeGeometry Encode(IReadOnlyList<Gs1Token> tokens)
    {
        // A sentinel outside CSET 82 represents a functional separator, never a literal byte.
        const char separator = '\u001d';
        string text = string.Concat(tokens.Skip(1).Select(t => t.IsFnc1 ? "\u001d" : t.Data));
        if (text.Length > 48) throw new BarcodeCapacityException();

        const int b = 0, c = 1, fnc1 = 102;
        var cost = new int[text.Length + 1, 2];
        var next = new int[text.Length, 2];
        for (int i = text.Length - 1; i >= 0; i--)
        {
            bool pair = i + 1 < text.Length && char.IsAsciiDigit(text[i]) && char.IsAsciiDigit(text[i + 1]);
            for (int set = b; set <= c; set++)
            {
                if (text[i] == separator)
                {
                    cost[i, set] = 1 + cost[i + 1, set];
                    next[i, set] = set;
                    continue;
                }
                int useB = (set == b ? 1 : 2) + cost[i + 1, b];
                int useC = pair ? (set == c ? 1 : 2) + cost[i + 2, c] : int.MaxValue;
                next[i, set] = useB == useC ? set : useB < useC ? b : c;
                cost[i, set] = Math.Min(useB, useC);
            }
        }

        int active = cost[0, c] <= cost[0, b] ? c : b;
        var codes = new List<int> { active == c ? 105 : 104, fnc1 };
        for (int i = 0; i < text.Length; i++)
        {
            if (active != next[i, active])
            {
                active = next[i, active];
                codes.Add(active == c ? 99 : 100);
            }
            if (text[i] == separator) codes.Add(fnc1);
            else if (active == b) codes.Add(text[i] - 32);
            else codes.Add((text[i] - '0') * 10 + text[++i] - '0');
        }
        return Barcode1DEncoder.EncodeGs1(codes);
    }
}
