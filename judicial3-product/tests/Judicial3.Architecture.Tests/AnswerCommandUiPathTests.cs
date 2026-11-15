using System.Globalization;
using System.Text.Json;
using Judicial3.Application;
using Judicial3.Desktop;
using Judicial3.Domain;
using Judicial3.Storage;
using Xunit;

namespace Judicial3.Architecture.Tests;

// UI path end-to-end: app.js JSON -> trust boundary -> Desktop command -> Application -> Storage -> reopen.
public sealed class AnswerCommandUiPathTests : IDisposable
{
    private sealed class Factory : ICaseStoreFactory
    {
        public ICaseStore CreateNew(string path) => SourceStore.CreateNew(path);
        public ICaseStore OpenExisting(string path) => SourceStore.OpenExisting(path);
    }

    private static readonly DateTimeOffset At =
        DateTimeOffset.Parse("2026-11-16T10:00:00+08:00", CultureInfo.InvariantCulture);

    private readonly string dir = Path.Combine(Path.GetTempPath(), "j3-ui-" + Guid.NewGuid().ToString("N"));

    public AnswerCommandUiPathTests() => Directory.CreateDirectory(dir);

    public void Dispose() => Directory.Delete(dir, true);

    private CaseApplication Open() => CaseApplication.OpenOrCreate(new Factory(), dir);

    private static class Wire
    {
        public static string Answer(CaseId caseId, QuestionId qid, string text, ParticipantId? target)
        {
            string targetJson = target is { } t ? ",\"targetId\":\"" + t.Value.ToString("D") + "\"" : "";
            return "{\"version\":1,\"requestId\":\"" + Guid.NewGuid().ToString("D") + "\"" +
                   ",\"command\":\"answer.add\",\"caseId\":\"" + caseId.Value.ToString("D") + "\"" +
                   ",\"questionId\":\"" + qid.Value.ToString("D") + "\",\"text\":\"" + text + "\"" +
                   targetJson + "}";
        }

        public static string Question(CaseId caseId, ParticipantId target, ParticipantId? creator,
            string text, string purpose, SourceId sourceId, long revision)
        {
            string creatorJson = creator is { } c ? ",\"createdById\":\"" + c.Value.ToString("D") + "\"" : "";
            return "{\"version\":1,\"requestId\":\"" + Guid.NewGuid().ToString("D") + "\"" +
                   ",\"command\":\"question.add\",\"caseId\":\"" + caseId.Value.ToString("D") + "\"" +
                   ",\"targetId\":\"" + target.Value.ToString("D") + "\"" + creatorJson +
                   ",\"text\":\"" + text + "\",\"purpose\":\"" + purpose + "\"" +
                   ",\"sources\":[{\"sourceId\":\"" + sourceId.Value.ToString("D") +
                   "\",\"revision\":" + revision.ToString(CultureInfo.InvariantCulture) +
                   ",\"start\":0,\"length\":3}]}";
        }

        public static string Opening(CaseId caseId, ParticipantId target, ParticipantId? creator)
        {
            string creatorJson = creator is { } c ? ",\"createdById\":\"" + c.Value.ToString("D") + "\"" : "";
            return "{\"version\":1,\"requestId\":\"" + Guid.NewGuid().ToString("D") + "\"" +
                   ",\"command\":\"question.add_opening\",\"caseId\":\"" + caseId.Value.ToString("D") + "\"" +
                   ",\"targetId\":\"" + target.Value.ToString("D") + "\"" + creatorJson + "}";
        }
    }

    [Fact]
    public void AnswerAddTargetBecomesRespondentAndSurvivesReopen()
    {
        var app = Open();
        var summary = app.CreateCase(At, "UiPathAnswer");
        var source = app.AppendSource(summary.Id, 0, "UiPathFacts", At);
        var victim = app.AddParticipant(summary.Id, "Victim", ParticipantRole.Victim, []);
        var officer = app.AddParticipant(summary.Id, "Officer", ParticipantRole.Other, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);

        var opening = app.AddOpeningQuestion(summary.Id, victim.Id, OpeningQuestionTemplate.DefaultText,
            OpeningQuestionTemplate.DefaultPurpose, [reference], At, officer.Id);
        app.ReviewQuestion(summary.Id, opening.Id, true);
        app.MarkQuestionAsked(summary.Id, opening.Id, At, victim.Id);

        string json = Wire.Answer(summary.Id, opening.Id, "Fictional answer text.", victim.Id);
        WebMessageInspection inspection = WebMessageTrustBoundary.Inspect(json, new HashSet<Guid>());
        Assert.Equal(WebMessageRejection.None, inspection.Rejection);
        using var request = inspection.Request!;
        Assert.Equal("answer.add", request.Action);

        AnswerRecord recorded = AnswerCommand.Record(app, request.Root);
        Assert.Equal(victim.Id, recorded.RespondentId);

        var reopened = Open();
        var saved = Assert.Single(reopened.ListAnswers(summary.Id));
        Assert.Equal("Fictional answer text.", saved.Text);
        Assert.Equal(victim.Id, saved.RespondentId);
        Assert.Equal(opening.Id, saved.QuestionId);
    }

    [Fact]
    public void AnswerAddMustDeclareRespondent()
    {
        var app = Open();
        var summary = app.CreateCase(At, "UiPathMissingRespondent");
        var source = app.AppendSource(summary.Id, 0, "UiPathFacts", At);
        var victim = app.AddParticipant(summary.Id, "Victim", ParticipantRole.Victim, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);

        var opening = app.AddOpeningQuestion(summary.Id, victim.Id, OpeningQuestionTemplate.DefaultText,
            OpeningQuestionTemplate.DefaultPurpose, [reference], At);
        app.ReviewQuestion(summary.Id, opening.Id, true);
        app.MarkQuestionAsked(summary.Id, opening.Id, At, victim.Id);

        // 缺 targetId：契約層直接拒收（不得留下無回答者的紀錄）。
        string missing = Wire.Answer(summary.Id, opening.Id, "Missing respondent.", null);
        WebMessageInspection rejected = WebMessageTrustBoundary.Inspect(missing, new HashSet<Guid>());
        Assert.Equal(WebMessageRejection.UnexpectedFields, rejected.Rejection);
        Assert.Null(rejected.Request);

        // 空白 targetId：契約放行（字串），但 Desktop 解析層拒絕，不寫入任何回答。
        string blank = Wire.Answer(summary.Id, opening.Id, "Blank respondent.", null).Replace("\"text\"", "\"targetId\":\"\",\"text\"");
        WebMessageInspection accepted = WebMessageTrustBoundary.Inspect(blank, new HashSet<Guid>());
        Assert.Equal(WebMessageRejection.None, accepted.Rejection);
        using var request = accepted.Request!;
        Assert.Throws<ArgumentException>(() => AnswerCommand.Record(app, request.Root));

        var reopened = Open();
        Assert.Empty(reopened.ListAnswers(summary.Id));
    }

    [Fact]
    public void QuestionAddCreatorAndTargetStayDistinctAcrossReopen()
    {
        var app = Open();
        var summary = app.CreateCase(At, "UiPathCreator");
        var source = app.AppendSource(summary.Id, 0, "UiPathFacts", At);
        var victim = app.AddParticipant(summary.Id, "Victim", ParticipantRole.Victim, []);
        var officer = app.AddParticipant(summary.Id, "Officer", ParticipantRole.Other, []);

        string json = Wire.Question(summary.Id, victim.Id, officer.Id, "Fictional question.",
            "Fictional purpose", source.Id, source.Revision);
        WebMessageInspection inspection = WebMessageTrustBoundary.Inspect(json, new HashSet<Guid>());
        Assert.Equal(WebMessageRejection.None, inspection.Rejection);
        using var request = inspection.Request!;

        ParticipantId? creator = AnswerCommand.ReadOptionalParticipantId(request.Root, "createdById");
        ParticipantId? target = AnswerCommand.ReadOptionalParticipantId(request.Root, "targetId");
        Assert.Equal(officer.Id, creator);
        Assert.Equal(victim.Id, target);

        var reference = new SourceReference(source.Id, source.Revision, 0, 3);
        QuestionRecord created = app.AddQuestion(summary.Id, target!.Value, creator,
            "Fictional question.", "Fictional purpose", [reference]);

        var reopened = Open();
        var saved = Assert.Single(reopened.ListQuestions(summary.Id));
        Assert.Equal(created.Id, saved.Id);
        Assert.Equal(officer.Id, saved.CreatedBy);
        Assert.Equal(victim.Id, saved.Target);
        Assert.NotEqual(saved.CreatedBy, saved.Target);
    }

    [Fact]
    public void OpeningQuestionCreatorSurvivesReopen()
    {
        var app = Open();
        var summary = app.CreateCase(At, "UiPathOpeningCreator");
        var source = app.AppendSource(summary.Id, 0, "UiPathFacts", At);
        var victim = app.AddParticipant(summary.Id, "Victim", ParticipantRole.Victim, []);
        var officer = app.AddParticipant(summary.Id, "Officer", ParticipantRole.Other, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);

        string json = Wire.Opening(summary.Id, victim.Id, officer.Id);
        WebMessageInspection inspection = WebMessageTrustBoundary.Inspect(json, new HashSet<Guid>());
        Assert.Equal(WebMessageRejection.None, inspection.Rejection);
        using var request = inspection.Request!;

        ParticipantId? creator = AnswerCommand.ReadOptionalParticipantId(request.Root, "createdById");
        Assert.Equal(officer.Id, creator);

        QuestionRecord opening = app.AddOpeningQuestion(summary.Id, victim.Id,
            OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [reference], At, creator);

        var reopened = Open();
        var saved = Assert.Single(reopened.ListQuestions(summary.Id));
        Assert.Equal(opening.Id, saved.Id);
        Assert.Equal(officer.Id, saved.CreatedBy);
        Assert.Equal(victim.Id, saved.Target);
    }
}
