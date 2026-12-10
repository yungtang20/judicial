using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

/// <summary>
/// 票 01（最小共用契約）：ai_operation 稽核表與 legal_source 驗證契約。
/// Schema v10 的 DDL、遷移與資料存取都在本檔，票 01 是這些結構的唯一擁有者。
/// </summary>
public sealed partial class SourceStore
{
    /// <summary>
    /// v10（票 01）：ai_operation（AI 呼叫稽核與輸入版本）＋ legal_source／legal_source_verification（法源驗證事件契約）。
    /// 兩表均 append-only（ai_operation 只允許狀態欄演進；legal_source 兩表禁止 DELETE）。
    /// </summary>
    private const string ContentSchemaV10 = """
        CREATE TABLE IF NOT EXISTS ai_operation (
            operation_id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            source_revision INTEGER NOT NULL CHECK(source_revision > 0),
            answer_state_digest TEXT CHECK(answer_state_digest IS NULL OR length(answer_state_digest) = 64),
            evidence_digest TEXT CHECK(evidence_digest IS NULL OR length(evidence_digest) = 64),
            legal_source_digest TEXT CHECK(legal_source_digest IS NULL OR length(legal_source_digest) = 64),
            input_digest TEXT NOT NULL CHECK(length(input_digest) = 64),
            input_snapshot TEXT NOT NULL CHECK(length(trim(input_snapshot)) > 0),
            kind TEXT NOT NULL CHECK(kind IN ('AnalysisGenerate', 'QuestionsGenerate', 'FollowUpGenerate')),
            rule_version TEXT NOT NULL CHECK(length(trim(rule_version)) > 0),
            model_version TEXT NOT NULL CHECK(length(trim(model_version)) > 0),
            request_hash TEXT NOT NULL CHECK(length(request_hash) = 64),
            status TEXT NOT NULL DEFAULT 'Pending' CHECK(status IN ('Pending', 'Completed', 'Discarded', 'Superseded')),
            created_at TEXT NOT NULL,
            completed_at TEXT CHECK(completed_at IS NULL OR length(trim(completed_at)) > 0),
            discarded_reason TEXT CHECK(discarded_reason IS NULL OR length(trim(discarded_reason)) > 0),
            accepted_artifact_kind TEXT CHECK(accepted_artifact_kind IS NULL OR length(trim(accepted_artifact_kind)) > 0),
            accepted_artifact_id TEXT CHECK(accepted_artifact_id IS NULL OR length(trim(accepted_artifact_id)) > 0)
        );
        CREATE TRIGGER IF NOT EXISTS ai_operation_no_delete BEFORE DELETE ON ai_operation
        BEGIN SELECT RAISE(ABORT, 'ai_operation is append only'); END;
        CREATE TRIGGER IF NOT EXISTS ai_operation_same_case BEFORE INSERT ON ai_operation
        WHEN (SELECT id FROM case_record WHERE id = NEW.case_id) IS NULL
        BEGIN SELECT RAISE(ABORT, 'ai_operation case must exist'); END;
        CREATE TRIGGER IF NOT EXISTS ai_operation_insert_starts_pending BEFORE INSERT ON ai_operation
        WHEN NEW.status <> 'Pending'
        BEGIN SELECT RAISE(ABORT, 'ai_operation must start Pending'); END;
        CREATE TRIGGER IF NOT EXISTS ai_operation_input_immutable BEFORE UPDATE OF case_id, source_revision, answer_state_digest, evidence_digest, legal_source_digest, input_digest, input_snapshot, kind, rule_version, model_version, request_hash, created_at ON ai_operation
        BEGIN SELECT RAISE(ABORT, 'ai_operation input is append only'); END;
        CREATE TRIGGER IF NOT EXISTS ai_operation_completion_once BEFORE UPDATE OF status, completed_at, discarded_reason, accepted_artifact_kind, accepted_artifact_id ON ai_operation
        WHEN OLD.status <> 'Pending'
        BEGIN SELECT RAISE(ABORT, 'ai_operation is already resolved'); END;
        CREATE TRIGGER IF NOT EXISTS ai_operation_accept_requires_digests BEFORE UPDATE OF status ON ai_operation
        WHEN NEW.status = 'Completed' AND (NEW.completed_at IS NULL OR NEW.accepted_artifact_kind IS NULL OR NEW.accepted_artifact_id IS NULL)
        BEGIN SELECT RAISE(ABORT, 'completed ai_operation requires completed_at and accepted artifact'); END;
        CREATE TRIGGER IF NOT EXISTS ai_operation_discard_requires_reason BEFORE UPDATE OF status ON ai_operation
        WHEN NEW.status IN ('Discarded', 'Superseded') AND (NEW.discarded_reason IS NULL OR length(trim(NEW.discarded_reason)) = 0)
        BEGIN SELECT RAISE(ABORT, 'discarded ai_operation requires a reason'); END;

        CREATE TABLE IF NOT EXISTS legal_source (
            source_id TEXT PRIMARY KEY NOT NULL,
            name TEXT NOT NULL CHECK(length(trim(name)) > 0),
            version TEXT,
            effective_date TEXT,
            sha256 TEXT CHECK(sha256 IS NULL OR length(sha256) = 64),
            retrieved_at TEXT,
            transcript_source TEXT,
            source_status TEXT NOT NULL CHECK(source_status IN ('SourceMissing', 'UnverifiedTranscript', 'RetrievedUnreviewed', 'Verified', 'Superseded')),
            superseded_by TEXT,
            note TEXT,
            created_at TEXT NOT NULL,
            updated_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS legal_source_verification (
            verification_id TEXT PRIMARY KEY NOT NULL,
            source_id TEXT NOT NULL REFERENCES legal_source(source_id),
            sha256 TEXT NOT NULL CHECK(length(sha256) = 64),
            source_version TEXT NOT NULL CHECK(length(trim(source_version)) > 0),
            verified_at TEXT NOT NULL CHECK(length(trim(verified_at)) > 0),
            verified_by TEXT NOT NULL CHECK(length(trim(verified_by)) > 0),
            verification_method TEXT NOT NULL CHECK(length(trim(verification_method)) > 0),
            approval_ref TEXT NOT NULL CHECK(length(trim(approval_ref)) > 0),
            evidence_ref TEXT NOT NULL CHECK(length(trim(evidence_ref)) > 0),
            note TEXT
        );
        CREATE UNIQUE INDEX IF NOT EXISTS legal_source_sha256_unique ON legal_source(sha256) WHERE sha256 IS NOT NULL;
        -- 1. 轉移 trigger：只允許契約列出的轉移（含同名重寫與一般欄位更新時的狀態保持）。
        CREATE TRIGGER IF NOT EXISTS legal_source_status_transition BEFORE UPDATE OF source_status ON legal_source
        WHEN NOT (
            (OLD.source_status = NEW.source_status)
            OR (OLD.source_status = 'SourceMissing' AND NEW.source_status IN ('UnverifiedTranscript', 'RetrievedUnreviewed'))
            OR (OLD.source_status = 'UnverifiedTranscript' AND NEW.source_status = 'RetrievedUnreviewed')
            OR (OLD.source_status = 'RetrievedUnreviewed' AND NEW.source_status IN ('Verified', 'Superseded'))
            OR (OLD.source_status = 'Verified' AND NEW.source_status = 'Superseded')
        )
        BEGIN SELECT RAISE(ABORT, 'invalid legal source status transition'); END;
        -- 2. 驗證事件 trigger：任何寫成 Verified 的列必須有完全相符的授權驗證事件。
        CREATE TRIGGER IF NOT EXISTS legal_source_verified_requires_event BEFORE UPDATE OF source_status ON legal_source
        WHEN NEW.source_status = 'Verified'
        BEGIN
            SELECT RAISE(ABORT, 'Verified requires a matching authorized verification record')
            WHERE NOT EXISTS (
                SELECT 1 FROM legal_source_verification v
                WHERE v.source_id = NEW.source_id
                  AND v.sha256 = NEW.sha256
                  AND v.source_version = NEW.version
            );
        END;
        CREATE TRIGGER IF NOT EXISTS legal_source_insert_verified_requires_event BEFORE INSERT ON legal_source
        WHEN NEW.source_status = 'Verified'
        BEGIN
            SELECT RAISE(ABORT, 'Verified requires a matching authorized verification record')
            WHERE NOT EXISTS (
                SELECT 1 FROM legal_source_verification v
                WHERE v.source_id = NEW.source_id
                  AND v.sha256 = NEW.sha256
                  AND v.source_version = NEW.version
            );
        END;
        -- 3. 凍結 trigger：Verified 後不得直接改 sha256／version／effective_date（不看 NEW 狀態——
        --    單一 UPDATE 同時 Superseded＋改值的縫已封）；先 Superseded 再重新核驗。
        CREATE TRIGGER IF NOT EXISTS legal_source_verified_freeze BEFORE UPDATE OF sha256, version, effective_date ON legal_source
        WHEN OLD.source_status = 'Verified'
          AND (NEW.sha256 IS NOT OLD.sha256 OR NEW.version IS NOT OLD.version OR NEW.effective_date IS NOT OLD.effective_date)
        BEGIN SELECT RAISE(ABORT, 'Verified source cannot change sha256/version without re-verification'); END;
        -- 4. 兩表禁止 DELETE。
        CREATE TRIGGER IF NOT EXISTS legal_source_no_delete BEFORE DELETE ON legal_source
        BEGIN SELECT RAISE(ABORT, 'legal source is append only'); END;
        CREATE TRIGGER IF NOT EXISTS legal_source_verification_no_delete BEFORE DELETE ON legal_source_verification
        BEGIN SELECT RAISE(ABORT, 'legal source verification is append only'); END;
        """;

    private partial void Migrate9To10()
    {
        string backup = databasePath + ".migrate-v9-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV10 + "PRAGMA user_version = 10;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}

/// <summary>法源登錄紀錄（票 01 契約）。</summary>
public sealed record LegalSourceRecord(
    string SourceId,
    string Name,
    string? Version,
    string? EffectiveDate,
    string? Sha256,
    string? RetrievedAt,
    string? TranscriptSource,
    string SourceStatus,
    string? SupersededBy,
    string? Note);

/// <summary>法源核驗事件（append-only，票 01 契約）。</summary>
public sealed record LegalSourceVerificationRecord(
    string VerificationId,
    string SourceId,
    string Sha256,
    string SourceVersion,
    string VerifiedAt,
    string VerifiedBy,
    string VerificationMethod,
    string ApprovalRef,
    string EvidenceRef,
    string? Note);

/// <summary>AI 呼叫稽核紀錄（票 01 契約；02／03／04 共用）。</summary>
public sealed record AiOperationRecord(
    string OperationId,
    Guid CaseId,
    long SourceRevision,
    string? AnswerStateDigest,
    string? EvidenceDigest,
    string? LegalSourceDigest,
    string InputDigest,
    string InputSnapshot,
    string Kind,
    string RuleVersion,
    string ModelVersion,
    string RequestHash,
    string Status,
    string CreatedAt,
    string? CompletedAt,
    string? DiscardedReason,
    string? AcceptedArtifactKind,
    string? AcceptedArtifactId);

public sealed partial class SourceStore
{
    private static string Sha256Hex(string input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    private static string NowO(DateTimeOffset at) => at.ToString("O", CultureInfo.InvariantCulture);

    // ---- legal_source ------------------------------------------------------

    /// <summary>登錄法源。同一 sha256（非空）重複匯入回傳既有列，不產生第二筆。</summary>
    public LegalSourceRecord AddLegalSource(
        string name, string? version, string? effectiveDate, string? sha256,
        string? transcriptSource, string sourceStatus, string? note, DateTimeOffset recordedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (sourceStatus is not ("SourceMissing" or "UnverifiedTranscript" or "RetrievedUnreviewed"))
            throw new ArgumentException("Initial legal source status must be SourceMissing, UnverifiedTranscript or RetrievedUnreviewed.", nameof(sourceStatus));
        if (sourceStatus == "UnverifiedTranscript" && string.IsNullOrWhiteSpace(transcriptSource))
            throw new ArgumentException("UnverifiedTranscript requires a transcript source.", nameof(transcriptSource));
        if (sourceStatus == "RetrievedUnreviewed" && (string.IsNullOrWhiteSpace(sha256) || string.IsNullOrWhiteSpace(version)))
            throw new ArgumentException("RetrievedUnreviewed requires sha256 and version.", nameof(sha256));
        if (sha256 is not null && sha256.Length != 64) throw new ArgumentException("sha256 must be 64 hex characters.", nameof(sha256));

        using var connection = Connect();
        using var transaction = connection.BeginTransaction();

        if (!string.IsNullOrEmpty(sha256))
        {
            using var existing = connection.CreateCommand();
            existing.Transaction = transaction;
            existing.CommandText = "SELECT source_id FROM legal_source WHERE sha256 = $sha LIMIT 1";
            existing.Parameters.AddWithValue("$sha", sha256);
            if (existing.ExecuteScalar() is string existingId)
            {
                transaction.Commit();
                return GetLegalSource(connection, existingId) ?? throw new InvalidOperationException("Legal source disappeared during dedup check.");
            }
        }

        string sourceId = Guid.NewGuid().ToString("D");
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO legal_source(source_id, name, version, effective_date, sha256, retrieved_at, transcript_source, source_status, note, created_at, updated_at)
            VALUES ($id, $name, $version, $effective, $sha, $retrieved, $transcript, $status, $note, $now, $now)
            """;
        insert.Parameters.AddWithValue("$id", sourceId);
        insert.Parameters.AddWithValue("$name", name);
        insert.Parameters.AddWithValue("$version", (object?)version ?? DBNull.Value);
        insert.Parameters.AddWithValue("$effective", (object?)effectiveDate ?? DBNull.Value);
        insert.Parameters.AddWithValue("$sha", (object?)sha256 ?? DBNull.Value);
        insert.Parameters.AddWithValue("$retrieved", (object?)(sourceStatus == "RetrievedUnreviewed" ? NowO(recordedAt) : null) ?? DBNull.Value);
        insert.Parameters.AddWithValue("$transcript", (object?)transcriptSource ?? DBNull.Value);
        insert.Parameters.AddWithValue("$status", sourceStatus);
        insert.Parameters.AddWithValue("$note", (object?)note ?? DBNull.Value);
        insert.Parameters.AddWithValue("$now", NowO(recordedAt));
        insert.ExecuteNonQuery();
        transaction.Commit();
        return GetLegalSource(connection, sourceId)!;
    }

    public LegalSourceRecord? GetLegalSource(string sourceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        using var connection = Connect();
        return GetLegalSource(connection, sourceId);
    }

    private static LegalSourceRecord? GetLegalSource(SqliteConnection connection, string sourceId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT source_id, name, version, effective_date, sha256, retrieved_at, transcript_source, source_status, superseded_by, note FROM legal_source WHERE source_id = $id";
        command.Parameters.AddWithValue("$id", sourceId);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return ReadLegalSource(reader);
    }

    private static LegalSourceRecord ReadLegalSource(SqliteDataReader reader) => new(
        reader.GetString(0), reader.GetString(1),
        reader.IsDBNull(2) ? null : reader.GetString(2),
        reader.IsDBNull(3) ? null : reader.GetString(3),
        reader.IsDBNull(4) ? null : reader.GetString(4),
        reader.IsDBNull(5) ? null : reader.GetString(5),
        reader.IsDBNull(6) ? null : reader.GetString(6),
        reader.GetString(7),
        reader.IsDBNull(8) ? null : reader.GetString(8),
        reader.IsDBNull(9) ? null : reader.GetString(9));

    public IReadOnlyList<LegalSourceRecord> ListLegalSources()
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT source_id, name, version, effective_date, sha256, retrieved_at, transcript_source, source_status, superseded_by, note FROM legal_source ORDER BY rowid";
        using var reader = command.ExecuteReader();
        var result = new List<LegalSourceRecord>();
        while (reader.Read()) result.Add(ReadLegalSource(reader));
        return result.AsReadOnly();
    }

    /// <summary>更新法源狀態／欄位。DB trigger 是最後防線；此方法不做狀態機判斷，違規直接被 SQLite 拒絕。
    /// 規格 §4.2 必要欄位：SourceMissing → RetrievedUnreviewed 時必須帶 sha256＋retrievedAt；
    /// SourceMissing → UnverifiedTranscript 時必須帶 transcriptSource。</summary>
    public void UpdateLegalSource(string sourceId, string? sourceStatus = null, string? version = null, string? effectiveDate = null,
        string? sha256 = null, string? supersededBy = null, string? note = null, DateTimeOffset recordedAt = default,
        string? transcriptSource = null, string? retrievedAt = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        var assignments = new List<string>();
        var parameters = new Dictionary<string, object?> { ["$id"] = sourceId, ["$now"] = NowO(recordedAt == default ? DateTimeOffset.UtcNow : recordedAt) };
        void Set(string column, string param, object? value, bool hasValue)
        {
            if (!hasValue) return;
            assignments.Add($"{column} = {param}");
            parameters[param] = value;
        }
        Set("source_status", "$status", sourceStatus, sourceStatus is not null);
        Set("version", "$version", version, version is not null);
        Set("effective_date", "$effective", effectiveDate, effectiveDate is not null);
        Set("sha256", "$sha", sha256, sha256 is not null);
        Set("superseded_by", "$superseded", supersededBy, supersededBy is not null);
        Set("note", "$note", note, note is not null);
        Set("transcript_source", "$transcript", transcriptSource, transcriptSource is not null);
        Set("retrieved_at", "$retrieved", retrievedAt, retrievedAt is not null);
        if (assignments.Count == 0) throw new ArgumentException("No fields to update.", nameof(sourceStatus));

        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = $"UPDATE legal_source SET {string.Join(", ", assignments)}, updated_at = $now WHERE source_id = $id";
        foreach (var (key, value) in parameters)
            command.Parameters.AddWithValue(key, value ?? DBNull.Value);
        if (command.ExecuteNonQuery() != 1) throw new KeyNotFoundException("Legal source not found.");
    }

    /// <summary>記錄核驗事件（append-only）。</summary>
    public LegalSourceVerificationRecord AddLegalSourceVerification(
        string sourceId, string sha256, string sourceVersion, DateTimeOffset verifiedAt,
        string verifiedBy, string verificationMethod, string approvalRef, string evidenceRef, string? note)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        if (string.IsNullOrWhiteSpace(sha256) || sha256.Length != 64) throw new ArgumentException("sha256 must be 64 hex characters.", nameof(sha256));
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(verifiedBy);
        ArgumentException.ThrowIfNullOrWhiteSpace(verificationMethod);
        ArgumentException.ThrowIfNullOrWhiteSpace(approvalRef);
        ArgumentException.ThrowIfNullOrWhiteSpace(evidenceRef);
        string verificationId = Guid.NewGuid().ToString("D");
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO legal_source_verification(verification_id, source_id, sha256, source_version, verified_at, verified_by, verification_method, approval_ref, evidence_ref, note)
            VALUES ($vid, $sid, $sha, $ver, $at, $by, $method, $approval, $evidence, $note)
            """;
        command.Parameters.AddWithValue("$vid", verificationId);
        command.Parameters.AddWithValue("$sid", sourceId);
        command.Parameters.AddWithValue("$sha", sha256);
        command.Parameters.AddWithValue("$ver", sourceVersion);
        command.Parameters.AddWithValue("$at", NowO(verifiedAt));
        command.Parameters.AddWithValue("$by", verifiedBy);
        command.Parameters.AddWithValue("$method", verificationMethod);
        command.Parameters.AddWithValue("$approval", approvalRef);
        command.Parameters.AddWithValue("$evidence", evidenceRef);
        command.Parameters.AddWithValue("$note", (object?)note ?? DBNull.Value);
        command.ExecuteNonQuery();
        return new LegalSourceVerificationRecord(verificationId, sourceId, sha256, sourceVersion, NowO(verifiedAt), verifiedBy, verificationMethod, approvalRef, evidenceRef, note);
    }

    public IReadOnlyList<LegalSourceVerificationRecord> ListLegalSourceVerifications(string sourceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceId);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT verification_id, source_id, sha256, source_version, verified_at, verified_by, verification_method, approval_ref, evidence_ref, note FROM legal_source_verification WHERE source_id = $id ORDER BY rowid";
        command.Parameters.AddWithValue("$id", sourceId);
        using var reader = command.ExecuteReader();
        var result = new List<LegalSourceVerificationRecord>();
        while (reader.Read()) result.Add(new LegalSourceVerificationRecord(
            reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
            reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetString(7), reader.GetString(8),
            reader.IsDBNull(9) ? null : reader.GetString(9)));
        return result.AsReadOnly();
    }

    // ---- ai_operation ------------------------------------------------------

    /// <summary>記錄一次 AI 呼叫（Pending）。input_digest 由呼叫端以正規化快照計算；此處提供 SHA-256 輔助。</summary>
    public AiOperationRecord AddAiOperation(
        CaseId caseId, long sourceRevision, string kind, string inputSnapshot, string? answerStateDigest,
        string? evidenceDigest, string? legalSourceDigest, string ruleVersion, string modelVersion, DateTimeOffset recordedAt)
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        var record = AddAiOperationCore(connection, transaction, caseId, sourceRevision, kind, inputSnapshot,
            answerStateDigest, evidenceDigest, legalSourceDigest, ruleVersion, modelVersion, recordedAt);
        transaction.Commit();
        return record;
    }

    private static AiOperationRecord AddAiOperationCore(SqliteConnection connection, SqliteTransaction transaction,
        CaseId caseId, long sourceRevision, string kind, string inputSnapshot, string? answerStateDigest,
        string? evidenceDigest, string? legalSourceDigest, string ruleVersion, string modelVersion, DateTimeOffset recordedAt)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (sourceRevision <= 0) throw new ArgumentOutOfRangeException(nameof(sourceRevision));
        if (kind is not ("AnalysisGenerate" or "QuestionsGenerate" or "FollowUpGenerate"))
            throw new ArgumentException("Unknown AI operation kind.", nameof(kind));
        ArgumentException.ThrowIfNullOrWhiteSpace(inputSnapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelVersion);

        string operationId = Guid.NewGuid().ToString("D");
        string snapshotJson = inputSnapshot.Trim();
        string requestHash = Sha256Hex($"{caseId.Value.ToString("D")}|{sourceRevision}|{kind}|{snapshotJson}");
        string inputDigest = Sha256Hex(string.Join("|", requestHash, answerStateDigest ?? "-", evidenceDigest ?? "-", legalSourceDigest ?? "-", ruleVersion, modelVersion));

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO ai_operation(operation_id, case_id, source_revision, answer_state_digest, evidence_digest, legal_source_digest,
                input_digest, input_snapshot, kind, rule_version, model_version, request_hash, status, created_at)
            VALUES ($op, $case, $rev, $answerD, $evidenceD, $legalD, $inputD, $snapshot, $kind, $rule, $model, $hash, 'Pending', $at)
            """;
        command.Parameters.AddWithValue("$op", operationId);
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.Parameters.AddWithValue("$rev", sourceRevision);
        command.Parameters.AddWithValue("$answerD", (object?)answerStateDigest ?? DBNull.Value);
        command.Parameters.AddWithValue("$evidenceD", (object?)evidenceDigest ?? DBNull.Value);
        command.Parameters.AddWithValue("$legalD", (object?)legalSourceDigest ?? DBNull.Value);
        command.Parameters.AddWithValue("$inputD", inputDigest);
        command.Parameters.AddWithValue("$snapshot", snapshotJson);
        command.Parameters.AddWithValue("$kind", kind);
        command.Parameters.AddWithValue("$rule", ruleVersion);
        command.Parameters.AddWithValue("$model", modelVersion);
        command.Parameters.AddWithValue("$hash", requestHash);
        command.Parameters.AddWithValue("$at", NowO(recordedAt));
        command.ExecuteNonQuery();
        return GetAiOperation(connection, operationId)!;
    }

    /// <summary>
    /// 命令層用：開始一次 AI 呼叫並落庫 Pending（US-S3/S4）；回傳 operation id 與落庫 input_digest，
    /// 供 provider 回應返回時比對——digest 不符即 <c>DiscardAiOperation(..., "Superseded")</c> 拒收，不寫產物。
    /// </summary>
    public (string OperationId, string InputDigest) BeginAiOperation(
        CaseId caseId, long sourceRevision, string kind, string inputSnapshot, string? answerStateDigest,
        string? evidenceDigest, string? legalSourceDigest, string ruleVersion, string modelVersion, DateTimeOffset recordedAt)
    {
        AiOperationRecord record = AddAiOperation(caseId, sourceRevision, kind, inputSnapshot, answerStateDigest,
            evidenceDigest, legalSourceDigest, ruleVersion, modelVersion, recordedAt);
        return (record.OperationId, record.InputDigest);
    }

    /// <summary>回覆返回時重算 digest：相符才接受；不符標 Superseded（INPUT_CHANGED），晚到／取消標 Discarded。</summary>
    public void CompleteAiOperation(string operationId, string recalculatedInputDigest, string acceptedArtifactKind, string acceptedArtifactId, DateTimeOffset completedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(recalculatedInputDigest);
        if (recalculatedInputDigest.Length != 64) throw new ArgumentException("input digest must be 64 hex characters.", nameof(recalculatedInputDigest));
        ArgumentException.ThrowIfNullOrWhiteSpace(acceptedArtifactKind);
        ArgumentException.ThrowIfNullOrWhiteSpace(acceptedArtifactId);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        var existing = GetAiOperation(connection, operationId) ?? throw new KeyNotFoundException("AI operation not found.");
        if (!string.Equals(existing.InputDigest, recalculatedInputDigest, StringComparison.Ordinal))
            throw new InvalidOperationException($"INPUT_CHANGED: recorded {existing.InputDigest[..12]}…, recalculated {recalculatedInputDigest[..12]}…; operation must be discarded, not accepted.");
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE ai_operation SET status = 'Completed', completed_at = $at,
                accepted_artifact_kind = $kind, accepted_artifact_id = $artifact
            WHERE operation_id = $op AND status = 'Pending'
            """;
        command.Parameters.AddWithValue("$at", NowO(completedAt));
        command.Parameters.AddWithValue("$kind", acceptedArtifactKind);
        command.Parameters.AddWithValue("$artifact", acceptedArtifactId);
        command.Parameters.AddWithValue("$op", operationId);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("AI operation is already resolved.");
        transaction.Commit();
    }

    /// <summary>丟棄（晚到／取消／INPUT_CHANGED）。原回答與既有資料不受影響。
    /// 規格 §4.4：INPUT_CHANGED 標 <c>Superseded</c>；晚到／取消標 <c>Discarded</c>。</summary>
    public void DiscardAiOperation(string operationId, string reason, string status = "Discarded")
    {
        if (!TryDiscardPendingAiOperation(operationId, reason, status))
            throw new InvalidOperationException("AI operation is already resolved.");
    }

    /// <summary>僅在操作仍為 Pending 時原子地丟棄；已完成或已丟棄時不改寫。</summary>
    public bool TryDiscardPendingAiOperation(string operationId, string reason, string status = "Discarded")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (status is not ("Discarded" or "Superseded")) throw new ArgumentException("Discard status must be Discarded or Superseded.", nameof(status));
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE ai_operation SET status = $status, discarded_reason = $reason, completed_at = $at
            WHERE operation_id = $op AND status = 'Pending'
            """;
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$reason", reason);
        command.Parameters.AddWithValue("$at", NowO(DateTimeOffset.UtcNow));
        command.Parameters.AddWithValue("$op", operationId);
        bool discarded = command.ExecuteNonQuery() == 1;
        if (!discarded)
        {
            using var check = connection.CreateCommand();
            check.Transaction = transaction;
            check.CommandText = "SELECT status FROM ai_operation WHERE operation_id = $op";
            check.Parameters.AddWithValue("$op", operationId);
            if (check.ExecuteScalar() is not string observed || observed == "Pending")
                throw new InvalidOperationException("AI operation status could not be confirmed.");
        }
        transaction.Commit();
        return discarded;
    }

    public AiOperationRecord? GetAiOperation(string operationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        using var connection = Connect();
        return GetAiOperation(connection, operationId);
    }

    private static AiOperationRecord? GetAiOperation(SqliteConnection connection, string operationId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT operation_id, case_id, source_revision, answer_state_digest, evidence_digest, legal_source_digest,
                   input_digest, input_snapshot, kind, rule_version, model_version, request_hash, status,
                   created_at, completed_at, discarded_reason, accepted_artifact_kind, accepted_artifact_id
            FROM ai_operation WHERE operation_id = $id
            """;
        command.Parameters.AddWithValue("$id", operationId);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return ReadAiOperation(reader);
    }

    private static AiOperationRecord ReadAiOperation(SqliteDataReader reader) => new(
        reader.GetString(0), Guid.Parse(reader.GetString(1)), reader.GetInt64(2),
        reader.IsDBNull(3) ? null : reader.GetString(3),
        reader.IsDBNull(4) ? null : reader.GetString(4),
        reader.IsDBNull(5) ? null : reader.GetString(5),
        reader.GetString(6), reader.GetString(7), reader.GetString(8), reader.GetString(9),
        reader.GetString(10), reader.GetString(11), reader.GetString(12), reader.GetString(13),
        reader.IsDBNull(14) ? null : reader.GetString(14),
        reader.IsDBNull(15) ? null : reader.GetString(15),
        reader.IsDBNull(16) ? null : reader.GetString(16),
        reader.IsDBNull(17) ? null : reader.GetString(17));

    public IReadOnlyList<AiOperationRecord> ListAiOperations(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT operation_id, case_id, source_revision, answer_state_digest, evidence_digest, legal_source_digest,
                   input_digest, input_snapshot, kind, rule_version, model_version, request_hash, status,
                   created_at, completed_at, discarded_reason, accepted_artifact_kind, accepted_artifact_id
            FROM ai_operation WHERE case_id = $case ORDER BY rowid
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<AiOperationRecord>();
        while (reader.Read()) result.Add(ReadAiOperation(reader));
        return result.AsReadOnly();
    }
}
