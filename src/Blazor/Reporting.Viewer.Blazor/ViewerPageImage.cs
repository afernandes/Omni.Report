using Reporting.Layout.Primitives;

namespace Reporting.Viewer.Blazor;

internal sealed record ViewerPageImage(byte[] Png, int DisplayWidth, double AspectRatio, DrawTextPrimitive[] DetailCells);
