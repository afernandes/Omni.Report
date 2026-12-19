using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Reporting.Data;
using Reporting.DataSources;
using Reporting.Designer.Blazor.ViewModels;

namespace Reporting.Designer.Blazor.Components;

public partial class SourceWizard : IDisposable
{
    [Inject] private IServiceProvider Services { get; set; } = default!;
    [Parameter, EditorRequired] public DesignerDataSource Source { get; set; } = default!;
    [Parameter] public DesignerState? Document { get; set; }
    [Parameter] public EventCallback Closed { get; set; }
    [Parameter] public EventCallback Deleted { get; set; }
    [Parameter] public bool IsNew { get; set; }
    [Parameter] public IReadOnlyList<DesignerDataSource> AllDataSources { get; set; } = [];
    [Parameter] public IReadOnlyList<DesignerParameter> Parameters { get; set; } = [];
    [Parameter] public IEnumerable<DesignerRelation>? Relations { get; set; }
    [Parameter] public EventCallback<DesignerDataSource> Applied { get; set; }
    [Parameter] public EventCallback Advanced { get; set; }

    private SourceCatalog _catalog = default!;
    private CatalogSource[] _entries = [];
    private CatalogSource? _entry;
    private readonly Dictionary<string, string> _arguments = [];
    private readonly List<SourceColumn> _columns = [];
    private string _name = "";
    private string _search = "";
    private string _culture = "";
    private bool _localSample;
    private DelimitedTextOptions? _csv;
    private readonly Dictionary<string, string> _testArguments = [];
    private bool IsHttp => _entry?.UsesHttpGet == true;
    private bool _manualXml;
    private string[] _namespaces = [];
    private bool IsXml => _manualXml || _entry?.SampleFormat == SourceSampleFormat.Xml;
    private bool CanSampleXml => _catalog.XmlReader is not null && _catalog.AllowManualSources;
    private bool IsCsv => _csv is not null;
    private bool AllowsLocalSample => _catalog.AllowManualSources && _entry?.SampleFormat switch
    {
        SourceSampleFormat.Json => true,
        SourceSampleFormat.Xml => CanSampleXml,
        SourceSampleFormat.Delimited => CanSample,
        _ => false
    };
    private bool CanSample => _catalog.DelimitedReader is not null && _catalog.AllowManualSources;
    private IEnumerable<CatalogSource> Matches => _entries.Where(entry =>
        entry.Title.Contains(_search.Trim(), StringComparison.OrdinalIgnoreCase)
        || entry.Provider.Contains(_search.Trim(), StringComparison.OrdinalIgnoreCase));
    private string _collection = "";
    private string _text = "";
    private string? _error;
    private string? _reviewed;
    private IReadOnlySet<string>? _references;
    private IBrowserFile? _file;
    private bool _manual;
    private bool _ready;
    private SourceSnapshot? _snapshot;
    private CancellationTokenSource? _pending;
    private static readonly Type[] Types = [typeof(string), typeof(long), typeof(decimal), typeof(DateTime), typeof(bool)];
    private IEnumerable<SourceColumn> Selected => _columns.Where(column => column.Selected);
    private bool Duplicate => AllDataSources.Any(item => item != Source && item.Name.Equals(_name.Trim(), StringComparison.OrdinalIgnoreCase));
    private bool Valid => !Duplicate && !string.IsNullOrWhiteSpace(_name) && Selected.Any()
        && Selected.All(column => !string.IsNullOrWhiteSpace(column.Name))
        && Selected.Select(column => column.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == Selected.Count()
        && (_entry is null || _entry.Arguments.All(argument => Parameters.Any(parameter =>
            parameter.Name == _arguments.GetValueOrDefault(argument.Name) && (!IsHttp || !parameter.AllowMultiple))));
    private SourceBinding? Binding => _entry is null ? null : _entry.Bind(_collection) with { Arguments = new(_arguments), Culture = _culture, DelimitedText = _csv };

    protected override void OnInitialized()
    {
        _catalog = Services.GetService(typeof(SourceCatalog)) as SourceCatalog ?? new([]);
        _entries = _catalog.Available.ToArray();
        _name = Source.Name;
        if (!IsNew && Document is not null)
        {
            _references = Reporting.Layout.Analysis.FieldReferenceReview.Collect(Document.BuildDefinition());
        }
        if (Source.Binding is not { } binding) return;
        if (binding.Version != 1)
        {
            _error = T("Resource unavailable. The saved definition is preserved.");
            return;
        }
        _entry = _entries.FirstOrDefault(item => item.Provider == binding.Provider && item.Id == binding.Resource);
        _collection = binding.Collection;
        _culture = binding.Culture;
        _csv = binding.DelimitedText ?? _entry?.DelimitedText;
        foreach (var pair in binding.Arguments) _arguments[pair.Key] = pair.Value;
        if (_entry is null)
        {
            _error = T("Resource unavailable. The saved definition is preserved.");
        }
        else
        {
            foreach (var field in Source.ToDefinition().Fields)
                _columns.Add(new(binding.Paths.GetValueOrDefault(field.Name, field.Name), field.Name, field.FieldType ?? typeof(string), true) { Title = field.DisplayName });
            if (IsXml) _namespaces = XmlSourcePath.Namespaces(_columns.Select(column => column.Path).Append(_collection));
            _ready = true;
        }
    }

    private ElementReference _nameInput;
    private ElementReference _searchInput;
    private ElementReference _changeButton;
    private bool _focusSelection;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_focusSelection) return;
        _focusSelection = false;
        var target = _entry is not null || _manual ? _changeButton : _entries.Length > 3 ? _searchInput : _nameInput;
        try
        {
            await target.FocusAsync();
        }
        catch (Microsoft.JSInterop.JSDisconnectedException)
        {
            // The circuit was closed during a source change.
        }
    }

    private void Select(CatalogSource? entry, bool csv = false, bool xml = false)
    {
        Reset();
        _focusSelection = true;
        _manual = entry is null;
        _manualXml = xml;
        _csv = csv ? new() : entry?.DelimitedText;
        _culture = entry?.Culture ?? "";
        _localSample = false;
        _entry = entry;
        _arguments.Clear();
        _testArguments.Clear();
        _collection = _entry?.DefaultCollection ?? "";
        _text = "";
        _file = null;
        if (entry is null) return;
        foreach (var argument in entry.Arguments)
            _arguments[argument.Name] = Parameters.FirstOrDefault(p => p.Name == argument.Name)?.Name ?? "";
    }

    private string ProviderLabel(CatalogSource entry) => entry.UsesHttpGet ? $"HTTP · {entry.SampleFormat.ToString().ToUpperInvariant()}" : entry.Provider switch
    {
        "application" => T("Application"),
        _ => entry.Provider.ToUpperInvariant()
    };

    private void MapArgument(string name, ChangeEventArgs args)
    {
        if (!_localSample && string.IsNullOrEmpty(_testArguments.GetValueOrDefault(name))) Reset();
        _arguments[name] = args.Value?.ToString() ?? "";
    }

    private void Reset()
    {
        CancelPending();
        _snapshot = null;
        _namespaces = [];
        _error = _reviewed = null;
        _columns.Clear();
        _ready = false;
    }

    private int _fileInput;

    private void SetText(ChangeEventArgs args)
    {
        Reset();
        if (_file is not null) _fileInput++;
        _collection = _entry?.DefaultCollection ?? "";
        _file = null;
        _text = args.Value?.ToString() ?? "";
    }

    private void SetFile(InputFileChangeEventArgs args)
    {
        Reset();
        _collection = _entry?.DefaultCollection ?? "";
        _text = "";
        _file = args.File;
    }

    private async Task Load(bool sample = false)
    {
        CancelPending();
        _error = null;
        using var pending = new CancellationTokenSource(_catalog.Timeout);
        _pending = pending;
        var token = pending.Token;
        try
        {
            SourceSnapshot snapshot;
            if (IsXml && (_manual || _localSample))
            {
                snapshot = await LoadXmlAsync(token);
            }
            else if (_csv is not null && (_manual || _localSample))
            {
                snapshot = await LoadCsvAsync(_csv, token);
            }
            else if (_manual || _localSample)
            {
                JsonTable table;
                if (_file is not null)
                {
                    await using var stream = _file.OpenReadStream(_catalog.SampleBytes, token);
                    table = await JsonTable.ReadAsync(stream, _collection, _catalog.SampleBytes, _catalog.SampleRows, token);
                }
                else
                {
                    table = JsonTable.Sample(_text, _collection, _catalog.SampleRows, _catalog.SampleBytes);
                }
                var rows = new List<IReportRecord>();
                await foreach (var row in table.ReadAsync(token)) rows.Add(row);
                snapshot = new(table.Schema.Fields, rows, table.Collections);
            }
            else
            {
                var values = Parameters.ToDictionary(parameter => parameter.Name,
                    parameter => parameter.ToReportParameter().DefaultValue, StringComparer.OrdinalIgnoreCase);
                snapshot = await _catalog.DiscoverAsync(Binding!, values, sample, token, _testArguments);
            }
            token.ThrowIfCancellationRequested();
            if (_pending != pending) return;
            _snapshot = snapshot;
            if (IsXml)
            {
                _namespaces = XmlSourcePath.Namespaces(snapshot.Collections.Concat(snapshot.Fields.Select(field => field.Name)));
                if (_collection.Length > 0 && snapshot.Fields.Count == 0)
                    _error = T("No XML records found. Select another element.");
            }
            if (IsXml ? _collection.Length == 0 : !snapshot.Collections.Contains(_collection)) _collection = snapshot.Collections.FirstOrDefault() ?? "";
            var previous = _columns.ToArray();
            _columns.Clear();
            foreach (var field in snapshot.Fields)
            {
                var existing = previous.FirstOrDefault(column => column.Path == field.Name);
                _columns.Add(new(field.Name, existing?.Name ?? FieldName(field.Name),
                    sample && existing is not null ? existing.Type : field.Type, existing?.Selected ?? true)
                { Title = existing?.Title });
            }
            _ready = true;
            _reviewed = null;
        }
        catch (HttpSourceException error)
        {
            if (_pending == pending) _error = T(error.Message);
        }
        catch (InvalidOperationException) when (IsHttp && !_localSample)
        {
            if (_pending == pending) _error = T("Check permissions, parameter mappings and test values.");
        }
        catch (XmlSampleLimitException)
        {
            if (_pending == pending) _error = T("XML exceeds {0} bytes. Use a smaller sample.", _catalog.SampleBytes);
        }
        catch (DelimitedTextException error)
        {
            if (_pending == pending) _error = T("Line {0}. {1}", error.Line, T(error.Reason));
        }
        catch (OperationCanceledException)
        {
            if (_pending == pending) _error = T("The data request timed out.");
        }
        catch (Exception error)
        {
            if (_pending == pending)
            {
                _error = IsXml && (_manual || _localSample || error is InvalidDataException or System.Xml.XmlException)
                    ? T("Check the XML format and size. DTDs are not allowed.")
                    : IsCsv && (_manual || _localSample) ? T("Check the CSV settings and file size.")
                    : _manual || _localSample ? T("Check the JSON format, collection and file size.")
                    : T("Unable to read the resource. Check permissions and parameters.");
            }
        }
        finally
        {
            if (_pending == pending) _pending = null;
        }
    }

    private string FieldName(string path)
    {
        if (IsXml) path = DisplayPath(path).Replace("@", "").TrimStart('#');
        else if (!IsCsv) return path.Replace('.', '_');
        var name = System.Text.RegularExpressions.Regex.Replace(path, @"[^\p{L}\p{Nd}_]+", "_");
        return char.IsDigit(name[0]) ? "_" + name : name;
    }

    private string DisplayPath(string path) => IsXml ? XmlSourcePath.Display(path, _namespaces) : path;

    private async Task<SourceSnapshot> LoadXmlAsync(CancellationToken token)
    {
        var reader = _catalog.XmlReader ?? throw new InvalidOperationException("XML reader is unavailable.");
        if ((_file?.Size ?? System.Text.Encoding.UTF8.GetByteCount(_text)) > _catalog.SampleBytes)
            throw new XmlSampleLimitException(_catalog.SampleBytes);
        await using var input = _file?.OpenReadStream(_catalog.SampleBytes, token)
            ?? new MemoryStream(System.Text.Encoding.UTF8.GetBytes(_text));
        return await reader.SampleAsync(input, _collection, _catalog.SampleRows, _catalog.SampleBytes, token);
    }

    private async Task<SourceSnapshot> LoadCsvAsync(DelimitedTextOptions options, CancellationToken token)
    {
        var reader = _catalog.DelimitedReader ?? throw new InvalidOperationException("CSV reader is unavailable.");
        if (_file is not null)
        {
            await using var stream = _file.OpenReadStream(_catalog.SampleBytes, token);
            return await reader.SampleAsync(stream, options, _culture, _catalog.SampleRows, _catalog.SampleBytes, token);
        }
        if (System.Text.Encoding.UTF8.GetByteCount(_text) > _catalog.SampleBytes)
            throw new DelimitedTextException(1, "Sample byte limit exceeded.");
        using var sample = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(_text));
        return await reader.SampleAsync(sample, options with { EncodingName = "utf-8" }, _culture,
            _catalog.SampleRows, _catalog.SampleBytes, token);
    }

    private void ToggleSample()
    {
        Reset();
        _localSample = !_localSample;
        _testArguments.Clear();
        _collection = _entry?.DefaultCollection ?? "";
        _text = "";
        _file = null;
    }

    private object? Project(IReportRecord row, SourceColumn column)
        => SourceCatalog.ConvertValue(row[column.Path], column.Type, column.Name, _culture);

    private string Display(IReportRecord row, SourceColumn column)
    {
        try
        {
            var text = Project(row, column)?.ToString() ?? "—";
            return text.Length > 120 ? text[..120] + "…" : text;
        }
        catch (InvalidOperationException)
        {
            return T("Invalid value");
        }
    }

    private bool Compatible()
    {
        if (_snapshot is null) return true;
        try
        {
            foreach (var column in Selected)
            {
                foreach (var row in _snapshot.Rows) Project(row, column);
            }
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private string Changes()
    {
        if (IsNew) return "";
        var old = Source.ToDefinition().Fields;
        var changes = new List<string>();
        foreach (var field in old)
        {
            var current = Selected.FirstOrDefault(column => column.Name.Trim() == field.Name);
            if (current is null) changes.Add("− " + field.Name);
            else if (current.Type != field.FieldType) changes.Add($"{field.Name} ({field.FieldType?.Name} → {current.Type.Name})");
        }
        changes.AddRange(Selected.Where(column => !old.Any(field => field.Name == column.Name.Trim())).Select(column => "+ " + column.Name));
        return string.Join(", ", changes);
    }

    private string AffectedFields()
        => string.Join(", ", Source.ToDefinition().Fields
            .Where(field => _references?.Contains(field.Name) == true
                && !Selected.Any(column => column.Name.Trim() == field.Name && column.Type == field.FieldType))
            .Select(field => field.Name));

    private IEnumerable<string> BrokenLinks()
    {
        foreach (var link in Relations ?? [])
        {
            if ((link.ParentSource == Source.Name && !Selected.Any(column => column.Name.Trim() == link.ParentField))
                || (link.ChildSource == Source.Name && !Selected.Any(column => column.Name.Trim() == link.ChildField)))
            {
                yield return link.Name;
            }
        }
    }

    private bool CanApply => _ready && _error is null && Valid && Compatible() && !BrokenLinks().Any() && _pending is null
        && (Changes() is not { Length: > 0 } changes || changes == _reviewed);

    private async Task Apply()
    {
        if (!CanApply) return;
        var binding = Binding;
        if (binding is not null)
        {
            if (!_entry!.Authorize(SourceOperation.Configure))
            {
                _error = T("Resource unavailable. The saved definition is preserved.");
                return;
            }
            binding = binding with { Paths = new(Selected.ToDictionary(column => column.Name.Trim(), column => column.Path)) };
        }
        var definition = Source.ToDefinition() with
        {
            Name = _name.Trim(),
            Parameters = default,
            Binding = binding,
            Fields = new(Selected.Select(column => new DataField(column.Name.Trim(), column.Type, string.IsNullOrWhiteSpace(column.Title) ? null : column.Title.Trim())))
        };
        await Applied.InvokeAsync(DesignerDataSource.FromDefinition(definition));
    }

    public void Dispose() => CancelPending();

    private void Stop()
    {
        CancelPending();
        _error = T("Data request stopped. You can retry.");
    }

    private void CancelPending()
    {
        var previous = _pending;
        _pending = null;
        previous?.Cancel();
    }
}
