using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor;

public partial class ReportDesigner
{
    // Group binding dialog state.
    private bool _groupEditorOpen;
    private BandViewModel? _groupEditing;

    /// <summary>Band properties dialog opened from the band context menu.</summary>
    private bool _bandPropsOpen;
    private BandViewModel? _bandPropsEditing;

    private void OpenGroupBinding(BandViewModel band)
    {
        _groupEditing = band;
        _groupEditorOpen = true;
    }

    /// <summary>Opens the RDL band properties dialog (PageBreak / NoRowsMessage / Filter /
    /// Sort / Variables — whichever apply to this band kind).</summary>
    private void OpenBandProperties(BandViewModel band)
    {
        _bandPropsEditing = band;
        _bandPropsOpen = true;
    }
}
