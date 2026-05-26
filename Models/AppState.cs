namespace CodexTrayWidget.Models;

public sealed class AppState
{
    public bool LaunchOnStartup { get; set; } = true;
    public List<AccountRecord> Accounts { get; set; } = [];
}
