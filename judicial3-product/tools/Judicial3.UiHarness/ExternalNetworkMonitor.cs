using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

namespace Judicial3.UiHarness;

internal sealed record ExternalNetworkObservation(
    int ProcessId,
    int SampleCount,
    int SampleErrors,
    IReadOnlyList<string> RemoteConnections,
    int? ProcessExitCode,
    string ProcessError,
    string Limit);

/// <summary>定期採樣指定 Desktop PID 的非 loopback TCP；這不是核心層封包擷取。</summary>
internal sealed class ExternalNetworkMonitor : IDisposable
{
    private readonly CancellationTokenSource cancellation = new();
    private readonly ConcurrentDictionary<string, byte> remoteConnections = new(StringComparer.Ordinal);
    private readonly Process process;
    private readonly Task worker;
    private int sampleCount;
    private int sampleErrors;
    private int stopped;

    public ExternalNetworkMonitor(int processId)
    {
        ProcessId = processId;
        string command = "$ErrorActionPreference='SilentlyContinue'; while ($true) { " +
            $"$connections = @(Get-NetTCPConnection -OwningProcess {processId} | " +
            "Where-Object { $_.RemoteAddress -notin @('127.0.0.1','::1','0.0.0.0','::') } | " +
            "Select-Object RemoteAddress,RemotePort,State); $json = if ($connections.Count -eq 0) { '[]' } else { ConvertTo-Json -InputObject $connections -Compress }; " +
            "[Console]::Out.WriteLine($json); [Console]::Out.Flush(); Start-Sleep -Milliseconds 400 }";
        process = new Process
        {
            StartInfo = new ProcessStartInfo("pwsh")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.StartInfo.ArgumentList.Add("-NoProfile");
        process.StartInfo.ArgumentList.Add("-Command");
        process.StartInfo.ArgumentList.Add(command);
        if (!process.Start()) throw new InvalidOperationException("無法啟動網路採樣程序。");
        worker = Task.Run(() => ReadSamplesAsync(cancellation.Token));
    }

    private int ProcessId { get; }

    public async Task EnsureReadyAsync()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        while (sampleCount == 0 && !process.HasExited)
        {
            await Task.Delay(50, timeout.Token);
            if (sampleErrors > 0) throw new InvalidOperationException("網路採樣發生錯誤。");
        }
        if (sampleCount == 0) throw new TimeoutException("網路採樣尚未產生有效樣本。");
    }

    public async Task<ExternalNetworkObservation> StopAsync()
    {
        if (Interlocked.Exchange(ref stopped, 1) == 0)
        {
            cancellation.Cancel();
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        }
        await worker;
        string processError = process.StandardError.ReadToEnd();
        int? exitCode = process.HasExited ? process.ExitCode : null;
        return new ExternalNetworkObservation(ProcessId, sampleCount, sampleErrors, remoteConnections.Keys.Order().ToArray(),
            exitCode, processError,
            "單一 PowerShell 定期取得 Get-NetTCPConnection；短於採樣間隔或由其他 PID 發出的連線不在此證據範圍。");
    }

    public void Dispose() => StopAsync().GetAwaiter().GetResult();

    private async Task ReadSamplesAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested && !process.HasExited)
            {
                string? line = await process.StandardOutput.ReadLineAsync(token);
                if (line is null) break;
                Interlocked.Increment(ref sampleCount);
                if (string.IsNullOrWhiteSpace(line)) continue;
                try
                {
                    using var document = JsonDocument.Parse(line);
                    if (document.RootElement.ValueKind == JsonValueKind.Object)
                        Add(document.RootElement);
                    else if (document.RootElement.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement item in document.RootElement.EnumerateArray()) Add(item);
                }
                catch (JsonException)
                {
                    Interlocked.Increment(ref sampleErrors);
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (InvalidOperationException) when (token.IsCancellationRequested) { }
    }

    private void Add(JsonElement item)
    {
        string address = item.GetProperty("RemoteAddress").GetString() ?? "UNKNOWN";
        string port = item.GetProperty("RemotePort").GetInt32().ToString();
        string state = item.GetProperty("State").GetString() ?? "UNKNOWN";
        remoteConnections.TryAdd($"{address}:{port} ({state})", 0);
    }
}
