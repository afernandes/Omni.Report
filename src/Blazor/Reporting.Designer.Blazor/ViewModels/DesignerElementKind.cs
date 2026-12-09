using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Reflection;
using Reporting.Common;
using Reporting.Designer.Blazor.Services;
using Reporting.Elements;
using Reporting.Geometry;
using Reporting.Metadata;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.ViewModels;

// Toolbox presentation lives next to the value via [ToolboxElement]; the ElementToolbox reflects over
// these (ToolboxCatalog) so a new annotated kind appears in the palette with no markup edits.
public enum DesignerElementKind
{
    [ToolboxElement("Basic", "Label", "hash", "Plain text", Hotkey = "L", Draggable = true, DefaultText = "Text")]
    Label,
    [ToolboxElement("Basic", "TextBox", "type", "Expression / template", Hotkey = "T", Draggable = true, DefaultExpression = "{Fields.X}")]
    TextBox,
    [ToolboxElement("Basic", "Line", "minus", "Line", Draggable = true, DefaultWidthMm = 50, DefaultHeightMm = 0)]
    Line,
    [ToolboxElement("Basic", "Rectangle", "square", "Rectangle", Draggable = true)]
    Rectangle,
    [ToolboxElement("Basic", "Ellipse", "circle", "Ellipse", Draggable = true)]
    Ellipse,
    [ToolboxElement("Basic", "Picture", "image", "Image", Draggable = true)]
    Image,
    [ToolboxElement("Basic", "Barcode", "barcode", "Barcode", Draggable = true, DefaultWidthMm = 50, DefaultHeightMm = 15, DefaultExpression = "1234567890")]
    Barcode,
    [ToolboxElement("Basic", "QR Code", "qr-code", "QR Code", Draggable = true, DefaultWidthMm = 25, DefaultHeightMm = 25, DefaultExpression = "https://example.com")]
    QrCode,
    [ToolboxElement("Charts", "Chart", "bar-chart-2", "Bar, line or pie chart", DefaultWidthMm = 80, DefaultHeightMm = 55)]
    Chart,
    [ToolboxElement("Data", "Table", "table", "Banded table", DefaultWidthMm = 120, DefaultHeightMm = 30, PreviewLabel = "▦ Table")]
    Tablix,
    [ToolboxElement("Charts", "Gauge", "gauge", "Gauge", DefaultWidthMm = 50, DefaultHeightMm = 40, PreviewLabel = "◷ Gauge")]
    Gauge,
    [ToolboxElement("Advanced", "Data Bar", "bar-chart-3", "Proportional data bar", PreviewLabel = "▬ Data bar")]
    DataBar,
    [ToolboxElement("Charts", "Sparkline", "trending-up", "Sparkline", DefaultWidthMm = 40, DefaultHeightMm = 15, PreviewLabel = "∿ Sparkline")]
    Sparkline,
    [ToolboxElement("Advanced", "Indicator", "locate", "KPI indicator (arrow, shape or rating)", DefaultWidthMm = 14, DefaultHeightMm = 14, PreviewLabel = "◆ Indicator")]
    Indicator,
    [ToolboxElement("Charts", "Map", "map", "Map", DefaultWidthMm = 80, DefaultHeightMm = 60, PreviewLabel = "🗺 Map")]
    Map,
    [ToolboxElement("Advanced", "Subreport", "files", "Embedded subreport", PreviewLabel = "📄 Subreport")]
    Subreport,
    [ToolboxElement("Advanced", "Code", "code", "Embedded C# helper methods (Code.Method) for the optional Roslyn evaluator", PreviewLabel = "Code block")]
    Code,
}
