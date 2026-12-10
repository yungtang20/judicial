using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>
/// 票 01：最小共用前置契約——遷移基礎、ai_operation 稽核、legal_source 驗證事件。
/// 反向驗收依據 CONTRACT_VERIFICATION §1（探針 C1：CHECK 不足；C3～C7：事件契約）。
/// </summary>
public sealed class LegalSourceOperationTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-LegalSourceTests-" + Guid.NewGuid().ToString("N"));
    public LegalSourceOperationTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);
    private string Pathname => Path.Combine(directory, "cases.sqlite3");
    private static DateTimeOffset At(int h) => DateTimeOffset.Parse($"2026-11-13T{h:D2}:00:00+08:00", System.Globalization.CultureInfo.InvariantCulture);

    private static string Sha(string s) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(s))).ToLowerInvariant();

    private SqliteConnection OpenRaw()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    [Fact]
    public void AiQuestionBatchRollsBackWhenSecondInsertFails()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源", At(8));
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var operation = store.BeginAiOperation(id, 1, "QuestionsGenerate", "虛構來源", null, null, null, "v1", "test", At(9));
        using (var connection = OpenRaw())
            Execute(connection, "CREATE TRIGGER fail_second BEFORE INSERT ON question WHEN NEW.content = '失敗' BEGIN SELECT RAISE(ABORT, 'injected'); END;");
        var reference = new SourceReference(source.Id, 1, 0, 2);
        QuestionRecord[] batch =
        [
            new(QuestionId.New(), id, participant.Id, null, "第一題", "釐清", [reference], DraftState.Draft),
            new(QuestionId.New(), id, participant.Id, null, "失敗", "釐清", [reference], DraftState.Draft),
        ];

        Assert.Throws<SqliteException>(() => store.AcceptAiQuestionBatch(id, 1, batch, operation.OperationId, operation.InputDigest));
        Assert.Empty(store.ListQuestions(id));
        Assert.Equal("Pending", store.GetAiOperation(operation.OperationId)!.Status);
    }

    [Fact]
    public void AiQuestionBatchCommitsOnlyForCurrentPendingOperation()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源", At(8));
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var operation = store.BeginAiOperation(id, 1, "QuestionsGenerate", "虛構來源", null, null, null, "v1", "test", At(9));
        var reference = new SourceReference(source.Id, 1, 0, 2);
        QuestionRecord[] batch = [new(QuestionId.New(), id, participant.Id, null, "第一題", "釐清", [reference], DraftState.Draft)];

        store.AcceptAiQuestionBatch(id, 1, batch, operation.OperationId, operation.InputDigest);
        Assert.Single(store.ListQuestions(id));
        Assert.Equal(("Ai", (long?)1), store.GetQuestionOrigin(batch[0].Id));
        Assert.Equal("Completed", store.GetAiOperation(operation.OperationId)!.Status);
        Assert.Throws<InvalidOperationException>(() => store.AcceptAiQuestionBatch(id, 1,
            [batch[0] with { Id = QuestionId.New() }], operation.OperationId, operation.InputDigest));
        Assert.Single(store.ListQuestions(id));
    }

    [Fact]
    public void AiQuestionBatchRejectsReplyAfterSourceChanges()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源", At(8));
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var operation = store.BeginAiOperation(id, 1, "QuestionsGenerate", "虛構來源", null, null, null, "v1", "test", At(9));
        var reference = new SourceReference(source.Id, 1, 0, 2);
        QuestionRecord[] batch = [new(QuestionId.New(), id, participant.Id, null, "第一題", "釐清", [reference], DraftState.Draft)];
        store.AppendSource(id, 1, "補充虛構來源", At(10));

        Assert.Throws<InvalidOperationException>(() => store.AcceptAiQuestionBatch(id, 1, batch, operation.OperationId, operation.InputDigest));
        Assert.Empty(store.ListQuestions(id));
        Assert.NotEqual("Completed", store.GetAiOperation(operation.OperationId)!.Status);
    }

    [Fact]
    public void AiAnalysisAcceptsRunAndCompletesOperationTogether()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源", At(8));
        var operation = store.BeginAiOperation(id, 1, "AnalysisGenerate", "虛構來源", null, null, null, "v1", "test", At(9));
        AnalysisElementInput[] elements = [new("待查", "待查", "虛構", "", ElementStatus.Satisfied, ElementInference.ConfirmedFact, [new SourceReference(source.Id, 1, 0, 2)])];

        var run = store.AddAnalysisRun(id, 1, "v1", "test", operation.InputDigest, null, operation.OperationId, true, "{}", elements, [], At(10));

        Assert.Single(store.ListAnalysisRuns(id));
        var completed = store.GetAiOperation(operation.OperationId)!;
        Assert.Equal("Completed", completed.Status);
        Assert.Equal(run.RunId.ToString("D"), completed.AcceptedArtifactId);
    }

    [Fact]
    public void AiAnalysisRejectsLateReplyWithoutSavingRun()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源", At(8));
        var operation = store.BeginAiOperation(id, 1, "AnalysisGenerate", "虛構來源", null, null, null, "v1", "test", At(9));
        store.AppendSource(id, 1, "補充虛構來源", At(10));
        AnalysisElementInput[] elements = [new("待查", "待查", "", "", ElementStatus.Unknown, ElementInference.SourceMissing, [])];

        Assert.Throws<InvalidOperationException>(() => store.AddAnalysisRun(id, 1, "v1", "test", operation.InputDigest, null,
            operation.OperationId, true, "{}", elements, [], At(10)));
        Assert.Empty(store.ListAnalysisRuns(id));
        Assert.NotEqual("Completed", store.GetAiOperation(operation.OperationId)!.Status);
    }

    // ---- 遷移與可重入 -------------------------------------------------------

    [Fact]
    public void V9DatabaseMigratesToV10WithBackupAndOldReadingsUnchanged()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源", At(8));
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var question = store.AddOpeningQuestion(id, participant.Id, "虛構問句", "釐清", [], At(8));
        store.ReviewQuestion(id, question.Id, true);
        store.MarkQuestionAsked(id, question.Id, At(8), participant.Id);
        store.RecordAnswer(id, question.Id, "虛構回答", At(9), participant.Id);
        store.AddDocumentVersion(id, DocumentSlot.Acceptance, "虛構.docx", "0A", 10);
        using (var downgrade = OpenRaw())
            Execute(downgrade, "PRAGMA user_version = 9");

        var reopened = SourceStore.OpenExisting(Pathname);
        Assert.Equal("虛構來源", Assert.Single(reopened.ReadSources(id)).Text);
        Assert.Equal("虛構回答", Assert.Single(reopened.ListAnswers(id)).Text);
        Assert.Single(reopened.ListDocumentVersions(id));
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v9-*.bak"));
        using (var versionConnection = OpenRaw())
            Assert.Equal(21L, ReadVersion(versionConnection));
    }

    [Fact]
    public void NewDatabaseIsCreatedAtVersionTenWithLegalSourceTables()
    {
        SourceStore.CreateNew(Pathname);
        using (var versionConnection = OpenRaw())
            Assert.Equal(21L, ReadVersion(versionConnection));
        using var connection = OpenRaw();
        foreach (string table in new[] { "ai_operation", "legal_source", "legal_source_verification" })
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name='{table}'";
            Assert.Equal(1L, command.ExecuteScalar());
        }
    }

    // ---- 法源契約（負向九列＋正向） -------------------------------------------

    [Fact]
    public void LegalSourceInitialStatusCannotBeVerified()
    {
        var store = SourceStore.CreateNew(Pathname);
        Assert.Throws<ArgumentException>(() =>
            store.AddLegalSource("刑法", "2026-07-22", null, Sha("x"), null, "Verified", null, At(8)));
    }

    [Fact]
    public void DuplicateSha256DoesNotCreateSecondLegalSource()
    {
        var store = SourceStore.CreateNew(Pathname);
        string sha = Sha("法規內容");
        var first = store.AddLegalSource("刑法", "2026-07-22", null, sha, null, "RetrievedUnreviewed", null, At(8));
        var second = store.AddLegalSource("刑法", "2026-07-22", null, sha, null, "RetrievedUnreviewed", null, At(9));
        Assert.Equal(first.SourceId, second.SourceId);
        Assert.Single(store.ListLegalSources());
    }

    [Fact]
    public void UnverifiedTranscriptRequiresTranscriptSourceAndKeepsNullSha()
    {
        var store = SourceStore.CreateNew(Pathname);
        Assert.Throws<ArgumentException>(() => store.AddLegalSource("113函", null, null, null, null, "UnverifiedTranscript", null, At(8)));
        var source = store.AddLegalSource("113年10月11日警署刑偵字第1130013461號函", null, null, null, "內部轉錄", "UnverifiedTranscript", null, At(8));
        Assert.Null(source.Sha256);
        Assert.Equal("UnverifiedTranscript", source.SourceStatus);
    }

    [Fact]
    public void SourceMissingOrUnverifiedTranscriptCannotBecomeVerifiedDirectly()
    {
        var store = SourceStore.CreateNew(Pathname);
        var missing = store.AddLegalSource("某函", null, null, null, null, "SourceMissing", null, At(8));
        var transcript = store.AddLegalSource("113函", null, null, null, "轉錄", "UnverifiedTranscript", null, At(8));
        string sha = Sha("原件");

        // SourceMissing → Verified：被轉移 trigger 拒絕。
        Assert.Throws<SqliteException>(() => store.UpdateLegalSource(missing.SourceId, sourceStatus: "Verified"));
        // UnverifiedTranscript → Verified（即使有驗證事件也不行：狀態機先擋）。
        store.AddLegalSourceVerification(transcript.SourceId, sha, "v1", At(9), "審查者", "比對原件", "核定-001", "證據-001", null);
        Assert.Throws<SqliteException>(() => store.UpdateLegalSource(transcript.SourceId, sourceStatus: "Verified"));
    }

    [Fact]
    public void VerifiedWithoutMatchingEventIsRejectedIncludingInsert()
    {
        var store = SourceStore.CreateNew(Pathname);
        var source = store.AddLegalSource("刑法", "2026-07-22", null, Sha("原件A"), null, "RetrievedUnreviewed", null, At(8));

        // 無驗證事件 → UPDATE 成 Verified 被拒。
        Assert.Throws<SqliteException>(() => store.UpdateLegalSource(source.SourceId, sourceStatus: "Verified"));

        // 直接 INSERT Verified（無事件）也被拒。
        using var connection = OpenRaw();
        using var command = connection.CreateCommand();
        command.CommandText = $"INSERT INTO legal_source(source_id, name, version, sha256, source_status, created_at, updated_at) VALUES ('{Guid.NewGuid()}', '直插', 'v1', '{Sha("B")}', 'Verified', 'x', 'x')";
        Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
    }

    [Fact]
    public void VerificationEventWithMismatchedShaOrMissingApprovalIsRejected()
    {
        var store = SourceStore.CreateNew(Pathname);
        var source = store.AddLegalSource("刑法", "2026-07-22", null, Sha("原件A"), null, "RetrievedUnreviewed", null, At(8));

        // SHA 不符的事件 → 之後升 Verified 被拒（事件本身可寫入，但比對不成立）。
        store.AddLegalSourceVerification(source.SourceId, Sha("不符"), "2026-07-22", At(9), "審查者", "比對", "核定-001", "證據-001", null);
        Assert.Throws<SqliteException>(() => store.UpdateLegalSource(source.SourceId, sourceStatus: "Verified"));

        // 缺 approval_ref 的事件 → 契約要求非空，直接被拒。
        Assert.Throws<ArgumentException>(() =>
            store.AddLegalSourceVerification(source.SourceId, Sha("原件A"), "2026-07-22", At(10), "審查者", "比對", "", "證據-001", null));
    }

    [Fact]
    public void VerifiedSourceCannotChangeShaOrVersionWithoutSuperseding()
    {
        var store = SourceStore.CreateNew(Pathname);
        string sha = Sha("原件A");
        var source = store.AddLegalSource("刑法", "2026-07-22", null, sha, null, "RetrievedUnreviewed", null, At(8));
        store.AddLegalSourceVerification(source.SourceId, sha, "2026-07-22", At(9), "審查者", "比對原件", "核定-001", "證據-001", null);
        store.UpdateLegalSource(source.SourceId, sourceStatus: "Verified", recordedAt: At(10));
        Assert.Equal("Verified", store.GetLegalSource(source.SourceId)!.SourceStatus);

        // Verified 後改 SHA／version → 凍結 trigger 拒絕。
        Assert.Throws<SqliteException>(() => store.UpdateLegalSource(source.SourceId, sha256: Sha("改掉")));
        Assert.Throws<SqliteException>(() => store.UpdateLegalSource(source.SourceId, version: "2026-08-01"));

        // Verified → Superseded 允許；Superseded 不得直接轉回 Verified。
        store.UpdateLegalSource(source.SourceId, sourceStatus: "Superseded", supersededBy: "新版法規", recordedAt: At(11));
        Assert.Equal("Superseded", store.GetLegalSource(source.SourceId)!.SourceStatus);
        Assert.Throws<SqliteException>(() => store.UpdateLegalSource(source.SourceId, sourceStatus: "Verified"));
    }

    [Fact]
    public void LegalSourceAndVerificationRowsCannotBeDeleted()
    {
        var store = SourceStore.CreateNew(Pathname);
        var source = store.AddLegalSource("刑法", "2026-07-22", null, Sha("原件A"), null, "RetrievedUnreviewed", null, At(8));
        store.AddLegalSourceVerification(source.SourceId, Sha("原件A"), "2026-07-22", At(9), "審查者", "比對", "核定-001", "證據-001", null);
        using var connection = OpenRaw();
        Assert.Throws<SqliteException>(() => Execute(connection, $"DELETE FROM legal_source WHERE source_id = '{source.SourceId}'"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM legal_source_verification"));
    }

    [Fact]
    public void FullVerifiedPathFromRetrievedUnreviewedSucceeds()
    {
        var store = SourceStore.CreateNew(Pathname);
        string sha = Sha("原件A");
        var source = store.AddLegalSource("中華民國刑法", "2026-07-22", "2026-07-22", sha, null, "RetrievedUnreviewed", null, At(8));
        store.AddLegalSourceVerification(source.SourceId, sha, "2026-07-22", At(9), "審查者甲", "與 raw 快照逐字比對", "核定-001", "evaluation/legal-sources/raw", null);
        store.UpdateLegalSource(source.SourceId, sourceStatus: "Verified", recordedAt: At(10));
        var verified = store.GetLegalSource(source.SourceId)!;
        Assert.Equal("Verified", verified.SourceStatus);
        Assert.Single(store.ListLegalSourceVerifications(source.SourceId));
    }

    // ---- ai_operation 契約 ---------------------------------------------------

    [Fact]
    public void AiOperationRecordsDigestsAndCompletesOnceWithMatchingDigest()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源", At(8));

        var op = store.AddAiOperation(id, 1, "AnalysisGenerate", "{\"prompt\":\"虛構\"}", Sha("answers"), Sha("evidence"), Sha("legal"), "rules-v1", "glm-5.3-flash", At(9));
        Assert.Equal("Pending", op.Status);
        Assert.Equal(64, op.InputDigest.Length);
        Assert.Equal(64, op.RequestHash.Length);

        // 重算相符 → 接受；寫入 accepted_artifact 與 completed_at。
        store.CompleteAiOperation(op.OperationId, op.InputDigest, "analysis_draft", Guid.NewGuid().ToString("D"), At(10));
        var completed = store.GetAiOperation(op.OperationId)!;
        Assert.Equal("Completed", completed.Status);
        Assert.NotNull(completed.CompletedAt);
        Assert.Equal("analysis_draft", completed.AcceptedArtifactKind);

        // 同一 operation_id 二次完成 → 狀態機拒絕。
        Assert.Throws<InvalidOperationException>(() => store.CompleteAiOperation(op.OperationId, op.InputDigest, "analysis_draft", Guid.NewGuid().ToString("D"), At(11)));
    }

    [Fact]
    public void FailureCleanupDiscardsOnlyPendingOperations()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源", At(8));
        var pending = store.BeginAiOperation(id, 1, "AnalysisGenerate", "{}", null, null, null, "v1", "test", At(9));
        var completed = store.BeginAiOperation(id, 1, "AnalysisGenerate", "{}", null, null, null, "v1", "test", At(9));
        store.CompleteAiOperation(completed.OperationId, completed.InputDigest, "analysis_draft", Guid.NewGuid().ToString("D"), At(10));

        Assert.True(store.TryDiscardPendingAiOperation(pending.OperationId, "AI operation failed before acceptance."));
        Assert.False(store.TryDiscardPendingAiOperation(pending.OperationId, "must not overwrite reason"));
        Assert.False(store.TryDiscardPendingAiOperation(completed.OperationId, "must not discard completed"));
        Assert.Equal("Discarded", store.GetAiOperation(pending.OperationId)!.Status);
        Assert.Throws<InvalidOperationException>(() => store.TryDiscardPendingAiOperation(Guid.NewGuid().ToString("D"), "unknown operation"));
        Assert.Equal("AI operation failed before acceptance.", store.GetAiOperation(pending.OperationId)!.DiscardedReason);
        Assert.Equal("Completed", store.GetAiOperation(completed.OperationId)!.Status);
    }

    [Fact]
    public void AiOperationWithChangedInputDigestIsSupersededNotAccepted()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源", At(8));
        var op = store.AddAiOperation(id, 1, "QuestionsGenerate", "{\"prompt\":\"虛構\"}", null, null, null, "rules-v1", "glm-5.3-flash", At(9));

        // 回答更正後重算 digest 不同 → Complete 被拒；改走 Discard 標記原因。
        string changed = Sha("更正後輸入");
        Assert.Throws<InvalidOperationException>(() => store.CompleteAiOperation(op.OperationId, changed, "question_plan", Guid.NewGuid().ToString("D"), At(10)));
        store.DiscardAiOperation(op.OperationId, "INPUT_CHANGED");
        var discarded = store.GetAiOperation(op.OperationId)!;
        Assert.Equal("Discarded", discarded.Status);
        Assert.Equal("INPUT_CHANGED", discarded.DiscardedReason);

        // 晚到回覆想再接受已解析的操作 → 拒絕。
        Assert.Throws<InvalidOperationException>(() => store.CompleteAiOperation(op.OperationId, op.InputDigest, "question_plan", Guid.NewGuid().ToString("D"), At(11)));
    }

    [Fact]
    public void DiscardRequiresReasonAndOperationRequiresExistingCase()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源", At(8));
        var op = store.AddAiOperation(id, 1, "FollowUpGenerate", "{}", null, null, null, "rules-v1", "glm", At(9));
        Assert.Throws<ArgumentException>(() => store.DiscardAiOperation(op.OperationId, ""));

        // 不存在的 case → DB trigger 拒絕。
        Assert.Throws<SqliteException>(() => store.AddAiOperation(CaseId.New(), 1, "AnalysisGenerate", "{}", null, null, null, "rules-v1", "glm", At(9)));
    }

    [Fact]
    public void AiOperationRowsCannotBeDeleted()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源", At(8));
        var op = store.AddAiOperation(id, 1, "AnalysisGenerate", "{}", null, null, null, "rules-v1", "glm", At(9));
        using var connection = OpenRaw();
        Assert.Throws<SqliteException>(() => Execute(connection, $"DELETE FROM ai_operation WHERE operation_id = '{op.OperationId}'"));
    }

    // ---- 審查 findings 修復回歸（2026-11-13 review） ---------------------------

    [Fact]
    public void VerifiedSourceCannotSwapValuesWhileSupersedingInSingleUpdate()
    {
        // 審查 finding 1：單一 UPDATE 同時 Verified→Superseded＋改 sha/version 必須被凍結 trigger 拒絕。
        var store = SourceStore.CreateNew(Pathname);
        string sha = Sha("原件A");
        var source = store.AddLegalSource("刑法", "2026-07-22", "2026-07-22", sha, null, "RetrievedUnreviewed", null, At(8));
        store.AddLegalSourceVerification(source.SourceId, sha, "2026-07-22", At(9), "審查者", "比對", "核定-001", "證據-001", null);
        store.UpdateLegalSource(source.SourceId, sourceStatus: "Verified", recordedAt: At(10));
        using var connection = OpenRaw();
        using var command = connection.CreateCommand();
        command.CommandText = $"UPDATE legal_source SET sha256 = '{Sha("篡改")}', version = '2026-08-01', source_status = 'Superseded' WHERE source_id = '{source.SourceId}'";
        Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        Assert.Equal("Verified", store.GetLegalSource(source.SourceId)!.SourceStatus);
    }

    [Fact]
    public void AiOperationResolvedRowAndInputFieldsCannotBeTampered()
    {
        // 審查 findings 2＋4：已解析列不可改任何解析欄；輸入欄位永不可改；INSERT 不得跳過 Pending。
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源", At(8));
        var op = store.AddAiOperation(id, 1, "AnalysisGenerate", "{}", null, null, null, "rules-v1", "glm", At(9));
        store.CompleteAiOperation(op.OperationId, op.InputDigest, "analysis_draft", Guid.NewGuid().ToString("D"), At(10));

        using var connection = OpenRaw();
        Assert.Throws<SqliteException>(() => Execute(connection, $"UPDATE ai_operation SET input_digest = '{Sha("x")}' WHERE operation_id = '{op.OperationId}'"));
        Assert.Throws<SqliteException>(() => Execute(connection, $"UPDATE ai_operation SET input_snapshot = '{{}}' WHERE operation_id = '{op.OperationId}'"));
        Assert.Throws<SqliteException>(() => Execute(connection, $"UPDATE ai_operation SET rule_version = 'tampered' WHERE operation_id = '{op.OperationId}'"));
        Assert.Throws<SqliteException>(() => Execute(connection, $"UPDATE ai_operation SET completed_at = '2020-01-01T00:00:00Z' WHERE operation_id = '{op.OperationId}'"));
        Assert.Throws<SqliteException>(() => Execute(connection, $"UPDATE ai_operation SET discarded_reason = NULL WHERE operation_id = '{op.OperationId}'"));

        string forged = Guid.NewGuid().ToString("D");
        Assert.Throws<SqliteException>(() => Execute(connection,
            $"INSERT INTO ai_operation(operation_id, case_id, source_revision, input_digest, input_snapshot, kind, rule_version, model_version, request_hash, status, created_at) VALUES ('{forged}', '{id.Value.ToString("D")}', 1, '{Sha("x")}', '{{}}', 'AnalysisGenerate', 'r', 'm', '{Sha("y")}', 'Completed', 'x')"));
    }

    [Fact]
    public void SourceMissingCanAdvanceToRetrievedUnreviewedWithRequiredFields()
    {
        // 審查 finding 3：兩條合法轉移必須能補上規格必要欄位（retrieved_at／transcript_source）。
        var store = SourceStore.CreateNew(Pathname);
        var missing = store.AddLegalSource("某函", null, null, null, null, "SourceMissing", null, At(8));
        string sha = Sha("原件");
        store.UpdateLegalSource(missing.SourceId, sourceStatus: "RetrievedUnreviewed", version: "v1", sha256: sha, retrievedAt: At(9).ToString("O"), recordedAt: At(9));
        var retrieved = store.GetLegalSource(missing.SourceId)!;
        Assert.Equal("RetrievedUnreviewed", retrieved.SourceStatus);
        Assert.Equal(sha, retrieved.Sha256);
        Assert.NotNull(retrieved.RetrievedAt);

        var transcriptPath = store.AddLegalSource("另函", null, null, null, null, "SourceMissing", null, At(8));
        store.UpdateLegalSource(transcriptPath.SourceId, sourceStatus: "UnverifiedTranscript", transcriptSource: "內部轉錄", recordedAt: At(9));
        var transcript = store.GetLegalSource(transcriptPath.SourceId)!;
        Assert.Equal("UnverifiedTranscript", transcript.SourceStatus);
        Assert.Equal("內部轉錄", transcript.TranscriptSource);
    }

    [Fact]
    public void CompleteWithMalformedDigestThrowsArgumentNotInvalidOperation()
    {
        // 審查 finding 5：畸形 digest 以 ArgumentException 分流，不會誤判成 INPUT_CHANGED。
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源", At(8));
        var op = store.AddAiOperation(id, 1, "AnalysisGenerate", "{}", null, null, null, "rules-v1", "glm", At(9));
        Assert.Throws<ArgumentException>(() => store.CompleteAiOperation(op.OperationId, "", "analysis_draft", "artifact", At(10)));
        Assert.Throws<ArgumentException>(() => store.CompleteAiOperation(op.OperationId, "short", "analysis_draft", "artifact", At(10)));
        // 正確的 INPUT_CHANGED 路徑仍以 InvalidOperationException 分流。
        Assert.Throws<InvalidOperationException>(() => store.CompleteAiOperation(op.OperationId, Sha("不同輸入"), "analysis_draft", "artifact", At(10)));
    }

    [Fact]
    public void InputChangedCanBeMarkedSupersededPerSpec()
    {
        // 審查 finding 8：規格 §4.4 INPUT_CHANGED → Superseded 有 API 路徑。
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源", At(8));
        var op = store.AddAiOperation(id, 1, "QuestionsGenerate", "{}", null, null, null, "rules-v1", "glm", At(9));
        store.DiscardAiOperation(op.OperationId, "INPUT_CHANGED", "Superseded");
        var record = store.GetAiOperation(op.OperationId)!;
        Assert.Equal("Superseded", record.Status);
        Assert.Equal("INPUT_CHANGED", record.DiscardedReason);
        Assert.Throws<ArgumentException>(() => store.DiscardAiOperation(Guid.NewGuid().ToString("D"), "x", "Completed"));
    }

    [Fact]
    public void FailedV9MigrationRollsBackToVersionNine()
    {
        // 審查 finding 6：v9→v10 遷移中途失敗 → 交易回滾，DB 維持 v9 且可開啟（對稱於 v6 失敗注入測試）。
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源", At(8));
        using (var downgrade = OpenRaw())
            Execute(downgrade, "PRAGMA user_version = 9");
        // 注入失敗：v10 遷移要 CREATE TABLE legal_source（v9 資料庫沒有）；
        // 但 downgrade 只是 pragma，v10 的表還在——先DROP 再放一個同名 VIEW，讓 CREATE TABLE 失敗。
        using (var damaged = OpenRaw())
        {
            Execute(damaged, "DROP TABLE legal_source_verification");
            Execute(damaged, "DROP TABLE ai_operation");
            Execute(damaged, "DROP TABLE legal_source");
            Execute(damaged, "CREATE VIEW legal_source AS SELECT 1 AS broken");
        }

        Assert.ThrowsAny<Exception>(() => SourceStore.OpenExisting(Pathname));
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v9-*.bak"));
        using (var connection = OpenRaw())
            Assert.Equal(9L, ReadVersion(connection));

        // 清掉注入後可正常遷移（可恢復性）。
        using (var repair = OpenRaw())
            Execute(repair, "DROP VIEW legal_source");
        var reopened = SourceStore.OpenExisting(Pathname);
        using (var versionConnection = OpenRaw())
            Assert.Equal(21L, ReadVersion(versionConnection));
        Assert.Equal("虛構來源", Assert.Single(reopened.ReadSources(id)).Text);
    }

    [Fact]
    public void DuplicateSha256ViaDirectSqlIsRejectedByUniqueIndex()
    {
        // 審查 finding 7：同 sha256 去重在 DB 層也有 UNIQUE 索引防線。
        var store = SourceStore.CreateNew(Pathname);
        string sha = Sha("原件A");
        store.AddLegalSource("刑法", "2026-07-22", null, sha, null, "RetrievedUnreviewed", null, At(8));
        using var connection = OpenRaw();
        Assert.Throws<SqliteException>(() => Execute(connection,
            $"INSERT INTO legal_source(source_id, name, version, sha256, source_status, created_at, updated_at) VALUES ('{Guid.NewGuid()}', '重複', 'v1', '{sha}', 'RetrievedUnreviewed', 'x', 'x')"));
        // NULL sha256 不去重（規格明載）：多筆 UnverifiedTranscript 並存合法。
        store.AddLegalSource("甲函", null, null, null, "轉錄1", "UnverifiedTranscript", null, At(9));
        store.AddLegalSource("乙函", null, null, null, "轉錄2", "UnverifiedTranscript", null, At(9));
        Assert.Equal(3, store.ListLegalSources().Count);
    }

    private static long ReadVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return (long)command.ExecuteScalar()!;
    }
}
