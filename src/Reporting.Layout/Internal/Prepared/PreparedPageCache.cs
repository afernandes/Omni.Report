using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Reporting.Paper;

namespace Reporting.Layout.Internal;

internal static class PreparedPageCache
{
    // The temporary cache retains layout metadata. Portable documents store only physical pages.
    internal static readonly JsonSerializerOptions Options = PreparedPageSerializer.CreateOptions(info =>
    {
        if (info.Type == typeof(PhysicalPageSetup))
        {
            info.PolymorphismOptions = new JsonPolymorphismOptions
            {
                DerivedTypes = { new JsonDerivedType(typeof(PageSetup), "flow") }
            };
        }
    });
}
