using Reporting.Layout;
using Reporting.Layout.Primitives;

namespace Reporting.Benchmarks.DocumentReuse;

internal sealed class PageAudit(ReuseWorkload workload)
{
    private int _rows;
    private int _subtotal;
    private int _images;
    public int Pages { get; private set; }

    public void Visit(RenderedPage page)
    {
        Pages++;
        foreach (var primitive in page.Primitives)
        {
            if (primitive is DrawImagePrimitive image && image.Data.Count > 0)
                _images++;
            if (primitive is not DrawTextPrimitive line)
                continue;
            if (line.Text.StartsWith(workload.Prefix, StringComparison.Ordinal))
            {
                if (!int.TryParse(line.Text.AsSpan(workload.Prefix.Length), out int id) || id != ++_rows)
                    throw new InvalidDataException("Unexpected row order.");
            }
            else if (workload.Scenario == "grouped" && !line.Text.StartsWith("Store ", StringComparison.Ordinal))
            {
                int expected = Math.Min(100, workload.Rows - _subtotal);
                if (expected <= 0 || !int.TryParse(line.Text, out int value) || value != expected || _rows != _subtotal + value)
                    throw new InvalidDataException("Invalid subtotal.");
                _subtotal += expected;
            }
        }
    }

    public void Complete()
    {
        if (_rows != workload.Rows || (workload.Scenario == "grouped" && _subtotal != _rows) ||
            (workload.Scenario == "images" && _images != _rows))
        {
            throw new InvalidDataException("Incomplete document.");
        }
    }

    public static void Check(RenderedPage page, string expected)
    {
        if (!page.Primitives.OfType<DrawTextPrimitive>().Any(line => line.Text == expected))
            throw new InvalidDataException("Missing expected row or incorrect document key.");
    }
}
