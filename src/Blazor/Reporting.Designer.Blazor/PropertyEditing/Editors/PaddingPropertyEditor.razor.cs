using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Designer.Blazor.PropertyEditing.Editors;

public partial class PaddingPropertyEditor
{
    private static Thickness? PaddingFromMm(double mm)
    {
        if (mm <= 0)
        {
            return null;
        }
        var u = Unit.FromMm(mm);
        return new Thickness(u, u, u, u);
    }

}
