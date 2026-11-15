using Judicial3.Domain;
using Xunit;

namespace Judicial3.Domain.Tests;

public sealed class CaseContentTests
{
    private static SourceReference Ref() => new(SourceId.New(), 1, 0, 1);

    [Fact]
    public void FactRequiresSourceAndQuestionRequiresSameCaseParticipant()
    {
        var caseId = CaseId.New();
        var content = new CaseContent(caseId);
        Assert.Throws<ArgumentException>(() => content.AddFact("沒有來源的事實", FactConfidence.Unknown, []));
        Assert.Throws<InvalidOperationException>(() => content.AddQuestion(ParticipantId.New(), null, "問題", "目的", [Ref()]));
        var victim = content.AddParticipant("虛構被害人", ParticipantRole.Victim, []);
        var question = content.AddQuestion(victim.Id, null, "當時發生什麼事？", "釐清事實", [Ref()]);
        Assert.Equal(DraftState.Draft, question.Review);
    }

    [Fact]
    public void AnswersAreManualOnlyAndRejectedQuestionsCannotBeAnswered()
    {
        var content = new CaseContent(CaseId.New());
        var participant = content.AddParticipant("虛構嫌疑人", ParticipantRole.Suspect, []);
        var asked = content.AddQuestion(participant.Id, null, "是否知情？", "釐清主觀", [Ref()]);
        var refused = content.AddQuestion(participant.Id, null, "是否認罪？", "不當預設", [Ref()]);
        var draftQuestion = content.AddQuestion(participant.Id, null, "AI 草稿問句", "釐清事實", [Ref()]);
        content.ReviewQuestion(refused.Id, approve: false);
        Assert.Equal(DraftState.Confirmed, content.ReviewQuestion(asked.Id, approve: true).Review);
        Assert.Throws<InvalidOperationException>(() => content.RecordAnswer(refused.Id, null, "回答", DateTimeOffset.UtcNow));
        // 業務裁定（2026-11-11，08-observation #2）：Draft 問句未經人工確認不可回答。
        Assert.Throws<InvalidOperationException>(() => content.RecordAnswer(draftQuestion.Id, null, "回答", DateTimeOffset.UtcNow));
        content.ReviewQuestion(draftQuestion.Id, approve: true);
        content.RecordAnswer(draftQuestion.Id, null, "確認後可回答", DateTimeOffset.UtcNow);
        Assert.Equal(1, content.Answers.Count);
        var answer = content.RecordAnswer(asked.Id, null, "我不知情。", DateTimeOffset.UtcNow);
        Assert.Equal("我不知情。", content.Answers.Last(a => a.QuestionId == asked.Id).Text);
        Assert.Equal(answer.Id, content.Answers[^1].Id);
        Assert.Equal(2, content.Answers.Count);
        Assert.Throws<KeyNotFoundException>(() => content.RecordAnswer(QuestionId.New(), null, "無對應題", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void CrossCaseContentIsRejected()
    {
        var content = new CaseContent(CaseId.New());
        var other = new CaseContent(CaseId.New());
        var foreignParticipant = other.AddParticipant("他人", ParticipantRole.Witness, []);
        Assert.Throws<InvalidOperationException>(() => content.AddQuestion(foreignParticipant.Id, null, "跨案問題", "測試", [Ref()]));
        Assert.Throws<ArgumentException>(() => new CaseContent(new CaseId(Guid.Empty)));
    }
}
