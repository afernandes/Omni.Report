namespace Reporting.Designer.Blazor.Features.Workspace;

/// <summary>The application can isolate preferences by signed-in user or persist them across devices.</summary>
public interface IDesignerPreferencesStore
{
    ValueTask<WorkspacePreferences?> LoadAsync(string key);
    ValueTask SaveAsync(string key, WorkspacePreferences preferences);
}
