using Reporting.Elements;

namespace Reporting.CodeFirst;

public sealed partial class BandContent
{
    /// <summary>Adds a full PDF417 symbol with automatic dimensions unless overridden.</summary>
    public BandContent Pdf417(string expression, Action<Pdf417Builder>? configure = null)
    {
        var builder = new Pdf417Builder(expression);
        configure?.Invoke(builder);
        Flush();
        _pending = builder.Element;
        return this;
    }
}
