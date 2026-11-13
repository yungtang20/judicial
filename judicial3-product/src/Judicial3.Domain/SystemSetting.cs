namespace Judicial3.Domain;

public sealed record SystemSetting(string Key, string Value, DateTimeOffset UpdatedAt);
