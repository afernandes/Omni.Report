using Microsoft.AspNetCore.Components;
using Reporting.Authoring;
using Reporting.DataSources;
using Reporting.Designer.Blazor.ViewModels;
using Reporting.Layout;
using ParameterValue = Reporting.Parameters.ParameterValue;
using System.Security.Authentication;

namespace Reporting.Designer.Blazor.Features.Creation;

public partial class NewReportWizard
{
    [Parameter] public WizardPreviewPolicy Policy { get; set; } = new();
    [Parameter]
    public Func<DesignerParameter, IReadOnlyDictionary<string, string?>, CancellationToken,
        Task<IReadOnlyList<ParameterValue>>>? ResolveOptions
    { get; set; }

    private PreviewDataSession? _session;
    private CancellationTokenSource? _prompt;
    private IReadOnlyDictionary<string, string?>? _values;
    private string? _parameterIssue;
    private bool _full;
    private bool HasParameters => _draft!.Parameters.Any(parameter => !parameter.Hidden);
    private bool CanFinish => !_invalidExpression && (Policy.AllowCreateWithoutData || (_preview is not null && !EmptySource));
    private bool _invalidExpression;
    private string? _filterIssue;
    private string MainSource => _draft!.Detail.DataSetName ?? _data.Source!.Name;
    private bool EmptySource => _session?.Counts.TryGetValue(MainSource, out var count) == true && count == 0;

    private string[] RequiredSources()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { MainSource, _data.Source!.Name };
        if (_template == ReportTemplate.MasterDetail || LinkedInvoice)
        {
            foreach (var relation in _data.Source.Relations.Where(link => link.Name == _data.Relation))
                names.Add(relation.ChildSource);
        }
        return names.ToArray();
    }

    private void ClosePrompt()
    {
        var prompt = _prompt;
        _prompt = null;
        prompt?.Cancel();
        prompt?.Dispose();
    }

    private void ResetPreview()
    {
        ClosePrompt();
        Stop();
        _values = null;
        _session = null;
        _invalidExpression = false;
        _preview?.Dispose();
        _preview = null;
    }

    private void Stop()
    {
        var pending = _request;
        _request = null;
        pending?.Cancel();
    }

    private async Task ConfirmAsync((IReadOnlyDictionary<string, string?> Values, bool Remember) result)
    {
        if (_prompt is null) return;
        ClosePrompt();
        _values = result.Values;
        await RunAsync(_full);
    }

    private async Task RunAsync(bool full, bool editParameters = false)
    {
        if (Busy || _draft is null || (full && !Policy.AllowFullRun)) return;
        _full = full;
        if (HasParameters && (_values is null || editParameters))
        {
            _prompt = new();
            return;
        }

        _preview?.Dispose();
        _preview = null;
        _session = null;
        _error = null;
        using var request = new CancellationTokenSource();
        _request = request;
        try
        {
            var session = new PreviewDataSession(full ? null : Policy.SampleRows);
            var input = new WizardPreviewRequest(_draft, session, _values ?? new Dictionary<string, string?>(), RequiredSources());
            await Task.Yield();
            request.Token.ThrowIfCancellationRequested();
            var document = await Prepare(input, request.Token);
            if (request != _request)
            {
                document.Dispose();
                return;
            }
            _session = session;
            _invalidExpression = false;
            _preview = document;
        }
        catch (Exception error)
        {
            if (request != _request) return;
            (_error, var invalid) = Failure(error);
            _invalidExpression |= invalid;
        }
        finally
        {
            if (_request == request) _request = null;
        }
    }

    private static (string Message, bool Invalid) Failure(Exception exception)
    {
        for (Exception? error = exception; error is not null; error = error.InnerException)
        {
            switch (error)
            {
                case PaginationLimitExceededException:
                    return ("Preview limit reached. Reduce the selection or use a sample.", false);
                case PreviewSourceUnavailableException:
                    return ("Source unavailable. Check the connection or register the source.", false);
                case UnauthorizedAccessException or AuthenticationException:
                    return ("Credentials unavailable or access denied.", false);
                case Reporting.Expressions.ExpressionParseException or Reporting.Expressions.ExpressionEvaluationException or Reporting.Expressions.LayoutExpressionValidationException:
                    return ("Check the fields and expressions in the layout.", true);
            }
        }
        return ("Preview failed", false);
    }
}
