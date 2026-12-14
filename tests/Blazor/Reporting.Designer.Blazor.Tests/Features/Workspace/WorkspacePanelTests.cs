using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Reporting.Designer.Blazor.Features.Workspace;
using Reporting.Designer.Blazor.ViewModels;
using Xunit;

namespace Reporting.Designer.Blazor.Tests;

public sealed class WorkspacePanelTests : BunitContext
{
    [Theory]
    [InlineData("Toggle toolbox", "left")]
    [InlineData("Toggle properties", "right")]
    public async Task TogglePanel_CompactDrawer_PreservesDesktopPreferenceAndDocument(string label, string side)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var store = new TestPreferencesStore();
        Services.AddSingleton<IDesignerPreferencesStore>(store);
        var state = new DesignerState();
        var original = state.Save();
        var designer = Render<ReportDesigner>(p => p
            .Add(c => c.InitialState, state)
            .Add(c => c.PreferencesKey, "orders"));
        var toggle = $".workspace-actions button[aria-label='{label}']";
        var closed = $".report-designer.{side}-closed";
        var drawer = $".report-designer.drawer-{side}";

        await designer.Instance.WorkspaceResized(1440, 900, false);
        designer.Find(toggle).Click();
        Assert.Single(designer.FindAll(closed));
        var saved = store.Values["orders"];
        Assert.Equal(side == "left", saved.LeftCollapsed);
        Assert.Equal(side == "right", saved.RightCollapsed);

        await designer.Instance.WorkspaceResized(820, 1000, true);
        designer.Find(toggle).Click();
        Assert.Single(designer.FindAll(drawer));
        await designer.Instance.WorkspaceResized(393, 852, true);
        Assert.Empty(designer.FindAll(drawer));
        Assert.Single(designer.FindAll(".mobile-nav"));
        await designer.Instance.WorkspaceResized(1440, 900, false);
        Assert.Single(designer.FindAll(closed));
        Assert.Equal(saved, store.Values["orders"]);
        Assert.Equal(original, await designer.InvokeAsync(() => state.Save()));
    }
}
