using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using CodexTrayWidget.Models;

namespace CodexTrayWidget.Services;

public sealed class CodexAccountMonitorService
{
    private readonly AppPaths _appPaths;
    private readonly CodexExecutableLocator _codexExecutableLocator;

    public CodexAccountMonitorService(AppPaths appPaths, CodexExecutableLocator codexExecutableLocator)
    {
        _appPaths = appPaths;
        _codexExecutableLocator = codexExecutableLocator;
    }

    public async Task<AccountSnapshot> LoginAsync(
        AccountRecord accountRecord,
        IProgress<string> statusProgress,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(accountRecord.CodexHomePath);

        await using var client = await CodexJsonRpcClient.StartAsync(
            _codexExecutableLocator.Resolve(),
            accountRecord.CodexHomePath,
            cancellationToken);

        statusProgress.Report("Opening Codex login...");
        var loginResult = await client.SendRequestAsync(
            "account/login/start",
            new JsonObject
            {
                ["type"] = "chatgpt"
            },
            cancellationToken) as JsonObject
            ?? throw new InvalidOperationException("Codex did not return a login response.");

        var authUrl = loginResult["authUrl"]?.GetValue<string>()
                      ?? throw new InvalidOperationException("Codex did not return a browser login URL.");
        var loginId = loginResult["loginId"]?.GetValue<string>()
                      ?? throw new InvalidOperationException("Codex did not return a login id.");

        Process.Start(new ProcessStartInfo
        {
            FileName = authUrl,
            UseShellExecute = true
        });

        statusProgress.Report("Waiting for browser sign-in...");
        var completionNotification = await client.WaitForNotificationAsync(
            "account/login/completed",
            parameters => parameters?["loginId"]?.GetValue<string>() == loginId,
            cancellationToken) as JsonObject
            ?? throw new InvalidOperationException("Codex did not return a login completion notification.");

        var success = completionNotification["success"]?.GetValue<bool>() ?? false;
        if (!success)
        {
            var error = completionNotification["error"]?.GetValue<string>() ?? "Login failed.";
            throw new InvalidOperationException(error);
        }

        statusProgress.Report("Reading usage limits...");
        return await ReadSnapshotAsync(client, cancellationToken);
    }

    public async Task<AccountSnapshot> RefreshAsync(AccountRecord accountRecord, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(accountRecord.CodexHomePath))
        {
            return BuildUnauthenticatedSnapshot(accountRecord.Email);
        }

        await using var client = await CodexJsonRpcClient.StartAsync(
            _codexExecutableLocator.Resolve(),
            accountRecord.CodexHomePath,
            cancellationToken);

        return await ReadSnapshotAsync(client, cancellationToken);
    }

    public Task DeleteLocalDataAsync(AccountRecord accountRecord)
    {
        var fullAccountHomePath = Path.GetFullPath(accountRecord.CodexHomePath);
        var allowedRoot = Path.GetFullPath(_appPaths.AccountsDirectory);

        if (fullAccountHomePath.StartsWith(allowedRoot, StringComparison.OrdinalIgnoreCase)
            && Directory.Exists(fullAccountHomePath))
        {
            Directory.Delete(Path.GetDirectoryName(fullAccountHomePath)!, recursive: true);
        }

        return Task.CompletedTask;
    }

    private async Task<AccountSnapshot> ReadSnapshotAsync(
        CodexJsonRpcClient client,
        CancellationToken cancellationToken)
    {
        var accountResponse = await client.SendRequestAsync(
            "account/read",
            new JsonObject
            {
                ["refreshToken"] = false
            },
            cancellationToken) as JsonObject;

        var accountNode = accountResponse?["account"];
        var email = accountNode?["email"]?.GetValue<string>();
        if (accountNode is null)
        {
            return BuildUnauthenticatedSnapshot(email);
        }

        try
        {
            var rateLimitResponse = await client.SendRequestAsync("account/rateLimits/read", cancellationToken) as JsonObject;
            var primaryLimit = rateLimitResponse?["rateLimits"]?["primary"] as JsonObject;

            var usedPercent = primaryLimit?["usedPercent"]?.GetValue<int>() ?? 0;
            var percentLeft = Math.Clamp(100 - usedPercent, 0, 100);
            var resetsAtUnix = primaryLimit?["resetsAt"]?.GetValue<long>();
            DateTimeOffset? resetsAt = resetsAtUnix.HasValue
                ? DateTimeOffset.FromUnixTimeSeconds(resetsAtUnix.Value).ToLocalTime()
                : null;

            return new AccountSnapshot
            {
                Email = email,
                IsAuthenticated = true,
                UsedPercent = usedPercent,
                PercentLeft = percentLeft,
                ResetsAt = resetsAt,
                ResetText = RelativeTimeFormatter.FormatResetText(resetsAt)
            };
        }
        catch (Exception exception)
        {
            return new AccountSnapshot
            {
                Email = email,
                IsAuthenticated = true,
                UsedPercent = 0,
                PercentLeft = 0,
                ResetText = "Usage unavailable",
                ErrorText = exception.Message
            };
        }
    }

    private static AccountSnapshot BuildUnauthenticatedSnapshot(string? email)
    {
        return new AccountSnapshot
        {
            Email = email,
            IsAuthenticated = false,
            PercentLeft = 0,
            UsedPercent = 0,
            ResetText = "Sign in required",
            ErrorText = "This account is no longer authenticated."
        };
    }
}
