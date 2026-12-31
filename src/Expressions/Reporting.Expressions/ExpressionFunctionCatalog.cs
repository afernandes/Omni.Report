namespace Reporting.Expressions;

/// <summary>Built-in suggestions shared by the expression editor, completion provider and examples.</summary>
public static class ExpressionFunctionCatalog
{
    // The standard NCalc library exposes its own list. These additional names have report-specific evaluation.
    private static readonly HashSet<string> KnownFunctions = new(
        NCalc.Helpers.BuiltInFunctionHelper.GetBuiltInFunctionNames().Concat(new[]
        {
            "asc", "Average", "Avg", "cbool", "cdate", "cdbl", "cdec",
            "choose", "chr", "cint", "Coalesce", "concat", "Count", "CountDistinct",
            "CountRows", "cstr", "dateadd", "datediff", "datepart", "day", "FilterBetween",
            "FilterEqual", "FilterIn", "First", "fix", "Format", "formatcurrency", "formatdatetime",
            "formatnumber", "formatpercent", "hour", "iif", "instr", "instrrev", "int",
            "isnothing", "IsNull", "Last", "lcase", "left", "len", "like",
            "Lookup", "LookupSet", "lower", "ltrim", "Max", "mid", "Min",
            "minute", "month", "monthname", "MultiLookup", "Now", "PageNumber", "Previous",
            "replace", "right", "RowNumber", "rtrim", "RunningTotal", "RunningValue", "second",
            "space", "StDev", "StDevP", "strcomp", "strconv", "strdup", "strreverse",
            "Tr", "ReportLanguage", "ReportCulture", "Sum", "switch", "Today", "TotalPages", "trim", "ucase", "upper",
            "val", "Var", "VarP", "weekday", "weekdayname", "year",
        }), StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether this name is supported by the standard report evaluator, excluding host-defined calls.</summary>
    public static bool IsBuiltIn(string name) => KnownFunctions.Contains(name);

    /// <summary>Supported suggestions and examples suitable for insertion into a formula.</summary>
    public static IReadOnlyList<ExpressionFunctionExample> BuiltIns { get; } = Array.AsReadOnly<ExpressionFunctionExample>(
    [
        new("Aggregates", "Sum", "Sum(Fields.X)", "Sum(Fields.Total)", "Sums the field values in the current scope."),
        new("Aggregates", "Avg", "Avg(Fields.X)", "Avg(Fields.Total)", "Arithmetic mean of the values."),
        new("Aggregates", "Count", "Count(Fields.X)", "Count(Fields.Total)", "Counts non-null values."),
        new("Aggregates", "Min", "Min(Fields.X)", "Min(Fields.Total)", "Smallest field value."),
        new("Aggregates", "Max", "Max(Fields.X)", "Max(Fields.Total)", "Largest field value."),
        new("Aggregates", "RunningTotal", "RunningTotal(Fields.X)", "RunningTotal(Fields.Total)", "Running sum across rows."),
        new("Aggregates", "RunningValue", "RunningValue(Fields.X, Sum)", "RunningValue(Fields.Total, Sum)", "Running aggregate (SSRS): expression, function (Sum/Count/Avg/Min/Max) and scope."),
        new("Math", "Round", "Round(value, digits)", "Round(2.345, 2)", "Rounds a value to the specified number of decimal places."),
        new("Math", "Floor", "Floor(value)", "Floor(1.5)", "Rounds down."),
        new("Math", "Ceiling", "Ceiling(value)", "Ceiling(1.5)", "Rounds up."),
        new("Math", "Abs", "Abs(value)", "Abs(-2)", "Absolute value."),
        new("Math", "Pow", "Pow(base, exp)", "Pow(2, 3)", "Raises the base to the specified power."),
        new("Math", "Sqrt", "Sqrt(value)", "Sqrt(9)", "Square root."),
        new("Math", "Mod", "value % divisor", "5 % 2", "Remainder after division."),
        new("String", "Upper", "Upper(text)", "Upper('Omni')", "Converts text to uppercase."),
        new("String", "Lower", "Lower(text)", "Lower('OMNI')", "Converts text to lowercase."),
        new("String", "Trim", "Trim(text)", "Trim(' Omni ')", "Removes leading and trailing spaces."),
        new("String", "Len", "Len(text)", "Len('Omni')", "Length of a string."),
        new("String", "Mid", "Mid(text, start, length)", "Mid('Omni', 1, 2)", "Extracts text starting at a one-based position."),
        new("String", "Replace", "Replace(text, old, new)", "Replace('ABC', 'B', 'X')", "Replaces matching text."),
        new("String", "Tr", "Tr(key, ...)", "Tr('order.summary', 'A100', 12.50)", "Translates a message with numbered arguments."),
        new("String", "ReportLanguage", "ReportLanguage()", "ReportLanguage()", "Returns the document language."),
        new("String", "ReportCulture", "ReportCulture()", "ReportCulture()", "Returns the document formatting culture."),
        new("String", "Concat", "Concat(a, b)", "Concat('A', 'B')", "Joins strings."),
        new("String", "Left", "Left(text, count)", "Left('Omni', 2)", "Returns the first characters."),
        new("String", "Right", "Right(text, count)", "Right('Omni', 2)", "Returns the last characters."),
        new("String", "InStr", "InStr(text, value)", "InStr('Omni', 'mn')", "Returns the one-based position of a substring."),
        new("Date / Time", "Now", "Now()", "Now()", "Current date and time."),
        new("Date / Time", "Today", "Today()", "Today()", "Current date without a time."),
        new("Date / Time", "Year", "Year(date)", "Year(Today())", "Extracts the year."),
        new("Date / Time", "Month", "Month(date)", "Month(Today())", "Extracts the month."),
        new("Date / Time", "Day", "Day(date)", "Day(Today())", "Extracts the day."),
        new("Date / Time", "Hour", "Hour(date)", "Hour(Now())", "Extracts the hour."),
        new("Date / Time", "DateAdd", "DateAdd(interval, count, date)", "DateAdd('d', 1, Today())", "Adds an interval to a date."),
        new("Date / Time", "DateDiff", "DateDiff('day', a, b)", "DateDiff('d', Today(), Today())", "Difference between two dates."),
        new("Logical", "IIF", "IIF(condition, ifTrue, ifFalse)", "IIF(1 > 0, 'yes', 'no')", "Conditional expression."),
        new("Logical", "If", "if(condition, a, b)", "if(true, 1, 2)", "Lowercase alias for IIF."),
        new("Logical", "IsNull", "IsNull(value)", "IsNull(1)", "Checks for a null value."),
        new("Logical", "Coalesce", "Coalesce(a, b, c)", "Coalesce(1, 2)", "Returns the first non-null value."),
        new("Logical", "In", "In(value, 'a', 'b', 'c')", "In(2, 1, 2)", "Checks whether a value belongs to the set."),
        new("Conversion", "CStr", "CStr(value)", "CStr(42)", "Converts a value to text."),
        new("Conversion", "CDec", "CDec(value)", "CDec('2.5')", "Converts a value to a decimal."),
        new("Conversion", "CInt", "CInt(value)", "CInt(2.5)", "Converts a value to an integer."),
        new("Conversion", "CDate", "CDate(value)", "CDate('2026-01-01')", "Converts a value to DateTime."),
        new("Conversion", "Format", "Format(value, 'C')", "Format(12.5, 'N2')", "Applies a format string (e.g. C, N, P or a date pattern)."),
    ]);
}
