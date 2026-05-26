namespace CodexTrayWidget.Models;

public sealed class AccountRecord
{
    public string Id { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string CodexHomePath { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastSuccessfulRefreshAt { get; set; }
}
