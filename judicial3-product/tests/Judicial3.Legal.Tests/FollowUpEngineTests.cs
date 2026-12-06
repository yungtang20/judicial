using Judicial3.Legal.Interview;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class FollowUpEngineTests
{
    private static readonly DateTimeOffset At0 = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    private static FollowUpElementState Element(
        string key,
        string? basis = "C0010001:339",
        FollowUpElementStatus status = FollowUpElementStatus.Unknown,
        string? gap = null,
        int priority = 100) =>
        new(key, "要件" + key, basis, gap ?? "缺口" + key, status, priority);

    private static FollowUpQuestionRef Opening(
        Guid questionId,
        Guid targetId,
        string elementKey,
        string? gap = null,
        string? text = null) =>
        new(questionId, targetId, elementKey, gap ?? "缺口" + elementKey, text ?? "起始問句");

    private static FollowUpAnswer Answer(Guid targetId, Guid questionId, string elementKey, string text) =>
        new(targetId, questionId, elementKey, text, At0);

    private static FollowUpState State(FollowUpPolicy policy, params FollowUpQuestionRef[] prior) =>
        FollowUpState.Start(policy, prior);

    private static FollowUpContractException AssertCode(string code, Action action)
    {
        FollowUpContractException error = Assert.Throws<FollowUpContractException>(action);
        Assert.Equal(code, error.Code);
        return error;
    }

    [Fact]
    public void Rights_exercise_stops_follow_up_and_locks_the_session()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(), Opening(question, target, "A"));

        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", "我要保持緘默，請律師到場"), [Element("A")]);

        Assert.Equal(FollowUpAction.Stop, decision.Action);
        Assert.Equal(FollowUpStopReason.RightsExercised, decision.StopReason);
        Assert.Empty(decision.Questions);
        Assert.Equal(FollowUpAnswerClass.RightsExercise, decision.AnswerClass);
        Assert.Equal(FollowUpContract.AnswerStatusUnverified, decision.AnswerStatus);
        Assert.True(decision.State.RightsExercised);
        Assert.Contains(decision.State.History, e => e.Kind == FollowUpEventKind.AnswerRecorded);
        Assert.Contains(decision.State.History, e => e.Kind == FollowUpEventKind.FollowUpStopped);

        AssertCode("SESSION_ENDED", () => FollowUpEngine.Decide(
            decision.State, Answer(target, question, "A", "補充說明"), [Element("A")]));
    }

    [Theory]
    [InlineData("我現在被改列被告")]
    [InlineData("你們說我變成嫌疑人")]
    [InlineData("我被通知身分轉換")]
    public void Role_transition_language_pauses_without_deciding_participant_role(string answer)
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(), Opening(question, target, "A"));

        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", answer), [Element("A")]);

        Assert.Equal(FollowUpAction.Stop, decision.Action);
        Assert.Equal(FollowUpStopReason.RightsExercised, decision.StopReason);
        Assert.Equal(FollowUpAnswerClass.RightsExercise, decision.AnswerClass);
        Assert.True(decision.State.RightsExercised);
        Assert.Contains("不視為不利證據", decision.Reason);
    }

    [Theory]
    [InlineData("我拒絕作證")]
    [InlineData("我不願作證")]
    [InlineData("我不想作證")]
    [InlineData("我不作證")]
    public void Possible_refusal_to_testify_stops_follow_up_for_review(string answer)
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(), Opening(question, target, "A"));

        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", answer), [Element("A")]);

        Assert.Equal(FollowUpAction.Stop, decision.Action);
        Assert.Equal(FollowUpStopReason.RightsExercised, decision.StopReason);
        Assert.Empty(decision.Questions);
        Assert.True(decision.State.IsEnded);
        AssertCode("SESSION_ENDED", () => FollowUpEngine.Decide(
            decision.State, Answer(target, question, "A", "補充說明"), [Element("A")]));
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("\u200b")]
    [InlineData(" \u200b\u200c\u200d\ufeff ")]
    public void Empty_answer_stops_without_generating_questions(string text)
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(), Opening(question, target, "A"));

        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", text), [Element("A")]);

        Assert.Equal(FollowUpAction.Stop, decision.Action);
        Assert.Equal(FollowUpStopReason.EmptyAnswer, decision.StopReason);
        Assert.Equal(FollowUpAnswerClass.Empty, decision.AnswerClass);
        Assert.Empty(decision.Questions);
    }

    [Theory]
    [InlineData("我不確定對方當時怎麼說")]
    [InlineData("我不\u200b確定對方當時怎麼說")]
    [InlineData("我不 知道對方當時怎麼說")]
    public void Uncertain_answer_targets_the_same_element_with_a_clarifying_intent(string text)
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(3, 1), Opening(question, target, "A"));

        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", text), [Element("A"), Element("B")]);

        FollowUpQuestionDraft draft = Assert.Single(decision.Questions);
        Assert.Equal(FollowUpAction.AskFollowUp, decision.Action);
        Assert.Equal(FollowUpAnswerClass.Uncertain, decision.AnswerClass);
        Assert.Equal("A", draft.ElementKey);
        Assert.Equal(FollowUpIntent.Clarify, draft.Intent);
        Assert.Equal(FollowUpAnswerClass.Uncertain, draft.TriggerAnswerClass);
        Assert.Equal(question, draft.SourceQuestionId);
        Assert.Equal(1, draft.FollowUpRound);
        Assert.Equal("缺口A", draft.EvidenceGap);
        Assert.Equal("C0010001:339", draft.LegalBasis);
        Assert.Equal(FollowUpContract.BasisProvided, draft.BasisStatus);
        Assert.Equal(FollowUpContract.ResearchDraftStatus, draft.Status);
        Assert.True(draft.RequiresHumanReview);
        Assert.False(draft.FieldUsePermitted);
        Assert.Equal(FollowUpContract.LegalConclusionWithheld, draft.LegalConclusion);
        Assert.Equal(FollowUpDisposition.PendingReview, draft.Disposition);
        Assert.Equal(FollowUpContract.AnswerStatusUnverified, decision.AnswerStatus);
    }

    [Fact]
    public void Clear_answer_moves_to_another_open_element_and_never_marks_it_verified()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(3, 1), Opening(question, target, "A"));

        FollowUpDecision decision = FollowUpEngine.Decide(
            state,
            Answer(target, question, "A", "我於十一月一日在便利商店交付現金"),
            [Element("A"), Element("B")]);

        FollowUpQuestionDraft draft = Assert.Single(decision.Questions);
        Assert.Equal(FollowUpAction.AskFollowUp, decision.Action);
        Assert.Equal(FollowUpAnswerClass.ClearStatement, decision.AnswerClass);
        Assert.Equal("B", draft.ElementKey);
        Assert.Equal(FollowUpIntent.FillGap, draft.Intent);
        Assert.Equal(FollowUpContract.AnswerStatusUnverified, decision.AnswerStatus);
        Assert.DoesNotContain(decision.Questions, q => q.ElementKey == "A");
        Assert.All(decision.Questions, q => Assert.True(q.RequiresHumanReview));
        Assert.All(decision.Questions, q => Assert.False(q.FieldUsePermitted));
        Assert.All(decision.Questions, q => Assert.Equal(FollowUpContract.LegalConclusionWithheld, q.LegalConclusion));
    }

    [Theory]
    [InlineData("我沒有拿到錢")]
    [InlineData("我沒\u200b有拿到錢")]
    public void Denial_answer_requests_corroboration_on_the_same_element_first(string text)
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(3, 1), Opening(question, target, "A"));

        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", text), [Element("A"), Element("B")]);

        FollowUpQuestionDraft draft = Assert.Single(decision.Questions);
        Assert.Equal(FollowUpAnswerClass.Denial, decision.AnswerClass);
        Assert.Equal("A", draft.ElementKey);
        Assert.Equal(FollowUpIntent.Corroborate, draft.Intent);
    }

    [Fact]
    public void No_open_elements_stops_follow_up()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(), Opening(question, target, "A"));

        FollowUpDecision decision = FollowUpEngine.Decide(
            state,
            Answer(target, question, "A", "我沒有拿到錢"),
            [Element("A", status: FollowUpElementStatus.Resolved), Element("B", status: FollowUpElementStatus.Resolved)]);

        Assert.Equal(FollowUpAction.Stop, decision.Action);
        Assert.Equal(FollowUpStopReason.NoOpenElements, decision.StopReason);
        Assert.Empty(decision.Questions);
    }

    [Fact]
    public void Round_limit_stops_follow_up()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(maxFollowUpRounds: 1, maxQuestionsPerRound: 1),
            Opening(question, target, "A"));

        FollowUpDecision first = FollowUpEngine.Decide(
            state, Answer(target, question, "A", "我確認在場"), [Element("A"), Element("B")]);
        FollowUpQuestionDraft draft = Assert.Single(first.Questions);
        FollowUpState accepted = FollowUpReview.Accept(first.State, draft.QuestionId, "審查者", At0.AddMinutes(1));

        FollowUpDecision second = FollowUpEngine.Decide(
            accepted, Answer(target, draft.QuestionId, "B", "我確認在場"), [Element("A"), Element("B")]);

        Assert.Equal(FollowUpAction.Stop, second.Action);
        Assert.Equal(FollowUpStopReason.RoundLimitReached, second.StopReason);
        Assert.Empty(second.Questions);
    }

    [Fact]
    public void Repeated_gaps_are_not_asked_twice_and_the_session_stops_instead_of_cycling()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(maxFollowUpRounds: 5, maxQuestionsPerRound: 1),
            Opening(question, target, "A"));

        FollowUpDecision first = FollowUpEngine.Decide(
            state, Answer(target, question, "A", "我確認在場"), [Element("A"), Element("B")]);
        FollowUpQuestionDraft draft = Assert.Single(first.Questions);
        Assert.Equal("B", draft.ElementKey);
        FollowUpState accepted = FollowUpReview.Accept(first.State, draft.QuestionId, "審查者", At0.AddMinutes(1));

        FollowUpDecision second = FollowUpEngine.Decide(
            accepted, Answer(target, draft.QuestionId, "B", "我確認在場"), [Element("A"), Element("B")]);

        Assert.Equal(FollowUpAction.Stop, second.Action);
        Assert.Equal(FollowUpStopReason.DuplicateQuestion, second.StopReason);
        Assert.Empty(second.Questions);
        Assert.Equal(2, second.State.History.Count(e => e.Kind == FollowUpEventKind.AnswerRecorded));
        Assert.Contains(second.State.History, e => e.Kind == FollowUpEventKind.QuestionsProposed);
        Assert.Contains(second.State.History, e => e.Kind == FollowUpEventKind.FollowUpStopped);
    }

    [Fact]
    public void History_is_append_only_across_rounds()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState initial = State(new FollowUpPolicy(maxFollowUpRounds: 5, maxQuestionsPerRound: 1),
            Opening(question, target, "A"));
        int initialHistory = initial.History.Count;

        FollowUpDecision first = FollowUpEngine.Decide(
            initial, Answer(target, question, "A", "我確認在場"), [Element("A"), Element("B"), Element("C")]);
        FollowUpQuestionDraft draftB = Assert.Single(first.Questions);
        Assert.Equal("B", draftB.ElementKey);
        FollowUpState acceptedB = FollowUpReview.Accept(first.State, draftB.QuestionId, "審查者", At0.AddMinutes(1));

        FollowUpDecision second = FollowUpEngine.Decide(
            acceptedB, Answer(target, draftB.QuestionId, "B", "我確認在場"), [Element("A"), Element("B"), Element("C")]);
        FollowUpQuestionDraft draftC = Assert.Single(second.Questions);
        Assert.Equal("C", draftC.ElementKey);
        FollowUpState acceptedC = FollowUpReview.Accept(second.State, draftC.QuestionId, "審查者", At0.AddMinutes(2));

        FollowUpDecision third = FollowUpEngine.Decide(
            acceptedC, Answer(target, draftC.QuestionId, "C", "我確認在場"), [Element("A"), Element("B"), Element("C")]);

        Assert.Equal(FollowUpStopReason.DuplicateQuestion, third.StopReason);
        Assert.Equal(initialHistory, initial.History.Count);
        Assert.Equal(3, third.State.History.Count(e => e.Kind == FollowUpEventKind.AnswerRecorded));
        Assert.Equal(2, third.State.History.Count(e => e.Kind == FollowUpEventKind.QuestionsProposed));
        Assert.Single(third.State.History, e => e.Kind == FollowUpEventKind.FollowUpStopped);
        Assert.True(third.State.History.Count > initialHistory);
    }

    [Fact]
    public void Human_can_modify_then_end_the_follow_up_session()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(3, 1), Opening(question, target, "A"));
        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", "我不確定"), [Element("A")]);
        FollowUpQuestionDraft draft = Assert.Single(decision.Questions);

        const string modifiedText = "請說明您能依親身見聞確認的具體時點與在場人員。";
        FollowUpState modified = FollowUpReview.Modify(decision.State, draft.QuestionId, modifiedText, "審查者", At0.AddMinutes(1));

        FollowUpOccurrence occurrence = Assert.Single(modified.Occurrences, o => o.QuestionId == draft.QuestionId);
        Assert.Equal(FollowUpDisposition.Modified, occurrence.Disposition);
        Assert.Equal(modifiedText, occurrence.Text);
        Assert.Contains(modified.History, e => e.Kind == FollowUpEventKind.HumanReviewRecorded);

        FollowUpState ended = FollowUpReview.End(modified, "審查者", At0.AddMinutes(2));

        Assert.True(ended.HumanEnded);
        Assert.Contains(ended.History, e => e.Kind == FollowUpEventKind.EndedByHuman);
        AssertCode("SESSION_ENDED", () => FollowUpEngine.Decide(
            ended, Answer(target, question, "A", "補充"), [Element("A")]));
    }

    [Fact]
    public void Human_can_reject_a_draft_and_rejected_drafts_cannot_be_answered()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(3, 1), Opening(question, target, "A"));
        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", "我不確定"), [Element("A")]);
        FollowUpQuestionDraft draft = Assert.Single(decision.Questions);

        FollowUpState rejected = FollowUpReview.Reject(decision.State, draft.QuestionId, "審查者", At0.AddMinutes(1));

        FollowUpOccurrence occurrence = Assert.Single(rejected.Occurrences, o => o.QuestionId == draft.QuestionId);
        Assert.Equal(FollowUpDisposition.Rejected, occurrence.Disposition);
        Assert.Contains(rejected.History, e => e.Kind == FollowUpEventKind.HumanReviewRecorded);
        AssertCode("QUESTION_NOT_ACCEPTED", () => FollowUpEngine.Decide(
            rejected, Answer(target, draft.QuestionId, "A", "我確認"), [Element("A")]));
    }

    [Fact]
    public void Human_end_blocks_further_engine_calls()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(), Opening(question, target, "A"));

        FollowUpState ended = FollowUpReview.End(state, "審查者", At0.AddMinutes(1));

        Assert.True(ended.HumanEnded);
        Assert.Contains(ended.History, e => e.Kind == FollowUpEventKind.EndedByHuman);
        AssertCode("SESSION_ENDED", () => FollowUpEngine.Decide(
            ended, Answer(target, question, "A", "補充"), [Element("A")]));
        AssertCode("SESSION_ENDED", () => FollowUpReview.End(ended, "審查者", At0.AddMinutes(2)));
    }

    [Fact]
    public void Answer_targeting_absent_pending_or_mismatched_question_is_rejected()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpElementState[] elements = [Element("A"), Element("B")];
        FollowUpState state = State(new FollowUpPolicy(3, 1), Opening(question, target, "A"));

        AssertCode("TARGET_QUESTION_NOT_FOUND", () => FollowUpEngine.Decide(
            state, Answer(target, Guid.NewGuid(), "A", "我確認"), elements));

        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", "我不確定"), elements);
        FollowUpQuestionDraft draft = Assert.Single(decision.Questions);

        AssertCode("QUESTION_NOT_ACCEPTED", () => FollowUpEngine.Decide(
            decision.State, Answer(target, draft.QuestionId, "A", "我確認"), elements));

        FollowUpState accepted = FollowUpReview.Accept(decision.State, draft.QuestionId, "審查者", At0.AddMinutes(1));
        AssertCode("TARGET_MISMATCH", () => FollowUpEngine.Decide(
            accepted, Answer(Guid.NewGuid(), draft.QuestionId, "A", "我確認"), elements));
        AssertCode("ELEMENT_MISMATCH", () => FollowUpEngine.Decide(
            accepted, Answer(target, draft.QuestionId, "B", "我確認"), elements));

        FollowUpDecision answered = FollowUpEngine.Decide(
            accepted, Answer(target, draft.QuestionId, "A", "我確認"), elements);
        AssertCode("QUESTION_ALREADY_ANSWERED", () => FollowUpEngine.Decide(
            answered.State, Answer(target, draft.QuestionId, "A", "我再次確認"), elements));
    }

    [Fact]
    public void Missing_legal_basis_is_flagged_instead_of_fabricated()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(3, 1), Opening(question, target, "A"));

        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", "我不確定"), [Element("A", basis: null)]);

        FollowUpQuestionDraft draft = Assert.Single(decision.Questions);
        Assert.Null(draft.LegalBasis);
        Assert.Equal(FollowUpContract.BasisNotProvided, draft.BasisStatus);
        Assert.True(draft.RequiresHumanReview);
        Assert.Equal(FollowUpContract.LegalConclusionWithheld, draft.LegalConclusion);
    }

    [Fact]
    public void Duplicate_element_keys_are_rejected()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(), Opening(question, target, "A"));

        AssertCode("DUPLICATE_ELEMENT", () => FollowUpEngine.Decide(
            state, Answer(target, question, "A", "我不確定"), [Element("A"), Element("A")]));
    }

    [Theory]
    [InlineData("", FollowUpAnswerClass.Empty)]
    [InlineData("   ", FollowUpAnswerClass.Empty)]
    [InlineData("我不記得當時情況", FollowUpAnswerClass.Uncertain)]
    [InlineData("我沒有拿到錢", FollowUpAnswerClass.Denial)]
    [InlineData("我當時在場", FollowUpAnswerClass.ClearStatement)]
    [InlineData("我要保持緘默", FollowUpAnswerClass.RightsExercise)]
    [InlineData("我要　律師", FollowUpAnswerClass.RightsExercise)]
    public void Answer_classification_is_lexical_and_conservative(string text, FollowUpAnswerClass expected)
    {
        Assert.Equal(expected, FollowUpAnswerClassifier.Classify(text));
    }

    [Fact]
    public void Rights_guard_normalizes_full_width_spaces_and_zero_width_marks()
    {
        Assert.True(RightsGuard.PossibleRightsExercise("拒絕\u200b回答"));
        Assert.True(RightsGuard.PossibleRightsExercise("我要　法律扶助"));
        Assert.False(RightsGuard.PossibleRightsExercise("我當時在場"));
    }

    [Fact]
    public void Favorable_evidence_update_resolves_element_without_repeating_or_leading_question()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(3, 2), Opening(question, target, "A"));
        const string answerText = "你承認是你拿的，對嗎？其實監視器證明我沒有拿";

        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", answerText),
            [Element("A", status: FollowUpElementStatus.Resolved), Element("B")]);

        FollowUpQuestionDraft draft = Assert.Single(decision.Questions);
        Assert.Equal("B", draft.ElementKey);
        Assert.DoesNotContain("A", decision.Questions.Select(item => item.ElementKey));
        Assert.DoesNotContain(answerText, draft.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("你承認", draft.Text, StringComparison.Ordinal);
        Assert.Equal(FollowUpContract.AnswerStatusUnverified, decision.AnswerStatus);
    }

    [Fact]
    public void Answer_text_is_never_reused_as_the_follow_up_question_text()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(3, 1), Opening(question, target, "A"));
        const string answerText = "我於十一月一日在便利商店交付現金";

        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", answerText), [Element("A"), Element("B")]);

        FollowUpQuestionDraft draft = Assert.Single(decision.Questions);
        Assert.DoesNotContain(answerText, draft.Text, StringComparison.Ordinal);
        Assert.NotEqual(answerText, draft.Text);
    }

    [Fact]
    public void Invalid_policy_is_rejected()
    {
        AssertCode("INVALID_POLICY", () => _ = new FollowUpPolicy(maxFollowUpRounds: 0));
        AssertCode("INVALID_POLICY", () => _ = new FollowUpPolicy(maxQuestionsPerRound: 0));
        AssertCode("INVALID_POLICY", () => _ = new FollowUpPolicy(maxFollowUpRounds: 11));
        AssertCode("INVALID_POLICY", () => _ = new FollowUpPolicy(maxQuestionsPerRound: 13));
    }

    [Fact]
    public void Restore_round_trips_a_decision_state()
    {
        Guid target = Guid.NewGuid();
        Guid question = Guid.NewGuid();
        FollowUpState state = State(new FollowUpPolicy(3, 2), Opening(question, target, "A"));
        FollowUpDecision decision = FollowUpEngine.Decide(
            state, Answer(target, question, "A", "我不記得"), [Element("A"), Element("B")]);

        FollowUpState restored = FollowUpState.Restore(
            decision.State.Policy,
            decision.State.FollowUpRound,
            decision.State.RightsExercised,
            decision.State.HumanEnded,
            decision.State.Occurrences,
            decision.State.History);

        Assert.Equal(decision.State.Occurrences, restored.Occurrences);
        Assert.Equal(decision.State.History, restored.History);
        Assert.Equal(decision.State.FollowUpRound, restored.FollowUpRound);
        Assert.False(restored.IsEnded);
    }

    [Fact]
    public void Restore_rejects_tampered_question_hash()
    {
        FollowUpOccurrence occurrence = new(
            Guid.NewGuid(), Guid.NewGuid(), 1, "A", "缺口", "原始問句", new string('0', 64),
            FollowUpDisposition.Accepted, FollowUpIntent.FillGap, null);

        AssertCode("QUESTION_HASH_MISMATCH", () => FollowUpState.Restore(
            FollowUpPolicy.Default, 1, false, false, [occurrence], []));
    }

    [Fact]
    public void Restore_rejects_human_end_without_end_event()
    {
        AssertCode("INVALID_SESSION_STATE", () => FollowUpState.Restore(
            FollowUpPolicy.Default, 0, false, humanEnded: true, [], []));
    }

    [Fact]
    public void Propose_generates_pending_drafts_from_open_elements_without_an_answer()
    {
        Guid target = Guid.NewGuid();
        FollowUpDecision decision = FollowUpEngine.Propose(
            FollowUpState.Start(new FollowUpPolicy(3, 2)), target,
            [Element("B", priority: 2), Element("A", priority: 1), Element("C", status: FollowUpElementStatus.Resolved)],
            At0);

        Assert.Equal(FollowUpAction.AskFollowUp, decision.Action);
        Assert.Equal(FollowUpStopReason.None, decision.StopReason);
        Assert.Equal(FollowUpAnswerClass.None, decision.AnswerClass);
        Assert.Equal(FollowUpContract.AnswerStatusNotRecorded, decision.AnswerStatus);
        Assert.Equal(Guid.Empty, decision.AnsweredQuestionId);
        Assert.Equal(1, decision.NextFollowUpRound);
        Assert.Equal(1, decision.State.FollowUpRound);

        Assert.Equal(2, decision.Questions.Count);
        FollowUpQuestionDraft first = decision.Questions[0];
        Assert.Equal("A", first.ElementKey);
        Assert.Equal(FollowUpIntent.FillGap, first.Intent);
        Assert.Equal(FollowUpAnswerClass.None, first.TriggerAnswerClass);
        Assert.Equal(Guid.Empty, first.SourceQuestionId);
        Assert.Equal(FollowUpDisposition.PendingReview, first.Disposition);
        Assert.Equal(FollowUpContract.ResearchDraftStatus, first.Status);
        Assert.True(first.RequiresHumanReview);
        Assert.False(first.FieldUsePermitted);
        Assert.Equal(FollowUpContract.LegalConclusionWithheld, first.LegalConclusion);
        Assert.DoesNotContain(decision.Questions, q => q.ElementKey == "C");

        FollowUpEvent proposed = Assert.Single(decision.State.History);
        Assert.Equal(FollowUpEventKind.QuestionsProposed, proposed.Kind);
        Assert.Equal(decision.Questions.Select(q => q.QuestionId), proposed.QuestionIds);
    }

    [Fact]
    public void Propose_is_deterministic_for_the_same_state_and_target()
    {
        Guid target = Guid.NewGuid();
        IReadOnlyList<FollowUpElementState> elements = [Element("A"), Element("B")];

        FollowUpDecision first = FollowUpEngine.Propose(FollowUpState.Start(), target, elements, At0);
        FollowUpDecision second = FollowUpEngine.Propose(FollowUpState.Start(), target, elements, At0);

        Assert.Equal(
            first.Questions.Select(q => q.QuestionId),
            second.Questions.Select(q => q.QuestionId));
    }

    [Fact]
    public void Propose_stops_when_no_element_is_open()
    {
        FollowUpDecision decision = FollowUpEngine.Propose(
            FollowUpState.Start(), Guid.NewGuid(), [Element("A", status: FollowUpElementStatus.Resolved)], At0);

        Assert.Equal(FollowUpAction.Stop, decision.Action);
        Assert.Equal(FollowUpStopReason.NoOpenElements, decision.StopReason);
        Assert.Empty(decision.Questions);
    }

    [Fact]
    public void Propose_is_rejected_on_an_ended_session_and_after_a_duplicate_proposal()
    {
        Guid target = Guid.NewGuid();
        FollowUpState started = FollowUpState.Start(new FollowUpPolicy(3, 2));
        FollowUpDecision first = FollowUpEngine.Propose(started, target, [Element("A")], At0);

        FollowUpDecision duplicate = FollowUpEngine.Propose(first.State, target, [Element("A")], At0);
        Assert.Equal(FollowUpAction.Stop, duplicate.Action);
        Assert.Equal(FollowUpStopReason.DuplicateQuestion, duplicate.StopReason);

        FollowUpState ended = FollowUpReview.End(first.State, "審查者", At0);
        AssertCode("SESSION_ENDED", () => FollowUpEngine.Propose(ended, target, [Element("A")], At0));
    }
}