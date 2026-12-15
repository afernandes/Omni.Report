namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>Metadata for one selectable database provider. External IDs must be stable and unique.</summary>
public sealed record DesignerProviderInfo(DataConnectionKind Kind, string DisplayName,
    string ConnectionHint, string ParameterHint = "@name")
{
    /// <summary>Creates a host-defined provider without extending the built-in enum.</summary>
    public static DesignerProviderInfo External(int id, string name, string connectionHint, string parameterHint = "@name")
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(id, 1000);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new((DataConnectionKind)id, name, connectionHint, parameterHint);
    }

    /// <summary>Providers available in the standard connection dialog.</summary>
    public static IReadOnlyList<DesignerProviderInfo> Defaults { get; } = Array.AsReadOnly<DesignerProviderInfo>(
    [
        new(DataConnectionKind.Sqlite, "SQLite", "Data Source=app.db", "$name"),
        new(DataConnectionKind.PostgreSql, "PostgreSQL", "Host=localhost;Username=app;Database=erp"),
        new(DataConnectionKind.SqlServer, "SQL Server", @"Server=.\SQLEXPRESS;Database=erp;Integrated Security=true"),
        new(DataConnectionKind.MySql, "MySQL / MariaDB", "Server=localhost;Database=erp;User=app")
    ]);
}
