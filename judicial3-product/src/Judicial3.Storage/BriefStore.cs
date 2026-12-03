using System.Globalization;
using System.Text.Json;
using Judicial3.Application;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

public sealed partial class SourceStore
{
    private const string ContentSchemaV5 = """
        CREATE TABLE IF NOT EXISTS brief (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            slot TEXT NOT NULL CHECK(slot IN ('Acceptance', 'Solved', 'Transfer')),
            source_revision INTEGER NOT NULL CHECK(source_revision > 0),
            state TEXT NOT NULL DEFAULT 'Draft' CHECK(state IN ('Draft', 'Confirmed', 'Rejected', 'Stale')),
            created_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS brief_section (
            brief_id TEXT NOT NULL REFERENCES brief(id),
            position INTEGER NOT NULL CHECK(position >= 0),
            heading TEXT NOT NULL,
            content TEXT NOT NULL,
            PRIMARY KEY (brief_id, position)
        );
        CREATE TABLE IF NOT EXISTS brief_section_source (
            brief_id TEXT NOT NULL REFERENCES brief(id),
            position INTEGER NOT NULL,
            source_id TEXT NOT NULL,
            revision INTEGER NOT NULL CHECK(revision > 0),
            start INTEGER NOT NULL CHECK(start >= 0),
            length INTEGER NOT NULL CHECK(length > 0),
            PRIMARY KEY (brief_id, position, source_id, revision, start, length),
            FOREIGN KEY (brief_id, position) REFERENCES brief_section(brief_id, position)
        );
        CREATE TABLE IF NOT EXISTS document_version (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            slot TEXT NOT NULL CHECK(slot IN ('Acceptance', 'Solved', 'Transfer')),
            version_number INTEGER NOT NULL CHECK(version_number > 0),
            file_name TEXT NOT NULL,
            sha256 TEXT NOT NULL,
            bytes INTEGER NOT NULL CHECK(bytes > 0),
            stored_at TEXT NOT NULL,
            is_active INTEGER NOT NULL DEFAULT 0 CHECK(is_active IN (0, 1)),
            UNIQUE(case_id, slot, version_number)
        );
        CREATE UNIQUE INDEX IF NOT EXISTS document_version_one_active ON document_version(case_id, slot) WHERE is_active = 1;
        CREATE TRIGGER IF NOT EXISTS brief_no_delete BEFORE DELETE ON brief BEGIN SELECT RAISE(ABORT, 'brief is append only'); END;
        CREATE TRIGGER IF NOT EXISTS brief_no_rewrite BEFORE UPDATE OF id, case_id, slot, source_revision, created_at ON brief BEGIN SELECT RAISE(ABORT, 'brief identity is append only'); END;
        CREATE TRIGGER IF NOT EXISTS brief_state_transition BEFORE UPDATE OF state ON brief
        WHEN NOT ((OLD.state = 'Draft' AND NEW.state IN ('Confirmed', 'Rejected', 'Stale')) OR (OLD.state = 'Confirmed' AND NEW.state = 'Stale'))
        BEGIN SELECT RAISE(ABORT, 'invalid brief state transition'); END;
        CREATE TRIGGER IF NOT EXISTS brief_section_no_rewrite BEFORE UPDATE OF brief_id, position, heading, content ON brief_section BEGIN SELECT RAISE(ABORT, 'brief section content is append only'); END;
        CREATE TRIGGER IF NOT EXISTS brief_section_no_delete BEFORE DELETE ON brief_section BEGIN SELECT RAISE(ABORT, 'brief section is append only'); END;
        CREATE TRIGGER IF NOT EXISTS document_no_delete BEFORE DELETE ON document_version BEGIN SELECT RAISE(ABORT, 'document version is append only'); END;
        CREATE TRIGGER IF NOT EXISTS document_no_rewrite BEFORE UPDATE OF id, case_id, slot, file_name, sha256, bytes, stored_at ON document_version BEGIN SELECT RAISE(ABORT, 'document content is append only'); END;
        PRAGMA user_version = 5;
        """;

    private void Migrate4To5()
    {
        string backup = databasePath + ".migrate-v4-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV5;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public Brief AddBrief(CaseId id, DocumentSlot slot, long sourceRevision, IReadOnlyList<BriefSection> sections)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (sourceRevision <= 0) throw new ArgumentOutOfRangeException(nameof(sourceRevision));
        ArgumentNullException.ThrowIfNull(sections);
        if (sections.Count == 0) throw new ArgumentException("A brief needs at least one section.", nameof(sections));
        foreach (var section in sections)
        {
            if (string.IsNullOrWhiteSpace(section.Heading) || string.IsNullOrWhiteSpace(section.Text))
                throw new ArgumentException("Section heading and text are required.");
            foreach (var reference in section.Sources) VerifySourceQuote(id, reference.SourceId, reference.Revision, reference.Start, reference.Length);
        }
        var brief = new Brief(BriefId.New(), id, slot, sections, DraftState.Draft, sourceRevision);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO brief(id, case_id, slot, source_revision, state, created_at) SELECT $id, id, $slot, $revision, 'Draft', $at FROM case_record WHERE id = $case AND revision = $revision";
        insert.Parameters.AddWithValue("$id", brief.Id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$slot", slot.ToString());
        insert.Parameters.AddWithValue("$revision", sourceRevision);
        insert.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        if (insert.ExecuteNonQuery() != 1) throw new InvalidOperationException("Case missing or source revision has changed.");
        foreach (var section in sections)
        {
            using var insertSection = connection.CreateCommand();
            insertSection.Transaction = transaction;
            insertSection.CommandText = "INSERT INTO brief_section(brief_id, position, heading, content) VALUES ($brief, $position, $heading, $content)";
            insertSection.Parameters.AddWithValue("$brief", brief.Id.Value.ToString("D"));
            insertSection.Parameters.AddWithValue("$position", section.Order);
            insertSection.Parameters.AddWithValue("$heading", section.Heading);
            insertSection.Parameters.AddWithValue("$content", section.Text);
            insertSection.ExecuteNonQuery();
            foreach (var reference in section.Sources)
            {
                using var insertSource = connection.CreateCommand();
                insertSource.Transaction = transaction;
                insertSource.CommandText = "INSERT INTO brief_section_source(brief_id, position, source_id, revision, start, length) VALUES ($brief, $position, $source, $revision, $start, $length)";
                insertSource.Parameters.AddWithValue("$brief", brief.Id.Value.ToString("D"));
                insertSource.Parameters.AddWithValue("$position", section.Order);
                insertSource.Parameters.AddWithValue("$source", reference.SourceId.Value.ToString("D"));
                insertSource.Parameters.AddWithValue("$revision", reference.Revision);
                insertSource.Parameters.AddWithValue("$start", reference.Start);
                insertSource.Parameters.AddWithValue("$length", reference.Length);
                insertSource.ExecuteNonQuery();
            }
        }
        transaction.Commit();
        return brief;
    }

    public void ReviewBrief(CaseId id, BriefId briefId, DraftState state)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (briefId.Value == Guid.Empty) throw new ArgumentException("Brief ID is required.", nameof(briefId));
        if (state is not (DraftState.Confirmed or DraftState.Rejected))
            throw new ArgumentException("Only confirm or reject are review decisions.", nameof(state));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE brief SET state = $state
            WHERE id = $brief AND case_id = $case AND state = 'Draft'
            AND source_revision = (SELECT revision FROM case_record WHERE id = $case)
            """;
        command.Parameters.AddWithValue("$state", state.ToString());
        command.Parameters.AddWithValue("$brief", briefId.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Brief missing or already reviewed.");
    }

    public IReadOnlyList<Brief> ListBriefs(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT b.id, b.slot, b.source_revision, b.state, s.position, s.heading, s.content, r.source_id, r.revision, r.start, r.length
            FROM brief b LEFT JOIN brief_section s ON s.brief_id = b.id
            LEFT JOIN brief_section_source r ON r.brief_id = s.brief_id AND r.position = s.position
            WHERE b.case_id = $case ORDER BY b.rowid, s.position, r.rowid
            """;
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<Brief>();
        while (reader.Read())
        {
            var briefId = new BriefId(Guid.Parse(reader.GetString(0)));
            var existing = result.FindIndex(b => b.Id == briefId);
            if (existing < 0)
            {
                result.Add(new Brief(briefId, id, Enum.Parse<DocumentSlot>(reader.GetString(1)), [], Enum.Parse<DraftState>(reader.GetString(3)), reader.GetInt64(2)));
                existing = result.Count - 1;
            }
            // 第一列（existing < 0）同樣帶有 brief_section 資料，必須與後續列走同一條累積路徑，
            // 否則單一 section 的條陳讀回時 Sections 會是空的。
            if (reader.IsDBNull(4)) continue;
            int position = reader.GetInt32(4);
            var sections = result[existing].Sections.ToList();
            var found = sections.FindIndex(s => s.Order == position);
            if (found < 0) sections.Add(new BriefSection(position, reader.GetString(5), reader.GetString(6), ReadSectionSources(reader)));
            else if (!reader.IsDBNull(7)) sections[found] = sections[found] with { Sources = [.. sections[found].Sources, .. ReadSectionSources(reader)] };
            result[existing] = result[existing] with { Sections = sections };
        }
        return result.AsReadOnly();
    }

    /// <summary>讀取目前列（欄位 7-10）的 section 來源引用；無引用時回傳空集合。</summary>
    private static IReadOnlyList<SourceReference> ReadSectionSources(SqliteDataReader reader) =>
        reader.IsDBNull(7)
            ? []
            : [new SourceReference(new SourceId(Guid.Parse(reader.GetString(7))), reader.GetInt64(8), reader.GetInt32(9), reader.GetInt32(10))];

    public DocumentVersion AddDocumentVersion(CaseId id, DocumentSlot slot, string fileName, string sha256, long bytes)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256);
        if (bytes <= 0) throw new ArgumentOutOfRangeException(nameof(bytes));
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var max = connection.CreateCommand();
        max.Transaction = transaction;
        max.CommandText = "SELECT IFNULL(MAX(version_number), 0) FROM document_version WHERE case_id = $case AND slot = $slot";
        max.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        max.Parameters.AddWithValue("$slot", slot.ToString());
        long number = (long)(max.ExecuteScalar() ?? 0L) + 1;
        var version = new DocumentVersion(DocumentVersionId.New(), id, slot, fileName, sha256, bytes, DateTimeOffset.UtcNow, false, (int)number);
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO document_version(id, case_id, slot, version_number, file_name, sha256, bytes, stored_at, is_active) VALUES ($id, $case, $slot, $number, $name, $sha, $bytes, $at, 0)";
        insert.Parameters.AddWithValue("$id", version.Id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$slot", slot.ToString());
        insert.Parameters.AddWithValue("$number", number);
        insert.Parameters.AddWithValue("$name", fileName);
        insert.Parameters.AddWithValue("$sha", sha256);
        insert.Parameters.AddWithValue("$bytes", bytes);
        insert.Parameters.AddWithValue("$at", version.StoredAt.ToString("O", CultureInfo.InvariantCulture));
        insert.ExecuteNonQuery();
        transaction.Commit();
        return version;
    }

    public void ActivateDocumentVersion(CaseId id, DocumentVersionId versionId)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (versionId.Value == Guid.Empty) throw new ArgumentException("Document version ID is required.", nameof(versionId));
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var clear = connection.CreateCommand();
        clear.Transaction = transaction;
        clear.CommandText = """
            UPDATE document_version SET is_active = 0
            WHERE case_id = $case AND is_active = 1
              AND slot = (SELECT slot FROM document_version WHERE id = $id AND case_id = $case)
            """;
        clear.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        clear.Parameters.AddWithValue("$id", versionId.Value.ToString("D"));
        clear.ExecuteNonQuery();
        using var set = connection.CreateCommand();
        set.Transaction = transaction;
        set.CommandText = "UPDATE document_version SET is_active = 1 WHERE id = $id AND case_id = $case";
        set.Parameters.AddWithValue("$id", versionId.Value.ToString("D"));
        set.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        if (set.ExecuteNonQuery() != 1) throw new InvalidOperationException("Document version not found in this case.");
        transaction.Commit();
    }

    public IReadOnlyList<DocumentVersion> ListDocumentVersions(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, slot, version_number, file_name, sha256, bytes, stored_at, is_active FROM document_version WHERE case_id = $case ORDER BY slot, version_number";
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<DocumentVersion>();
        while (reader.Read())
        {
            int number = reader.GetInt32(2);
            result.Add(new DocumentVersion(new DocumentVersionId(Guid.Parse(reader.GetString(0))), id, Enum.Parse<DocumentSlot>(reader.GetString(1)), reader.GetString(3), reader.GetString(4), reader.GetInt64(5), DateTimeOffset.ParseExact(reader.GetString(6), "O", CultureInfo.InvariantCulture), reader.GetInt64(7) == 1, number));
        }
        return result.AsReadOnly();
    }
}
