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
        command.CommandText = ContentSchemaV4;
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
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count == 0) throw new ArgumentException("A fact requires at least one source reference.", nameof(sources));
        foreach (var reference in sources) VerifySourceQuote(id, reference.SourceId, reference.Revision, reference.Start, reference.Length);
        var fact = new FactRecord(FactId.New(), id, text, confidence, sources);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO fact(id, case_id, content, confidence) VALUES ($id, $case, $content, $confidence)";
        insert.Parameters.AddWithValue("$id", fact.Id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$content", text);
        insert.Parameters.AddWithValue("$confidence", confidence.ToString());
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
            SELECT f.id, f.content, f.confidence, s.source_id, s.revision, s.start, s.length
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
            if (!reader.IsDBNull(3))
                sources.Add(new SourceReference(new SourceId(Guid.Parse(reader.GetString(3))), reader.GetInt64(4), reader.GetInt32(5), reader.GetInt32(6)));
            var existing = result.FindIndex(f => f.Id == factId);
            if (existing < 0)
                result.Add(new FactRecord(factId, id, reader.GetString(1), Enum.Parse<FactConfidence>(reader.GetString(2)), sources));
            else
                result[existing] = result[existing] with { Sources = result[existing].Sources.Concat(sources).ToArray() };
        }
        return result.AsReadOnly();
    }

    public QuestionRecord AddQuestion(CaseId id, ParticipantId target, string text, string purpose, IReadOnlyList<SourceReference> sources)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (target.Value == Guid.Empty) throw new ArgumentException("Participant ID is required.", nameof(target));
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        ArgumentNullException.ThrowIfNull(sources);
        foreach (var reference in sources) VerifySourceQuote(id, reference.SourceId, reference.Revision, reference.Start, reference.Length);
        var question = new QuestionRecord(QuestionId.New(), id, target, text, purpose, sources, DraftState.Draft);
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
        insert.CommandText = "INSERT INTO question(id, case_id, participant_id, content, purpose, review) VALUES ($id, $case, $participant, $content, $purpose, 'Draft')";
        insert.Parameters.AddWithValue("$id", question.Id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$participant", target.Value.ToString("D"));
        insert.Parameters.AddWithValue("$content", text);
        insert.Parameters.AddWithValue("$purpose", purpose);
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
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE question SET review = $review WHERE id = $q AND case_id = $case AND review = 'Draft'";
        command.Parameters.AddWithValue("$review", approve ? "Confirmed" : "Rejected");
        command.Parameters.AddWithValue("$q", questionId.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Question missing or already reviewed.");
    }

    public IReadOnlyList<QuestionRecord> ListQuestions(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT q.id, q.participant_id, q.content, q.purpose, q.review, s.source_id, s.revision, s.start, s.length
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
            if (!reader.IsDBNull(5))
                sources.Add(new SourceReference(new SourceId(Guid.Parse(reader.GetString(5))), reader.GetInt64(6), reader.GetInt32(7), reader.GetInt32(8)));
            var existing = result.FindIndex(q => q.Id == questionId);
            if (existing < 0)
                result.Add(new QuestionRecord(questionId, id, new ParticipantId(Guid.Parse(reader.GetString(1))), reader.GetString(2), reader.GetString(3), sources, Enum.Parse<DraftState>(reader.GetString(4))));
            else
                result[existing] = result[existing] with { Sources = result[existing].Sources.Concat(sources).ToArray() };
        }
        return result.AsReadOnly();
    }

    public AnswerRecord RecordAnswer(CaseId id, QuestionId questionId, string text, DateTimeOffset recordedAt)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        using var connection = Connect();
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT review FROM question WHERE id = $q AND case_id = $case";
        check.Parameters.AddWithValue("$q", questionId.Value.ToString("D"));
        check.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        var review = check.ExecuteScalar() as string;
        if (review is null) throw new KeyNotFoundException("Question not found in this case.");
        if (review == "Rejected") throw new InvalidOperationException("A rejected question cannot be answered.");
        // 業務裁定（2026-11-11，08-observation #2）：只有人工確認過的問句可記錄回答。
        if (review != "Confirmed") throw new InvalidOperationException("問句需先人工確認");
        var answer = new AnswerRecord(AnswerId.New(), id, questionId, text, recordedAt);
        using var insert = connection.CreateCommand();
        insert.CommandText = "INSERT INTO answer_record(id, case_id, question_id, content, recorded_at) VALUES ($id, $case, $q, $content, $at)";
        insert.Parameters.AddWithValue("$id", answer.Id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$q", questionId.Value.ToString("D"));
        insert.Parameters.AddWithValue("$content", text);
        insert.Parameters.AddWithValue("$at", recordedAt.ToString("O", CultureInfo.InvariantCulture));
        insert.ExecuteNonQuery();
        return answer;
    }

    public IReadOnlyList<AnswerRecord> ListAnswers(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, question_id, content, recorded_at FROM answer_record WHERE case_id = $case ORDER BY rowid";
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<AnswerRecord>();
        while (reader.Read())
            result.Add(new AnswerRecord(new AnswerId(Guid.Parse(reader.GetString(0))), id, new QuestionId(Guid.Parse(reader.GetString(1))), reader.GetString(2), DateTimeOffset.ParseExact(reader.GetString(3), "O", CultureInfo.InvariantCulture)));
        return result.AsReadOnly();
    }
}
