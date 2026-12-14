using Microsoft.AspNetCore.Components;
using Reporting.Designer.Blazor.Features.Workspace;

namespace Reporting.Designer.Blazor.PropertyEditing.Editors;

public partial class UnitPropertyEditor
{
    [CascadingParameter] private WorkspacePreferences Preferences { get; set; } = new() { Precision = 2 };
}
