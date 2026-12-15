using Android.Content;
using Reporting.Printing;
using Reporting.Printing.Android;

public static class AndroidConsumer
{
    public static IReportPrinter Create(Context context) => new AndroidPrintFrameworkPrinter(context);
}
