using Reporting.Layout.Internal;

namespace Reporting.Layout;

/// <summary>Stores self-contained REPDOC v4 physical pages. Caller-provided streams remain open.</summary>
public static class RenderedReportFile
{
    /// <summary>Default package size limit of 32 MiB.</summary>
    public const int DefaultMaxBytes = 32 * 1024 * 1024;

    /// <summary>Writes a complete version 4 package with the default budgets.</summary>
    public static void Save(RenderedReport report, Stream destination) => SavePackage(report, destination);

    /// <summary>Writes a complete version 4 package with the default budgets.</summary>
    public static void Save(RenderedReport report, string path) => SavePackage(report, path);

    /// <summary>Writes pages in order. Discard the stream contents on failure.</summary>
    public static void SavePackage(RenderedReport report, Stream destination,
        RepDocLimits? limits = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        PackageWriter.Write(report.Name, report.Globalization, report.Diagnostics, report.PageCount, report.Pages,
            destination, limits ?? new(), cancellationToken);
    }

    /// <summary>Writes pages in order. Discard the stream contents on failure.</summary>
    public static void SavePackage(IPreparedPageSource report, Stream destination,
        RepDocLimits? limits = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        using var pages = report.OpenPages(cancellationToken: cancellationToken);
        PackageWriter.Write(report.Name, report.Globalization, report.Diagnostics, pages.Count, pages,
            destination, limits ?? new(), cancellationToken);
    }

    /// <summary>Writes the physical pages in order, one at a time. Path replacement is atomic.</summary>
    public static void SavePackage(RenderedReport report, string path,
        RepDocLimits? limits = null, CancellationToken cancellationToken = default)
        => Replace(path, stream => SavePackage(report, stream, limits, cancellationToken), cancellationToken);

    /// <summary>Writes the physical pages in order, one at a time. Path replacement is atomic.</summary>
    public static void SavePackage(IPreparedPageSource report, string path,
        RepDocLimits? limits = null, CancellationToken cancellationToken = default)
        => Replace(path, stream => SavePackage(report, stream, limits, cancellationToken), cancellationToken);

    private static void Replace(string path, Action<Stream> save, CancellationToken token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        token.ThrowIfCancellationRequested();
        string target = Path.GetFullPath(path);
        string temp = Path.Combine(Path.GetDirectoryName(target)!, Path.GetRandomFileName());
        var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file) save(file);
            token.ThrowIfCancellationRequested();
            File.Move(temp, target, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <summary>Opens a private file handle. Active page selections retain it until disposed.</summary>
    public static RepDocPageSource OpenPackage(string path, RepDocLimits? limits = null,
        CancellationToken cancellationToken = default)
        => RepDocPageSource.Open(File.OpenRead(path), true, limits ?? new(), cancellationToken);

    /// <summary>Keep seekable input open and unchanged until all readers are disposed.
    /// Non-seekable input and embedded packages are staged to a private temporary file.</summary>
    public static RepDocPageSource OpenPackage(Stream source, RepDocLimits? limits = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        var budget = limits ?? new();
        budget.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        if (source.CanSeek && source.Position == 0)
        {
            return RepDocPageSource.Open(source, false, budget, cancellationToken);
        }

        var file = CreateTemporaryFile();
        try
        {
            byte[] buffer = new byte[81920];
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int count = source.Read(buffer, 0, (int)Math.Min(buffer.Length, budget.MaxBytes - file.Position + 1));
                if (count == 0) break;
                if (file.Position + count > budget.MaxBytes) throw new InvalidDataException("Document exceeds the configured byte limit.");
                file.Write(buffer, 0, count);
            }
            file.Position = 0;
            return RepDocPageSource.Open(file, true, budget, cancellationToken);
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>Copies an asynchronous upload once into bounded private storage owned by the package.
    /// Leaves the caller's input open. No page is decompressed during the transfer.</summary>
    public static async Task<RepDocPageSource> OpenUploadAsync(Stream source, RepDocLimits? limits = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        var budget = limits ?? new();
        budget.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        var file = CreateTemporaryFile();
        try
        {
            byte[] buffer = new byte[81920];
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int size = (int)Math.Min(buffer.Length, budget.MaxBytes - file.Position + 1);
                int count = await source.ReadAsync(buffer.AsMemory(0, size), cancellationToken).ConfigureAwait(false);
                if (count == 0) break;
                if (file.Position + count > budget.MaxBytes)
                    throw new InvalidDataException("Document exceeds the configured byte limit.");
                await file.WriteAsync(buffer.AsMemory(0, count), cancellationToken).ConfigureAwait(false);
            }
            file.Position = 0;
            return RepDocPageSource.Open(file, true, budget, cancellationToken);
        }
        catch
        {
            await file.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static FileStream CreateTemporaryFile()
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            Options = FileOptions.DeleteOnClose | FileOptions.RandomAccess | FileOptions.Asynchronous,
        };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), options);
    }

    /// <summary>Opens and materializes all pages using the specified physical size limit and default expansion limits.</summary>
    public static RenderedReport Load(Stream source, int maxBytes = DefaultMaxBytes)
    {
        using var package = OpenPackage(source, new RepDocLimits { MaxBytes = maxBytes });
        return package.Materialize();
    }

    /// <summary>Opens and materializes all pages using the specified physical size limit and default expansion limits.</summary>
    public static RenderedReport Load(string path, int maxBytes = DefaultMaxBytes)
    {
        using var package = OpenPackage(path, new RepDocLimits { MaxBytes = maxBytes });
        return package.Materialize();
    }
}
