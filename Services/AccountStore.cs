using System.IO;
using System.Text.Json;
using CodexTrayWidget.Models;

namespace CodexTrayWidget.Services;

public sealed class AccountStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly AppPaths _appPaths;

    public AccountStore(AppPaths appPaths)
    {
        _appPaths = appPaths;
    }

    public async Task<AppState> LoadAsync()
    {
        Directory.CreateDirectory(_appPaths.RootDirectory);
        Directory.CreateDirectory(_appPaths.AccountsDirectory);

        if (!File.Exists(_appPaths.StateFilePath))
        {
            return new AppState();
        }

        await using var stream = File.OpenRead(_appPaths.StateFilePath);
        return await JsonSerializer.DeserializeAsync<AppState>(stream, JsonOptions) ?? new AppState();
    }

    public async Task SaveAsync(AppState state)
    {
        Directory.CreateDirectory(_appPaths.RootDirectory);
        Directory.CreateDirectory(_appPaths.AccountsDirectory);

        await using var stream = File.Create(_appPaths.StateFilePath);
        await JsonSerializer.SerializeAsync(stream, state, JsonOptions);
    }
}
