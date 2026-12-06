using System.Linq;
using System.Globalization;
using System.Text.Json;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

public sealed partial class SourceStore
{
    private void Migrate3To4()
    {
        string backup = databasePath + ".migrate-v3-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV4 + "PRAGMA user_version = 4;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public Participant AddParticipant(CaseId id, string name, ParticipantRole role, IReadOnlyList<string> aliases)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(aliases);
        var participant = new Participant(ParticipantId.New(), id, name, role, aliases);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO participant(id, case_id, name, role, aliases) SELECT $id, id, $name, $role, $aliases FROM case_record WHERE id = $case";
        command.Parameters.AddWithValue("$id", participant.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$role", role.ToString());
        command.Parameters.AddWithValue("$aliases", JsonSerializer.Serialize(aliases));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Case not found.");
        return participant;
    }

    public IReadOnlyList<Participant> ListParticipants(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, name, role, aliases FROM participant WHERE case_id = $case ORDER BY rowid";
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<Participant>();
        while (reader.Read())
            result.Add(new Participant(new ParticipantId(Guid.Parse(reader.GetString(0))), id, reader.GetString(1), Enum.Parse<ParticipantRole>(reader.GetString(2)), JsonSerializer.Deserialize<string[]>(reader.GetString(3)) ?? []));
        return result.AsReadOnly();
    }

    public FactRecord AddFact(CaseId id, string text, FactConfidence confidence, IReadOnlyList<SourceReference> sources)
        => AddFact(id, text, confidence, FactKind.Unknown, sources);

    public FactRecord AddFact(CaseId id, string text, FactConfidence confidence, FactKind kind, IReadOnlyList<SourceReference> sources)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count == 0) throw new ArgumentException("A fact requires at least one source reference.", nameof(sources));
        // 當事人陳述不得在同一筆直接升格為「已補強」；補強須另立已知事實並保留原陳述。
        if (kind == FactKind.PartyStatement && confidence == FactConfidence.Corroborated)
            throw new ArgumentException("A party statement cannot be recorded as corroborated.", nameof(confidence));
        foreach (var reference in sources) VerifySourceQuote(id, reference.SourceId, reference.Revision, reference.Start, reference.Length);
        var fact = new FactRecord(FactId.New(), id, text, confidence, sources, kind);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO fact(id, case_id, content, confidence, kind) VALUES ($id, $case, $content, $confidence, $kind)";
        insert.Parameters.AddWithValue("$id", fact.Id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$content", text);
        insert.Parameters.AddWithValue("$confidence", confidence.ToString());
        insert.Parameters.AddWithValue("$kind", kind.ToString());
        insert.ExecuteNonQuery();
        foreach (var reference in sources)
        {
            using var link = connection.CreateCommand();
            link.Transaction = transaction;
            link.CommandText = "INSERT INTO fact_source(fact_id, source_id, revision, start, length) VALUES ($fact, $source, $revision, $start, $length)";
            link.Parameters.AddWithValue("$fact", fact.Id.Value.ToString("D"));
            link.Parameters.AddWithValue("$source", reference.SourceId.Value.ToString("D"));
            link.Parameters.AddWithValue("$revision", reference.Revision);
            link.Parameters.AddWithValue("$start", reference.Start);
            link.Parameters.AddWithValue("$length", reference.Length);
            link.ExecuteNonQuery();
        }
        transaction.Commit();
        return fact;
    }

    public IReadOnlyList<FactRecord> ListFacts(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT f.id, f.content, f.confidence, f.kind, s.source_id, s.revision, s.start, s.length
            FROM fact f LEFT JOIN fact_source s ON s.fact_id = f.id
            WHERE f.case_id = $case ORDER BY f.rowid, s.rowid
            """;
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<FactRecord>();
        while (reader.Read())
        {
            var factId = new FactId(Guid.Parse(reader.GetString(0)));
            var sources = new List<SourceReference>();
            if (!reader.IsDBNull(4))
                sources.Add(new SourceReference(new SourceId(Guid.Parse(reader.GetString(4))), reader.GetInt64(5), reader.GetInt32(6), reader.GetInt32(7)));
            var existing = result.FindIndex(f => f.Id == factId);
            if (existing < 0)
                result.Add(new FactRecord(factId, id, reader.GetString(1), Enum.Parse<FactConfidence>(reader.GetString(2)), sources, Enum.Parse<FactKind>(reader.GetString(3))));
            else
                result[existing] = result[existing] with { Sources = result[existing].Sources.Concat(sources).ToArray() };
        }
        return result.AsReadOnly();
    }

    public QuestionRecord AddQuestion(CaseId id, ParticipantId target, ParticipantId? createdBy, string text, string purpose, IReadOnlyList<SourceReference> sources)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (target.Value == Guid.Empty) throw new ArgumentException("Participant ID is required.", nameof(target));
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        ArgumentNullException.ThrowIfNull(sources);
        foreach (var reference in sources) VerifySourceQuote(id, reference.SourceId, reference.Revision, reference.Start, reference.Length);
        var question = new QuestionRecord(QuestionId.New(), id, target, createdBy, text, purpose, sources, DraftState.Draft);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var exists = connection.CreateCommand();
        exists.Transaction = transaction;
        exists.CommandText = "SELECT COUNT(1) FROM participant WHERE id = $p AND case_id = $case";
        exists.Parameters.AddWithValue("$p", target.Value.ToString("D"));
        exists.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        if ((long)(exists.ExecuteScalar() ?? 0L) != 1) throw new InvalidOperationException("Question target is not a participant of this case.");
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO question(id, case_id, participant_id, content, purpose, review, origin, created_at, source_revision, created_by)
            VALUES ($id, $case, $participant, $content, $purpose, 'Draft', 'Manual', $createdAt, $sourceRevision, $createdBy)
            """;
        insert.Parameters.AddWithValue("$id", question.Id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$participant", target.Value.ToString("D"));
        insert.Parameters.AddWithValue("$content", text);
        insert.Parameters.AddWithValue("$purpose", purpose);
        insert.Parameters.AddWithValue("$createdBy", createdBy is { } cb ? cb.Value.ToString("D") : DBNull.Value);
        insert.Parameters.AddWithValue("$createdAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        insert.Parameters.AddWithValue("$sourceRevision", sources.Select(s => s.Revision).DefaultIfEmpty(1L).Min());
        insert.ExecuteNonQuery();
        foreach (var reference in sources)
        {
            using var link = connection.CreateCommand();
            link.Transaction = transaction;
            link.CommandText = "INSERT INTO question_source(question_id, source_id, revision, start, length) VALUES ($q, $source, $revision, $start, $length)";
            link.Parameters.AddWithValue("$q", question.Id.Value.ToString("D"));
            link.Parameters.AddWithValue("$source", reference.SourceId.Value.ToString("D"));
            link.Parameters.AddWithValue("$revision", reference.Revision);
            link.Parameters.AddWithValue("$start", reference.Start);
            link.Parameters.AddWithValue("$length", reference.Length);
            link.ExecuteNonQuery();
        }
        transaction.Commit();
        return question;
    }

    public void ReviewQuestion(CaseId id, QuestionId questionId, bool approve)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "UPDATE question SET review = $review WHERE id = $q AND case_id = $case AND review = 'Draft'";
        command.Parameters.AddWithValue("$review", approve ? "Confirmed" : "Rejected");
        command.Parameters.AddWithValue("$q", questionId.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Question missing or already reviewed.");
        transaction.Commit();
    }

    public IReadOnlyList<QuestionRecord> ListQuestions(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT q.id, q.participant_id, q.content, q.purpose, q.review, q.created_by,
                   s.source_id, s.revision, s.start, s.length
            FROM question q LEFT JOIN question_source s ON s.question_id = q.id
            WHERE q.case_id = $case ORDER BY q.rowid, s.rowid
            """;
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<QuestionRecord>();
        while (reader.Read())
        {
            var questionId = new QuestionId(Guid.Parse(reader.GetString(0)));
            var sources = new List<SourceReference>();
            if (!reader.IsDBNull(6))
                sources.Add(new SourceReference(new SourceId(Guid.Parse(reader.GetString(6))), reader.GetInt64(7), reader.GetInt32(8), reader.GetInt32(9)));
            var existing = result.FindIndex(q => q.Id == questionId);
            if (existing < 0)
                result.Add(new QuestionRecord(questionId, id, new ParticipantId(Guid.Parse(reader.GetString(1))), reader.IsDBNull(5) ? null : new ParticipantId(Guid.Parse(reader.GetString(5))), reader.GetString(2), reader.GetString(3), sources, Enum.Parse<DraftState>(reader.GetString(4))));
            else
                result[existing] = result[existing] with { Sources = result[existing].Sources.Concat(sources).ToArray() };
        }
        return result.AsReadOnly();
    }

    public AnswerRecord RecordAnswer(CaseId id, QuestionId questionId, string text, DateTimeOffset recordedAt, ParticipantId? expectedTarget = null)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var answer = new AnswerRecord(AnswerId.New(), id, questionId, expectedTarget, text, recordedAt);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = "SELECT review, participant_id FROM question WHERE id = $q AND case_id = $case";
        check.Parameters.AddWithValue("$q", questionId.Value.ToString("D"));
        check.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        string? review = null;
        ParticipantId target = default!;
        using (var reader = check.ExecuteReader())
        {
            if (reader.Read())
            {
                review = reader.GetString(0);
                target = new ParticipantId(Guid.Parse(reader.GetString(1)));
            }
        }
        if (review is null) throw new KeyNotFoundException("Question not found in this case.");
        if (review == "Rejected") throw new InvalidOperationException("A rejected question cannot be answered.");
        if (review != "Confirmed") throw new InvalidOperationException("問句需先人工確認");
        if (expectedTarget is { } declared && declared.Value != target.Value)
            throw new InvalidOperationException("回答對象與問句對象不符：請切換為該問句的受詢人。");

        // 順序防線：問句必須已實際提出（asked_at 已設定）才能記錄回答，
        // 不論其為開放式第一題或後續問句。
        using var askedCheck = connection.CreateCommand();
        askedCheck.Transaction = transaction;
        askedCheck.CommandText = "SELECT COUNT(1) FROM question WHERE id = $q AND case_id = $case AND asked_at IS NOT NULL";
        askedCheck.Parameters.AddWithValue("$q", questionId.Value.ToString("D"));
        askedCheck.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        long askedCount = (long)(askedCheck.ExecuteScalar() ?? 0L);
        if (askedCount == 0)
            throw new InvalidOperationException("問句尚未標記為已提出，不得記錄回答。");
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO answer_record(id, case_id, question_id, respondent_id, content, recorded_at) VALUES ($id, $case, $q, $rid, $content, $at)";
        insert.Parameters.AddWithValue("$id", answer.Id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$q", questionId.Value.ToString("D"));
        if (expectedTarget is { } rid)
        {
            insert.Parameters.AddWithValue("$rid", rid.Value.ToString("D"));
        }
        else
        {
            insert.Parameters.AddWithValue("$rid", DBNull.Value);
        }
        insert.Parameters.AddWithValue("$content", text);
        insert.Parameters.AddWithValue("$at", recordedAt.ToString("O", CultureInfo.InvariantCulture));
        insert.ExecuteNonQuery();
        transaction.Commit();
        return answer;
    }

    public IReadOnlyList<AnswerRecord> ListAnswers(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, question_id, respondent_id, content, recorded_at FROM answer_record WHERE case_id = $case ORDER BY rowid";
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<AnswerRecord>();
        while (reader.Read())
            result.Add(new AnswerRecord(new AnswerId(Guid.Parse(reader.GetString(0))), id, new QuestionId(Guid.Parse(reader.GetString(1))), reader.IsDBNull(2) ? null : new ParticipantId(Guid.Parse(reader.GetString(2))), reader.GetString(3), DateTimeOffset.ParseExact(reader.GetString(4), "O", CultureInfo.InvariantCulture)));
        return result.AsReadOnly();
    }

    public IReadOnlyList<QuestionRecord> AcceptAiQuestionBatch(CaseId id, long revision, IReadOnlyList<QuestionRecord> questions, string operationId, string inputDigest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        return AcceptGeneratedQuestionBatch(id, revision, questions, inputDigest, "Ai", operationId);
    }

    public IReadOnlyList<QuestionRecord> AcceptOfflineResearchQuestionBatch(CaseId id, long revision, IReadOnlyList<QuestionRecord> questions, string inputDigest) =>
        AcceptGeneratedQuestionBatch(id, revision, questions, inputDigest, "OfflineResearch", null);

    private IReadOnlyList<QuestionRecord> AcceptGeneratedQuestionBatch(
        CaseId id, long revision, IReadOnlyList<QuestionRecord> questions, string inputDigest, string generationKind, string? operationId)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (revision <= 0) throw new ArgumentException("Case and revision are required.", nameof(id));
        ArgumentNullException.ThrowIfNull(questions);
        if (questions.Count is < 1 or > 12) throw new ArgumentException("A batch must contain 1 to 12 questions.");
        ArgumentException.ThrowIfNullOrWhiteSpace(inputDigest);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        foreach (var question in questions)
        {
            if (question.CaseId != id || question.Review != DraftState.Draft ||
                string.IsNullOrWhiteSpace(question.Text) || string.IsNullOrWhiteSpace(question.Purpose) ||
                question.Sources.Count is < 1 or > 3) throw new ArgumentException("Invalid AI question.");
            using var participant = connection.CreateCommand();
            participant.Transaction = transaction;
            participant.CommandText = "SELECT COUNT(1) FROM participant WHERE id = $p AND case_id = $case";
            participant.Parameters.AddWithValue("$p", question.Target.Value.ToString("D"));
            participant.Parameters.AddWithValue("$case", id.Value.ToString("D"));
            if ((long)(participant.ExecuteScalar() ?? 0L) != 1) throw new InvalidOperationException("Question target is not a participant of this case.");
            foreach (var reference in question.Sources)
            {
                using var source = connection.CreateCommand();
                source.Transaction = transaction;
                source.CommandText = "SELECT content FROM source_record WHERE id = $id AND case_id = $case AND revision = $revision";
                source.Parameters.AddWithValue("$id", reference.SourceId.Value.ToString("D"));
                source.Parameters.AddWithValue("$case", id.Value.ToString("D"));
                source.Parameters.AddWithValue("$revision", reference.Revision);
                if (reference.Revision != revision || source.ExecuteScalar() is not string text)
                    throw new InvalidOperationException("Question source is missing or stale.");
                _ = reference.ExtractFrom(new SourceRecord(reference.SourceId, text, revision, DateTimeOffset.MinValue));
            }
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO question(id, case_id, participant_id, content, purpose, review, origin, created_at, source_revision, created_by, generation_kind)
                VALUES ($id, $case, $participant, $content, $purpose, 'Draft', 'Ai', $createdAt, $sourceRevision, $createdBy, $generationKind)
                """;
            insert.Parameters.AddWithValue("$id", question.Id.Value.ToString("D"));
            insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
            insert.Parameters.AddWithValue("$participant", question.Target.Value.ToString("D"));
            insert.Parameters.AddWithValue("$createdAt", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            insert.Parameters.AddWithValue("$sourceRevision", question.Sources.Select(s => s.Revision).DefaultIfEmpty(1L).Min());
            insert.Parameters.AddWithValue("$content", question.Text);
            insert.Parameters.AddWithValue("$purpose", question.Purpose);
            insert.Parameters.AddWithValue("$createdBy", question.CreatedBy is { } cb ? cb.Value.ToString("D") : DBNull.Value);
            insert.Parameters.AddWithValue("$generationKind", generationKind);
            insert.ExecuteNonQuery();
            foreach (var reference in question.Sources)
            {
                using var link = connection.CreateCommand();
                link.Transaction = transaction;
                link.CommandText = "INSERT INTO question_source(question_id, source_id, revision, start, length) VALUES ($q, $source, $revision, $start, $length)";
                link.Parameters.AddWithValue("$q", question.Id.Value.ToString("D"));
                link.Parameters.AddWithValue("$source", reference.SourceId.Value.ToString("D"));
                link.Parameters.AddWithValue("$revision", reference.Revision);
                link.Parameters.AddWithValue("$start", reference.Start);
                link.Parameters.AddWithValue("$length", reference.Length);
                link.ExecuteNonQuery();
            }
        }
        if (generationKind == "Ai")
        {
            using var complete = connection.CreateCommand();
            complete.Transaction = transaction;
            complete.CommandText = """
                UPDATE ai_operation SET status = 'Completed', completed_at = $at,
                    accepted_artifact_kind = 'question_batch', accepted_artifact_id = $artifact
                WHERE operation_id = $op AND case_id = $case AND source_revision = $revision
                  AND input_digest = $digest AND kind = 'QuestionsGenerate' AND status = 'Pending'
                  AND source_revision = (SELECT revision FROM case_record WHERE id = $case)
                """;
            complete.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            complete.Parameters.AddWithValue("$artifact", JsonSerializer.Serialize(questions.Select(q => q.Id.Value.ToString("D"))));
            complete.Parameters.AddWithValue("$op", operationId);
            complete.Parameters.AddWithValue("$case", id.Value.ToString("D"));
            complete.Parameters.AddWithValue("$revision", revision);
            complete.Parameters.AddWithValue("$digest", inputDigest);
            if (complete.ExecuteNonQuery() != 1) throw new InvalidOperationException("AI operation is no longer valid.");
        }
        transaction.Commit();
        return questions;
    }
}
