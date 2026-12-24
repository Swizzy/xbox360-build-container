namespace Xbox360Build.Wine;

/// <summary>Converts between the container's paths and the paths the XDK tools see in Wine.</summary>
public static class WinePath
{
    public const string WindowsXdk = @"C:\Program Files (x86)\Microsoft Xbox 360 SDK";
    public const string WindowsProject = @"C:\src";

    private const string LinuxProject = "/src";
    private const string LinuxXdk = "/xdk/sdk";

    // Wine shows the whole Linux file system as this drive.
    private const string WindowsRoot = "Z:";

    public static string ToWindows(string linuxPath)
    {
        var path = linuxPath.Replace('\\', '/');
        if (!path.StartsWith('/'))
        {
            return path.Replace('/', '\\');
        }

        var inProject = ReplaceRoot(path, LinuxProject, WindowsProject, StringComparison.Ordinal);
        var inXdk = ReplaceRoot(path, LinuxXdk, WindowsXdk, StringComparison.Ordinal);

        return (inProject ?? inXdk ?? WindowsRoot + path).Replace('/', '\\');
    }

    public static string ToLinux(string windowsPath)
    {
        var path = windowsPath.Replace('\\', '/');
        return ReplaceRoot(path, WindowsProject.Replace('\\', '/'), LinuxProject, StringComparison.OrdinalIgnoreCase)
            ?? ReplaceRoot(path, WindowsXdk.Replace('\\', '/'), LinuxXdk, StringComparison.OrdinalIgnoreCase)
            ?? ReplaceRoot(path, WindowsRoot, string.Empty, StringComparison.OrdinalIgnoreCase)
            ?? path;
    }

    /// <summary>Gives the full Linux path of a file that is named relative to a folder.</summary>
    public static string ToLinux(string windowsPath, string folder) => Path.GetFullPath(ToLinux(windowsPath), folder);

    private static string? ReplaceRoot(string path, string root, string replacement, StringComparison comparison)
    {
        var isInRoot = path.StartsWith(root, comparison) && (path.Length == root.Length || path[root.Length] == '/');
        if (!isInRoot)
        {
            return null;
        }

        return replacement + path[root.Length..];
    }
}
