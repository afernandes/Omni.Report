using System.Net;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Reporting.DataSources.WebService;

namespace Reporting.Samples.BlazorServer;

internal sealed class SampleApi : IDisposable
{
    public HttpReportEndpoint? Endpoint { get; }

    public SampleApi(IServer server, IWebHostEnvironment environment)
    {
        if (!environment.IsDevelopment()) return;
        var origin = server.Features.Get<IServerAddressesFeature>()?.Addresses
            .Select(value => Uri.TryCreate(value, UriKind.Absolute, out var uri) ? uri : null)
            .Where(uri => uri is { IsLoopback: true, Scheme: "http" or "https" })
            .OrderByDescending(uri => uri!.Scheme == "https")
            .FirstOrDefault();
        if (origin is not null)
        {
            Endpoint = new HttpReportEndpoint(origin, IPAddress.Loopback, allowLoopbackHttp: true);
        }
    }

    public static void Map(WebApplication app)
    {
        app.MapGet("/sample-data/orders", (int? cursor) =>
        {
            int offset = cursor ?? 0;
            if (offset is < 0 or >= 75 || offset % 15 != 0) return Results.BadRequest();
            return Results.Ok(new
            {
                items = Enumerable.Range(offset, 15).Select(i => new
                {
                    Id = i + 1,
                    Store = i / 25 + 1,
                    Amount = (i + 1) * 1.25m
                }),
                next = offset + 15 < 75 ? (offset + 15).ToString(System.Globalization.CultureInfo.InvariantCulture) : null
            });
        });
        app.MapGet("/sample-data/products", () => new
        {
            items = new[] { new { Code = "001", Product = "Coffee", Price = 19.95m },
                new { Code = "002", Product = "Tea", Price = 12.50m } }
        });
        app.MapGet("/sample-data/invoice", () => Results.Stream(
            typeof(SampleApi).Assembly.GetManifestResourceStream("Data.NFe.xml")!, "application/xml"));
        app.MapGet("/sample-data/sales/{store}", (string store, DateTime from, HttpRequest request) =>
            new { items = new[] { new { Store = store, From = from, Region = request.Headers["X-Report-Region"].ToString() } } });
    }

    public void Dispose() => Endpoint?.Dispose();
}
