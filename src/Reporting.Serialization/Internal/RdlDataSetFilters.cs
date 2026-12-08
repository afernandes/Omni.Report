using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Reporting.Serialization.Internal;

/// <summary>Translates ordered RDL filters and retains only the mapped operators for round trips.</summary>
internal static class RdlDataSetFilters
{
    internal static string Key(string name) => "RdlFilters:" + name;

    internal static string? Read(XElement filters, string name, List<string> warnings, out XElement mapped)
    {
        var ns = filters.Name.Namespace;
        var target = RdlWriter.Rdl;
        mapped = new XElement(target + "Filters");
        var clauses = new List<string>();
        var index = 0;
        foreach (var filter in filters.Elements())
        {
            index++;
            var operand = (string?)filter.Element(ns + "FilterExpression");
            var op = ((string?)filter.Element(ns + "Operator") ?? "Equal").Trim();
            var values = filter.Element(ns + "FilterValues")?.Elements(ns + "FilterValue").ToArray() ?? [];
            var left = RdlExpression.Convert(operand);
            var args = values.Select(v => FilterValue(v, op)).ToArray();
            void Warn(string reason) => warnings.Add(
                $"RDL_FILTER: DataSet '{name}', filter #{index} ({op}, {operand}): {reason}");

            if (filter.Name != ns + "Filter" || string.IsNullOrWhiteSpace(left)
                || filter.Elements(ns + "FilterExpression").Count() != 1
                || filter.Elements(ns + "Operator").Count() > 1
                || filter.Elements(ns + "FilterValues").Count() != 1)
            {
                Warn("Missing or invalid filter structure.");
                continue;
            }
            if (args.Length == 0 || args.Any(string.IsNullOrWhiteSpace)
                || (op != "In" && args.Length != (op == "Between" ? 2 : 1)))
            {
                Warn("Missing or invalid comparison values.");
                continue;
            }
            var first = args[0];
            if (filter.Element(ns + "Operator") is null) Warn("Missing Operator. Equal was assumed.");
            if (op == "TopN" && !IsValidLimit(values[0].Value, first))
            {
                Warn("TopN requires a non-negative integer.");
                continue;
            }

            var clause = op switch
            {
                "Equal" => $"FilterEqual({left}, {first})",
                "NotEqual" => $"{left} <> {first}",
                "GreaterThan" => $"{left} > {first}",
                "GreaterThanOrEqual" => $"{left} >= {first}",
                "LessThan" => $"{left} < {first}",
                "LessThanOrEqual" => $"{left} <= {first}",
                "Like" => $"Like({left}, {first})",
                "In" => $"FilterIn({left}, {string.Join(", ", args)})",
                "Between" => $"FilterBetween({left}, {first}, {args[1]})",
                "TopN" => $"TopN({left}, {first})",
                _ => null,
            };
            if (clause is null)
            {
                Warn("Unsupported operator.");
                continue;
            }
            clauses.Add(clause);
            mapped.Add(new XElement(target + "Filter",
                new XElement(target + "FilterExpression", operand),
                new XElement(target + "Operator", op),
                new XElement(target + "FilterValues", values.Select(v =>
                    new XElement(target + "FilterValue", v.Attribute("DataType"), v.Value)))));
        }
        if (index == 0) warnings.Add($"RDL_FILTER: DataSet '{name}' has an empty Filters element.");
        return clauses.Count == 0 ? null : string.Join(" && ", clauses);
    }

    private static string FilterValue(XElement value, string op)
    {
        var raw = value.Value;
        if (raw.Length == 0) return string.Empty;
        if (RdlExpression.IsExpression(raw)) return RdlExpression.Convert(raw);
        // Do not collapse identifiers such as "007" into the number 7.
        var preserveZeros = (op is "Equal" or "In" or "Between")
            && raw.Length > 1 && raw[0] == '0' && char.IsDigit(raw[1]);
        if (!preserveZeros && (string?)value.Attribute("DataType") != "String"
            && decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            return raw.Trim();
        }
        return "\"" + raw.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    private static bool IsValidLimit(string raw, string expression)
    {
        if (decimal.TryParse(expression, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return number >= 0 && number <= int.MaxValue && decimal.Truncate(number) == number;
        }
        // A dynamic limit is evaluated once per dataset, outside the row context.
        return RdlExpression.IsExpression(raw) && !expression.Contains("Fields.", StringComparison.OrdinalIgnoreCase);
    }

    internal static XElement? Restore(ReportDefinition report, string name, string expression)
    {
        if (!report.Metadata.TryGetValue(Key(name), out var xml)) return null;
        try
        {
            var warnings = new List<string>();
            var translated = Read(XElement.Parse(xml), name, warnings, out var mapped);
            // The editable native expression is authoritative. Never restore stale metadata.
            return warnings.Count == 0 && translated == expression ? mapped : null;
        }
        catch (XmlException)
        {
            return null;
        }
    }
}
