using System.Text.Json;
using Judicial3.Application;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>
/// 相片紀錄文字契約（v8 §8.1 路徑穿越）：檔名只能是檔名，不得帶路徑或磁碟機。
/// </summary>
public sealed class CasePhotoRecordsTests
{
    private static string Entry(string key, string value) =>
        JsonSerializer.Serialize(new[] { new Dictionary<string, string> { [key] = value } });

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MissingRecordsAreEmpty(string? stored) => Assert.Empty(CasePhotoRecords.Parse(stored));

    [Fact]
    public void ValidRecordsArePreserved()
    {
        string stored = """
            [{"fileName":"photo-01.jpg","time":"114年1月1日","place":"虛構地點","description":"虛構說明"},
             {"fileName":"photo-02.png","time":"114年1月2日","place":"","description":"","note":"額外欄位"}]
            """;
        var entries = CasePhotoRecords.Parse(stored);
        Assert.Equal(2, entries.Count);
        Assert.Equal("photo-01.jpg", entries[0]["fileName"]);
        Assert.Equal("虛構地點", entries[0]["place"]);
        Assert.Equal("額外欄位", entries[1]["note"]);
    }

    [Fact]
    public void SafeFileNamesAreAccepted()
    {
        string fileName = "1110林○華涉嫌詐欺案 (陳大明) 移送書.jpg";
        Assert.Equal(fileName, Assert.Single(CasePhotoRecords.Parse(Entry("fileName", fileName)))["fileName"]);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"fileName\":\"photo-01.jpg\"}")]
    [InlineData("[1,2]")]
    [InlineData("[{\"fileName\":\"photo-01.jpg\"},3]")]
    public void MalformedRecordsAreRejected(string stored) =>
        Assert.Throws<InvalidDataException>(() => CasePhotoRecords.Parse(stored));

    [Theory]
    [InlineData("../secret.jpg")]
    [InlineData("..\\..\\Windows\\win.ini")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("/etc/passwd")]
    [InlineData("sub\\photo.jpg")]
    [InlineData("sub/photo.jpg")]
    [InlineData("..")]
    [InlineData("photo:01.jpg")]
    public void UnsafeFileNamesAreRejected(string fileName) =>
        Assert.Throws<InvalidDataException>(() => CasePhotoRecords.Parse(Entry("fileName", fileName)));

    [Fact]
    public void EntryWithoutFileNameIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => CasePhotoRecords.Parse(Entry("time", "114年1月1日")));
        Assert.Throws<InvalidDataException>(() => CasePhotoRecords.Parse(Entry("fileName", "")));
        Assert.Throws<InvalidDataException>(() => CasePhotoRecords.Parse("[{\"fileName\":null}]"));
    }
}
