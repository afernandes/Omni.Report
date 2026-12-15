using System.Text.Json.Nodes;

namespace Reporting.Serialization.Native;

internal sealed class NativeMigrations
{
    private readonly Dictionary<SchemaVersion, OmniMigration> _steps = [];
    private static readonly SchemaVersion Current = SchemaVersion.Parse(NativeDocument.Version);

    internal NativeMigrations(IEnumerable<OmniMigration>? steps)
    {
        foreach (var step in steps ?? [])
        {
            ArgumentNullException.ThrowIfNull(step.Apply);
            if (step.From.Major < 0 || step.From.Minor < 0 || step.To.Minor < 0 ||
                step.To <= step.From || step.To > Current || !_steps.TryAdd(step.From, step))
            {
                throw new ArgumentException($"Invalid or duplicate upgrade from {step.From} to {step.To}.", nameof(steps));
            }
        }
    }

    internal void Upgrade(JsonObject root)
    {
        if (root.RequiredText("format") != NativeDocument.Format)
        {
            throw new FormatException("Expected an Omni.Report definition.");
        }
        var text = root.RequiredText("schemaVersion");
        var version = SchemaVersion.Parse(text);
        if (text != version.ToString() || version > Current)
        {
            throw new FormatException($"Unsupported schema version '{text}'. Expected {Current}.");
        }
        while (version < Current)
        {
            if (!_steps.TryGetValue(version, out var step))
            {
                throw new FormatException($"No migration from {version} to {Current}.");
            }
            step.Apply(root);
            version = step.To;
            root["schemaVersion"] = version.ToString();
        }
    }
}
