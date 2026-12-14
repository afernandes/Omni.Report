using Reporting.Designer.Blazor.Features.Workspace;

namespace Reporting.Designer.Blazor.Tests;

internal sealed class TestPreferencesStore : IDesignerPreferencesStore
{
    public Dictionary<string, WorkspacePreferences> Values { get; } = new()
    {
        ["orders"] = new() { ShowGrid = false }
    };

    public ValueTask<WorkspacePreferences?> LoadAsync(string key) => ValueTask.FromResult(Values.GetValueOrDefault(key));

    public ValueTask SaveAsync(string key, WorkspacePreferences preferences)
    {
        Values[key] = preferences;
        return ValueTask.CompletedTask;
    }
}
