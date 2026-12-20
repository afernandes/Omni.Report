using Reporting.Expressions;
using Reporting.Parameters;

namespace Reporting.Designer.Blazor.ViewModels;

/// <summary>One editable reference, or a manual review location for opaque text.</summary>
internal sealed record ParameterUsage(string Location, Func<string, IDesignerCommand>? Rename)
{
    internal static List<ParameterUsage> Find(string name, IEnumerable<DesignerParameter> parameters,
        IEnumerable<DesignerDataSource> sources, DocumentTab? document, Func<string, string> translate)
    {
        var uses = new List<ParameterUsage>();

        void Add(string location, Func<string?> read, Action<string> write, bool direct = false, bool template = false)
        {
            var text = read();
            if (string.IsNullOrEmpty(text) || !text.Contains(name, StringComparison.Ordinal)) return;

            string Replace(string target)
            {
                if (direct) return text == name ? target : text;
                if (!template) return ParameterReferences.Rename(text, name, target);
                var result = new System.Text.StringBuilder();
                int offset = 0;
                TemplateRenderer.VisitExpressions(text, (start, length) =>
                {
                    result.Append(text, offset, start - offset);
                    result.Append(ParameterReferences.Rename(text.Substring(start, length), name, target));
                    offset = start + length;
                });
                return result.Append(text, offset, text.Length - offset).ToString();
            }

            try
            {
                if (Replace(name + "_") != text)
                {
                    uses.Add(new(location, target => new ChangePropertyCommand<string>(location,
                        () => read()!, write, Replace(target))));
                }
            }
            catch (TemplateSyntaxException)
            {
                uses.Add(new(location, null));
            }
        }

        void Element(ElementViewModel item, string path, int position)
        {
            path += " / " + (string.IsNullOrWhiteSpace(item.Name) ? $"{translate(item.Kind.ToString())} #{position}" : item.Name);
            Add(path, () => item.Expression, v => item.Expression = v, template: item.Expression.Contains('{'));
            Add(path, () => item.Text, v => item.Text = v, template: true);
            Add(path, () => item.ImageExpression, v => item.ImageExpression = v);
            foreach (var key in item.PropertyExpressions.Keys)
                Add($"{path} / {key}", () => item.GetPropertyExpression(key), v => item.SetPropertyExpression(key, v));
            foreach (var rule in item.ConditionalFormats)
                Add(path, () => rule.Condition, v => rule.Condition = v);
            foreach (var link in item.DrillthroughParameters)
                Add($"{path} / {link.Name}", () => link.Value, v => link.Value = v);
            foreach (var series in item.ChartSeries)
            {
                var key = $"{path} / {series.Name}";
                Add(key, () => series.ValueExpression, v => series.ValueExpression = v);
                Add(key, () => series.CategoryExpression, v => series.CategoryExpression = v);
                Add(key, () => series.SizeExpression, v => series.SizeExpression = v);
                Add(key, () => series.HighExpression, v => series.HighExpression = v);
                Add(key, () => series.LowExpression, v => series.LowExpression = v);
            }
            switch (item.Kind)
            {
                case DesignerElementKind.Tablix:
                    Add(path, () => item.TablixCellExpr, v => item.TablixCellExpr = v);
                    Add(path, () => item.TablixCorner, v => item.TablixCorner = v, template: true);
                    break;
                case DesignerElementKind.Subreport:
                    Add(path, () => item.SubreportDataExpression, v => item.SubreportDataExpression = v);
                    Add(path, () => item.SubreportParametersText, v => item.SubreportParametersText = v);
                    break;
                case DesignerElementKind.DataBar:
                    Add(path, () => item.DataBarValue, v => item.DataBarValue = v);
                    Add(path, () => item.DataBarMin, v => item.DataBarMin = v);
                    Add(path, () => item.DataBarMax, v => item.DataBarMax = v);
                    break;
                case DesignerElementKind.Gauge:
                    Add(path, () => item.GaugeValue, v => item.GaugeValue = v);
                    Add(path, () => item.GaugeMin, v => item.GaugeMin = v);
                    Add(path, () => item.GaugeMax, v => item.GaugeMax = v);
                    break;
                case DesignerElementKind.Sparkline:
                    Add(path, () => item.SparkValue, v => item.SparkValue = v);
                    Add(path, () => item.SparkCategory, v => item.SparkCategory = v);
                    break;
                case DesignerElementKind.Map:
                    Add(path, () => item.MapLatitude, v => item.MapLatitude = v);
                    Add(path, () => item.MapLongitude, v => item.MapLongitude = v);
                    break;
                case DesignerElementKind.Indicator:
                    Add(path, () => item.IndicatorValue, v => item.IndicatorValue = v);
                    break;
            }
            int childIndex = 0;
            foreach (var child in item.Children) Element(child, path, ++childIndex);
        }

        foreach (var p in parameters.Where(p => p.Name != name))
        {
            Add(p.Name, () => p.AvailableValuesDependsOn, v => p.AvailableValuesDependsOn = v, direct: true);
            Add(p.Name, () => p.DefaultValueExpression, v => p.DefaultValueExpression = v);
        }
        foreach (var source in sources)
        {
            if (source.Sql?.Contains(name, StringComparison.OrdinalIgnoreCase) == true)
                uses.Add(new($"{source.Name} / SQL", null));
            if (source.Binding is { } resource)
            {
                foreach (var key in resource.Arguments.Keys)
                {
                    Add($"{source.Name} / {key}", () => source.Binding!.Arguments[key], value =>
                    {
                        var arguments = new Dictionary<string, string>(source.Binding!.Arguments) { [key] = value };
                        source.Binding = source.Binding with { Arguments = new(arguments) };
                    }, direct: true);
                }
            }
            foreach (var binding in source.SqlParameters)
                Add($"{source.Name} / {binding.SqlName}", () => binding.ReportParameter, v => binding.ReportParameter = v, direct: true);
            Add(source.Name, () => source.FilterExpression, v => source.FilterExpression = v);
            foreach (var sort in source.SortExpressions)
                Add(source.Name, () => sort.Expression, v => sort.Expression = v);
            foreach (var field in source.CalculatedFields)
                Add($"{source.Name} / {field.Name}", () => field.Expression, v => field.Expression = v);
        }
        if (document is null) return uses;
        foreach (var script in document.Report.Scripts)
        {
            if (script.Source.Contains(name, StringComparison.OrdinalIgnoreCase))
                uses.Add(new($"{script.Name} / {script.LanguageId}", null));
        }
        foreach (var variable in document.Variables)
            Add(variable.Name, () => variable.Expression, v => variable.Expression = v);
        foreach (var band in document.Report.Bands)
        {
            var bandLabel = translate(band.DisplayLabel);
            Add(bandLabel, () => band.GroupExpression, v => band.GroupExpression = v);
            Add(bandLabel, () => band.FilterExpression, v => band.FilterExpression = v);
            for (int i = 0; i < band.ConditionalFormats.Count; i++)
            {
                int indexOfRule = i;
                Add(bandLabel, () => band.ConditionalFormats[indexOfRule].Condition, v => band.SetRuleCondition(indexOfRule, v));
            }
            foreach (var key in band.PropertyExpressions.Keys)
                Add($"{bandLabel} / {key}", () => band.PropertyExpressions[key], v => band.SetExpression(key, v));
            foreach (var variable in band.Variables)
                Add($"{bandLabel} / {variable.Name}", () => variable.Expression, v => variable.Expression = v);
            foreach (var sort in band.SortExpressions)
                Add(bandLabel, () => sort.Expression, v => sort.Expression = v);
            int index = 0;
            foreach (var item in band.Elements) Element(item, bandLabel, ++index);
        }
        return uses;
    }
}
