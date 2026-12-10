using System.Text.Json;
using Judicial3.Application;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>
/// v8 §3.4 WebMessage 信任邊界反例（R-26）：未知命令、來源文件、協定版本、請求 ID 重複、
/// 多餘欄位、大小與深度上限、路徑穿越。全部使用虛構資料，不接觸網路或真實案件。
/// </summary>
public sealed class WebMessageTrustBoundaryTests
{
    private static string Id() => Guid.NewGuid().ToString("D");

    private static string Message(string command, string requestId, params (string Key, string Json)[] fields)
    {
        var parts = new List<string>
        {
            "\"version\":1",
            "\"requestId\":\"" + requestId + "\"",
            "\"command\":\"" + command + "\"",
        };
        parts.AddRange(fields.Select(field => "\"" + field.Key + "\":" + field.Json));
        return "{" + string.Join(",", parts) + "}";
    }

    private static WebMessageRejection Check(string json, ISet<Guid>? seenRequestIds = null)
    {
        var inspection = WebMessageTrustBoundary.Inspect(json, seenRequestIds ?? new HashSet<Guid>());
        inspection.Request?.Dispose();
        return inspection.Rejection;
    }

    [Fact]
    public void ConnectionPreviewAndConfirmedSendAreAcceptedButUnconfirmedSendIsRejected()
    {
        Assert.Equal(WebMessageRejection.None, Check(Message("ai.prepare_connection", Id())));
        var fields = new (string Key, string Json)[]
        {
            ("caseId", "\"" + Id() + "\""), ("revision", "1"), ("previewId", "\"" + Id() + "\""),
            ("payloadSha256", "\"hash\""), ("mappingSha256", "\"hash\""), ("dataClass", "\"analysis\"")
        };
        Assert.NotEqual(WebMessageRejection.None, Check(Message("ai.test_connection", Id(), fields)));
        Assert.Equal(WebMessageRejection.None, Check(Message("ai.test_connection", Id(), [.. fields, ("confirmed", "true")])));
        Assert.Equal(WebMessageRejection.None, Check(Message("ai.send", Id(), [.. fields, ("confirmed", "true")])));
    }

    [Fact]
    public void InterviewCommandsAcceptTheCurrentInterviewee()
    {
        string caseId = "\"" + Id() + "\"";
        string targetId = "\"" + Id() + "\"";
        string questionId = "\"" + Id() + "\"";
        Assert.Equal(WebMessageRejection.None, Check(Message("question.add_opening", Id(), ("caseId", caseId), ("targetId", targetId), ("sources", "[]"))));
        Assert.Equal(WebMessageRejection.None, Check(Message("question.mark_asked", Id(), ("caseId", caseId), ("questionId", questionId), ("targetId", targetId))));
        Assert.Equal(WebMessageRejection.None, Check(Message("answer.add", Id(), ("caseId", caseId), ("questionId", questionId), ("text", "\"虛構回答\""), ("targetId", targetId))));
        Assert.NotEqual(WebMessageRejection.None, Check(Message("question.mark_asked", Id(), ("caseId", caseId), ("questionId", questionId))));
        Assert.NotEqual(WebMessageRejection.None, Check(Message("answer.add", Id(), ("caseId", caseId), ("questionId", questionId), ("text", "\"虛構回答\""))));
    }

    [Fact]
    public void CoreIssueCommandsAcceptPrecisePayloads()
    {
        string caseId = "\"" + Id() + "\"";
        string entityId = "\"" + Id() + "\"";
        Assert.Equal(WebMessageRejection.None, Check(Message("issue.list", Id(), ("caseId", caseId))));
        Assert.Equal(WebMessageRejection.None, Check(Message("issue.add", Id(),
            ("caseId", caseId), ("runId", entityId), ("kind", "\"Fact\""), ("text", "\"虛構爭點\""),
            ("elementIds", "[]"), ("candidateOffenseIds", "[]"), ("sources", "[]"))));
        Assert.Equal(WebMessageRejection.None, Check(Message("issue.status", Id(),
            ("caseId", caseId), ("issueId", entityId), ("status", "\"Investigating\""),
            ("basis", "\"待查監視器\""), ("recordedBy", "\"審查者\""))));
        Assert.Equal(WebMessageRejection.None, Check(Message("issue.confirm", Id(),
            ("caseId", caseId), ("issueId", entityId), ("confirmedBy", "\"審查者\""))));
        Assert.Equal(WebMessageRejection.None, Check(Message("gap.list", Id(), ("caseId", caseId))));
        Assert.Equal(WebMessageRejection.None, Check(Message("gap.add", Id(),
            ("caseId", caseId), ("runId", entityId), ("category", "\"ObjectiveTrace\""),
            ("text", "\"虛構缺口\""), ("issueIds", "[]"), ("elementIds", "[]"))));
        Assert.Equal(WebMessageRejection.None, Check(Message("gap.status", Id(),
            ("caseId", caseId), ("gapId", entityId), ("status", "\"Obtained\""),
            ("basis", "\"取得畫面\""), ("recordedBy", "\"審查者\""))));
    }

    [Fact]
    public void ExpectedSourceIsOriginPlusTheSingleAllowedDocument() =>
        Assert.Equal(WebMessageTrustBoundary.Origin + "index.html", WebMessageTrustBoundary.ExpectedSource);

    [Theory]
    [InlineData("https://judicial3-dev.local/index.html", true)]
    [InlineData("https://judicial3-dev.local/other.html", false)]
    [InlineData("https://judicial3-dev.local/", false)]
    [InlineData("http://judicial3-dev.local/index.html", false)]
    [InlineData("https://judicial3-dev.local.evil.local/index.html", false)]
    [InlineData("about:blank", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void OnlyTheExpectedDocumentMaySendCommands(string? source, bool expected) =>
        Assert.Equal(expected, WebMessageTrustBoundary.IsExpectedSource(source));

    [Fact]
    public void AcceptedMessageExposesPayloadAndConsumesRequestId()
    {
        var seen = new HashSet<Guid>();
        string caseId = Id();
        string requestId = Id();
        var inspection = WebMessageTrustBoundary.Inspect(Message("source.list", requestId, ("caseId", "\"" + caseId + "\"")), seen);
        Assert.Equal(WebMessageRejection.None, inspection.Rejection);
        using var request = inspection.Request!;
        Assert.Equal(Guid.Parse(requestId), request.RequestId);
        Assert.Equal("source.list", request.Action);
        Assert.Equal(caseId, request.Root.GetProperty("caseId").GetString());
        Assert.False(request.Has("text"));
        Assert.Contains(Guid.Parse(requestId), seen);
    }

    [Fact]
    public void EveryWhitelistedCommandAcceptsExactlyItsRequiredKeys()
    {
        foreach (var action in WebMessageTrustBoundary.CommandContracts.Keys)
        {
            var contract = WebMessageTrustBoundary.CommandContracts[action];
            (string Key, string Json)[] fields = contract.RequiredKeys
                .Where(key => key is not ("version" or "requestId" or "command"))
                .Select(key => (Key: key, Json: "\"x\""))
                .ToArray();
            var inspection = WebMessageTrustBoundary.Inspect(Message(action, Id(), fields), new HashSet<Guid>());
            using var request = inspection.Request;
            Assert.True(inspection.Rejection == WebMessageRejection.None, action + " was rejected as " + inspection.Rejection);
            Assert.NotNull(request);
        }
    }

    [Fact]
    public void OptionalKeysAreAcceptedOnlyWhereDeclared()
    {
        string name = "\"虛構案名\"";
        Assert.Equal(WebMessageRejection.None, Check(Message("case.create", Id())));
        Assert.Equal(WebMessageRejection.None, Check(Message("case.create", Id(), ("name", name))));
        Assert.Equal(WebMessageRejection.UnexpectedFields, Check(Message("case.list", Id(), ("name", name))));
        Assert.Equal(WebMessageRejection.UnexpectedFields, Check(Message("case.archive", Id(), ("name", name), ("caseId", "\"" + Id() + "\""))));
    }

    [Theory]
    [InlineData("case.list_all")]
    [InlineData("case.LIST")]
    [InlineData("execute")]
    [InlineData("execute_command")]
    [InlineData("process.start")]
    [InlineData("shell.open")]
    [InlineData("case.list ")]
    [InlineData("")]
    public void UnknownCommandsAreRejected(string command)
    {
        var inspection = WebMessageTrustBoundary.Inspect(Message(command, Id()), new HashSet<Guid>());
        Assert.Equal(WebMessageRejection.UnknownCommand, inspection.Rejection);
        Assert.Null(inspection.Request);
        Assert.NotEqual(Guid.Empty, inspection.RequestId);
    }

    [Fact]
    public void UnexpectedFieldsAreRejectedForEveryCommand()
    {
        foreach (string action in WebMessageTrustBoundary.CommandContracts.Keys)
            Assert.Equal(WebMessageRejection.UnexpectedFields, Check(Message(action, Id(), ("dangerous", "1"))));
    }

    [Fact]
    public void MissingRequiredFieldIsRejectedForEveryCommandThatHasOne()
    {
        foreach (var action in WebMessageTrustBoundary.CommandContracts.Keys)
        {
            string[] specific = WebMessageTrustBoundary.CommandContracts[action].RequiredKeys
                .Where(key => key is not ("version" or "requestId" or "command"))
                .ToArray();
            if (specific.Length == 0) continue;
            (string Key, string Json)[] kept = specific.Skip(1).Select(key => (Key: key, Json: "\"x\"")).ToArray();
            Assert.Equal(WebMessageRejection.UnexpectedFields, Check(Message(action, Id(), kept)));
        }
    }

    [Theory]
    [InlineData("\"version\":0")]
    [InlineData("\"version\":2")]
    [InlineData("\"version\":\"1\"")]
    [InlineData("\"version\":1.0")]
    [InlineData("\"version\":null")]
    [InlineData("\"version\":true")]
    [InlineData("")]
    public void WrongProtocolVersionIsRejected(string versionPart)
    {
        string json = "{" + (versionPart.Length == 0 ? "" : versionPart + ",") + "\"requestId\":\"" + Id() + "\",\"command\":\"case.list\"}";
        Assert.Equal(WebMessageRejection.WrongVersion, Check(json));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    [InlineData("42")]
    [InlineData("null")]
    public void MalformedEnvelopesAreRejected(string json) => Assert.Equal(WebMessageRejection.Malformed, Check(json));

    [Fact]
    public void DuplicateJsonKeysAreRejected()
    {
        string json = "{\"version\":1,\"version\":1,\"requestId\":\"" + Id() + "\",\"command\":\"case.list\"}";
        Assert.Equal(WebMessageRejection.Malformed, Check(json));
    }

    [Fact]
    public void InvalidRequestIdsAreRejected()
    {
        const string command = "\"command\":\"case.list\"";
        Assert.Equal(WebMessageRejection.BadRequestId, Check("{\"version\":1," + command + "}"));
        Assert.Equal(WebMessageRejection.BadRequestId, Check("{\"version\":1,\"requestId\":\"" + Guid.Empty + "\"," + command + "}"));
        Assert.Equal(WebMessageRejection.BadRequestId, Check("{\"version\":1,\"requestId\":\"not-a-guid\"," + command + "}"));
        Assert.Equal(WebMessageRejection.BadRequestId, Check("{\"version\":1,\"requestId\":123," + command + "}"));
        Assert.Equal(WebMessageRejection.BadRequestId, Check("{\"version\":1,\"requestId\":null," + command + "}"));
    }

    [Fact]
    public void DuplicateSubmissionIsRejectedAndConsumedEvenWhenTheCommandIsUnknown()
    {
        var seen = new HashSet<Guid>();
        string requestId = Id();
        Assert.Equal(WebMessageRejection.None, Check(Message("case.list", requestId), seen));
        Assert.Equal(WebMessageRejection.DuplicateRequest, Check(Message("case.list", requestId), seen));
        string unknown = Id();
        Assert.Equal(WebMessageRejection.UnknownCommand, Check(Message("no.such_command", unknown), seen));
        Assert.Equal(WebMessageRejection.DuplicateRequest, Check(Message("case.list", unknown), seen));
    }

    [Fact]
    public void RequestIdWindowEvictsOldEntryAndKeepsAcceptingAtTheCap()
    {
        // I-11 活性修正：視窗滿載時淘汰任一舊 id，fresh 請求仍被接受且集合維持上限；視窗內 id 仍被去重。
        var seen = new HashSet<Guid>();
        while (seen.Count < WebMessageTrustBoundary.MaxTrackedRequestIds) seen.Add(Guid.NewGuid());
        Assert.Equal(WebMessageRejection.None, Check(Message("case.list", Id()), seen));
        Assert.Equal(WebMessageTrustBoundary.MaxTrackedRequestIds, seen.Count);
        Guid stillTracked = seen.First();
        Assert.Equal(WebMessageRejection.DuplicateRequest,
            Check(Message("case.list", stillTracked.ToString("D")), seen));
    }

    [Fact]
    public void OversizedPayloadIsRejected() =>
        Assert.Equal(WebMessageRejection.TooLarge, Check(new string('x', WebMessageTrustBoundary.MaxJsonLength + 1)));

    [Fact]
    public void ExcessiveNestingIsRejected()
    {
        string nested = new string('[', 6) + new string(']', 6);
        string json = "{\"version\":1,\"requestId\":\"" + Id() + "\",\"command\":\"case.list\",\"extra\":" + nested + "}";
        Assert.Equal(WebMessageRejection.Malformed, Check(json));
    }

    [Theory]
    [InlineData("..\\..\\Windows\\win.ini")]
    [InlineData("../../etc/passwd")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("/etc/passwd")]
    [InlineData("cases\\other\\移送書.pdf")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("移送書\t.pdf")]
    [InlineData("file:name.pdf")]
    [InlineData("wild*card.pdf")]
    public void PathTraversalFileNamesAreRejectedByTheMessageContract(string fileName)
    {
        string json = Message("document.register_transfer", Id(), ("caseId", "\"" + Id() + "\""), ("fileName", JsonSerializer.Serialize(fileName)));
        Assert.Equal(WebMessageRejection.UnsafeFieldValue, Check(json));
    }

    [Theory]
    [InlineData("移送書.pdf")]
    [InlineData("1110林○華涉嫌詐欺案 (陳大明) 移送書.pdf")]
    [InlineData("photo-01.PNG")]
    public void PlainFileNamesAreAccepted(string fileName)
    {
        string json = Message("document.register_transfer", Id(), ("caseId", "\"" + Id() + "\""), ("fileName", JsonSerializer.Serialize(fileName)));
        Assert.Equal(WebMessageRejection.None, Check(json));
    }

    [Fact]
    public void PathFieldMustBePresentAndAString()
    {
        string caseId = "\"" + Id() + "\"";
        Assert.Equal(WebMessageRejection.UnexpectedFields, Check(Message("document.register_transfer", Id(), ("caseId", caseId))));
        Assert.Equal(WebMessageRejection.UnsafeFieldValue, Check(Message("document.register_transfer", Id(), ("caseId", caseId), ("fileName", "123"))));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(" ", false)]
    [InlineData("..", false)]
    [InlineData(".", false)]
    [InlineData("normal.pdf", true)]
    [InlineData("C:\\Windows\\win.ini", false)]
    [InlineData("../../x", false)]
    [InlineData("sub/file.pdf", false)]
    [InlineData("file:name.pdf", false)]
    public void IsPlainFileNameIsExplicit(string? value, bool expected) =>
        Assert.Equal(expected, WebMessageTrustBoundary.IsPlainFileName(value));

    [Fact]
    public void OverlongFileNameIsRejected()
    {
        Assert.False(WebMessageTrustBoundary.IsPlainFileName(new string('a', WebMessageTrustBoundary.MaxFileNameLength + 1)));
        Assert.True(WebMessageTrustBoundary.IsPlainFileName(new string('a', WebMessageTrustBoundary.MaxFileNameLength)));
    }
}
