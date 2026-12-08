namespace Judicial3.Domain;

public readonly record struct ParticipantId
{
    public Guid Value { get; }
    public ParticipantId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Participant ID is required.", nameof(value));
    public static ParticipantId New() => new(Guid.NewGuid());
}

public readonly record struct FactId
{
    public Guid Value { get; }
    public FactId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Fact ID is required.", nameof(value));
    public static FactId New() => new(Guid.NewGuid());
}

public readonly record struct QuestionId
{
    public Guid Value { get; }
    public QuestionId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Question ID is required.", nameof(value));
    public static QuestionId New() => new(Guid.NewGuid());
}

public readonly record struct AnswerId
{
    public Guid Value { get; }
    public AnswerId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Answer ID is required.", nameof(value));
    public static AnswerId New() => new(Guid.NewGuid());
}

public enum ParticipantRole { Victim, Complainant, Suspect, Witness, InterestedParty, Other }

/// <summary>問句處理狀態：草稿→已採用→已略過／已拒絕；來源前進後轉為 STALE。</summary>
public enum QuestionStatus { Draft, Adopted, Skipped, Rejected, Stale }

/// <summary>單一問句要素：對應的犯罪構成要件、待查明事實、法條依據。</summary>
public sealed record QuestionElement(
    string Element,            // 對應的構成要件
    string? FactToAscertain,   // 待查明事實
    string? LegalBasis,        // 法條依據（如 中華民國刑法#339#1）
    string? ArticleKey,        // 凍結法源鍵（已核驗時）
    string? LawVersionId,      // 法源版本
    bool ElementVerified);      // 要件是否已核驗成立；false 表示待查

public enum FactConfidence { Asserted, Corroborated, Disputed, Unknown }

/// <summary>四類事實：已知事實／當事人陳述／AI 推論／未知。AI 只能產生推論與未知；回答只到陳述。</summary>
public enum FactKind { Unknown, KnownFact, PartyStatement, AiInference }

/// <summary>來源種類：敘事（案情輸入）或陳述（由回答經人工確認後追加）。</summary>
public enum SourceKind { Narrative, Statement }

public sealed record Participant(ParticipantId Id, CaseId CaseId, string Name, ParticipantRole Role, IReadOnlyList<string> Aliases);

public sealed record FactRecord(FactId Id, CaseId CaseId, string Text, FactConfidence Confidence, IReadOnlyList<SourceReference> Sources, FactKind Kind = FactKind.Unknown);

public sealed record QuestionRecord(
    QuestionId Id,
    CaseId CaseId,
    ParticipantId Target,
    ParticipantId? CreatedBy,
    string Text,
    string Purpose,
    IReadOnlyList<SourceReference> Sources,
    DraftState Review,
    QuestionStatus Status = QuestionStatus.Draft,
    IReadOnlyList<QuestionElement>? Elements = null,
    int Round = 1,
    int? FollowUpRound = null);

public sealed record AnswerRecord(AnswerId Id, CaseId CaseId, QuestionId QuestionId, ParticipantId? RespondentId, string Text, DateTimeOffset RecordedAt);

public sealed class CaseContent
{
    private readonly List<Participant> participants = [];
    private readonly List<FactRecord> facts = [];
    private readonly List<QuestionRecord> questions = [];
    private readonly List<AnswerRecord> answers = [];
    private readonly List<CandidateOffense> candidateOffenses = [];

    public CaseId CaseId { get; }
    public IReadOnlyList<Participant> Participants => participants.ToArray();
    public IReadOnlyList<FactRecord> Facts => facts.ToArray();
    public IReadOnlyList<QuestionRecord> Questions => questions.ToArray();
    public IReadOnlyList<AnswerRecord> Answers => answers.ToArray();
    public IReadOnlyList<CandidateOffense> CandidateOffenses => candidateOffenses.ToArray();

    public CaseContent(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        CaseId = caseId;
    }

    public Participant AddParticipant(string name, ParticipantRole role, IReadOnlyList<string> aliases)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(aliases);
        var participant = new Participant(ParticipantId.New(), CaseId, name, role, aliases);
        participants.Add(participant);
        return participant;
    }

    public FactRecord AddFact(string text, FactConfidence confidence, IEnumerable<SourceReference> sources, FactKind kind = FactKind.Unknown)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count() == 0) throw new ArgumentException("A fact requires at least one source reference.", nameof(sources));
        var fact = new FactRecord(FactId.New(), CaseId, text, confidence, sources.ToArray(), kind);
        facts.Add(fact);
        return fact;
    }

    public QuestionRecord AddQuestion(ParticipantId target, ParticipantId? createdBy, string text, string purpose, IEnumerable<SourceReference> sources,
        QuestionStatus status = QuestionStatus.Draft, IReadOnlyList<QuestionElement>? elements = null, int round = 1, int? followUpRound = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        ArgumentNullException.ThrowIfNull(sources);
        if (target.Value == Guid.Empty) throw new ArgumentException("Participant ID is required.", nameof(target));
        if (!participants.Any(p => p.Id == target)) throw new InvalidOperationException("Question target is not a participant of this case.");
        foreach (var source in sources)
        {
            if (source.SourceId.Value == Guid.Empty) throw new ArgumentException("Source ID is required.", nameof(source.SourceId));
            if (source.Revision <= 0) throw new ArgumentOutOfRangeException(nameof(source.Revision));
        }
        if (round < 1) throw new ArgumentOutOfRangeException(nameof(round));
        var question = new QuestionRecord(QuestionId.New(), CaseId, target, createdBy, text, purpose, sources.ToArray(), DraftState.Draft, status, elements ?? [], round, followUpRound);
        questions.Add(question);
        return question;
    }

    public QuestionRecord ReviewQuestion(QuestionId questionId, bool approve)
    {
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        int index = questions.FindIndex(q => q.Id == questionId);
        if (index < 0) throw new KeyNotFoundException("Question not found in this case.");
        var question = questions[index];
        if (question.Review != DraftState.Draft) throw new InvalidOperationException("Question is already reviewed.");
        question = question with { Review = approve ? DraftState.Confirmed : DraftState.Rejected };
        questions[index] = question;
        return question;
    }

    public AnswerRecord RecordAnswer(QuestionId questionId, ParticipantId? respondentId, string text, DateTimeOffset recordedAt)
    {
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var questionIndex = questions.FindIndex(q => q.Id == questionId);
        if (questionIndex < 0) throw new KeyNotFoundException("Question not found in this case.");
        if (questions[questionIndex].Review != DraftState.Confirmed) throw new InvalidOperationException("問句需先人工確認");
        var answer = new AnswerRecord(AnswerId.New(), CaseId, questionId, respondentId, text, recordedAt);
        answers.Add(answer);
        return answer;
    }

    public CandidateOffense AddCandidateOffense(string offense, string? status, string? reasonsFor, string? reasonsAgainst, DateTimeOffset recordedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(offense);
        if (status is not null and not "true" and not "false" and not "unknown")
            throw new ArgumentException("Status must be true, false or unknown.", nameof(status));
        var candidate = new CandidateOffense(CandidateOffenseId.New().Value, CaseId.Value, offense, status, reasonsFor, reasonsAgainst,
            OffenseDisposition.Undecided, recordedAt, null, null, null, null, null, null);
        candidateOffenses.Add(candidate);
        return candidate;
    }

    public CandidateOffense AdoptCandidateOffense(Guid id, DateTimeOffset adoptedAt, string? adoptedBy)
    {
        var index = candidateOffenses.FindIndex(c => c.Id == id);
        if (index < 0) throw new KeyNotFoundException("Candidate offense not found in this case.");
        var candidate = candidateOffenses[index];
        if (candidate.Disposition == OffenseDisposition.Adopted) throw new InvalidOperationException("Candidate offense is already adopted.");
        candidate = candidate with { Disposition = OffenseDisposition.Adopted, AdoptedAt = adoptedAt, AdoptedBy = adoptedBy };
        candidateOffenses[index] = candidate;
        return candidate;
    }

    public CandidateOffense ExcludeCandidateOffense(Guid id, DateTimeOffset excludedAt, string? excludedBy)
    {
        var index = candidateOffenses.FindIndex(c => c.Id == id);
        if (index < 0) throw new KeyNotFoundException("Candidate offense not found in this case.");
        var candidate = candidateOffenses[index];
        if (candidate.Disposition == OffenseDisposition.Excluded) throw new InvalidOperationException("Candidate offense is already excluded.");
        candidate = candidate with { Disposition = OffenseDisposition.Excluded, ExcludedAt = excludedAt, ExcludedBy = excludedBy };
        candidateOffenses[index] = candidate;
        return candidate;
    }

    public CandidateOffense RestoreCandidateOffense(Guid id, DateTimeOffset restoredAt, string? restoredBy)
    {
        var index = candidateOffenses.FindIndex(c => c.Id == id);
        if (index < 0) throw new KeyNotFoundException("Candidate offense not found in this case.");
        var candidate = candidateOffenses[index];
        if (candidate.Disposition != OffenseDisposition.Excluded) throw new InvalidOperationException("Only an excluded candidate offense can be restored.");
        candidate = candidate with { Disposition = OffenseDisposition.Restored, RestoredAt = restoredAt, RestoredBy = restoredBy };
        candidateOffenses[index] = candidate;
        return candidate;
    }
}

/// <summary>多重程序身分指派（票 03 契約）。</summary>
public sealed record RoleAssignmentRecord(
    string AssignmentId,
    Guid CaseId,
    Guid ParticipantId,
    string RoleCode,
    string EffectiveFrom,
    string? EffectiveTo,
    string BasisKind,
    string BasisRef,
    string RecordedAt,
    string? Note);