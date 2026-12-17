using System.Globalization;
using System.Text;
using Reporting.Common;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Rendering;

internal sealed class ParagraphComposer(
    ITextMeasurer measurer, TextStyle basis, Unit width, ResolvedParagraph paragraph,
    StringBuilder text, List<ComposedLine> lines, Unit top)
{
    private readonly List<TextFragment> _line = [];
    private readonly List<TextFragment> _word = [];
    private readonly Dictionary<TextStyle, Unit> _ascents = [];
    private Unit _used;
    private Unit _indent = paragraph.FirstLineIndent;
    private Unit _hanging;
    private int _start = text.Length;
    private Unit Available => width - basis.Padding.Horizontal - _indent;

    internal Unit Compose()
    {
        if (!string.IsNullOrEmpty(paragraph.ListMarker))
        {
            Append(new InlineText(paragraph.ListMarker + " ", basis));
            _hanging = _used;
        }
        foreach (var span in paragraph.Runs) Append(span);
        FlushWord();
        Finish(text.Length, false);
        return top;
    }

    private void Append(InlineText span)
    {
        string value = span.Text.ReplaceLineEndings("\n");
        int start = 0;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (!char.IsWhiteSpace(c) || c is '\u00a0' or '\u202f') continue;
            if (i > start) _word.Add(Measure(value[start..i], span));
            FlushWord();
            if (c == '\n')
            {
                text.Append(c);
                Finish(text.Length, false);
            }
            else
            {
                Place(Measure(c == ' ' ? " " : c.ToString(), span));
            }
            start = i + 1;
        }
        if (start < value.Length) _word.Add(Measure(value[start..], span));
    }

    private TextFragment Measure(string value, InlineText span)
    {
        int start = text.Length;
        text.Append(value);
        var style = span.Style;
        if (style.WordWrap || style.Padding != default || style.HorizontalAlignment != HorizontalAlignment.Left ||
            style.VerticalAlignment != VerticalAlignment.Top)
        {
            style = new TextStyle(style.Font, style.ForeColor, WordWrap: false);
        }
        var size = measurer.Measure(value, style);
        return new TextFragment(start, value.Length, new Rectangle(Unit.Zero, Unit.Zero, size.Width, size.Height),
            style, span.BackgroundColor)
        { NavigationId = span.NavigationId };
    }

    private void FlushWord()
    {
        if (_word.Count == 0) return;
        var total = Unit.Zero;
        foreach (var part in _word) total += part.Bounds.Width;
        if (basis.WordWrap && _line.Count > 0 && _used + total > Available)
        {
            Finish(_word[0].Start, true);
        }
        foreach (var part in _word)
        {
            if (!basis.WordWrap || _used + part.Bounds.Width <= Available)
            {
                Place(part);
                continue;
            }

            // A long token may wrap, but never in the middle of a grapheme cluster.
            var token = text.ToString(part.Start, part.Length);
            var elements = StringInfo.GetTextElementEnumerator(token);
            while (elements.MoveNext())
            {
                var value = elements.GetTextElement();
                var size = measurer.Measure(value, part.Style);
                int start = part.Start + elements.ElementIndex;
                if (_line.Count > 0 && _used + size.Width > Available) Finish(start, true);
                Place(part with { Start = start, Length = value.Length, Bounds = part.Bounds with { Width = size.Width } });
            }
        }
        _word.Clear();
    }

    private void Place(TextFragment fragment)
    {
        _line.Add(fragment);
        _used += fragment.Bounds.Width;
    }

    private Unit Ascent(TextStyle style)
    {
        if (!_ascents.TryGetValue(style, out var ascent))
        {
            _ascents.Add(style, ascent = measurer.MeasureAscent(style));
        }
        return ascent;
    }

    private void Finish(int end, bool wrapped)
    {
        var up = Unit.Zero;
        var down = Unit.Zero;
        int last = _line.Count - 1;
        bool IsSpace(TextFragment f) => f.Length == 1 && char.IsWhiteSpace(text[f.Start]);
        while (last >= 0 && IsSpace(_line[last])) _used -= _line[last--].Bounds.Width;
        int gaps = 0;
        for (int i = 0; i < _line.Count; i++)
        {
            var fragment = _line[i];
            var ascent = Ascent(fragment.Style);
            if (ascent > up) up = ascent;
            var descent = fragment.Bounds.Height - ascent;
            if (descent > down) down = descent;
            if (i < last && IsSpace(fragment)) gaps++;
        }

        var height = _line.Count == 0 ? measurer.Measure("M", basis).Height : up + down;
        if (height <= Unit.Zero) height = new Unit(1);
        var extra = Available > _used ? Available - _used : Unit.Zero;
        var left = basis.Padding.Left + _indent + (paragraph.HorizontalAlignment switch
        {
            HorizontalAlignment.Center => extra / 2,
            HorizontalAlignment.Right => extra,
            _ => Unit.Zero
        });
        bool justify = wrapped && paragraph.HorizontalAlignment == HorizontalAlignment.Justify && gaps > 0;
        var fragments = new List<TextFragment>();
        foreach (var fragment in _line)
        {
            var box = fragment.Bounds with { X = left, Y = top + up - Ascent(fragment.Style) };
            if (justify && IsSpace(fragment) && gaps > 0)
            {
                var offset = extra / gaps--;
                extra -= offset;
                fragments.Add(fragment with { Bounds = box with { Width = box.Width + offset } });
                left += offset;
            }
            else if (fragments.Count > 0 && fragments[^1] is var previous &&
                (!justify || !IsSpace(previous)) && previous.Start + previous.Length == fragment.Start && previous.Style == fragment.Style &&
                previous.BackgroundColor == fragment.BackgroundColor && previous.NavigationId == fragment.NavigationId)
            {
                fragments[^1] = previous with
                {
                    Length = previous.Length + fragment.Length,
                    Bounds = previous.Bounds with { Width = previous.Bounds.Width + box.Width }
                };
            }
            else
            {
                fragments.Add(fragment with { Bounds = box });
            }
            left += box.Width;
        }
        lines.Add(new ComposedLine(_start, end - _start, top, height, EquatableArray.From(fragments)));
        top += height;
        if (wrapped || end > 0 && text[end - 1] == '\n') top += paragraph.LineSpacing;
        _indent = _hanging;
        _line.Clear();
        _used = Unit.Zero;
        _start = end;
    }
}
