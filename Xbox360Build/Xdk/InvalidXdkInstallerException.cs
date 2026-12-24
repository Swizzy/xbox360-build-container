namespace Xbox360Build.Xdk;

public sealed class InvalidXdkInstallerException(string path) : Exception($"Not an XDK installer: {path}");
