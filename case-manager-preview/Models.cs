using System.Text.Json.Serialization;

namespace CaseManagerPreview;

public sealed class PersonRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Alias { get; set; } = "";
    public string Name { get; set; } = "";
    public string NationalId { get; set; } = "";
    public string BirthPlace { get; set; } = "";
    public string Phone { get; set; } = "";
    public string BirthDate { get; set; } = "";
    public string RegisteredAddress { get; set; } = "";
    public string CurrentAddress { get; set; } = "";
    public string Occupation { get; set; } = "";
    public string Education { get; set; } = "";
    public string Age { get; set; } = "";
    public string Gender { get; set; } = "";
    public string Relationship { get; set; } = "";
    public string CaseStatement { get; set; } = "";
    [JsonIgnore] public string TransferNumber { get; set; } = "";
}

public sealed class ManualCorrection
{
    public string Original { get; set; } = "";
    public string Replacement { get; set; } = "";
    public DateTime RecordedUtc { get; set; } = DateTime.UtcNow;
}

public sealed class CaseRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "新案件（測試）";
    public string Summary { get; set; } = "";
    public string TransferNumber { get; set; } = "";
    public int NextAliasNumber { get; set; } = 1;
    public List<PersonRecord> People { get; set; } = new();
    public List<ManualCorrection> Corrections { get; set; } = new();
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public string CreateAlias()
    {
        int number = NextAliasNumber++;
        string[] letters = { "甲", "乙", "丙", "丁", "戊", "己", "庚", "辛", "壬", "癸" };
        return number <= letters.Length ? "人物" + letters[number - 1] : "人物" + number.ToString();
    }
}
