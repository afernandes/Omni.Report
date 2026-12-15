using System.Xml.Linq;
using static Reporting.Serialization.Internal.RdlXml;

namespace Reporting.Serialization.Internal;

internal sealed class RdlMatrixAxis
{
    internal RdlMatrixAxis(XElement? members)
    {
        Leaves = MatrixLeaves(members).ToArray();
        Details = Leaves.Select((leaf, index) => (leaf, index))
            .Where(x => x.leaf.Detail).Select(x => x.index).ToArray();
        HasTotals = HasSubtotalMember(members) || Leaves.Any(leaf => leaf.Total);
        HasParallelBranches = HasParallelGroups(members);
    }

    internal RdlMatrixLeaf[] Leaves { get; }
    internal int[] Details { get; }
    internal bool HasTotals { get; }
    internal bool HasParallelBranches { get; }

    // SSRS emits a group total as an EMPTY <Group/> member — no GroupExpression AND no Name — sitting as a
    // SIBLING of the dynamic group member at the same nesting level. A level that holds BOTH a dynamic group
    // and such a total member signals a subtotal on that axis. Detection is deliberately CONSERVATIVE: a named
    // static group (<Group Name="Details"/> = detail rows) and a label member (no <Group> at all) are NOT
    // totals, so they never produce a false positive (worst case is a missed total, which imports cleanly).
    private static bool HasSubtotalMember(XElement? members)
    {
        if (members is null)
        {
            return false;
        }
        bool anyDynamic = false, anyTotal = false;
        foreach (var m in members.Elements().Where(e => e.Name.LocalName == "TablixMember"))
        {
            var group = El(m, "Group");
            bool isDynamic = !string.IsNullOrEmpty(Val(El(group, "GroupExpressions"), "GroupExpression"));
            if (isDynamic)
            {
                anyDynamic = true;
            }
            else if (group is not null && string.IsNullOrEmpty(group.Attribute("Name")?.Value))
            {
                anyTotal = true; // empty <Group/> with no Name = the static total member
            }
            if (HasSubtotalMember(El(m, "TablixMembers"))) // nested levels (inner group totals)
            {
                return true;
            }
        }
        return anyDynamic && anyTotal;
    }

    private static IEnumerable<RdlMatrixLeaf> MatrixLeaves(
        XElement? members, bool dynamicPath = false, bool total = false, XElement? staticBranch = null)
    {
        var siblings = members?.Elements().Where(e => e.Name.LocalName == "TablixMember").ToArray() ?? [];
        bool hasDynamic = siblings.Any(IsDynamic);
        foreach (var member in siblings)
        {
            bool dynamic = IsDynamic(member);
            var group = El(member, "Group");
            bool isTotal = total || Val(member, "DataElementName") == RdlWriter.MatrixTotalMember
                || (group is not null && !dynamic && string.IsNullOrEmpty((string?)group.Attribute("Name")));
            var branch = staticBranch ?? (!dynamic && hasDynamic ? member : null);
            bool isDetail = (dynamic || dynamicPath) && branch is null && !isTotal;
            if (El(member, "TablixMembers") is { } children)
            {
                foreach (var leaf in MatrixLeaves(children, isDetail, isTotal, branch)) yield return leaf;
            }
            else
            {
                string? title = dynamic ? null : TextboxValue(FirstTextbox(El(member, "TablixHeader")));
                yield return new RdlMatrixLeaf(isDetail, isTotal, branch, title);
            }
        }
    }

    private static bool IsDynamic(XElement member) =>
        !string.IsNullOrEmpty(Val(El(El(member, "Group"), "GroupExpressions"), "GroupExpression"));

    private static bool HasParallelGroups(XElement? members) =>
        members?.DescendantsAndSelf().Where(e => e.Name.LocalName == "TablixMembers")
            .Any(level => level.Elements().Count(IsDynamic) > 1) == true;
}
