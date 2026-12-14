using Microsoft.AspNetCore.Components;

namespace Reporting.Designer.Blazor.PropertyEditing.Editors;

public partial class EnumPropertyEditor
{
    private Type EnumType => Nullable.GetUnderlyingType(Context.Property.Type) ?? Context.Property.Type;

    private Task SelectValue(ChangeEventArgs args) =>
        Context.SetValueAsync(args.Value?.ToString() is { Length: > 0 } name ? Enum.Parse(EnumType, name) : null);

    private ulong Bits(object value) => Type.GetTypeCode(Enum.GetUnderlyingType(EnumType)) switch
    {
        TypeCode.SByte => unchecked((byte)Convert.ToSByte(value)),
        TypeCode.Int16 => unchecked((ushort)Convert.ToInt16(value)),
        TypeCode.Int32 => unchecked((uint)Convert.ToInt32(value)),
        TypeCode.Int64 => unchecked((ulong)Convert.ToInt64(value)),
        _ => Convert.ToUInt64(value),
    };

    private bool IsSingleBit(Enum flag) => System.Numerics.BitOperations.IsPow2(Bits(flag));

    private Task ToggleFlag(Enum flag, bool enabled)
    {
        var bits = Context.Value is null ? 0UL : Bits(Context.Value);
        var mask = Bits(flag);
        return Context.SetValueAsync(Enum.ToObject(EnumType, enabled ? bits | mask : bits & ~mask));
    }
}
