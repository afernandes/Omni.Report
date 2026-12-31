using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;

namespace Reporting.Expressions;

/// <summary>A synchronous application function published to report authors.</summary>
public sealed class ApplicationFunction
{
    private readonly Delegate _handler;
    private readonly bool _injectMessages;
    private readonly ParameterInfo[] _parameters;

    internal ApplicationFunction(string name, Delegate handler, string category, string description)
    {
        Name = name;
        Category = category;
        Description = description;
        _handler = handler;
        var signature = handler.GetType().GetMethod("Invoke")!;
        _parameters = signature.GetParameters();
        ReturnType = signature.ReturnType;
        if (ReturnType == typeof(void) || ReturnType.IsByRef || ReturnType.IsByRefLike ||
            ReturnType.GetMethod("GetAwaiter", Type.EmptyTypes) is not null ||
            _parameters.Any(p => p.ParameterType.IsByRef || p.ParameterType.IsByRefLike))
        {
            throw new ArgumentException("A report function must return a synchronous value and accept parameters by value.", nameof(handler));
        }

        var methodParameters = handler.Method.GetParameters();
        var names = methodParameters.Length == _parameters.Length ? methodParameters : _parameters;
        _injectMessages = _parameters.FirstOrDefault()?.ParameterType == typeof(Globalization.ReportMessages);
        if (_injectMessages)
        {
            names = names[1..];
            _parameters = _parameters[1..];
        }
        var arguments = names.Select(p => p.Name ?? $"argument{p.Position + 1}").ToArray();
        InsertText = $"Code.{name}({string.Join(", ", arguments)})";
        Signature = $"Code.{name}({string.Join(", ", _parameters.Select((p, i) => $"{arguments[i]}: {p.ParameterType.Name}"))}) → {ReturnType.Name}";
    }

    /// <summary>Unqualified name following the Code prefix.</summary>
    public string Name { get; }
    /// <summary>Group displayed in the authoring catalog.</summary>
    public string Category { get; }
    /// <summary>Host-provided help for report authors.</summary>
    public string Description { get; }
    /// <summary>Editable call with named argument placeholders.</summary>
    public string InsertText { get; }
    /// <summary>Names and CLR types of the arguments and return value.</summary>
    public string Signature { get; }
    /// <summary>Declared return type of the delegate.</summary>
    public Type ReturnType { get; }
    /// <summary>Number of required positional arguments.</summary>
    public int ParameterCount => _parameters.Length;

    internal object? Invoke(object?[] arguments, Globalization.ReportMessages? messages)
    {
        if (arguments.Length != ParameterCount)
            throw new ArgumentException($"{Signature} expects {ParameterCount} argument(s), received {arguments.Length}.");

        var values = new object?[arguments.Length];
        for (int i = 0; i < values.Length; i++)
        {
            var type = _parameters[i].ParameterType;
            object? value = arguments[i] is DBNull ? null : arguments[i];
            if (value is null)
            {
                if (type.IsValueType && Nullable.GetUnderlyingType(type) is null)
                    throw new ArgumentException($"Argument {i + 1} of {Signature} cannot be null.");
                continue;
            }
            try
            {
                values[i] = type.IsInstanceOfType(value) ? value :
                    Convert.ChangeType(value, Nullable.GetUnderlyingType(type) ?? type, CultureInfo.InvariantCulture);
            }
            catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
            {
                throw new ArgumentException($"Argument {i + 1} of {Signature} cannot be converted to {type.Name}.", ex);
            }
        }
        try
        {
            return _handler.DynamicInvoke(_injectMessages
                ? [messages ?? Globalization.ReportMessages.Original([]), .. values] : values);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }
}
