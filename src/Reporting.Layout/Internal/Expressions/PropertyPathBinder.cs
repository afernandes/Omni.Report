using Reporting.Common;
using System.Globalization;
using System.Reflection;
using Reporting.Elements;
using Reporting.Expressions;
using Reporting.Geometry;
using Reporting.Styling;

namespace Reporting.Layout.Internal;

/// <summary>
/// Applies a per-property expression result onto an immutable <see cref="ReportElement"/> by a dotted
/// property <b>path</b> (e.g. <c>"Style.Font.Size"</c>). Navigates the path by reflection, coerces the
/// raw value to the leaf property's type, and rebuilds the record chain bottom-up via each record's
/// synthesized clone (<c>with</c>) — so the original element is never mutated. Plans are cached per
/// <c>(type, path)</c>. On any failure (unknown path, uncoercible value, null record on the way) it
/// returns the input unchanged, so the property's static value remains the graceful fallback.
/// </summary>
internal static partial class PropertyPathBinder
{

    private static readonly BoundedCache<(Type Type, string Path), Plan?> Cache = new(1024);

    internal static ReportElement Evaluate(ReportElement element, ExpressionEvaluator evaluator,
        IReportExpressionContext ctx, bool measuring = false)
    {
        var result = element;
        foreach (var (path, expression) in element.PropertyExpressions)
        {
            if (measuring && Reporting.Metadata.ReportPropertyPath.Find(element.GetType(), path)?.Phase == Reporting.Metadata.ReportEvaluationPhase.Drawing)
            {
                continue;
            }
            object? raw;
            try
            {
                raw = evaluator.Evaluate(expression, ctx);
            }
            catch (Exception ex) when (ex is ExpressionParseException or ExpressionEvaluationException)
            {
                continue; // graceful: a bad binding skips, keeping the static value — never breaks the render
            }
            result = PropertyPathBinder.Apply(result, path, raw, ctx.Culture);
        }
        return result;
    }

    public static ReportElement Apply(ReportElement element, string path, object? raw, CultureInfo culture)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 512) return element;
        var plan = Cache.GetOrAdd((element.GetType(), path), k => BuildPlan(k.Type, k.Path));
        if (plan is null || !TryCoerce(raw, plan.LeafType, culture, out var value))
        {
            return element;
        }
        return (ReportElement)SetRecursive(element, plan, 0, value)!;
    }

    private static Plan? BuildPlan(Type rootType, string path)
    {
        var property = Reporting.Metadata.ReportPropertyPath.Find(rootType, path);
        if (property is null) return null;
        var members = property.Members;
        var levels = new Level[members.Count];
        var cur = rootType;
        for (int i = 0; i < members.Count; i++)
        {
            var owner = Nullable.GetUnderlyingType(cur) ?? cur;
            var p = members[i];
            var clone = owner.GetMethod("<Clone>$", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (clone is not null)
            {
                levels[i] = new Level(p, clone, null, null); // record class
            }
            else if (owner.IsValueType)
            {
                // record struct → rebuild via its positional constructor (ctor param name = property name).
                var ctor = owner.GetConstructors()
                    .OrderByDescending(c => c.GetParameters().Length)
                    .FirstOrDefault(c => c.GetParameters().Length > 0);
                var props = ctor?.GetParameters()
                    .Select(par => owner.GetProperty(par.Name!, BindingFlags.Public | BindingFlags.Instance))
                    .ToArray();
                if (ctor is null || props is null || Array.IndexOf(props, null) >= 0)
                {
                    return null; // not a positional record struct we can reconstruct
                }
                levels[i] = new Level(p, null, ctor, props!);
            }
            else
            {
                return null; // neither a record class nor a reconstructible value type
            }
            cur = p.PropertyType;
        }
        return new Plan(levels, levels[^1].Prop.PropertyType);
    }

    private static object? SetRecursive(object obj, Plan plan, int i, object? leafValue)
    {
        var level = plan.Levels[i];
        object? newComponent;
        if (i == plan.Levels.Length - 1)
        {
            newComponent = leafValue;
        }
        else
        {
            var child = level.Prop.GetValue(obj) ?? Reporting.Metadata.ReportCompoundAttribute.CreateDefault(level.Prop.PropertyType);
            if (child is null)
            {
                return obj; // can't navigate into an absent nested record/struct
            }
            newComponent = SetRecursive(child, plan, i + 1, leafValue);
        }
        if (obj is Style style && i + 1 < plan.Levels.Length && level.Prop.Name is nameof(Style.Font) or nameof(Style.Border)
            && newComponent is not null)
        {
            return style.WithCompoundMember(level.Prop.Name, plan.Levels[i + 1].Prop.Name, newComponent);
        }
        if (level.CloneFn is not null)
        {
            var copy = level.CloneFn.Invoke(obj, null)!; // record `with`-clone of this level
            level.Prop.SetValue(copy, newComponent); // init-only set is allowed via reflection on the copy
            return copy;
        }
        // record struct: rebuild via its positional ctor, swapping only the navigated component.
        var args = new object?[level.CtorProps!.Length];
        for (int j = 0; j < args.Length; j++)
        {
            args[j] = level.CtorProps[j].Name == level.Prop.Name ? newComponent : level.CtorProps[j].GetValue(obj);
        }
        return level.Ctor!.Invoke(args);
    }

    /// <summary>Coerces an expression result to the target property type. Handles the domain types
    /// <see cref="Color"/> (from a <c>#hex</c> string) and <see cref="Unit"/> (a bare number = mm), any
    /// enum (by name or number, case-insensitive), and everything else via <see cref="Convert.ChangeType(object?, Type, IFormatProvider?)"/>.
    /// Returns false (caller skips, keeping the static value) on any failure.</summary>
    internal static bool TryCoerce(object? raw, Type target, CultureInfo culture, out object? value)
    {
        value = null;
        var u = Nullable.GetUnderlyingType(target) ?? target;
        if (raw is null)
        {
            return Nullable.GetUnderlyingType(target) is not null || !target.IsValueType;
        }
        if (u.IsInstanceOfType(raw))
        {
            value = raw;
            return true;
        }
        try
        {
            if (u == typeof(Color))
            {
                // A colour result is a STRING: a #hex literal, or a known CSS/RDL name (e.g. the ubiquitous
                // negative-in-red expression =IIf(x<0,"Red","Black")). A numeric result (e.g. 160000) must
                // NOT be mis-read as "#160000" — reject it so the static colour stays the fallback.
                if (raw is not string colorText)
                {
                    return false;
                }
                if (colorText.TrimStart().StartsWith('#'))
                {
                    value = Color.FromHex(colorText.Trim());
                    return true;
                }
                if (Color.FromName(colorText) is { } named)
                {
                    value = named;
                    return true;
                }
                return false;
            }
            if (u == typeof(Unit))
            {
                // A bare number = millimetres. Try invariant FIRST (an expression result typically uses a
                // '.' decimal) and WITHOUT AllowThousands — NumberStyles.Any would read "2.5" under pt-BR
                // as the grouping separator (2.5 → 25), a silent 10× corruption.
                var s = Convert.ToString(raw, culture);
                const NumberStyles styles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint
                    | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
                if (double.TryParse(s, styles, CultureInfo.InvariantCulture, out var mm)
                    || double.TryParse(s, styles, culture, out mm))
                {
                    value = Unit.FromMm(mm);
                    return true;
                }
                return false;
            }
            if (u == typeof(DateOnly))
            {
                if (raw is DateTime dateTime) value = DateOnly.FromDateTime(dateTime);
                else if (raw is DateTimeOffset timestamp) value = DateOnly.FromDateTime(timestamp.DateTime);
                else if (raw is string text && DateOnly.TryParse(text, culture, out var date)) value = date;
                return value is not null;
            }
            if (u == typeof(TimeOnly))
            {
                if (raw is DateTime dateTime) value = TimeOnly.FromDateTime(dateTime);
                else if (raw is DateTimeOffset timestamp) value = TimeOnly.FromDateTime(timestamp.DateTime);
                else if (raw is string text && TimeOnly.TryParse(text, culture, out var time)) value = time;
                return value is not null;
            }
            if (u == typeof(DateTimeOffset) && raw is string offsetText)
            {
                if (!DateTimeOffset.TryParse(offsetText, culture, DateTimeStyles.AssumeUniversal, out var timestamp)) return false;
                value = timestamp;
                return true;
            }
            if (u.IsEnum)
            {
                var text = Convert.ToString(raw, culture)!;
                var isFlags = u.IsDefined(typeof(FlagsAttribute), inherit: false);
                if (!isFlags && text.Contains(','))
                {
                    return false; // a comma-list is only valid for a [Flags] enum, not a single-value one
                }
                var parsed = Enum.Parse(u, text, ignoreCase: true);
                if (isFlags)
                {
                    // [Flags] (e.g. FontStyle): accept any combination of defined bits, reject the rest.
                    long mask = 0;
                    foreach (var v in Enum.GetValues(u))
                    {
                        mask |= Convert.ToInt64(v, culture);
                    }
                    if ((Convert.ToInt64(parsed, culture) & ~mask) != 0)
                    {
                        return false;
                    }
                }
                else if (!Enum.IsDefined(u, parsed))
                {
                    return false; // an out-of-range number (e.g. "99") is a coercion failure → keep the static value
                }
                value = parsed;
                return true;
            }
            if (u == typeof(double) || u == typeof(float) || u == typeof(decimal)
                || u == typeof(int) || u == typeof(long) || u == typeof(short) || u == typeof(byte)
                || u == typeof(sbyte) || u == typeof(uint) || u == typeof(ulong) || u == typeof(ushort))
            {
                // A STRING numeric result must parse invariant-first, no thousands — the same pt-BR
                // "2.5"→25 (10×) trap that Unit had. A boxed numeric value is converted invariantly too.
                if (raw is string num)
                {
                    const NumberStyles ns = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint
                        | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowExponent;
                    if (!double.TryParse(num, ns, CultureInfo.InvariantCulture, out var d)
                        && !double.TryParse(num, ns, culture, out d))
                    {
                        return false;
                    }
                    value = Convert.ChangeType(d, u, CultureInfo.InvariantCulture);
                    return true;
                }
                value = Convert.ChangeType(raw, u, CultureInfo.InvariantCulture);
                return true;
            }
            value = Convert.ChangeType(raw, u, culture);
            return true;
        }
        catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException or ArgumentException)
        {
            return false;
        }
    }
}
