using System.Text.Json.Nodes;

namespace Reporting.Serialization;

/// <summary>Host-supplied upgrade of a private JSON tree. The serializer owns the version field.</summary>
public sealed record OmniMigration(SchemaVersion From, SchemaVersion To, Action<JsonObject> Apply);
