using Judicial3.Domain;
using Judicial3.Storage;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: Judicial3.SourceCheck <new-synthetic-sqlite-path>");
    return 2;
}

try
{
    var store = SourceStore.CreateNew(args[0]);
    var caseId = CaseId.New();
    var other = CaseId.New();
    store.CreateCase(caseId, "虛構甲案");
    store.CreateCase(other, "虛構乙案");
    var timestamp = DateTimeOffset.Parse("2026-01-01T00:00:00+08:00");
    store.AppendSource(caseId, 0, "原始虛構來源", timestamp);
    var draft = store.AddAnalysisDraft(caseId, "虛構分析草稿", 1);
    store.ReviewAnalysis(caseId, draft.Id, true);
    store.AppendSource(caseId, 1, "補充虛構來源", timestamp);
    store.AppendSource(other, 0, "另一案件來源", timestamp);
    var reopened = SourceStore.OpenExisting(args[0]);
    if (!reopened.ReadSources(caseId).Select(s => s.Text).SequenceEqual(["原始虛構來源", "補充虛構來源"]) ||
        !reopened.ReadSources(other).Select(s => s.Text).SequenceEqual(["另一案件來源"]))
        throw new InvalidOperationException("Reopened source records differ from the input.");
    if (reopened.ReadAnalysisDrafts(caseId).Single().State != DraftState.Stale)
        throw new InvalidOperationException("Source revision did not mark analysis stale.");
    bool rejected = false;
    try { reopened.AppendSource(caseId, 1, "禁止的舊版提交", timestamp); }
    catch (InvalidOperationException) { rejected = true; }
    if (!rejected) throw new InvalidOperationException("Stale revision was accepted.");
    Console.WriteLine("PASS: synthetic source append, reopen, case isolation, stale analysis and revision rejection");
    Console.WriteLine("Database: " + Path.GetFullPath(args[0]));
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine("FAIL: " + ex.Message);
    return 1;
}
