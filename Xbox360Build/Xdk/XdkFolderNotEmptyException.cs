namespace Xbox360Build.Xdk;

public sealed class XdkFolderNotEmptyException(string directory, string firstEntry)
    : Exception($"{directory} already contains files (such as {firstEntry}) but not a finished XDK setup. Nothing was changed. "
              + "If they are from a setup that was interrupted, remove the Docker volume yourself and run setup again.");
