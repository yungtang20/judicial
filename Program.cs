using Microsoft.Data.Sqlite;

string db = Path.Combine(Path.GetTempPath(), "probe-fz.db");
File.Delete(db);
using var c = new SqliteConnection($"Data Source={db};Pooling=false");
c.Open();

void Exec(string sql)
{
    using var cmd = c.CreateCommand();
    cmd.CommandText = sql;
    cmd.ExecuteNonQuery();
}

Exec("""
PRAGMA foreign_keys=OFF;
CREATE TABLE legal_source(
  source_id TEXT PRIMARY KEY NOT NULL, name TEXT NOT NULL, version TEXT, effective_date TEXT,
  sha256 TEXT CHECK(sha256 IS NULL OR length(sha256)=64), retrieved_at TEXT, transcript_source TEXT,
  source_status TEXT NOT NULL CHECK(source_status IN ('SourceMissing','UnverifiedTranscript','RetrievedUnreviewed','Verified','Superseded')),
  superseded_by TEXT, note TEXT, created_at TEXT NOT NULL, updated_at TEXT NOT NULL);
CREATE TABLE legal_source_verification(
  verification_id TEXT PRIMARY KEY NOT NULL, source_id TEXT NOT NULL REFERENCES legal_source(source_id),
  sha256 TEXT NOT NULL CHECK(length(sha256)=64), source_version TEXT NOT NULL, verified_at TEXT NOT NULL,
  verified_by TEXT NOT NULL, verification_method TEXT NOT NULL, approval_ref TEXT NOT NULL, evidence_ref TEXT NOT NULL, note TEXT);
CREATE TRIGGER legal_source_status_transition BEFORE UPDATE OF source_status ON legal_source
WHEN NOT (
  (OLD.source_status = NEW.source_status)
  OR (OLD.source_status='SourceMissing' AND NEW.source_status IN ('UnverifiedTranscript','RetrievedUnreviewed'))
  OR (OLD.source_status='UnverifiedTranscript' AND NEW.source_status='RetrievedUnreviewed')
  OR (OLD.source_status='RetrievedUnreviewed' AND NEW.source_status IN ('Verified','Superseded'))
  OR (OLD.source_status='Verified' AND NEW.source_status='Superseded')
) BEGIN SELECT RAISE(ABORT,'invalid transition'); END;
CREATE TRIGGER legal_source_verified_freeze BEFORE UPDATE OF sha256, version, effective_date ON legal_source
WHEN OLD.source_status='Verified' AND NEW.source_status='Verified'
BEGIN SELECT RAISE(ABORT,'freeze'); END;
""");

// Probe 1: Verified -> Superseded in one UPDATE while swapping sha256/version
Exec("INSERT INTO legal_source VALUES('s1','法','v1',NULL,'"+new string('a',64)+"','r',NULL,'Verified',NULL,NULL,'t','t')");
try
{
    Exec($"UPDATE legal_source SET sha256='{new string('b',64)}', version='v2', source_status='Superseded' WHERE source_id='s1'");
    using var q = c.CreateCommand();
    q.CommandText = "SELECT sha256, version, source_status FROM legal_source WHERE source_id='s1'";
    using var r = q.ExecuteReader(); r.Read();
    Console.WriteLine($"probe1: ALLOWED -> sha now {(r.GetString(0)[..8])}..., version {r.GetString(1)}, status {r.GetString(2)}");
}
catch (SqliteException e) { Console.WriteLine($"probe1: REJECTED -> {e.Message}"); }

// Probe 2: two-step: Supersede first (sha unchanged), then change sha while Superseded, then re-verify
File.Delete(db);
Exec("""
PRAGMA foreign_keys=OFF;
CREATE TABLE legal_source(
  source_id TEXT PRIMARY KEY NOT NULL, name TEXT NOT NULL, version TEXT, effective_date TEXT,
  sha256 TEXT CHECK(sha256 IS NULL OR length(sha256)=64), retrieved_at TEXT, transcript_source TEXT,
  source_status TEXT NOT NULL CHECK(source_status IN ('SourceMissing','UnverifiedTranscript','RetrievedUnreviewed','Verified','Superseded')),
  superseded_by TEXT, note TEXT, created_at TEXT NOT NULL, updated_at TEXT NOT NULL);
CREATE TRIGGER legal_source_verified_freeze BEFORE UPDATE OF sha256, version, effective_date ON legal_source
WHEN OLD.source_status='Verified' AND NEW.source_status='Verified'
BEGIN SELECT RAISE(ABORT,'freeze'); END;
CREATE TRIGGER legal_source_verified_row_freeze BEFORE UPDATE ON legal_source
WHEN OLD.source_status='Verified' AND NEW.source_status='Verified'
  AND (NEW.sha256 IS NOT OLD.sha256 OR NEW.version IS NOT OLD.version)
BEGIN SELECT RAISE(ABORT,'row freeze'); END;
""");
Exec($"INSERT INTO legal_source VALUES('s1','法','v1',NULL,'{new string('c',64)}','r',NULL,'Verified',NULL,NULL,'t','t')");
try
{
    Exec("UPDATE legal_source SET source_status='Superseded' WHERE source_id='s1'");
    Exec($"UPDATE legal_source SET sha256='{new string('d',64)}' WHERE source_id='s1'");
    Console.WriteLine("probe2: sha changed while Superseded: ALLOWED (expected contract path)");
}
catch (SqliteException e) { Console.WriteLine($"probe2: REJECTED -> {e.Message}"); }
