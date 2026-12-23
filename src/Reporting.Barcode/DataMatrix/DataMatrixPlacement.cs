// Adapted from ZXing DefaultPlacement. Copyright 2006 Jeremias Maerki.
// Apache-2.0. See LICENSE-ZXing.txt. Uses row-major coordinates and run-length vector output.
namespace Reporting.Barcode;

internal sealed class DataMatrixPlacement(DataMatrixSymbol symbol)
{
    private readonly int _width = symbol.DataWidth;
    private readonly int _height = symbol.DataHeight;
    private readonly bool?[,] _bits = new bool?[symbol.DataHeight, symbol.DataWidth];

    private void Place(byte word, ReadOnlySpan<(int Row, int Column)> positions)
    {
        int mask = 128;
        foreach (var position in positions)
        {
            var (row, column) = position;
            if (row < 0)
            {
                row += _height;
                column += 4 - (_height + 4) % 8;
            }
            if (column < 0)
            {
                column += _width;
                row += 4 - (_width + 4) % 8;
            }
            _bits[row, column] = (word & mask) != 0;
            mask >>= 1;
        }
    }

    private void Utah(byte word, int y, int x) => Place(word,
    [
        (y - 2, x - 2), (y - 2, x - 1),
        (y - 1, x - 2), (y - 1, x - 1), (y - 1, x),
        (y, x - 2), (y, x - 1), (y, x)
    ]);

    private void Populate(ReadOnlySpan<byte> words)
    {
        int y = 4, x = 0, index = 0;
        int r = _height - 1, c = _width - 1;
        do
        {
            if (y == _height && x == 0)
                Place(words[index++], [(r, 0), (r, 1), (r, 2), (0, c - 1), (0, c), (1, c), (2, c), (3, c)]);
            if (y == _height - 2 && x == 0 && _width % 4 != 0)
                Place(words[index++], [(r - 2, 0), (r - 1, 0), (r, 0), (0, c - 3), (0, c - 2), (0, c - 1), (0, c), (1, c)]);
            if (y == _height - 2 && x == 0 && _width % 8 == 4)
                Place(words[index++], [(r - 2, 0), (r - 1, 0), (r, 0), (0, c - 1), (0, c), (1, c), (2, c), (3, c)]);
            if (y == _height + 4 && x == 2 && _width % 8 == 0)
                Place(words[index++], [(r, 0), (r, c), (0, c - 2), (0, c - 1), (0, c), (1, c - 2), (1, c - 1), (1, c)]);

            do
            {
                if (y < _height && x >= 0 && !_bits[y, x].HasValue) Utah(words[index++], y, x);
                y -= 2;
                x += 2;
            } while (y >= 0 && x < _width);
            y++;
            x += 3;
            do
            {
                if (y >= 0 && x < _width && !_bits[y, x].HasValue) Utah(words[index++], y, x);
                y += 2;
                x -= 2;
            } while (y < _height && x >= 0);
            y += 3;
            x++;
        } while (y < _height || x < _width);

        if (index != words.Length) throw new InvalidOperationException("Unexpected ECC200 placement length.");
        if (!_bits[r, c].HasValue) _bits[r, c] = _bits[r - 1, c - 1] = true;
    }

    internal BarcodeGeometry Draw(ReadOnlySpan<byte> words, int quiet)
    {
        Populate(words);
        int width = symbol.Columns / symbol.Across;
        int height = symbol.Rows / symbol.Down;
        var bars = new List<BarcodeRect>();
        for (int y = 0; y < symbol.Rows; y++)
        {
            int row = y % height;
            int start = -1;
            for (int x = 0; x <= symbol.Columns; x++)
            {
                int col = x % width;
                bool dark = x < symbol.Columns && (row == 0 ? col % 2 == 0 :
                    row == height - 1 || col == 0 || (col == width - 1 ? row % 2 == 1 :
                        _bits[y - 2 * (y / height) - 1, x - 2 * (x / width) - 1] == true));
                if (dark && start < 0) start = x;
                if (!dark && start >= 0)
                {
                    bars.Add(new BarcodeRect(quiet + start, quiet + y, x - start, 1));
                    start = -1;
                }
            }
        }
        return new BarcodeGeometry(bars, symbol.Columns + quiet * 2, symbol.Rows + quiet * 2, string.Empty);
    }
}
