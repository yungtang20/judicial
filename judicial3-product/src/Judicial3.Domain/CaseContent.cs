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

public enum ParticipantRole { Victim, Suspect, Witness, Other }

public enum FactConfidence { Asserted, Corroborated, Disputed, Unknown }

public sealed record Participant(ParticipantId Id, CaseId CaseId, string Name, ParticipantRole Role, IReadOnlyList<string> Aliases);

public sealed record FactRecord(FactId Id, CaseId CaseId, string Text, FactConfidence Confidence, IReadOnlyList<SourceReference> Sources);

public sealed record QuestionRecord(QuestionId Id, CaseId CaseId, ParticipantId Target, string Text, string Purpose, IReadOnlyList<SourceReference> Sources, DraftState Review);

public sealed record AnswerRecord(AnswerId Id, CaseId CaseId, QuestionId QuestionId, string Text, DateTimeOffset RecordedAt);

public sealed class CaseContent
{
    private readonly List<Participant> participants = [];
    private readonly List<FactRecord> facts = [];
    private readonly List<QuestionRecord> questions = [];
    private readonly List<AnswerRecord> answers = [];

    public CaseId CaseId { get; }
    public IReadOnlyList<Participant> Participants => participants.ToArray();
    public IReadOnlyList<FactRecord> Facts => facts.ToArray();
    public IReadOnlyList<QuestionRecord> Questions => questions.ToArray();
    public IReadOnlyList<AnswerRecord> Answers => answers.ToArray();

    public CaseContent(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        CaseId = caseId;
    }

    public Participant AddParticipant(string name, ParticipantRole role, IEnumerable<string>? aliases = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var participant = new Participant(ParticipantId.New(), CaseId, name, role, (aliases ?? []).ToArray());
        participants.Add(participant);
        return participant;
    }

    public FactRecord AddFact(string text, FactConfidence confidence, IEnumerable<SourceReference> sources)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(sources);
        var list = sources.ToArray();
        if (list.Length == 0) throw new ArgumentException("A fact requires at least one source reference.", nameof(sources));
        foreach (var reference in list)
            if (reference.SourceId.Value == Guid.Empty) throw new ArgumentException("Source reference is required.", nameof(sources));
        var fact = new FactRecord(FactId.New(), CaseId, text, confidence, list);
        facts.Add(fact);
        return fact;
    }

    public QuestionRecord AddQuestion(ParticipantId target, string text, string purpose, IEnumerable<SourceReference> sources)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        if (!participants.Any(p => p.Id == target)) throw new InvalidOperationException("Question target is not a participant of this case.");
        var list = (sources ?? []).ToArray();
        var question = new QuestionRecord(QuestionId.New(), CaseId, target, text, purpose, list, DraftState.Draft);
        questions.Add(question);
        return question;
    }

    public QuestionRecord ReviewQuestion(QuestionId id, bool approve)
    {
        int index = questions.FindIndex(q => q.Id == id);
        if (index < 0) throw new KeyNotFoundException("Question not found in this case.");
        var question = questions[index];
        if (question.Review != DraftState.Draft) throw new InvalidOperationException("Only a draft question can be reviewed.");
        question = question with { Review = approve ? DraftState.Confirmed : DraftState.Rejected };
        questions[index] = question;
        return question;
    }

    public AnswerRecord RecordAnswer(QuestionId questionId, string text, DateTimeOffset recordedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var question = questions.FirstOrDefault(q => q.Id == questionId)
            ?? throw new KeyNotFoundException("Question not found in this case.");
        // 業務裁定（2026-11-11，08-observation #2）：只有人工確認過的問句可記錄回答。
        if (question.Review != DraftState.Confirmed)
            throw new InvalidOperationException(question.Review == DraftState.Rejected
                ? "A rejected question cannot be answered."
                : "問句需先人工確認");
        var answer = new AnswerRecord(AnswerId.New(), CaseId, questionId, text, recordedAt);
        answers.Add(answer);
        return answer;
    }
}
