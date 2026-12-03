namespace Judicial3.Domain;

public sealed record SystemSetting(string Key, string Value, DateTimeOffset UpdatedAt);

/// <summary>單一 AI 模型設定：提供者、端點、模型與連線參數；API Key 不存於此處（由 DPAPI 儲存）。</summary>
public sealed record AiConfig(
    string Name,
    string Provider,
    string BaseUrl,
    string Model,
    string? InvokeUrl,
    bool IsDefault,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);