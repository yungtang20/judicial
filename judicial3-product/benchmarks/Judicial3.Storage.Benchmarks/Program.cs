using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;

[MemoryDiagnoser]
public class ListAnalysisRunsBenchmark
{
    private SourceStore store = null!;
    private CaseId caseId;
    private string directory = "";

    [Params(50, 200)]
    public int Runs { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        directory = Path.Combine(Path.GetTempPath(), "Judicial3-Bench-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "bench.sqlite3");
        store = SourceStore.CreateNew(path);
        caseId = CaseId.New();
        store.CreateCase(caseId, "基準虛構案");
        var src = store.AppendSource(caseId, 0, "來源一原文文字", DateTimeOffset.UtcNow);
        store.AppendSource(caseId, 1, "來源二原文文字", DateTimeOffset.UtcNow);

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        connection.Open();
        using var tx = connection.BeginTransaction();
        void Run(string sql, params (string Name, object Value)[] parameters)
        {
            using var cmd = connection.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
            foreach (var (name, value) in parameters) cmd.Parameters.AddWithValue(name, value);
            cmd.ExecuteNonQuery();
        }
        string caseText = caseId.Value.ToString("D");
        string at = "2026-01-01T00:00:00.0000000+00:00";
        for (int r = 0; r < Runs; r++)
        {
            string runId = Guid.NewGuid().ToString("D");
            Run("INSERT INTO analysis_run VALUES ($run,$case,2,'r1','m1',$digest,NULL,NULL,1,'{}',$at)",
                ("$run", runId), ("$case", caseText), ("$digest", new string('a', 64)), ("$at", at));
            for (int e = 0; e < 12; e++)
            {
                string el = Guid.NewGuid().ToString("D");
                Run("INSERT INTO analysis_element(element_id,run_id,case_id,offense,element,support,against,status,inference,created_at,article_key,law_version_id,verification_status) VALUES ($el,$run,$case,'詐欺','要件','','','Unknown','AiInference',$at,'刑法#339','v1','LEGAL_SOURCE_UNVERIFIED')",
                    ("$el", el), ("$run", runId), ("$case", caseText), ("$at", at));
                for (int q = 0; q < 2; q++)
                    Run("INSERT INTO analysis_element_quote VALUES ($qid,$el,$src,1,0,2,'來源',$at)",
                        ("$qid", Guid.NewGuid().ToString("D")), ("$el", el), ("$src", src.Id.Value.ToString("D")), ("$at", at));
                string fid = Guid.NewGuid().ToString("D");
                Run("INSERT INTO fact(id,case_id,content,confidence) VALUES ($fid,$case,'虛構事實','Asserted')",
                    ("$fid", fid), ("$case", caseText));
                Run("INSERT INTO analysis_element_fact VALUES ($el,$fid,$at)",
                    ("$el", el), ("$fid", fid), ("$at", at));
            }
            for (int g = 0; g < 2; g++)
                Run("INSERT INTO analysis_gap VALUES ($gid,$run,$case,'SubjectiveEvidence','虛構缺口',$at)",
                    ("$gid", Guid.NewGuid().ToString("D")), ("$run", runId), ("$case", caseText), ("$at", at));
        }
        tx.Commit();
    }

    [Benchmark]
    public int ListRuns() => store.ListAnalysisRuns(caseId).Count;

    [GlobalCleanup]
    public void Cleanup()
    {
        try { Directory.Delete(directory, recursive: true); } catch { }
    }
}

public static class Program
{
    public static void Main(string[] args) => BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}
