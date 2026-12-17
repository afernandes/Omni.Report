namespace Reporting.Viewer.Blazor;

internal static class ViewerOutputStorage
{
    public static Stream Create()
    {
        if (OperatingSystem.IsBrowser()) return new MemoryStream();

        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            Options = FileOptions.DeleteOnClose | FileOptions.SequentialScan,
            BufferSize = 65536
        };
        if (!OperatingSystem.IsWindows())
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

        return new FileStream(Path.Combine(Path.GetTempPath(), $"omni-output-{Guid.NewGuid():N}.tmp"), options);
    }
}
