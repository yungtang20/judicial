using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Judicial3.Legal;

/// <summary>
/// Stdio JSON-RPC (MCP 2024-11-05 subset) client for the legal-skill provider.
/// Implemented on built-in APIs only — no new packages (product AGENTS.md
/// requires evaluation before introducing dependencies).
/// Requests are serialized one at a time; responses are matched by id.
/// Any provider/protocol failure throws <see cref="InvalidOperationException"/>
/// (fail closed, ADR-0013) instead of returning substituted results.
/// </summary>
public sealed class McpLegalSkillClient : ILegalSkillClient, IDisposable
{
    private const string ProtocolVersion = "2024-11-05";

    private readonly TextReader _reader;
    private readonly TextWriter _writer;
    private readonly Process? _ownedProcess;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _initialized;
    private bool _disposed;
    private int _nextId;

    /// <summary>Creates a client over caller-owned streams (used by tests).</summary>
    public McpLegalSkillClient(TextReader reader, TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(writer);
        _reader = reader;
        _writer = writer;
    }

    private McpLegalSkillClient(Process process)
    {
        _ownedProcess = process;
        _reader = process.StandardOutput;
        _writer = process.StandardInput;
    }

    /// <summary>Starts the provider process with redirected stdio and connects to it.</summary>
    public static McpLegalSkillClient Start(string fileName, string? workingDirectory, params string[] arguments)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = false,
            UseShellExecute = false,
            // Wire format is UTF-8 JSON lines; never inherit the legacy
            // console codepage, which corrupts multibyte payloads.
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            StandardOutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        };
        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            startInfo.WorkingDirectory = workingDirectory;
        }

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        Process process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start legal skill provider: {fileName}");
        return new McpLegalSkillClient(process);
    }

    public Task<JsonElement> AnalyzeAsync(JsonElement syntheticCase, CancellationToken cancellationToken = default)
    {
        var arguments = new JsonObject
        {
            ["case"] = JsonNode.Parse(syntheticCase.GetRawText()),
        };
        return CallAsync("lst_analyze", arguments, cancellationToken);
    }

    public Task<JsonElement> InterviewReplayAsync(JsonElement replayInput, CancellationToken cancellationToken = default)
    {
        var arguments = new JsonObject
        {
            ["input"] = JsonNode.Parse(replayInput.GetRawText()),
        };
        return CallAsync("lst_interview_replay", arguments, cancellationToken);
    }

    public Task<JsonElement> LawLookupAsync(string snapshotPath, string pcode, string? article = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshotPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(pcode);
        var arguments = new JsonObject
        {
            ["snapshot"] = snapshotPath,
            ["pcode"] = pcode,
            ["article"] = article,
        };
        return CallAsync("lst_law_lookup", arguments, cancellationToken);
    }

    public Task<JsonElement> VerifySourceAsync(string sourceId, JsonElement response, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        var arguments = new JsonObject
        {
            ["source_id"] = sourceId,
            ["response"] = JsonNode.Parse(response.GetRawText()),
        };
        return CallAsync("lst_verify_source", arguments, cancellationToken);
    }

    public Task<JsonElement> PublicCatalogAsync(CancellationToken cancellationToken = default) =>
        CallAsync("lst_public_catalog", new JsonObject(), cancellationToken);

    private async Task<JsonElement> CallAsync(string toolName, JsonObject arguments, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureInitializedAsync(cancellationToken).ConfigureAwait(false);
            int id = Interlocked.Increment(ref _nextId);
            var request = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["method"] = "tools/call",
                ["params"] = new JsonObject
                {
                    ["name"] = toolName,
                    ["arguments"] = arguments,
                },
            };
            string line = await SendForLineAsync(request, cancellationToken).ConfigureAwait(false);
            return ParseToolResult(line, id, toolName);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        if (_initialized)
        {
            return;
        }

        int id = Interlocked.Increment(ref _nextId);
        var request = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["method"] = "initialize",
            ["params"] = new JsonObject
            {
                ["protocolVersion"] = ProtocolVersion,
                ["capabilities"] = new JsonObject(),
                ["clientInfo"] = new JsonObject
                {
                    ["name"] = "judicial3",
                    ["version"] = "0.1.0",
                },
            },
        };
        string line = await SendForLineAsync(request, cancellationToken).ConfigureAwait(false);
        using JsonDocument document = JsonDocument.Parse(line);
        JsonElement root = document.RootElement;
        EnsureNoProtocolError(root);
        EnsureId(root, id);
        JsonElement serverInfo = root.GetProperty("result").GetProperty("serverInfo");
        string? providerVersion = serverInfo.TryGetProperty("version", out JsonElement versionElement)
            && versionElement.ValueKind == JsonValueKind.String
            ? versionElement.GetString()
            : null;
        if (!IsCompatibleProviderVersion(providerVersion))
        {
            // ADR-0013 I2: fail closed before the initialized notification
            // when the provider reports a missing or unsupported version.
            throw new LegalSkillProviderVersionException(providerVersion);
        }

        var notification = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["method"] = "notifications/initialized",
        };
        await _writer.WriteLineAsync(notification.ToJsonString().AsMemory(), cancellationToken).ConfigureAwait(false);
        await _writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        _initialized = true;
    }

    private static bool IsCompatibleProviderVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return false;
        }

        string core = version.Trim().TrimStart('v', 'V');
        int dash = core.IndexOf('-');
        if (dash >= 0)
        {
            core = core[..dash];
        }

        int plus = core.IndexOf('+');
        if (plus >= 0)
        {
            core = core[..plus];
        }

        string[] parts = core.Split('.');
        return parts.Length >= 2
            && TryParseLeadingInt(parts[0], out int major) && major == 0
            && TryParseLeadingInt(parts[1], out int minor) && minor == 1;
    }

    private static bool TryParseLeadingInt(string part, out int value)
    {
        value = 0;
        int length = 0;
        while (length < part.Length && char.IsDigit(part[length]))
        {
            length++;
        }

        return length > 0 && int.TryParse(part[..length], out value);
    }

    private async Task<string> SendForLineAsync(JsonObject request, CancellationToken cancellationToken)
    {
        await _writer.WriteLineAsync(request.ToJsonString().AsMemory(), cancellationToken).ConfigureAwait(false);
        await _writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        string? line = await _reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
        if (line is null)
        {
            throw new InvalidOperationException("Legal skill provider closed the stream.");
        }

        return line;
    }

    private static JsonElement ParseToolResult(string line, int expectedId, string toolName)
    {
        using JsonDocument document = JsonDocument.Parse(line);
        JsonElement root = document.RootElement;
        EnsureNoProtocolError(root);
        EnsureId(root, expectedId);
        JsonElement result = root.GetProperty("result");
        JsonElement content = result.GetProperty("content");
        string text = content[0].GetProperty("text").GetString()
            ?? throw new InvalidOperationException($"Legal skill tool '{toolName}' returned no text content.");
        if (result.TryGetProperty("isError", out JsonElement isError) && isError.ValueKind == JsonValueKind.True)
        {
            throw new InvalidOperationException($"Legal skill tool '{toolName}' failed: {text}");
        }

        using JsonDocument payload = JsonDocument.Parse(text);
        return payload.RootElement.Clone();
    }

    private static void EnsureNoProtocolError(JsonElement root)
    {
        if (root.TryGetProperty("error", out JsonElement error))
        {
            int code = error.TryGetProperty("code", out JsonElement codeElement) ? codeElement.GetInt32() : 0;
            string message = error.TryGetProperty("message", out JsonElement messageElement)
                ? messageElement.GetString() ?? string.Empty
                : string.Empty;
            throw new InvalidOperationException($"Legal skill provider error {code}: {message}");
        }
    }

    private static void EnsureId(JsonElement root, int expectedId)
    {
        if (!root.TryGetProperty("id", out JsonElement idElement)
            || idElement.ValueKind != JsonValueKind.Number
            || idElement.GetInt32() != expectedId)
        {
            throw new InvalidOperationException(
                $"Legal skill provider response id mismatch (expected {expectedId}).");
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _gate.Dispose();
        if (_ownedProcess is not null)
        {
            try
            {
                if (!_ownedProcess.HasExited)
                {
                    _ownedProcess.Kill(entireProcessTree: false);
                }
            }
            catch (InvalidOperationException)
            {
                // Process already exited; nothing to clean up.
            }

            _ownedProcess.Dispose();
        }
    }
}
