using Microsoft.Extensions.DependencyInjection;
using Reporting.DataSources;
using Reporting.Layout;
using Reporting.Output;
using Reporting.Printing;
using Reporting.Rendering;
using Reporting.Rendering.Skia;
using Reporting.Serialization;

namespace Reporting.Hosting;

/// <summary>
/// Fluent configurator for OmniReport. Returned by
/// <see cref="ServiceCollectionExtensions.AddReporting"/>. Consumers chain
/// <c>UseXyz()</c> / <c>AddDataSource&lt;T&gt;()</c> to register the components their host
/// actually needs.
/// </summary>
public sealed class ReportingBuilder : IReportOutputBuilder
{
    public ReportingBuilder(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        Services = services;
        DataSources = new DataSourceRegistry();
        Services.AddSingleton(DataSources);
        // Singleton is safe: PaginateAsync isolates each run on its own instance, so concurrent
        // requests share only the (thread-safe) expression cache. Guarded by PaginatorConcurrencyTests.
        Services.AddSingleton(Functions);
        Services.AddSingleton<IReportPaginator>(sp => new ReportPaginator(
            sp.GetService<Reporting.Expressions.ExpressionCompiler>(), Functions)
        {
            DigitalLink = sp.GetService<Reporting.Barcode.Gs1.Gs1DigitalLink>(),
            MapShapes = sp.GetService<Reporting.Maps.MapShapeCatalog>()
        });
        Services.AddSingleton<RepxSerializer>();
        Services.AddSingleton<RepJsonSerializer>();
        Services.AddSingleton<IReportSerializer>(sp => sp.GetRequiredService<RepxSerializer>());
    }

    /// <summary>Shares a scoped, host-authorized source catalog between the Designer and runtime.
    /// Each scope receives an isolated registry with the startup sources.</summary>
    public ReportingBuilder UseSourceCatalog(Func<IServiceProvider, SourceCatalog> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        Services.AddScoped(create);
        Services.AddScoped(provider =>
        {
            var registry = new DataSourceRegistry { Catalog = provider.GetRequiredService<SourceCatalog>() };
            foreach (var name in DataSources.Names) registry.Register(DataSources.Get(name));
            return registry;
        });
        return this;
    }

    /// <summary>Registers trusted application fonts for the process at startup.</summary>
    public ReportingBuilder AddFonts(Action<ReportFontBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new ReportFontBuilder();
        configure(builder);
        var resolver = builder.Build();
        Services.AddSingleton(resolver);
        Reporting.Fonts.ReportFonts.Default = resolver;
        return this;
    }

    public IServiceCollection Services { get; }

    /// <summary>Application functions available to expressions in this configuration.</summary>
    public Reporting.Expressions.ExpressionFunctionRegistry Functions { get; } = new();

    /// <summary>Configures the application functions available to reports built by this host.</summary>
    public ReportingBuilder UseFunctions(Action<Reporting.Expressions.ExpressionFunctionRegistry> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(Functions);
        return this;
    }

    /// <summary>Shared registry the host can pre-populate before serving requests.</summary>
    public DataSourceRegistry DataSources { get; }

    /// <summary>Registers <see cref="SkiaRenderingContext"/> as the default
    /// <see cref="IRenderingContext"/> / <see cref="ITextMeasurer"/> (cross-platform).</summary>
    public ReportingBuilder UseSkiaRendering(float dpi = 96f)
    {
        Services.AddTransient<IRenderingContext>(_ => new SkiaRenderingContext(dpi));
        Services.AddTransient<ITextMeasurer>(_ => new SkiaRenderingContext(dpi));
        return this;
    }

    /// <summary>Registers an exporter under its concrete type and format. A later selection
    /// of the same format replaces the previous selection.</summary>
    public ReportingBuilder UseOutput(IReportExporter exporter)
    {
        RegisterOutput(exporter, options: null);
        return this;
    }

    void IReportOutputBuilder.RegisterOutput<TOptions>(IReportExporter exporter, TOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        RegisterOutput(exporter, ServiceDescriptor.Singleton(options));
    }

    private void RegisterOutput(IReportExporter exporter, ServiceDescriptor? options)
    {
        ArgumentNullException.ThrowIfNull(exporter);
        ArgumentException.ThrowIfNullOrWhiteSpace(exporter.Format);

        // Inspect only instance registrations. Factory lifetimes remain under the host's control.
        var matches = Services.Where(entry => entry.ServiceType == typeof(IReportExporter) && !entry.IsKeyedService
            && entry.ImplementationInstance is IReportExporter registered
            && string.Equals(registered.Format, exporter.Format, StringComparison.OrdinalIgnoreCase)).ToArray();
        foreach (var match in matches)
        {
            Services.Remove(match);
            if (match is OutputServiceDescriptor previous)
            {
                Services.Remove(previous.Concrete);
                if (previous.Options is not null)
                {
                    Services.Remove(previous.Options);
                }
            }
        }

        var registration = new OutputServiceDescriptor(exporter, options);
        Services.Add(registration.Concrete);
        if (options is not null)
        {
            Services.Add(options);
        }
        Services.Add(registration);
    }

    /// <summary>Registers a concrete <see cref="IReportPrinter"/> instance. The Windows
    /// spooler / ESC/POS / Android implementations are in their dedicated packages; the
    /// host picks whichever fits its target platform.</summary>
    public ReportingBuilder UsePrinter(IReportPrinter printer)
    {
        ArgumentNullException.ThrowIfNull(printer);
        Services.AddSingleton(printer);
        return this;
    }

    /// <summary>Registers an <see cref="IReportPrinter"/> resolved from DI by type.</summary>
    public ReportingBuilder UsePrinter<TPrinter>() where TPrinter : class, IReportPrinter
    {
        Services.AddSingleton<IReportPrinter, TPrinter>();
        return this;
    }

    /// <summary>Adds a strongly-typed in-memory data source.</summary>
    public ReportingBuilder AddDataSource<T>(string name, IEnumerable<T> items)
    {
        DataSources.Register(new Reporting.DataSources.Enumerable.EnumerableDataSource<T>(name, items));
        return this;
    }

    /// <summary>Adds an arbitrary <see cref="IReportDataSource"/> implementation.</summary>
    public ReportingBuilder AddDataSource(IReportDataSource dataSource)
    {
        DataSources.Register(dataSource);
        return this;
    }

    /// <summary>Registers the host-owned HTTPS prefix used by the Designer and paginator.</summary>
    public ReportingBuilder UseDigitalLink(string baseAddress)
    {
        Services.AddSingleton(new Reporting.Barcode.Gs1.Gs1DigitalLink(baseAddress));
        return this;
    }

    /// <summary>Uses an isolated catalog instead of the global map registry.</summary>
    public ReportingBuilder UseMapShapes(Reporting.Maps.MapShapeCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        Services.AddSingleton(catalog);
        return this;
    }
}
