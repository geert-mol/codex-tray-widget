using System.IO;

namespace CodexTrayWidget.Services;

public sealed class AppPaths
{
    public AppPaths(string appName)
    {
        RootDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            appName);
        AccountsDirectory = Path.Combine(RootDirectory, "accounts");
        StateFilePath = Path.Combine(RootDirectory, "state.json");
    }

    public string RootDirectory { get; }
    public string AccountsDirectory { get; }
    public string StateFilePath { get; }

    public string GetAccountHomePath(string accountId)
    {
        return Path.Combine(AccountsDirectory, accountId, "codex-home");
    }
}
