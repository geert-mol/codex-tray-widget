using System.IO;

namespace CodexTrayWidget.Services;

public sealed class CodexExecutableLocator
{
    private string? _cachedPath;

    public string Resolve()
    {
        if (!string.IsNullOrWhiteSpace(_cachedPath) && File.Exists(_cachedPath))
        {
            return _cachedPath;
        }

        var overridePath = Environment.GetEnvironmentVariable("CODEX_WIDGET_CODEX_PATH");
        if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath))
        {
            _cachedPath = overridePath;
            return _cachedPath;
        }

        var pathEntries = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var candidateNames = new[] { "codex.exe", "codex.cmd", "codex.bat" };
        foreach (var directory in pathEntries)
        {
            foreach (var candidateName in candidateNames)
            {
                var candidatePath = Path.Combine(directory, candidateName);
                if (File.Exists(candidatePath))
                {
                    _cachedPath = candidatePath;
                    return _cachedPath;
                }
            }
        }

        throw new FileNotFoundException(
            "Could not find the Codex CLI executable. Set CODEX_WIDGET_CODEX_PATH to the full codex executable path.");
    }
}
