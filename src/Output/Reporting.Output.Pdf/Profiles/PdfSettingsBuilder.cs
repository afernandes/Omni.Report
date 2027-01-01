namespace Reporting.Output.Pdf;

/// <summary>Fluent metadata and rendering settings shared by registration and individual files.</summary>
public abstract class PdfSettingsBuilder<TBuilder> where TBuilder : PdfSettingsBuilder<TBuilder>
{
    private protected PdfSettingsBuilder() { }

    private protected abstract TBuilder Change(Func<PdfExportOptions, PdfExportOptions> update);

    public TBuilder Metadata(string? title = null, string? author = null, string? creator = null,
        string? subject = null, string? keywords = null) =>
        Change(current => current with
        {
            Title = title ?? current.Title,
            Author = author ?? current.Author,
            Creator = creator ?? current.Creator,
            Subject = subject ?? current.Subject,
            Keywords = keywords ?? current.Keywords
        });

    /// <summary>Allow the configured form to be drawn.</summary>
    public TBuilder IncludePageForm(bool enabled = true) =>
        Change(current => current with { IncludePageForm = enabled });

    public TBuilder Title(string? title) => Change(current => current with { Title = title });

    public TBuilder Author(string? author) => Change(current => current with { Author = author });

    public TBuilder Subject(string? subject) => Change(current => current with { Subject = subject });

    public TBuilder Creator(string? creator) => Change(current => current with { Creator = creator });

    public TBuilder Producer(string producer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(producer);
        return Change(current => current with { Producer = producer });
    }

    public TBuilder Keywords(params string[] keywords)
    {
        var value = string.Join(", ", keywords);
        return Change(current => current with { Keywords = value });
    }

    public TBuilder CreationDate(DateTimeOffset? date) =>
        Change(current => current with { CreationDate = date?.UtcDateTime });

    public TBuilder SubsetFonts(bool enabled = true) =>
        Change(current => current with { SubsetFonts = enabled });

    public TBuilder CompressImages(bool enabled = true) =>
        Change(current => current with { CompressImages = enabled });

    public TBuilder MaxImageDpi(int? dpi) => Change(current => current with { MaxImageDpi = dpi });

    public TBuilder ImageQuality(int quality, int? maxImageDpi = null) =>
        Change(current => current with
        {
            CompressImages = true,
            ImageQuality = quality,
            MaxImageDpi = maxImageDpi ?? current.MaxImageDpi
        });
}
