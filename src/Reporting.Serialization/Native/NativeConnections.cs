using System.Data.Common;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Reporting.Serialization.Native;

internal static partial class NativeConnections
{
    [GeneratedRegex(@"(?:^|;)\s*(password|pwd|access token|api key|client secret)\s*=",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex Credential();

    [GeneratedRegex(@"\A\{secret:[^{}\s]+\}\z", RegexOptions.NonBacktracking)]
    private static partial Regex Placeholder();

    internal static void Validate(JsonObject report)
    {
        foreach (var source in report.Items("dataSources"))
        {
            var connection = (string?)source["parameters"]?["_connection"];
            if (connection is null || !Credential().IsMatch(connection)) continue;
            var builder = new DbConnectionStringBuilder { ConnectionString = connection };
            foreach (string key in builder.Keys)
            {
                if (Credential().IsMatch(key + "=") && builder[key] is string { Length: > 0 } value &&
                    !Placeholder().IsMatch(value))
                {
                    throw new JsonException($"Use a secret reference at {source.GetPath()}.parameters._connection.");
                }
            }
        }
    }
}
