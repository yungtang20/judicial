using System.Globalization;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;


namespace Judicial3.Storage;

/// <summary>
/// 票 02（元素級涵攝）：analysis_run／analysis_element／analysis_element_quote／analysis_gap。
/// 本檔是這些表與其存取方法的唯一擁有者；DDL、v11→v12 遷移與資料存取都在此。
/// 引文定位（QuoteLocator）與「任一引文未定位即整批拒收」由 Desktop 命令層負責（與問句 T03 同模式）；
/// 儲存層只落座標、做交易原子性與同案防呆。
/// </summary>
public sealed partial class SourceStore
{
    /// <summary>
    /// v11 → v12（票 02）：元素級構成要件分析落庫。四表皆 append-only；
    /// element 引文綁「確切來源座標」並受同案 trigger 防呆；run 以 source_revision 綁來源版本，
    /// 讀回時以案件目前修訂計算 IsStale（來源前進後舊 run 即過期，不另設狀態欄）。
    /// </summary>
    private const string ContentSchemaV12 = """
        CREATE TABLE IF NOT EXISTS analysis_run (
            run_id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            source_revision INTEGER NOT NULL CHECK(source_revision > 0),
            rule_version TEXT NOT NULL CHECK(length(trim(rule_version)) > 0),
            model_version TEXT NOT NULL CHECK(length(trim(model_version)) > 0),
            input_digest TEXT NOT NULL CHECK(length(input_digest) = 64),
            legal_source_digest TEXT CHECK(legal_source_digest IS NULL OR length(legal_source_digest) = 64),
            operation_id TEXT REFERENCES ai_operation(operation_id),
            requires_human_review INTEGER NOT NULL CHECK(requires_human_review IN (0, 1)),
            raw_json TEXT NOT NULL CHECK(length(trim(raw_json)) > 0),
            created_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS analysis_run_no_delete BEFORE DELETE ON analysis_run
        BEGIN SELECT RAISE(ABORT, 'analysis run is append only'); END;
        CREATE TRIGGER IF NOT EXISTS analysis_run_same_case BEFORE INSERT ON analysis_run
        WHEN (SELECT id FROM case_record WHERE id = NEW.case_id) IS NULL
        BEGIN SELECT RAISE(ABORT, 'analysis run case must exist'); END;
        CREATE TRIGGER IF NOT EXISTS analysis_run_revision_valid BEFORE INSERT ON analysis_run
        WHEN NEW.source_revision > (SELECT revision FROM case_record WHERE id = NEW.case_id)
        BEGIN SELECT RAISE(ABORT, 'analysis run cannot bind a future source revision'); END;

        CREATE TABLE IF NOT EXISTS analysis_element (
            element_id TEXT PRIMARY KEY NOT NULL,
            run_id TEXT NOT NULL REFERENCES analysis_run(run_id),
            case_id TEXT NOT NULL REFERENCES case_record(id),
            offense TEXT NOT NULL CHECK(length(trim(offense)) > 0),
            element TEXT NOT NULL CHECK(length(trim(element)) > 0),
            support TEXT NOT NULL DEFAULT '',
            against TEXT NOT NULL DEFAULT '',
            status TEXT NOT NULL CHECK(status IN ('Satisfied', 'NotSatisfied', 'Unknown', 'Disputed')),
            inference TEXT NOT NULL CHECK(inference IN ('ConfirmedFact', 'AiInference', 'SourceMissing')),
            created_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS analysis_element_no_delete BEFORE DELETE ON analysis_element
        BEGIN SELECT RAISE(ABORT, 'analysis element is append only'); END;
        CREATE TRIGGER IF NOT EXISTS analysis_element_same_run BEFORE INSERT ON analysis_element
        WHEN (SELECT case_id FROM analysis_run WHERE run_id = NEW.run_id) IS NULL
          OR (SELECT case_id FROM analysis_run WHERE run_id = NEW.run_id) <> NEW.case_id
        BEGIN SELECT RAISE(ABORT, 'analysis element run and case must agree'); END;

        CREATE TABLE IF NOT EXISTS analysis_element_quote (
            quote_id TEXT PRIMARY KEY NOT NULL,
            element_id TEXT NOT NULL REFERENCES analysis_element(element_id),
            source_id TEXT NOT NULL,
            revision INTEGER NOT NULL CHECK(revision > 0),
            start INTEGER NOT NULL CHECK(start >= 0),
            length INTEGER NOT NULL CHECK(length > 0),
            quote_text TEXT NOT NULL CHECK(length(trim(quote_text)) > 0),
            created_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS analysis_element_quote_no_delete BEFORE DELETE ON analysis_element_quote
        BEGIN SELECT RAISE(ABORT, 'analysis quote is append only'); END;
        CREATE TRIGGER IF NOT EXISTS analysis_element_quote_same_case BEFORE INSERT ON analysis_element_quote
        WHEN (SELECT case_id FROM source_record WHERE id = NEW.source_id AND revision = NEW.revision) IS NULL
          OR (SELECT case_id FROM source_record WHERE id = NEW.source_id AND revision = NEW.revision)
             <> (SELECT case_id FROM analysis_element WHERE element_id = NEW.element_id)
        BEGIN SELECT RAISE(ABORT, 'analysis quote source must belong to the same case'); END;

        CREATE TABLE IF NOT EXISTS analysis_gap (
            gap_id TEXT PRIMARY KEY NOT NULL,
            run_id TEXT NOT NULL REFERENCES analysis_run(run_id),
            case_id TEXT NOT NULL REFERENCES case_record(id),
            category TEXT NOT NULL CHECK(category IN ('SubjectiveEvidence', 'ObjectiveTrace', 'ProcedureCheck')),
            description TEXT NOT NULL CHECK(length(trim(description)) > 0),
            created_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS analysis_gap_no_delete BEFORE DELETE ON analysis_gap
        BEGIN SELECT RAISE(ABORT, 'analysis gap is append only'); END;
        CREATE TRIGGER IF NOT EXISTS analysis_gap_same_run BEFORE INSERT ON analysis_gap
        WHEN (SELECT case_id FROM analysis_run WHERE run_id = NEW.run_id) IS NULL
          OR (SELECT case_id FROM analysis_run WHERE run_id = NEW.run_id) <> NEW.case_id
        BEGIN SELECT RAISE(ABORT, 'analysis gap run and case must agree'); END;
        """;

    /// <summary>v15（T02）：要件法源綁定三欄；舊列以「未提供／未解析」預設值載入，不猜條號。</summary>
    private const string ContentSchemaV15AlterArticle = """
        ALTER TABLE analysis_element ADD COLUMN article_key TEXT NOT NULL DEFAULT '（未提供條號）'
            CHECK(length(trim(article_key)) > 0);
        """;

    private const string ContentSchemaV15AlterLawVersion = """
        ALTER TABLE analysis_element ADD COLUMN law_version_id TEXT NOT NULL DEFAULT 'UNRESOLVED'
            CHECK(length(trim(law_version_id)) > 0);
        """;

    private const string ContentSchemaV15AlterVerification = """
        ALTER TABLE analysis_element ADD COLUMN verification_status TEXT NOT NULL DEFAULT 'LEGAL_SOURCE_UNVERIFIED'
            CHECK(verification_status IN ('VERIFIED', 'LEGAL_SOURCE_UNVERIFIED'));
        """;

    /// <summary>v15（T02）：要件↔事實多對多；只記呼叫端已結構化的事實，不由引文座標推導。</summary>
    private const string ContentSchemaV15Objects = """
        CREATE TABLE IF NOT EXISTS analysis_element_fact (
            element_id TEXT NOT NULL REFERENCES analysis_element(element_id),
            fact_id TEXT NOT NULL REFERENCES fact(id),
            created_at TEXT NOT NULL,
            PRIMARY KEY (element_id, fact_id)
        );
        CREATE INDEX IF NOT EXISTS analysis_element_fact_fact_idx ON analysis_element_fact(fact_id);
        CREATE TRIGGER IF NOT EXISTS analysis_element_fact_no_update BEFORE UPDATE ON analysis_element_fact
        BEGIN SELECT RAISE(ABORT, 'analysis element fact link is append only'); END;
        CREATE TRIGGER IF NOT EXISTS analysis_element_fact_no_delete BEFORE DELETE ON analysis_element_fact
        BEGIN SELECT RAISE(ABORT, 'analysis element fact link is append only'); END;
        CREATE TRIGGER IF NOT EXISTS analysis_element_fact_same_case BEFORE INSERT ON analysis_element_fact
        WHEN (SELECT case_id FROM analysis_element WHERE element_id = NEW.element_id) IS NULL
          OR (SELECT case_id FROM fact WHERE id = NEW.fact_id) IS NULL
          OR (SELECT case_id FROM analysis_element WHERE element_id = NEW.element_id)
             <> (SELECT case_id FROM fact WHERE id = NEW.fact_id)
        BEGIN SELECT RAISE(ABORT, 'analysis element and fact must belong to the same case'); END;
        """;

    /// <summary>新資料庫用：先補三欄再建 v15 物件。</summary>
    private const string ContentSchemaV15 =
        ContentSchemaV15AlterArticle + ContentSchemaV15AlterLawVersion + ContentSchemaV15AlterVerification + ContentSchemaV15Objects;

    /// <summary>v11 → v12（票 02）：元素級分析表。實作在本檔；可重入（皆 IF NOT EXISTS）。</summary>
    private partial void Migrate11To12()
    {
        string backup = databasePath + ".migrate-v11-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV12 + "PRAGMA user_version = 12;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    /// <summary>
    /// v14 → v15（T02）。先備份，三欄與 fact 連結表收在同一交易內；可重入
    /// （夾具可能已有物理欄位，只把版本號降回 14）。
    /// </summary>
    private partial void Migrate14To15()
    {
        string backup = databasePath + ".migrate-v14-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var sql = new System.Text.StringBuilder();
        if (!ColumnExists(connection, transaction, "analysis_element", "article_key")) sql.Append(ContentSchemaV15AlterArticle);
        if (!ColumnExists(connection, transaction, "analysis_element", "law_version_id")) sql.Append(ContentSchemaV15AlterLawVersion);
        if (!ColumnExists(connection, transaction, "analysis_element", "verification_status")) sql.Append(ContentSchemaV15AlterVerification);
        sql.Append(ContentSchemaV15Objects);
        sql.Append("PRAGMA user_version = 15;");
        command.CommandText = sql.ToString();
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    /// <summary>
    /// 落庫一次元素級分析 run：單一交易寫 analysis_run + analysis_element + analysis_element_quote + analysis_gap。
    /// <paramref name="elements"/> 內每條引文須為**已由呼叫端定位完成**的 <see cref="SourceReference"/>；
    /// 任一引文的 (source_id, revision) 不屬本案或來源不存在時，trigger 中止、整筆回滾（無半筆）。
    /// elements 空、source_revision 超過案件目前修訂、case 不存在皆拋例外。
    /// </summary>
    public AnalysisRunRecord AddAnalysisRun(
        CaseId caseId, long sourceRevision, string ruleVersion, string modelVersion,
        string inputDigest, string? legalSourceDigest, string? operationId,
        bool requiresHumanReview, string rawJson,
        IReadOnlyList<AnalysisElementInput> elements, IReadOnlyList<AnalysisGapInput> gaps,
        DateTimeOffset recordedAt)
        => AddAnalysisRun(caseId, sourceRevision, ruleVersion, modelVersion, inputDigest, legalSourceDigest,
            operationId, requiresHumanReview, rawJson, elements, gaps, [], recordedAt);

    /// <summary>
    /// 同前，並在同一交易內把 AI 候選罪名寫入 <c>candidate_offense</c>（T01）。
    /// 每個候選都帶 run_id／source_revision／input_digest；有引文座標者另寫來源座標。
    /// 無任何引文座標的候選（全部要件皆 SourceMissing）不落候選列，避免偽造來源。
    /// </summary>
    public AnalysisRunRecord AddAnalysisRun(
        CaseId caseId, long sourceRevision, string ruleVersion, string modelVersion,
        string inputDigest, string? legalSourceDigest, string? operationId,
        bool requiresHumanReview, string rawJson,
        IReadOnlyList<AnalysisElementInput> elements, IReadOnlyList<AnalysisGapInput> gaps,
        IReadOnlyList<CandidateOffenseInput> candidates,
        DateTimeOffset recordedAt,
        string generationKind = "Ai",
        AnalysisCompletionStatus completionStatus = AnalysisCompletionStatus.Complete)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (sourceRevision <= 0) throw new ArgumentOutOfRangeException(nameof(sourceRevision));
        ArgumentException.ThrowIfNullOrWhiteSpace(ruleVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelVersion);
        if (string.IsNullOrWhiteSpace(inputDigest) || inputDigest.Length != 64)
            throw new ArgumentException("input digest must be 64 hex characters.", nameof(inputDigest));
        ArgumentNullException.ThrowIfNullOrWhiteSpace(rawJson);
        if (generationKind is not ("Ai" or "OfflineResearch")) throw new ArgumentException("Unknown generation kind.");
        if (elements is null || elements.Count == 0)
            throw new ArgumentException("An analysis run requires at least one element.", nameof(elements));
        gaps ??= [];
        candidates ??= [];

        var run = new AnalysisRunRecord(
            Guid.NewGuid(), caseId, sourceRevision, ruleVersion, modelVersion, inputDigest,
            legalSourceDigest, operationId, requiresHumanReview, rawJson, recordedAt, completionStatus);

        var elementIds = new Dictionary<int, Guid>();
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        try
        {
            using (var runCommand = connection.CreateCommand())
            {
                runCommand.Transaction = transaction;
                runCommand.CommandText = """
                    INSERT INTO analysis_run(run_id, case_id, source_revision, rule_version, model_version,
                        input_digest, legal_source_digest, operation_id, requires_human_review, raw_json, created_at, completion_status)
                    VALUES ($run, $case, $rev, $rule, $model, $inD, $legalD, $op, $hr, $json, $at, $completion)
                    """;
                runCommand.Parameters.AddWithValue("$run", run.RunId.ToString("D"));
                runCommand.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
                runCommand.Parameters.AddWithValue("$rev", sourceRevision);
                runCommand.Parameters.AddWithValue("$rule", ruleVersion);
                runCommand.Parameters.AddWithValue("$model", modelVersion);
                runCommand.Parameters.AddWithValue("$inD", inputDigest);
                runCommand.Parameters.AddWithValue("$legalD", (object?)legalSourceDigest ?? DBNull.Value);
                runCommand.Parameters.AddWithValue("$op", (object?)operationId ?? DBNull.Value);
                runCommand.Parameters.AddWithValue("$hr", requiresHumanReview ? 1 : 0);
                runCommand.Parameters.AddWithValue("$json", rawJson);
                runCommand.Parameters.AddWithValue("$at", NowO(recordedAt));
                runCommand.Parameters.AddWithValue("$completion", completionStatus.ToString());
                runCommand.ExecuteNonQuery();
            }

            for (int i = 0; i < elements.Count; i++)
            {
                var element = elements[i];
                var elementId = Guid.NewGuid();
                elementIds[i] = elementId;
                (string articleKey, string lawVersionId) = NormalizeLegalBinding(element);
                using var elementCommand = connection.CreateCommand();
                elementCommand.Transaction = transaction;
                elementCommand.CommandText = """
                    INSERT INTO analysis_element(element_id, run_id, case_id, offense, element, support, against, status, inference,
                        article_key, law_version_id, verification_status, created_at)
                    VALUES ($el, $run, $case, $offense, $element, $support, $against, $status, $inference,
                        $article, $lawVersion, $verification, $at)
                    """;
                elementCommand.Parameters.AddWithValue("$el", elementId.ToString("D"));
                elementCommand.Parameters.AddWithValue("$run", run.RunId.ToString("D"));
                elementCommand.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
                elementCommand.Parameters.AddWithValue("$offense", element.Offense);
                elementCommand.Parameters.AddWithValue("$element", element.Element);
                elementCommand.Parameters.AddWithValue("$support", element.Support ?? "");
                elementCommand.Parameters.AddWithValue("$against", element.Against ?? "");
                elementCommand.Parameters.AddWithValue("$status", element.Status.ToString());
                elementCommand.Parameters.AddWithValue("$inference", element.Inference.ToString());
                elementCommand.Parameters.AddWithValue("$article", articleKey);
                elementCommand.Parameters.AddWithValue("$lawVersion", lawVersionId);
                elementCommand.Parameters.AddWithValue("$verification", element.VerificationStatus.ToStorageValue());
                elementCommand.Parameters.AddWithValue("$at", NowO(recordedAt));
                elementCommand.ExecuteNonQuery();

                if (element.FactIds is { Count: > 0 })
                {
                    foreach (var factId in element.FactIds.Distinct())
                    {
                        using var factCommand = connection.CreateCommand();
                        factCommand.Transaction = transaction;
                        factCommand.CommandText = """
                            INSERT INTO analysis_element_fact(element_id, fact_id, created_at)
                            VALUES ($el, $fact, $at)
                            """;
                        factCommand.Parameters.AddWithValue("$el", elementId.ToString("D"));
                        factCommand.Parameters.AddWithValue("$fact", factId.Value.ToString("D"));
                        factCommand.Parameters.AddWithValue("$at", NowO(recordedAt));
                        factCommand.ExecuteNonQuery();
                    }
                }

                if (element.Quotes is { Count: > 0 })
                {
                    foreach (var quote in element.Quotes)
                    {
                        using var quoteCommand = connection.CreateCommand();
                        quoteCommand.Transaction = transaction;
                        quoteCommand.CommandText = """
                            INSERT INTO analysis_element_quote(quote_id, element_id, source_id, revision, start, length, quote_text, created_at)
                            VALUES ($q, $el, $sid, $rev, $start, $len, $text, $at)
                            """;
                        string quoteText = ExtractQuoteText(quote, connection);
                        quoteCommand.Parameters.AddWithValue("$q", Guid.NewGuid().ToString("D"));
                        quoteCommand.Parameters.AddWithValue("$el", elementId.ToString("D"));
                        quoteCommand.Parameters.AddWithValue("$sid", quote.SourceId.Value.ToString("D"));
                        quoteCommand.Parameters.AddWithValue("$rev", quote.Revision);
                        quoteCommand.Parameters.AddWithValue("$start", quote.Start);
                        quoteCommand.Parameters.AddWithValue("$len", quote.Length);
                        quoteCommand.Parameters.AddWithValue("$text", quoteText);
                        quoteCommand.Parameters.AddWithValue("$at", NowO(recordedAt));
                        quoteCommand.ExecuteNonQuery();
                    }
                }
            }

            for (int g = 0; g < gaps.Count; g++)
            {
                var gap = gaps[g];
                using var gapCommand = connection.CreateCommand();
                gapCommand.Transaction = transaction;
                gapCommand.CommandText = """
                    INSERT INTO analysis_gap(gap_id, run_id, case_id, category, description, created_at)
                    VALUES ($gap, $run, $case, $cat, $desc, $at)
                    """;
                gapCommand.Parameters.AddWithValue("$gap", Guid.NewGuid().ToString("D"));
                gapCommand.Parameters.AddWithValue("$run", run.RunId.ToString("D"));
                gapCommand.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
                gapCommand.Parameters.AddWithValue("$cat", gap.Category.ToString());
                gapCommand.Parameters.AddWithValue("$desc", gap.Text);
                gapCommand.Parameters.AddWithValue("$at", NowO(recordedAt));
                gapCommand.ExecuteNonQuery();
            }

            for (int c = 0; c < candidates.Count; c++)
            {
                var candidate = candidates[c];
                if (candidate.Sources is null || candidate.Sources.Count == 0) continue;
                var candidateId = Guid.NewGuid();
                using var candidateCommand = connection.CreateCommand();
                candidateCommand.Transaction = transaction;
                candidateCommand.CommandText = """
                    INSERT INTO candidate_offense(id, case_id, run_id, source_revision, input_digest, offense, status,
                        reasons_for, reasons_against, origin, created_at, generation_kind)
                    VALUES ($id, $case, $run, $rev, $digest, $offense, $status, $reasonsFor, $reasonsAgainst, 'Ai', $at, $generationKind)
                    """;
                candidateCommand.Parameters.AddWithValue("$id", candidateId.ToString("D"));
                candidateCommand.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
                candidateCommand.Parameters.AddWithValue("$run", run.RunId.ToString("D"));
                candidateCommand.Parameters.AddWithValue("$rev", sourceRevision);
                candidateCommand.Parameters.AddWithValue("$digest", inputDigest);
                candidateCommand.Parameters.AddWithValue("$offense", candidate.Offense);
                candidateCommand.Parameters.AddWithValue("$status", (object?)candidate.Status ?? DBNull.Value);
                candidateCommand.Parameters.AddWithValue("$reasonsFor", (object?)candidate.ReasonsFor ?? DBNull.Value);
                candidateCommand.Parameters.AddWithValue("$reasonsAgainst", (object?)candidate.ReasonsAgainst ?? DBNull.Value);
                candidateCommand.Parameters.AddWithValue("$at", NowO(recordedAt));
                candidateCommand.Parameters.AddWithValue("$generationKind", generationKind);
                candidateCommand.ExecuteNonQuery();

                foreach (var source in candidate.Sources)
                {
                    using var sourceCommand = connection.CreateCommand();
                    sourceCommand.Transaction = transaction;
                    sourceCommand.CommandText = """
                        INSERT INTO candidate_offense_source(candidate_id, source_id, revision, start, length)
                        VALUES ($id, $source, $revision, $start, $length)
                        """;
                    sourceCommand.Parameters.AddWithValue("$id", candidateId.ToString("D"));
                    sourceCommand.Parameters.AddWithValue("$source", source.SourceId.Value.ToString("D"));
                    sourceCommand.Parameters.AddWithValue("$revision", source.Revision);
                    sourceCommand.Parameters.AddWithValue("$start", source.Start);
                    sourceCommand.Parameters.AddWithValue("$length", source.Length);
                    sourceCommand.ExecuteNonQuery();
                }
            }

            if (operationId is not null)
            {
                using var complete = connection.CreateCommand();
                complete.Transaction = transaction;
                complete.CommandText = """
                    UPDATE ai_operation SET status = 'Completed', completed_at = $at,
                        accepted_artifact_kind = 'analysis_run', accepted_artifact_id = $artifact
                    WHERE operation_id = $op AND case_id = $case AND source_revision = $revision
                      AND input_digest = $digest AND kind = 'AnalysisGenerate' AND status = 'Pending'
                      AND source_revision = (SELECT revision FROM case_record WHERE id = $case)
                    """;
                complete.Parameters.AddWithValue("$at", NowO(recordedAt));
                complete.Parameters.AddWithValue("$artifact", run.RunId.ToString("D"));
                complete.Parameters.AddWithValue("$op", operationId);
                complete.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
                complete.Parameters.AddWithValue("$revision", sourceRevision);
                complete.Parameters.AddWithValue("$digest", inputDigest);
                if (complete.ExecuteNonQuery() != 1) throw new InvalidOperationException("AI operation is no longer valid.");
            }

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }

        return run;
    }

    /// <summary>
    /// 將要件的法源綁定正規化為落庫值。已核驗者必須帶合法條號格式與非 UNRESOLVED 版本；
    /// 未核驗者保留模型原字串，缺值以明示哨兵值落庫，不以空白或臆測條號填空。
    /// </summary>
    private static (string ArticleKey, string LawVersionId) NormalizeLegalBinding(AnalysisElementInput element)
    {
        string? articleKey = string.IsNullOrWhiteSpace(element.ArticleKey) ? null : element.ArticleKey.Trim();
        string? lawVersionId = string.IsNullOrWhiteSpace(element.LawVersionId) ? null : element.LawVersionId.Trim();
        if (element.VerificationStatus == LegalVerificationStatus.Verified)
        {
            if (articleKey is null || lawVersionId is null ||
                articleKey == AnalysisElementInput.UnspecifiedArticleKey ||
                lawVersionId == AnalysisElementInput.UnresolvedLawVersionId)
                throw new ArgumentException("Verified element requires a resolved article key and law version.", nameof(element));
            if (!LegalArticleKeyFormat.IsWellFormed(articleKey))
                throw new ArgumentException("Verified element article key is not in 法規#條號 format.", nameof(element));
            return (articleKey, lawVersionId);
        }
        return (articleKey ?? AnalysisElementInput.UnspecifiedArticleKey,
                lawVersionId ?? AnalysisElementInput.UnresolvedLawVersionId);
    }

    /// <summary>讀回本案所有元素級分析 run，含元素／引文／缺口；IsStale 依案件目前修訂計算（來源前進即過期）。</summary>
    public IReadOnlyList<AnalysisRunView> ListAnalysisRuns(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();

        var runs = new List<AnalysisRunView>();
        long currentRevision = CurrentCaseRevision(connection, caseId);

        using (var runReader = connection.CreateCommand())
        {
            runReader.CommandText = """
                SELECT run_id, case_id, source_revision, rule_version, model_version, input_digest,
                       legal_source_digest, operation_id, requires_human_review, raw_json, created_at, completion_status
                FROM analysis_run WHERE case_id = $case ORDER BY rowid
                """;
            runReader.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            using var reader = runReader.ExecuteReader();
            while (reader.Read())
            {
                var run = new AnalysisRunRecord(
                    Guid.Parse(reader.GetString(0)), caseId, reader.GetInt64(2),
                    reader.GetString(3), reader.GetString(4), reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7),
                    reader.GetInt64(8) == 1, reader.GetString(9), ParseO(reader.GetString(10)),
                    Enum.Parse<AnalysisCompletionStatus>(reader.GetString(11)));
                runs.Add(new AnalysisRunView(run, [], [], run.SourceRevision < currentRevision));
            }
        }

        for (int r = 0; r < runs.Count; r++)
        {
            var run = runs[r].Run;
            var elements = ReadRunElements(connection, run.RunId, caseId);
            var gaps = ReadRunGaps(connection, run.RunId, caseId);
            runs[r] = runs[r] with { Elements = elements, Gaps = gaps };
        }

        return runs.AsReadOnly();
    }

    private static long CurrentCaseRevision(SqliteConnection connection, CaseId caseId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT revision FROM case_record WHERE id = $id";
        command.Parameters.AddWithValue("$id", caseId.Value.ToString("D"));
        var scalar = command.ExecuteScalar();
        return scalar is null ? 0 : (long)scalar;
    }

    private static IReadOnlyList<AnalysisElementRecord> ReadRunElements(SqliteConnection connection, Guid runId, CaseId caseId)
    {
        var elements = new List<AnalysisElementRecord>();
        using var elementReader = connection.CreateCommand();
        elementReader.CommandText = """
            SELECT element_id, offense, element, support, against, status, inference,
                   article_key, law_version_id, verification_status
            FROM analysis_element WHERE run_id = $run ORDER BY rowid
            """;
        elementReader.Parameters.AddWithValue("$run", runId.ToString("D"));
        using var er = elementReader.ExecuteReader();
        while (er.Read())
        {
            Guid elementId = Guid.Parse(er.GetString(0));
            var quotes = ReadElementQuotes(connection, elementId, caseId);
            var facts = ReadElementFacts(connection, elementId);
            elements.Add(new AnalysisElementRecord(
                elementId, runId, er.GetString(1), er.GetString(2), er.GetString(3), er.GetString(4),
                (ElementStatus)Enum.Parse<ElementStatus>(er.GetString(5)),
                (ElementInference)Enum.Parse<ElementInference>(er.GetString(6)), quotes,
                er.GetString(7), er.GetString(8),
                LegalVerificationStatusValues.ParseStorageValue(er.GetString(9)), facts));
        }
        return elements.AsReadOnly();
    }

    private static IReadOnlyList<FactId> ReadElementFacts(SqliteConnection connection, Guid elementId)
    {
        var facts = new List<FactId>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT fact_id FROM analysis_element_fact WHERE element_id = $el ORDER BY rowid";
        command.Parameters.AddWithValue("$el", elementId.ToString("D"));
        using var reader = command.ExecuteReader();
        while (reader.Read()) facts.Add(new FactId(Guid.Parse(reader.GetString(0))));
        return facts.AsReadOnly();
    }

    private static IReadOnlyList<SourceReference> ReadElementQuotes(SqliteConnection connection, Guid elementId, CaseId caseId)
    {
        var quotes = new List<SourceReference>();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT source_id, revision, start, length
            FROM analysis_element_quote WHERE element_id = $el ORDER BY rowid
            """;
        command.Parameters.AddWithValue("$el", elementId.ToString("D"));
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            quotes.Add(new SourceReference(new SourceId(Guid.Parse(reader.GetString(0))), reader.GetInt64(1), reader.GetInt32(2), reader.GetInt32(3)));
        }
        return quotes.AsReadOnly();
    }

    private static IReadOnlyList<AnalysisGapRecord> ReadRunGaps(SqliteConnection connection, Guid runId, CaseId caseId)
    {
        var gaps = new List<AnalysisGapRecord>();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT gap_id, category, description
            FROM analysis_gap WHERE run_id = $run ORDER BY rowid
            """;
        command.Parameters.AddWithValue("$run", runId.ToString("D"));
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            gaps.Add(new AnalysisGapRecord(Guid.Parse(reader.GetString(0)), runId,
                (GapCategory)Enum.Parse<GapCategory>(reader.GetString(1)), reader.GetString(2)));
        }
        return gaps.AsReadOnly();
    }

    /// <summary>取出引文在來源原文中的實際文字（供落庫稽核；來源不存在時由同案 trigger 先中止）。</summary>
    private static string ExtractQuoteText(SourceReference quote, SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT content FROM source_record WHERE id = $id AND revision = $rev";
        command.Parameters.AddWithValue("$id", quote.SourceId.Value.ToString("D"));
        command.Parameters.AddWithValue("$rev", quote.Revision);
        string? content = command.ExecuteScalar() as string;
        if (content is null) return "";
        return quote.ExtractFrom(new SourceRecord(quote.SourceId, content, quote.Revision, DateTimeOffset.Now));
    }

    /// <summary>把 ISO-8601 "O" 格式讀回為 UTC <see cref="DateTimeOffset"/>（與 <c>NowO</c> 互為反演）。</summary>
    private static DateTimeOffset ParseO(string value) => DateTimeOffset.ParseExact(value, "O", CultureInfo.InvariantCulture);
    /// <summary>v16 → v17（T04）：analysis_element 核驗狀態擴充 FAILED／OUTDATED。</summary>
    private const string ContentSchemaV17 = """
        ALTER TABLE analysis_element DROP COLUMN verification_status;
        ALTER TABLE analysis_element ADD COLUMN verification_status TEXT NOT NULL DEFAULT 'LEGAL_SOURCE_UNVERIFIED'
            CHECK(verification_status IN ('VERIFIED', 'LEGAL_SOURCE_UNVERIFIED', 'FAILED', 'OUTDATED'));
        PRAGMA user_version = 17;
        """;

    private partial void Migrate16To17()
    {
        string backup = databasePath + ".migrate-v16-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV17;
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}