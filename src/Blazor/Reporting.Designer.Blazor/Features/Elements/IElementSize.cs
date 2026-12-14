using Reporting.Geometry;

namespace Reporting.Designer.Blazor.Features.Elements;

internal interface IElementSize
{
    Unit Width { get; set; }
    Unit Height { get; set; }
}
