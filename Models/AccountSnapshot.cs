namespace CodexTrayWidget.Models;

public sealed class AccountSnapshot
{
    public string? Email { get; init; }
    public bool IsAuthenticated { get; init; }
    public int PercentLeft { get; init; }
    public int UsedPercent { get; init; }
    public DateTimeOffset? ResetsAt { get; init; }
    public string ResetText { get; init; } = "Reset unavailable";
    public string? ErrorText { get; init; }
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorText);
}
