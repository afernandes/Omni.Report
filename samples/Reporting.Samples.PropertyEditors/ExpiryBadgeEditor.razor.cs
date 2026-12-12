using System.Globalization;
using Reporting.Elements;
using Reporting.Samples.ExpiryBadge;

namespace Reporting.Samples.PropertyEditors;

public partial class ExpiryBadgeEditor
{
    private string Preview => ((LabelElement)((ExpiryBadgeElement)Context.Model)
        .CreateVisual(CultureInfo.CurrentCulture)).Text;
}
