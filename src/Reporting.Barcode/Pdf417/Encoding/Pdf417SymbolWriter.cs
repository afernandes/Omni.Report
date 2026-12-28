namespace Reporting.Barcode;

internal static class Pdf417SymbolWriter
{
    internal static BarcodeGeometry Write(List<int> data, Pdf417Options options)
    {
        var grid = Pdf417Dimensions.Select(data.Count, options);
        Span<int> words = stackalloc int[grid.Rows * grid.Columns];
        words[0] = grid.Capacity + 1;
        data.CopyTo(words[1..]);
        words[(1 + data.Count)..words[0]].Fill(900);
        Pdf417ErrorCorrection.Append(words, grid.ErrorCorrection);

        var bars = new List<BarcodeRect>(grid.Rows * (4 * grid.Columns + 17));
        ReadOnlySpan<int> indicators = [(grid.Rows - 1) / 3, (int)grid.ErrorCorrection * 3 + (grid.Rows - 1) % 3, grid.Columns - 1];
        for (int row = 0; row < grid.Rows; row++)
        {
            int cluster = row % 3;
            int group = 30 * (row / 3);
            double x = grid.QuietZoneModules;
            double y = grid.QuietZoneModules + (double)row * grid.RowHeight;
            Emit(0x1fea8, 17);
            Emit(Pdf417Patterns.Get(cluster, group + indicators[cluster]), 17);
            foreach (int word in words.Slice(row * grid.Columns, grid.Columns))
                Emit(Pdf417Patterns.Get(cluster, word), 17);
            Emit(Pdf417Patterns.Get(cluster, group + indicators[(cluster + 2) % 3]), 17);
            Emit(0x3fa29, 18);

            void Emit(int pattern, int length)
            {
                int start = -1;
                for (int i = 0; i < length; i++)
                {
                    if ((pattern & (1 << (length - i - 1))) != 0)
                    {
                        if (start < 0) start = i;
                    }
                    else if (start >= 0)
                    {
                        bars.Add(new(x + start, y, i - start, grid.RowHeight));
                        start = -1;
                    }
                }
                if (start >= 0) bars.Add(new(x + start, y, length - start, grid.RowHeight));
                x += length;
            }
        }
        return new(bars, grid.Width, grid.Height, string.Empty)
        {
            DataCodewords = data.Count,
            Capacity = grid.Capacity,
            Pdf417 = grid
        };
    }
}
