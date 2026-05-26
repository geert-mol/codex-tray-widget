using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CodexTrayWidget.Services;

public sealed class CodexJsonRpcClient : IAsyncDisposable
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly Process _process;
    private readonly StreamWriter _stdin;
    private readonly CancellationTokenSource _disposeCancellationTokenSource = new();
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonNode?>> _pendingRequests = new();
    private readonly StringBuilder _stderrBuffer = new();
    private readonly Task _stdoutReaderTask;
    private readonly Task _stderrReaderTask;
    private int _nextRequestId;

    private CodexJsonRpcClient(Process process)
    {
        _process = process;
        _stdin = process.StandardInput;
        _stdoutReaderTask = Task.Run(ReadStdoutLoopAsync);
        _stderrReaderTask = Task.Run(ReadStderrLoopAsync);
    }

    public event Action<string, JsonNode?>? NotificationReceived;

    public static async Task<CodexJsonRpcClient> StartAsync(
        string codexExecutablePath,
        string codexHomePath,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(codexHomePath);

        var processStartInfo = BuildStartInfo(codexExecutablePath, codexHomePath);
        var process = new Process
        {
            StartInfo = processStartInfo,
            EnableRaisingEvents = true
        };

        if (!process.Start())
        {
            throw new InvalidOperationException("Could not start codex app-server.");
        }

        var client = new CodexJsonRpcClient(process);
        await client.InitializeAsync(cancellationToken);
        return client;
    }

    public async Task<JsonNode?> SendRequestAsync(
        string method,
        JsonNode? parameters,
        CancellationToken cancellationToken)
    {
        ThrowIfExited();

        var requestId = Interlocked.Increment(ref _nextRequestId);
        var tcs = new TaskCompletionSource<JsonNode?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingRequests[requestId] = tcs;

        using var registration = cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));
        await WriteMessageAsync(BuildRequest(requestId, method, parameters), cancellationToken);

        try
        {
            return await tcs.Task;
        }
        finally
        {
            _pendingRequests.TryRemove(requestId, out _);
        }
    }

    public Task<JsonNode?> SendRequestAsync(string method, CancellationToken cancellationToken)
    {
        return SendRequestAsync(method, null, cancellationToken);
    }

    public Task<JsonNode?> WaitForNotificationAsync(
        string method,
        Func<JsonNode?, bool> predicate,
        CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<JsonNode?>(TaskCreationOptions.RunContinuationsAsynchronously);

        void Handler(string incomingMethod, JsonNode? parameters)
        {
            if (incomingMethod == method && predicate(parameters))
            {
                tcs.TrySetResult(parameters);
            }
        }

        NotificationReceived += Handler;
        cancellationToken.Register(() => tcs.TrySetCanceled(cancellationToken));

        return tcs.Task.ContinueWith(task =>
        {
            NotificationReceived -= Handler;
            return task.GetAwaiter().GetResult();
        }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    public async ValueTask DisposeAsync()
    {
        _disposeCancellationTokenSource.Cancel();

        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Ignore teardown failures.
        }

        try
        {
            await Task.WhenAll(_stdoutReaderTask, _stderrReaderTask);
        }
        catch
        {
            // Ignore teardown failures.
        }

        _stdin.Dispose();
        _process.Dispose();
        _disposeCancellationTokenSource.Dispose();
    }

    private static ProcessStartInfo BuildStartInfo(string codexExecutablePath, string codexHomePath)
    {
        var extension = Path.GetExtension(codexExecutablePath);
        ProcessStartInfo processStartInfo;

        if (extension.Equals(".cmd", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".bat", StringComparison.OrdinalIgnoreCase))
        {
            processStartInfo = new ProcessStartInfo("cmd.exe", $"/c \"\"{codexExecutablePath}\" app-server\"\"");
        }
        else
        {
            processStartInfo = new ProcessStartInfo(codexExecutablePath, "app-server");
        }

        processStartInfo.UseShellExecute = false;
        processStartInfo.CreateNoWindow = true;
        processStartInfo.RedirectStandardInput = true;
        processStartInfo.RedirectStandardOutput = true;
        processStartInfo.RedirectStandardError = true;
        processStartInfo.StandardOutputEncoding = Encoding.UTF8;
        processStartInfo.StandardErrorEncoding = Encoding.UTF8;
        processStartInfo.Environment["CODEX_HOME"] = codexHomePath;
        return processStartInfo;
    }

    private async Task InitializeAsync(CancellationToken cancellationToken)
    {
        var initializeParameters = new JsonObject
        {
            ["clientInfo"] = new JsonObject
            {
                ["name"] = "codex_tray_widget",
                ["title"] = "Codex Tray Widget",
                ["version"] = "0.1.0"
            }
        };

        await SendRequestAsync("initialize", initializeParameters, cancellationToken);
        await WriteMessageAsync(new JsonObject
        {
            ["method"] = "initialized",
            ["params"] = new JsonObject()
        }, cancellationToken);
    }

    private async Task WriteMessageAsync(JsonObject message, CancellationToken cancellationToken)
    {
        var payload = message.ToJsonString(SerializerOptions);
        await _stdin.WriteLineAsync(payload);
        await _stdin.FlushAsync();
        cancellationToken.ThrowIfCancellationRequested();
    }

    private async Task ReadStdoutLoopAsync()
    {
        try
        {
            while (!_disposeCancellationTokenSource.IsCancellationRequested)
            {
                var line = await _process.StandardOutput.ReadLineAsync();
                if (line is null)
                {
                    break;
                }

                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                HandleIncomingMessage(line);
            }
        }
        catch (Exception exception)
        {
            FailPendingRequests(exception);
        }
        finally
        {
            if (!_disposeCancellationTokenSource.IsCancellationRequested)
            {
                FailPendingRequests(new InvalidOperationException(BuildExitErrorMessage()));
            }
        }
    }

    private async Task ReadStderrLoopAsync()
    {
        try
        {
            while (!_disposeCancellationTokenSource.IsCancellationRequested)
            {
                var line = await _process.StandardError.ReadLineAsync();
                if (line is null)
                {
                    break;
                }

                _stderrBuffer.AppendLine(line);
            }
        }
        catch
        {
            // Ignore stderr drain failures.
        }
    }

    private void HandleIncomingMessage(string line)
    {
        var node = JsonNode.Parse(line) as JsonObject
                   ?? throw new InvalidOperationException($"Could not parse codex app-server message: {line}");

        if (node["id"] is not null)
        {
            HandleResponse(node);
            return;
        }

        var method = node["method"]?.GetValue<string>()
                     ?? throw new InvalidOperationException($"Missing method in codex app-server message: {line}");
        NotificationReceived?.Invoke(method, node["params"]);
    }

    private void HandleResponse(JsonObject response)
    {
        var requestId = response["id"]?.GetValue<int>()
                        ?? throw new InvalidOperationException("Response was missing an integer request id.");

        if (!_pendingRequests.TryGetValue(requestId, out var tcs))
        {
            return;
        }

        if (response["error"] is JsonObject errorObject)
        {
            var message = errorObject["message"]?.GetValue<string>() ?? "Unknown Codex app-server error.";
            tcs.TrySetException(new InvalidOperationException(message));
            return;
        }

        tcs.TrySetResult(response["result"]);
    }

    private void FailPendingRequests(Exception exception)
    {
        foreach (var pendingRequest in _pendingRequests.Values)
        {
            pendingRequest.TrySetException(exception);
        }
    }

    private void ThrowIfExited()
    {
        if (_process.HasExited)
        {
            throw new InvalidOperationException(BuildExitErrorMessage());
        }
    }

    private string BuildExitErrorMessage()
    {
        var stderrText = _stderrBuffer.ToString().Trim();
        return string.IsNullOrWhiteSpace(stderrText)
            ? "Codex app-server exited unexpectedly."
            : $"Codex app-server exited unexpectedly: {stderrText}";
    }

    private static JsonObject BuildRequest(int requestId, string method, JsonNode? parameters)
    {
        var request = new JsonObject
        {
            ["method"] = method,
            ["id"] = requestId
        };

        if (parameters is not null)
        {
            request["params"] = parameters;
        }

        return request;
    }
}
