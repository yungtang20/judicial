using System.Text.Json;
using System.Text.Json.Nodes;
using Judicial3.Legal.Police;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class PolicePythonGoldenFixtureTests
{
    [Fact]
    public void Procedure_valid_invalid_and_error_codes_match_python()
    {
        using JsonDocument fixture = Load("police_review", "procedure.json");
        foreach (JsonElement testCase in fixture.RootElement.GetProperty("valid").EnumerateArray())
        {
            Dictionary<string, string?> input = testCase.GetProperty("input").EnumerateObject().ToDictionary(
                property => property.Name, property => property.Value.GetString(), StringComparer.Ordinal);
            JsonObject actual = Normalize(JsonSerializer.SerializeToNode(ProcedureReview.Review(input))!.AsObject());
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(testCase.GetProperty("expected").GetRawText()), actual),
                $"程序輸出不一致：{testCase.GetProperty("caseId").GetString()}\n{actual.ToJsonString()}");
        }
        foreach (JsonElement testCase in fixture.RootElement.GetProperty("invalid").EnumerateArray())
        {
            Dictionary<string, string?> input = testCase.GetProperty("input").EnumerateObject().ToDictionary(
                property => property.Name, property => property.Value.GetString(), StringComparer.Ordinal);
            PoliceContractException error = Assert.Throws<PoliceContractException>(() => ProcedureReview.Review(input));
            Assert.Equal(testCase.GetProperty("expectedError").GetString(), error.Code);
        }
    }

    [Fact]
    public void Powers_valid_invalid_and_int64_boundaries_match_python_contract()
    {
        using JsonDocument fixture = Load("police_powers_screen", "powers.json");
        foreach (JsonElement testCase in fixture.RootElement.GetProperty("valid").EnumerateArray())
        {
            JsonObject input = JsonNode.Parse(testCase.GetProperty("input").GetRawText())!.AsObject();
            JsonObject actual = Normalize(PolicePowersScreen.Review(input));
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(testCase.GetProperty("expected").GetRawText()), actual),
                $"警權輸出不一致：{testCase.GetProperty("caseId").GetString()}\n{actual.ToJsonString()}");
        }
        foreach (JsonElement testCase in fixture.RootElement.GetProperty("invalid").EnumerateArray())
        {
            JsonObject input = JsonNode.Parse(testCase.GetProperty("input").GetRawText())!.AsObject();
            PoliceContractException error = Assert.Throws<PoliceContractException>(() => PolicePowersScreen.Review(input));
            Assert.Equal(testCase.GetProperty("expectedError").GetString(), error.Code);
        }

        JsonElement overflow = fixture.RootElement.GetProperty("int64Overflow");
        Assert.True(overflow.GetProperty("pythonAccepted").GetBoolean());
        JsonObject overflowInput = JsonNode.Parse(overflow.GetProperty("input").GetRawText())!.AsObject();
        PoliceContractException overflowError = Assert.Throws<PoliceContractException>(() => PolicePowersScreen.Review(overflowInput));
        Assert.Equal(overflow.GetProperty("csharpExpectedError").GetString(), overflowError.Code);
    }

    private static JsonObject Normalize(JsonObject actual)
    {
        actual.Remove("legal_assessment");
        JsonNode? fieldUse = actual["product_field_use"]?.DeepClone();
        actual.Remove("product_field_use");
        actual["field_use"] = fieldUse;
        return actual;
    }

    private static JsonDocument Load(string module, string file)
    {
        string root = RepoRoot();
        return JsonDocument.Parse(File.ReadAllText(Path.Combine(root,
            "tests", "Judicial3.Legal.Tests", "Fixtures", module, file)));
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Judicial3.sln"))) return directory.FullName;
        }
        throw new InvalidOperationException("找不到 repo 根目錄");
    }
}
