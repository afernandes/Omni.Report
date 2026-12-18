using System.Resources;

namespace Reporting.Samples.OrderTemplates;

internal static class OrderText
{
    private static readonly ResourceManager Resources = new(typeof(OrderText));

    internal static string Get(string key) => Resources.GetString(key) ?? key;
}
