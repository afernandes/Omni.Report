using FluentAssertions;
using Reporting.Printing.EscPos;
using Xunit;

namespace Reporting.Printing.EscPos.Tests;

/// <summary>InternalsVisibleTo bridge — the constants are internal to the production
/// project, so we expose them through this helper that the Directory.Build.props grants
/// access to via the auto-applied test InternalsVisibleTo.</summary>
internal static class EscPosCommandsAccessor
{
    public static byte[] Reset => EscPosCommands.Reset;
    public static byte[] LineFeed => EscPosCommands.LineFeed;
    public static byte[] FullCut => EscPosCommands.FullCut;
    public static byte[] PartialCut => EscPosCommands.PartialCut;
    public static byte[] FeedAndCut(byte n) => EscPosCommands.FeedAndCut(n);
    public static byte[] FeedDots(byte dots) => EscPosCommands.FeedDots(dots);
    public static byte[] RasterImageHeader(int widthBytes, int heightDots, RasterMode mode = RasterMode.Normal)
        => EscPosCommands.RasterImageHeader(widthBytes, heightDots, mode);
}
