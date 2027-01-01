using System.Linq.Expressions;
using Reporting.Bands;
using Reporting.Common;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.DataSources.Enumerable;
using Reporting.Parameters;
using Reporting.Paper;
using Reporting.Styling;

namespace Reporting.CodeFirst;

/// <summary>The fluent root returned by <see cref="ReportBuilder.Create"/>.</summary>
public sealed class ReportBuilderRoot
{
    private readonly string _name;
    private readonly PageSetupBuilder _pageSetup = new();
    private WatermarkPolicy? _watermarks;
    private readonly ParameterListBuilder _parameters = new();
    private readonly DataSourceRegistry _dataSources = new();
    private Reporting.Expressions.ExpressionFunctionRegistry? _functions;
    private Reporting.Maps.MapShapeCatalog? _mapShapes;
    private Reporting.Barcode.Gs1.Gs1DigitalLink? _digitalLink;

    /// <summary>Configures the HTTPS prefix for this execution without embedding it in the template.</summary>
    public ReportBuilderRoot UseDigitalLink(string baseAddress)
    {
        _digitalLink = new(baseAddress);
        return this;
    }

    /// <summary>Configures the application functions available to reports built by this host.</summary>
    public ReportBuilderRoot UseFunctions(Action<Reporting.Expressions.ExpressionFunctionRegistry> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(_functions ??= new());
        return this;
    }
    private readonly List<DataSourceDefinition> _dataSourceDefinitions = [];
    private readonly List<GroupBuilder> _groups = [];
    private readonly List<Globalization.ReportTranslation> _translations = [];

    private readonly Dictionary<string, string> _messages = new(StringComparer.Ordinal);

    /// <summary>Declares an original message with numbered placeholders for Tr calls.</summary>
    public ReportBuilderRoot Message(string key, string original)
    {
        Globalization.ReportMessages.ValidateMessage(key, original);
        _messages.Add(key, original);
        return this;
    }

    private readonly HashSet<string> _translationLanguages = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Declares a language even when it has no reviewed translations yet.</summary>
    public ReportBuilderRoot TranslationLanguage(string language)
    {
        _translationLanguages.Add(new Globalization.ReportLanguage(language).Language.Name);
        return this;
    }

    /// <summary>Adds one reviewed translation. Use the persistent element ID and property or a prompt key.</summary>
    public ReportBuilderRoot Translate(string language, string key, string original, string text)
    {
        _translations.Add(new(language, key, original, text));
        return this;
    }

    private readonly Dictionary<string, string> _metadata = [];
    private readonly Dictionary<string, Style> _namedStyles = [];
    private readonly List<ReportScript> _scripts = [];
    private readonly List<Reporting.Parameters.ReportVariable> _variables = [];

    private BandContent? _reportHeader;
    private BandContent? _pageHeader;
    private BandContent? _detail;
    private BandContent? _pageFooter;
    private BandContent? _reportFooter;
    private readonly List<SubDetailBuilder> _subDetails = [];
    private string? _detailNoRows;
    private string? _detailDataSet;
    private string? _detailFilter;
    private readonly List<Reporting.Data.SortDescriptor> _detailSorts = [];
    private PageBreak _detailPageBreak;

    internal ReportBuilderRoot(string name)
    {
        _name = name;
    }

    /// <summary>Configures page setup (size, orientation, margins, columns) via the supplied
    /// builder action and returns this builder for chaining.</summary>
    public ReportBuilderRoot Page(Action<PageSetupBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(_pageSetup);
        return this;
    }

    /// <summary>Sets the ordered rules and named watermarks for this report.</summary>
    public ReportBuilderRoot Watermarks(WatermarkPolicy policy)
    {
        _watermarks = policy ?? throw new ArgumentNullException(nameof(policy));
        return this;
    }

    /// <summary>Configures the local catalog and physical page rules.</summary>
    public ReportBuilderRoot Watermarks(Action<WatermarkPolicyBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new WatermarkPolicyBuilder();
        configure(builder);
        return Watermarks(builder.Build());
    }

    /// <summary>Declares report parameters (RDL <c>&lt;ReportParameters&gt;</c>) via the supplied builder
    /// action; referenced in expressions as <c>Parameters.&lt;Name&gt;</c>. Returns this builder for chaining.</summary>
    public ReportBuilderRoot Parameters(Action<ParameterListBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        configure(_parameters);
        return this;
    }

    /// <summary>Adds a named report-wide module, accessible from any band.</summary>
    public ReportBuilderRoot Script(string languageId, string source, string? name = null, int version = 1)
    {
        var module = new ReportScript(name ?? ReportScript.NextName(_scripts), languageId, source, version);
        if (_scripts.Any(existing => string.Equals(existing.Name, module.Name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"A script module named '{name}' already exists.", nameof(name));
        }
        _scripts.Add(module);
        return this;
    }

    /// <summary>Declares a report-level computed variable (RDL <c>&lt;Variables&gt;</c>) — evaluated once
    /// per report (default) and referenced in expressions as <c>Variables.&lt;Name&gt;</c>.</summary>
    public ReportBuilderRoot Variable(string name, string expression,
        Reporting.Parameters.VariableScope scope = Reporting.Parameters.VariableScope.Report)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _variables.Add(new Reporting.Parameters.ReportVariable(name, expression, scope));
        return this;
    }

    /// <summary>Registers a typed in-memory data source and exposes its top-level fields
    /// to band expressions as <c>Fields.&lt;PropertyName&gt;</c>.</summary>
    public ReportBuilderRoot DataSource<T>(string name, IEnumerable<T> items)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(items);
        var ds = new EnumerableDataSource<T>(name, items);
        _dataSources.Register(ds);
        _dataSourceDefinitions.Add(new DataSourceDefinition(name,
            Fields: new EquatableArray<DataField>(ds.Schema.Fields.Select(f => new DataField(f.Name, f.Type)))));
        return this;
    }

    /// <summary>Uses the host catalog for declarative sources. No resource is opened until execution.</summary>
    public ReportBuilderRoot UseSourceCatalog(SourceCatalog catalog)
    {
        _dataSources.Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        return this;
    }

    /// <summary>Declares a projected resource using the same binding and field types as the Designer.</summary>
    public ReportBuilderRoot DataSource(string name, SourceBinding binding, params DataField[] fields)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(binding);
        if (fields.Length == 0 || fields.Select(f => f.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != fields.Length)
        {
            throw new ArgumentException("Select unique fields.", nameof(fields));
        }
        _dataSourceDefinitions.Add(new DataSourceDefinition(name, Fields: new(fields)) { Binding = binding });
        return this;
    }

    /// <summary>Registers an arbitrary <see cref="IReportDataSource"/> — e.g. database-backed,
    /// streaming, or remote. Use this for ADO.NET sources (PostgreSQL, SQL Server, SQLite),
    /// HTTP APIs, or any custom provider.</summary>
    /// <remarks>
    /// <para>When the source's <see cref="IReportDataSource.Schema"/> is empty at register time
    /// (typical for lazy-schema DB sources where the query hasn't run yet), pass
    /// <paramref name="fields"/> explicitly so designer field-binding and validation work. If
    /// omitted and the schema is empty, the report's <c>Fields.*</c> tokens won't be statically
    /// validated — they'll still resolve at render time, just without design-time hints.</para>
    /// </remarks>
    public ReportBuilderRoot DataSource(string name, IReportDataSource source,
        IEnumerable<DataField>? fields = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(source);
        _dataSources.Register(source);
        var declared = fields ?? source.Schema.Fields.Select(f => new DataField(f.Name, f.Type));
        _dataSourceDefinitions.Add(new DataSourceDefinition(name,
            Fields: new EquatableArray<DataField>(declared)));
        return this;
    }

    private Func<ReportDefinition, AnalysisProjection>? _analysis;
    private int? _groupColumn;

    /// <summary>Exports one matrix by its stable element ID, normalized by default.</summary>
    public ReportBuilderRoot MatrixAnalysis(string name, string matrixId, bool rectangular = false)
    {
        _analysis = definition => Data.MatrixAnalysis.Resolve(definition, matrixId).Project(name, rectangular, _groupColumn);
        return this;
    }

    /// <summary>Splits analysis worksheets by a zero-based authorized output column.</summary>
    public ReportBuilderRoot AnalysisGroupBy(int column)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        _groupColumn = column;
        return this;
    }

    /// <summary>Declares the ordered columns available for a separately authorized data export.</summary>
    public ReportBuilderRoot Analysis(string name, string dataSetName, params AnalysisColumn[] columns)
    {
        ArgumentNullException.ThrowIfNull(columns);
        var projection = new AnalysisProjection(name, dataSetName, new(columns.ToArray()));
        projection.Validate();
        _analysis = _ => projection with { GroupColumn = _groupColumn };
        return this;
    }

    /// <summary>Stores an arbitrary key/value pair on the report's metadata bag (round-trips through
    /// serialization). Overwrites any existing value for the same key. Returns this builder for chaining.</summary>
    public ReportBuilderRoot Metadata(string key, string value)
    {
        _metadata[key] = value;
        return this;
    }

    /// <summary>Defines a reusable named style (SSRS <c>Style[@Name]</c>). Elements reference it with
    /// <c>BandContent.BasedOn(name)</c>; at render the named style is the base and the element's inline style
    /// overlays it. <paramref name="configure"/> builds the style from <see cref="Style.Default"/> — e.g.
    /// <c>.NamedStyle("titulo", s =&gt; s with { ForeColor = Color.Navy, HorizontalAlignment = HorizontalAlignment.Center })</c>.</summary>
    public ReportBuilderRoot NamedStyle(string name, Func<Style, Style> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(configure);
        _namedStyles[name] = configure(Style.Default);
        return this;
    }

    /// <summary>Sets the report culture (RDL <c>&lt;Report&gt;&lt;Language&gt;</c>) used by
    /// <c>Format</c>/<c>FormatDateTime</c>/<c>Style.Format</c> at render — e.g. <c>"en-US"</c>. Stored in
    /// <c>Metadata["Language"]</c> (the same key the RDL importer produces), so it round-trips for free.</summary>
    public ReportBuilderRoot Language(string cultureName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cultureName);
        return Metadata("Language", cultureName);
    }

    /// <summary>Stores the culture name, including the empty name of the invariant culture.</summary>
    public ReportBuilderRoot Culture(System.Globalization.CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return Metadata("Language", culture.Name);
    }

    /// <summary>Defines the report-header band — content rendered once at the very start of the report,
    /// before the first detail row. Returns this builder for chaining.</summary>
    public ReportBuilderRoot ReportHeader(Action<BandContent> configure)
        => Configure(ref _reportHeader, configure);

    /// <summary>Defines the page-header band — content repeated at the top of every page. Returns this
    /// builder for chaining.</summary>
    public ReportBuilderRoot PageHeader(Action<BandContent> configure)
        => Configure(ref _pageHeader, configure);

    /// <summary>Defines the detail band — content rendered once per row of the bound data source.
    /// Returns this builder for chaining.</summary>
    public ReportBuilderRoot Detail(Action<BandContent> configure)
        => Configure(ref _detail, configure, isReportDetail: true);

    /// <summary>RDL <c>&lt;NoRows&gt;</c>: message rendered centered in the Detail position
    /// when the bound data source produces zero rows (after filter).</summary>
    public ReportBuilderRoot DetailNoRows(string message) { _detailNoRows = message; return this; }

    /// <summary>Binds the detail band to dataset rows. An omitted or blank binding prints the band once.
    /// Data regions inside the band can bind to their own datasets.</summary>
    public ReportBuilderRoot DetailDataSet(string? name)
    {
        _detailDataSet = string.IsNullOrWhiteSpace(name) ? null : name;
        return this;
    }

    /// <summary>RDL <c>&lt;Filters&gt;</c> at the Detail data region: boolean expression
    /// evaluated per row; non-matching rows are skipped.</summary>
    public ReportBuilderRoot DetailFilter(string expression) { _detailFilter = expression; return this; }

    /// <summary>RDL <c>&lt;SortExpressions&gt;</c> at the Detail data region: stable composite
    /// sort applied to iteration rows.</summary>
    public ReportBuilderRoot DetailSortBy(string expression,
        Reporting.Data.SortDirection direction = Reporting.Data.SortDirection.Ascending)
    {
        _detailSorts.Add(new Reporting.Data.SortDescriptor(expression, direction));
        return this;
    }

    /// <summary>RDL <c>&lt;PageBreak&gt;</c> rule on the Detail data region.</summary>
    public ReportBuilderRoot DetailPageBreak(PageBreak rule) { _detailPageBreak = rule; return this; }

    /// <summary>RDL <c>&lt;CalculatedField&gt;</c>: adds a virtual field whose value is
    /// computed per row from the expression. Exposed at runtime as <c>Fields.{name}</c>.
    /// Attached to the most recently registered data source.</summary>
    public ReportBuilderRoot CalculatedField(string name, string expression, Type? resultType = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        if (_dataSourceDefinitions.Count == 0)
        {
            throw new InvalidOperationException(
                "CalculatedField requires a registered data source — call .DataSource(...) first.");
        }
        var last = _dataSourceDefinitions[^1];
        var updated = last with
        {
            CalculatedFields = new EquatableArray<Reporting.Data.CalculatedField>(
                last.CalculatedFields.Concat([new Reporting.Data.CalculatedField(name, expression, resultType)])),
        };
        _dataSourceDefinitions[^1] = updated;
        return this;
    }

    /// <summary>Sets a filter on the most recently registered data source. Mirrors RDL
    /// <c>&lt;Filters&gt;</c> on a <c>&lt;DataSet&gt;</c>.</summary>
    public ReportBuilderRoot DataSourceFilter(string expression)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(expression);
        if (_dataSourceDefinitions.Count == 0) throw new InvalidOperationException("Call .DataSource first.");
        _dataSourceDefinitions[^1] = _dataSourceDefinitions[^1] with { FilterExpression = expression };
        return this;
    }

    /// <summary>Adds a sort to the most recently registered data source.</summary>
    public ReportBuilderRoot DataSourceSortBy(string expression,
        Reporting.Data.SortDirection direction = Reporting.Data.SortDirection.Ascending)
    {
        if (_dataSourceDefinitions.Count == 0) throw new InvalidOperationException("Call .DataSource first.");
        var ds = _dataSourceDefinitions[^1];
        _dataSourceDefinitions[^1] = ds with
        {
            SortExpressions = new EquatableArray<Reporting.Data.SortDescriptor>(
                ds.SortExpressions.Concat([new Reporting.Data.SortDescriptor(expression, direction)])),
        };
        return this;
    }

    /// <summary>Declares a sub-detail band — fires once per child row of
    /// <paramref name="dataMember"/> (a relation name on the primary source, or a registered
    /// data source name). Mirrors DevExpress XtraReports <c>DetailReportBand</c> / FastReport
    /// sub-band: parent Detail still fires once per parent, then each declared sub-detail
    /// loops its own child source.</summary>
    /// <example>
    /// <code>
    /// .DataSource("Clientes", clientes)
    /// .DataSource("Pedidos", pedidos)
    /// .Relation("PedidosDoCliente", parent: "Clientes", parentField: "Id",
    ///                                child: "Pedidos",  childField: "ClienteId")
    /// .Detail(d => d.Text("{Fields.Nome}").At(0, 0).Size(80, 6))
    /// .SubDetail("PedidosDoCliente", sub => sub
    ///     .Header(h => h.Label("Pedidos:"))
    ///     .Detail(s => s.Height(5)
    ///         .Text("  - {Fields.produto}").At(10, 0).Size(80, 5))
    ///     .Footer(f => f.Text("Subtotal: {Sum(Fields.total)}")))
    /// </code>
    /// </example>
    public ReportBuilderRoot SubDetail(string dataMember, Action<SubDetailBuilder> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataMember);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new SubDetailBuilder(dataMember, name: dataMember);
        configure(builder);
        _subDetails.Add(builder);
        return this;
    }

    /// <summary>Same as <see cref="SubDetail(string, Action{SubDetailBuilder})"/> but with an
    /// explicit logical name (useful when multiple sub-bands share the same data member).</summary>
    public ReportBuilderRoot SubDetail(string name, string dataMember, Action<SubDetailBuilder> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(dataMember);
        ArgumentNullException.ThrowIfNull(configure);
        var builder = new SubDetailBuilder(dataMember, name);
        configure(builder);
        _subDetails.Add(builder);
        return this;
    }

    /// <summary>Declares a master-detail relation between two registered data sources. The
    /// paginator + designer use it to filter children automatically when a sub-band references
    /// the relation by name.</summary>
    public ReportBuilderRoot Relation(string name, string parent, string parentField, string child, string childField)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(parent);
        ArgumentException.ThrowIfNullOrWhiteSpace(parentField);
        ArgumentException.ThrowIfNullOrWhiteSpace(child);
        ArgumentException.ThrowIfNullOrWhiteSpace(childField);
        // Attach to the parent's DataSourceDefinition so it round-trips through .repx.
        for (int i = 0; i < _dataSourceDefinitions.Count; i++)
        {
            var ds = _dataSourceDefinitions[i];
            if (!string.Equals(ds.Name, parent, StringComparison.Ordinal)) continue;
            var relations = ds.Relations.Concat([
                new DataRelation(name, parent, parentField, child, childField)
            ]);
            _dataSourceDefinitions[i] = ds with { Relations = new EquatableArray<DataRelation>(relations) };
            return this;
        }
        throw new InvalidOperationException(
            $"Cannot create relation '{name}': data source '{parent}' has not been registered yet. " +
            "Call .DataSource(...) for both parent and child before declaring the relation.");
    }

    /// <summary>Defines the page-footer band — content repeated at the bottom of every page. Returns
    /// this builder for chaining.</summary>
    public ReportBuilderRoot PageFooter(Action<BandContent> configure)
        => Configure(ref _pageFooter, configure);

    /// <summary>Defines the report-footer band — content rendered once at the very end of the report,
    /// after the last detail row. Returns this builder for chaining.</summary>
    public ReportBuilderRoot ReportFooter(Action<BandContent> configure)
        => Configure(ref _reportFooter, configure);

    /// <summary>Adds a group with a string expression as the key.</summary>
    public ReportBuilderRoot Group(string name, string groupExpression, Action<GroupBuilder> configure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(groupExpression);
        ArgumentNullException.ThrowIfNull(configure);
        var group = new GroupBuilder(name, groupExpression);
        configure(group);
        _groups.Add(group);
        return this;
    }

    /// <summary>Adds a group whose key is derived from a typed lambda
    /// (<c>v =&gt; v.Cliente.Nome</c>). Converts the lambda to a <c>Fields.&lt;path&gt;</c> expression.</summary>
    public ReportBuilderRoot Group<T>(string name, Expression<Func<T, object>> selector, Action<GroupBuilder> configure)
        => Group(name, FieldPathBuilder.From(selector), configure);

    /// <summary>Finalizes the fluent description and materializes a <see cref="Report"/> — assembling the
    /// page setup, parameters, data sources, bands, groups, named styles, and variables into an immutable
    /// definition bound to the registered data sources, ready to paginate.</summary>
    public Report Build()
    {
        // The Detail at the report level may also have been described inside a group.
        var detailFromGroup = _groups
            .Select(g => g.BuildDetail())
            .FirstOrDefault(d => d is not null);
        // Materialize sub-details once so they can be embedded into either the report-level
        // Detail or the group-level Detail (rare, but the API allows both).
        var subDetails = _subDetails.Count == 0
            ? EquatableArray<SubDetailBand>.Empty
            : new EquatableArray<SubDetailBand>(_subDetails.Select(b => b.Build()));

        var sorts = new EquatableArray<Reporting.Data.SortDescriptor>(_detailSorts);
        var detail = _detail is null
            ? (detailFromGroup is null
                ? DetailBand.Empty with
                {
                    NoRowsMessage = _detailNoRows,
                    FilterExpression = _detailFilter,
                    SortExpressions = sorts,
                    PageBreak = _detailPageBreak,
                    DataSetName = _detailDataSet,
                }
                : detailFromGroup with
                {
                    SubDetails = subDetails,
                    NoRowsMessage = _detailNoRows,
                    FilterExpression = _detailFilter,
                    SortExpressions = sorts,
                    PageBreak = _detailPageBreak,
                    DataSetName = _detailDataSet,
                })
            : new DetailBand(
                _detail.BandHeight, _detail.BuildElements(),
                CanGrow: _detail.DetailCanGrow, CanShrink: _detail.DetailCanShrink,
                Visible: _detail.Band.IsVisible, PropertyExpressions: _detail.Band.Expressions, BackgroundColor: _detail.Band.Fill, ConditionalFormats: _detail.Band.Rules,
                SubDetails: subDetails,
                NoRowsMessage: _detailNoRows,
                FilterExpression: _detailFilter,
                SortExpressions: sorts,
                PageBreak: _detailPageBreak,
                DataSetName: _detailDataSet);

        Globalization.ReportMessages.Validate(_translations);
        var definition = new ReportDefinition(_name, _pageSetup.Build(), detail)
        {
            Parameters = _parameters.Build(),
            Watermarks = _watermarks,
            DataSources = new EquatableArray<DataSourceDefinition>(_dataSourceDefinitions),
            Groups = new EquatableArray<GroupBand>(_groups.Select(g => g.BuildGroupBand())),
            ReportHeader = _reportHeader is null ? null : GroupBuilder.BuildReportBand(_reportHeader, BandKind.ReportHeader),
            PageHeader = _pageHeader is null ? null : GroupBuilder.BuildReportBand(_pageHeader, BandKind.PageHeader),
            PageFooter = _pageFooter is null ? null : GroupBuilder.BuildReportBand(_pageFooter, BandKind.PageFooter),
            ReportFooter = _reportFooter is null ? null : GroupBuilder.BuildReportBand(_reportFooter, BandKind.ReportFooter),
            Messages = new EquatableDictionary<string, string>(_messages),
            TranslationLanguages = EquatableArray.From(_translationLanguages),
            Translations = EquatableArray.From(_translations),
            Metadata = new EquatableDictionary<string, string>(_metadata),
            NamedStyles = new EquatableDictionary<string, Style>(_namedStyles),
            Scripts = new EquatableArray<ReportScript>(_scripts),
            Variables = new EquatableArray<Reporting.Parameters.ReportVariable>(_variables),
        };
        if (_analysis is not null)
        {
            var projection = _analysis(definition);
            projection.Validate();
            definition = definition with { Analysis = projection };
        }
        else if (_groupColumn.HasValue)
        {
            throw new InvalidOperationException("Select an analysis projection before grouping worksheets.");
        }
        if (ParameterDependencies.Check(definition.Parameters) is { } error)
        {
            throw new InvalidOperationException(error);
        }
        foreach (var parameter in definition.Parameters)
        {
            if (parameter.AvailableValues is not { IsQuery: true } options) continue;
            var source = definition.DataSources.FirstOrDefault(d => d.Name == options.DataSet);
            if (source is null) continue;
            var fields = source.Fields.Select(f => f.Name).Concat(source.CalculatedFields.Select(f => f.Name));
            if (ParameterDependencies.CheckFields(options, fields) is { } fieldError)
            {
                throw new InvalidOperationException(fieldError);
            }
        }
        if (definition.Watermarks is not null || definition.PageSetup.Form?.Expressions is not null)
            _ = new Reporting.Expressions.WatermarkResolver(definition);
        return new Report(definition, _dataSources) { Functions = _functions, MapShapes = _mapShapes, DigitalLink = _digitalLink };
    }

    private ReportBuilderRoot Configure(ref BandContent? slot, Action<BandContent> configure, bool isReportDetail = false)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var content = new BandContent(isReportDetail);
        configure(content);
        slot = content;
        return this;
    }

    /// <summary>Uses an isolated catalog instead of the global map registry.</summary>
    public ReportBuilderRoot UseMapShapes(Reporting.Maps.MapShapeCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _mapShapes = catalog;
        return this;
    }
}
