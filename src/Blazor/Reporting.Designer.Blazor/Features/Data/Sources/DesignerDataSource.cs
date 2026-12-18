using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using Reporting.Common;
using Reporting.Data;

namespace Reporting.Designer.Blazor.ViewModels;

public sealed partial class DesignerDataSource : Notifying
{
    public DesignerDataSource(string name, IEnumerable<DesignerField> fields)
    {
        _name = name;
        Fields = new ObservableCollection<DesignerField>(fields);
        Fields.CollectionChanged += (_, _) => RaiseChanged();
        foreach (var f in Fields) f.Changed += RaiseChanged;
        SqlParameters = new ObservableCollection<DesignerSqlParameter>();
        SqlParameters.CollectionChanged += (_, _) => RaiseChanged();
    }

    private string _name;
    public string Name { get => _name; set => Set(ref _name, value); }

    /// <summary>Live, mutable collection of fields. Renames / reorders / adds / removes all
    /// bubble through to the data tree and the expression-editor autocomplete.</summary>
    public ObservableCollection<DesignerField> Fields { get; }

    // ── Live database connection (set when Kind != InMemory) ───────────────────

    private DataConnectionKind _kind = DataConnectionKind.InMemory;
    /// <summary>Provider this data source talks to. Default <see cref="DataConnectionKind.InMemory"/>
    /// (no DB, host supplies data at runtime).</summary>
    public DataConnectionKind Kind { get => _kind; set => Set(ref _kind, value); }

    private string? _connectionString;
    /// <summary>Provider-specific connection string. <b>Persisted</b> in <c>.repx</c> by
    /// default — for production reports prefer secret references or environment overrides
    /// resolved at host start-up.</summary>
    public string? ConnectionString { get => _connectionString; set => Set(ref _connectionString, value); }

    private string? _sql;
    /// <summary>Query text. Should use parameter placeholders (no string concatenation).</summary>
    public string? Sql { get => _sql; set => Set(ref _sql, value); }

    private int? _commandTimeoutSeconds;
    /// <summary>Optional command timeout in seconds. <c>null</c> = provider default (~30s).</summary>
    public int? CommandTimeoutSeconds { get => _commandTimeoutSeconds; set => Set(ref _commandTimeoutSeconds, value); }

    private bool _isStoredProcedure;
    /// <summary>When true, <see cref="Sql"/> is treated as a stored-procedure name.</summary>
    public bool IsStoredProcedure { get => _isStoredProcedure; set => Set(ref _isStoredProcedure, value); }

    /// <summary>SQL placeholder ↔ report-parameter mapping. Empty when the query is static.</summary>
    public ObservableCollection<DesignerSqlParameter> SqlParameters { get; }

    // ── RDL Phase 1: CalculatedFields + Filter + Sort ──────────────────────────

    /// <summary>RDL <c>&lt;CalculatedField&gt;</c> rules — virtual fields whose values are
    /// computed per row from an expression. Each rule exposes <c>Fields.{Name}</c> at runtime.</summary>
    public ObservableCollection<DesignerCalculatedField> CalculatedFields { get; } = new();

    private string? _filterExpression;
    /// <summary>RDL <c>&lt;Filters&gt;</c> on the data source: boolean expression evaluated
    /// per row; non-matching rows are dropped before any region consumes them.</summary>
    public string? FilterExpression { get => _filterExpression; set => Set(ref _filterExpression, value); }

    /// <summary>RDL <c>&lt;SortExpressions&gt;</c> on the data source: ordered list of sort
    /// keys applied to all rows before any region sees them.</summary>
    public ObservableCollection<SortDescriptorRule> SortExpressions { get; } = new();

    public bool IsLiveDatabase => Kind != DataConnectionKind.InMemory;

    public void AddField(DesignerField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        field.Changed += RaiseChanged;
        Fields.Add(field);
    }

    public void RemoveField(DesignerField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        field.Changed -= RaiseChanged;
        Fields.Remove(field);
    }

    public void ReplaceFields(IEnumerable<DesignerField> fields)
    {
        foreach (var f in Fields) f.Changed -= RaiseChanged;
        Fields.Clear();
        foreach (var f in fields) AddField(f);
    }

    /// <summary>Maps a list of CLR-typed columns (as returned by
    /// <see cref="IDesignerDataConnect.DiscoverSchemaAsync"/>) into <see cref="DesignerField"/>s
    /// and replaces the current field list. Type inference: integer/decimal/double → Number,
    /// DateTime/DateOnly/TimeSpan → Date, bool → Bool, everything else → Text.</summary>
    public void ReplaceFromDiscovery(IEnumerable<DiscoveredField> discovered)
    {
        ArgumentNullException.ThrowIfNull(discovered);
        var mapped = new List<DesignerField>();
        foreach (var d in discovered)
        {
            mapped.Add(new DesignerField(d.Name, ClassifyClrType(d.ClrType)));
        }
        ReplaceFields(mapped);
    }

    // ClassifyClrType lives below (single source of truth shared by ReplaceFromDiscovery
    // and FromDefinition).

    /// <summary>Parses a JSON sample (object or array of objects) and infers a field list
    /// from the first record's keys. Handles strings, numbers, booleans, ISO/BR dates, and
    /// money-formatted strings. Returns true if at least one field was inferred.</summary>
    public static IReadOnlyList<DesignerField> InferFromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Array.Empty<DesignerField>();
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch { return Array.Empty<DesignerField>(); }

        using (doc)
        {
            var root = doc.RootElement;
            // Accept either a top-level array (take first item) or a single object.
            JsonElement record;
            if (root.ValueKind == JsonValueKind.Array)
            {
                if (root.GetArrayLength() == 0) return Array.Empty<DesignerField>();
                record = root[0];
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                record = root;
            }
            else
            {
                return Array.Empty<DesignerField>();
            }
            if (record.ValueKind != JsonValueKind.Object) return Array.Empty<DesignerField>();

            var fields = new List<DesignerField>();
            foreach (var prop in record.EnumerateObject())
            {
                var (type, sample) = InferFieldType(prop.Value);
                fields.Add(new DesignerField(prop.Name, type, sample));
            }
            return fields;
        }
    }

    private static (DesignerFieldType type, string? sample) InferFieldType(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.True:
            case JsonValueKind.False:
                return (DesignerFieldType.Bool, value.GetBoolean() ? "true" : "false");
            case JsonValueKind.Number:
                var raw = value.GetRawText();
                return (DesignerFieldType.Number, raw);
            case JsonValueKind.String:
                var s = value.GetString() ?? "";
                if (LooksLikeDate(s)) return (DesignerFieldType.Date, s);
                if (LooksLikeMoney(s)) return (DesignerFieldType.Money, s);
                return (DesignerFieldType.Text, s);
            case JsonValueKind.Null:
                return (DesignerFieldType.Text, null);
            default:
                // arrays / objects flatten to text representation
                return (DesignerFieldType.Text, value.GetRawText());
        }
    }

    private static bool LooksLikeDate(string s)
    {
        if (s.Length < 6) return false;
        // ISO 8601 yyyy-MM-dd / yyyy-MM-ddTHH:mm or dd/MM/yyyy
        if (s.Length >= 10 && s[4] == '-' && s[7] == '-') return true;
        if (s.Length >= 10 && (s[2] == '/' || s[2] == '-') && (s[5] == '/' || s[5] == '-')) return true;
        return false;
    }

    private static bool LooksLikeMoney(string s)
    {
        // R$ 1.234,56 or $ 1,234.56 or starts with currency symbol
        return s.StartsWith("R$", StringComparison.Ordinal)
            || s.StartsWith("$") || s.StartsWith("€") || s.StartsWith("£");
    }

    /// <summary>Converts the designer view-model into a core <see cref="DataSourceDefinition"/>
    /// ready to serialize to <c>.repx</c>/<c>.repjson</c>. Connection details live in the
    /// flat <c>Parameters</c> dictionary — no Core schema changes needed.</summary>
    public DataSourceDefinition ToDefinition()
    {
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        if (Kind != DataConnectionKind.InMemory)
        {
            parameters[RepxKeys.Kind] = Kind.ToString();
        }
        if (!string.IsNullOrEmpty(ConnectionString)) parameters[RepxKeys.Conn] = ConnectionString;
        if (!string.IsNullOrEmpty(Sql)) parameters[RepxKeys.Sql] = Sql;
        if (IsStoredProcedure) parameters[RepxKeys.StoredProc] = "true";
        if (CommandTimeoutSeconds is int t) parameters[RepxKeys.Timeout] = t.ToString(CultureInfo.InvariantCulture);
        foreach (var sp in SqlParameters)
        {
            if (string.IsNullOrWhiteSpace(sp.SqlName)) continue;
            // Encoded value: "<reportParameter>|<literal>". Either side can be empty.
            var encoded = $"{sp.ReportParameter ?? string.Empty}|{sp.Literal ?? string.Empty}";
            parameters[RepxKeys.SqlParamPrefix + sp.SqlName] = encoded;
        }

        var coreFields = Fields.Select(f => new DataField(f.Name,
            f.Original is { } original && ClassifyClrType(original.FieldType) == f.Type
                ? original.FieldType : MapFieldType(f.Type), f.Original?.DisplayName));
        var calcFields = CalculatedFields.Count == 0
            ? EquatableArray<CalculatedField>.Empty
            : new EquatableArray<CalculatedField>(
                CalculatedFields.Select(c => new CalculatedField(c.Name, c.Expression,
                    c.Original is { } original && ClassifyClrType(original.ResultType) == c.ResultType
                        ? original.ResultType : MapFieldType(c.ResultType))));
        var sorts = SortExpressions.Count == 0
            ? EquatableArray<Reporting.Data.SortDescriptor>.Empty
            : new EquatableArray<Reporting.Data.SortDescriptor>(
                SortExpressions.Select(s => s.ToDescriptor()));
        return new DataSourceDefinition(
            Name: Name,
            Fields: new EquatableArray<DataField>(coreFields),
            Parameters: new EquatableDictionary<string, string>(parameters),
            CalculatedFields: calcFields,
            FilterExpression: string.IsNullOrWhiteSpace(FilterExpression) ? null : FilterExpression,
            SortExpressions: sorts);
    }

    /// <summary>Round-trip from a <see cref="DataSourceDefinition"/> (just loaded from <c>.repx</c>)
    /// back into a designer view-model. Connection details are recovered from the
    /// <c>Parameters</c> dictionary using the <see cref="RepxKeys"/> conventions.</summary>
    public static DesignerDataSource FromDefinition(DataSourceDefinition def)
    {
        ArgumentNullException.ThrowIfNull(def);
        var fields = def.Fields.Select(f => new DesignerField(f.Name, ClassifyClrType(f.FieldType)) { Original = f });
        var ds = new DesignerDataSource(def.Name, fields);

        var pdict = def.Parameters;
        if (pdict.TryGetValue(RepxKeys.Kind, out var kindRaw)
            && Enum.TryParse<DataConnectionKind>(kindRaw, ignoreCase: true, out var kind))
        {
            ds.Kind = kind;
        }
        if (pdict.TryGetValue(RepxKeys.Conn, out var cs)) ds.ConnectionString = cs;
        if (pdict.TryGetValue(RepxKeys.Sql, out var sql)) ds.Sql = sql;
        if (pdict.TryGetValue(RepxKeys.StoredProc, out var sp)
            && bool.TryParse(sp, out var spBool))
        {
            ds.IsStoredProcedure = spBool;
        }

        if (pdict.TryGetValue(RepxKeys.Timeout, out var to)
            && int.TryParse(to, NumberStyles.Integer, CultureInfo.InvariantCulture, out var toInt))
        {
            ds.CommandTimeoutSeconds = toInt;
        }
        foreach (var kv in pdict)
        {
            if (!kv.Key.StartsWith(RepxKeys.SqlParamPrefix, StringComparison.Ordinal)) continue;
            var sqlName = kv.Key.Substring(RepxKeys.SqlParamPrefix.Length);
            var parts = (kv.Value ?? string.Empty).Split('|', 2);
            var reportParam = parts.Length > 0 && parts[0].Length > 0 ? parts[0] : null;
            var literal = parts.Length > 1 && parts[1].Length > 0 ? parts[1] : null;
            ds.SqlParameters.Add(new DesignerSqlParameter(sqlName, reportParam, literal));
        }
        // RDL Phase 1 round-trip: calculated fields + filter + sort.
        foreach (var cf in def.CalculatedFields)
        {
            ds.CalculatedFields.Add(new DesignerCalculatedField(cf.Name, cf.Expression, ClassifyClrType(cf.ResultType)) { Original = cf });
        }
        ds.FilterExpression = def.FilterExpression;
        foreach (var s in def.SortExpressions)
        {
            ds.SortExpressions.Add(SortDescriptorRule.From(s));
        }
        return ds;
    }

    private static Type? MapFieldType(DesignerFieldType t) => t switch
    {
        DesignerFieldType.Number => typeof(decimal),
        DesignerFieldType.Date => typeof(DateTime),
        DesignerFieldType.Bool => typeof(bool),
        DesignerFieldType.Money => typeof(decimal),
        _ => typeof(string),
    };

    private static DesignerFieldType ClassifyClrType(Type? clr)
    {
        if (clr is null) return DesignerFieldType.Text;
        clr = Nullable.GetUnderlyingType(clr) ?? clr;
        if (clr == typeof(bool)) return DesignerFieldType.Bool;
        if (clr == typeof(DateTime) || clr == typeof(DateTimeOffset) || clr == typeof(TimeSpan))
            return DesignerFieldType.Date;
        if (clr == typeof(decimal)) return DesignerFieldType.Money;  // best-effort heuristic
        if (clr == typeof(byte) || clr == typeof(sbyte) ||
            clr == typeof(short) || clr == typeof(ushort) ||
            clr == typeof(int) || clr == typeof(uint) ||
            clr == typeof(long) || clr == typeof(ulong) ||
            clr == typeof(float) || clr == typeof(double))
        {
            return DesignerFieldType.Number;
        }
        return DesignerFieldType.Text;
    }

    /// <summary>Sample dataset used by the in-designer preview — keeps the canvas honest
    /// when the host hasn't wired a real data source yet.</summary>
    public static DesignerDataSource SampleVendas { get; } = new("Sales",
    [
        new("Customer.Name",   DesignerFieldType.Text,   "Padaria Real"),
        new("Product",        DesignerFieldType.Text,   "Farinha 25kg"),
        new("Quantidade",     DesignerFieldType.Number, "12"),
        new("PrecoUnitario",  DesignerFieldType.Money,  "R$ 148,90"),
        new("Total",          DesignerFieldType.Money,  "R$ 1.786,80"),
        new("Data",           DesignerFieldType.Date,   "23/10/2025"),
    ]);
}
