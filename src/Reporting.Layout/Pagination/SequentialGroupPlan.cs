using System.Text.RegularExpressions;
using Reporting.Expressions;

namespace Reporting.Layout.Pagination;

/// <summary>Per-execution order check and bounded aggregate plan for one sorted detail source.</summary>
internal sealed class SequentialGroupPlan
{
    private static readonly Regex Aggregate = new(
        @"^\s*(?:(?<op>Sum|Avg|Average|Count)\s*\(\s*Fields\.(?<field>[\p{L}_][\p{L}\p{N}_]*)\s*,|CountRows\s*\()\s*'Group'\s*\)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    private object?[]? _previous;
    internal HashSet<(string Field, bool CountOnly)> Fields { get; } = [];

    internal static SequentialGroupPlan? Create(PaginationRequest request)
    {
        var groups = request.Definition.Groups;
        var fields = request.OrderedGroupFields;
        if (groups.Count == 0 || groups.Count != fields.Count ||
            request.Definition.DataSources.Any(source => source.CalculatedFields.Count > 0))
        {
            return null;
        }

        for (int i = 0; i < groups.Count; i++)
        {
            var group = groups[i];
            if (group.KeepTogether || group.SortExpressions.Count > 0 || group.Variables.Count > 0 ||
                !string.IsNullOrEmpty(group.FilterExpression) ||
                !Regex.IsMatch(fields[i], @"\A[\p{L}_][\p{L}\p{N}_]*\z") ||
                !string.Equals(group.GroupExpression, "Fields." + fields[i], StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }
        return new SequentialGroupPlan();
    }

    internal bool TryRegisterTemplate(string text)
    {
        int end = 0;
        bool valid = true;
        try
        {
            TemplateRenderer.VisitExpressions(text, (start, length) =>
            {
                var body = text.Substring(start, length);
                valid &= !text.AsSpan(end, start - end).Contains('(') &&
                    (!body.Contains('(') || TryRegister(body));
                end = start + length;
            });
        }
        catch (TemplateSyntaxException)
        {
            return false;
        }
        return valid && end > 0 && !text.AsSpan(end).Contains('(');
    }

    internal bool TryRegister(string expression)
    {
        var match = Aggregate.Match(expression);
        if (!match.Success) return false;
        if (match.Groups["field"].Success)
        {
            Fields.Add((match.Groups["field"].Value, match.Groups["op"].Value.Equals("Count", StringComparison.OrdinalIgnoreCase)));
        }
        return true;
    }

    internal void ValidateOrder(object?[] keys)
    {
        if (_previous is null)
        {
            _previous = (object?[])keys.Clone();
            return;
        }

        for (int i = 0; i < keys.Length; i++)
        {
            if (Equals(_previous[i], keys[i])) continue;
            bool increasing = (_previous[i], keys[i]) switch
            {
                (null, _) => true,
                (_, null) => false,
                (string left, string right) => string.CompareOrdinal(left, right) < 0,
                (IComparable left, { } right) when left.GetType() == right.GetType() => left.CompareTo(right) < 0,
                _ => false
            };
            if (!increasing)
            {
                throw new InvalidOperationException($"The source violated the ascending group order at level {i + 1}.");
            }
            keys.CopyTo(_previous, 0);
            return;
        }
    }
}
