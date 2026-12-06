using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TransferDesk.Core.Desk;
using TransferDesk.Core.Governance;

namespace TransferDesk.Api.Data;

public sealed class SqliteDeskStore : IDisposable
{
    private readonly string _connectionString;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public SqliteDeskStore(string connectionString) => _connectionString = connectionString;

    public string ConnectionString => _connectionString;

    public void EnsureCreated()
    {
        _gate.Wait();
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS cases (
                  id TEXT PRIMARY KEY,
                  opened_utc TEXT NOT NULL,
                  sla_due_utc TEXT NOT NULL,
                  status TEXT NOT NULL,
                  payload TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS governance_log (
                  id INTEGER PRIMARY KEY AUTOINCREMENT,
                  occurred_utc TEXT NOT NULL,
                  case_id TEXT NOT NULL,
                  model_version TEXT NOT NULL,
                  prompt_version TEXT NOT NULL,
                  rules_version TEXT NOT NULL,
                  drafter_version TEXT NOT NULL,
                  evidence_ids TEXT NOT NULL,
                  decision TEXT NOT NULL,
                  reviewer TEXT NOT NULL,
                  action TEXT NOT NULL,
                  draft_text TEXT NOT NULL,
                  note TEXT
                );

                CREATE TRIGGER IF NOT EXISTS governance_log_no_update
                BEFORE UPDATE ON governance_log
                BEGIN
                  SELECT RAISE(ABORT, 'governance log is append-only');
                END;

                CREATE TRIGGER IF NOT EXISTS governance_log_no_delete
                BEFORE DELETE ON governance_log
                BEGIN
                  SELECT RAISE(ABORT, 'governance log is append-only');
                END;
                """;
            command.ExecuteNonQuery();
        }
        finally
        {
            _gate.Release();
        }
    }

    public bool HasCases()
    {
        _gate.Wait();
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM cases;";
            return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void InsertCases(IReadOnlyList<StoredCase> cases)
    {
        _gate.Wait();
        try
        {
            using var connection = Open();
            using var tx = connection.BeginTransaction();
            foreach (var stored in cases)
            {
                using var command = connection.CreateCommand();
                command.Transaction = tx;
                command.CommandText = """
                    INSERT INTO cases (id, opened_utc, sla_due_utc, status, payload)
                    VALUES ($id, $opened, $due, $status, $payload);
                    """;
                BindCase(command, stored);
                command.ExecuteNonQuery();
            }

            tx.Commit();
        }
        finally
        {
            _gate.Release();
        }
    }

    public IReadOnlyList<StoredCase> List()
    {
        _gate.Wait();
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT payload, status FROM cases;";
            using var reader = command.ExecuteReader();
            var list = new List<StoredCase>();
            while (reader.Read())
            {
                list.Add(ReadCase(reader.GetString(0), reader.GetString(1)));
            }

            return list;
        }
        finally
        {
            _gate.Release();
        }
    }

    public StoredCase? Get(string id)
    {
        _gate.Wait();
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT payload, status FROM cases WHERE id = $id;";
            command.Parameters.AddWithValue("$id", id);
            using var reader = command.ExecuteReader();
            if (!reader.Read())
            {
                return null;
            }

            return ReadCase(reader.GetString(0), reader.GetString(1));
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Save(StoredCase stored)
    {
        _gate.Wait();
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE cases
                SET opened_utc = $opened, sla_due_utc = $due, status = $status, payload = $payload
                WHERE id = $id;
                """;
            BindCase(command, stored);
            if (command.ExecuteNonQuery() != 1)
            {
                throw new InvalidOperationException($"Case {stored.Case.Id} was not updated.");
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public GovernanceEntry AppendGovernance(GovernanceEntry entry)
    {
        _gate.Wait();
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO governance_log (
                  occurred_utc, case_id, model_version, prompt_version, rules_version, drafter_version,
                  evidence_ids, decision, reviewer, action, draft_text, note)
                VALUES (
                  $occurred, $case, $model, $prompt, $rules, $drafter,
                  $evidence, $decision, $reviewer, $action, $draft, $note);
                SELECT last_insert_rowid();
                """;
            command.Parameters.AddWithValue("$occurred", entry.OccurredUtc.ToString("o", CultureInfo.InvariantCulture));
            command.Parameters.AddWithValue("$case", entry.CaseId);
            command.Parameters.AddWithValue("$model", entry.ModelVersion);
            command.Parameters.AddWithValue("$prompt", entry.PromptVersion);
            command.Parameters.AddWithValue("$rules", entry.RulesVersion);
            command.Parameters.AddWithValue("$drafter", entry.DrafterVersion);
            command.Parameters.AddWithValue("$evidence", entry.EvidenceIds);
            command.Parameters.AddWithValue("$decision", entry.Decision);
            command.Parameters.AddWithValue("$reviewer", entry.Reviewer);
            command.Parameters.AddWithValue("$action", entry.Action);
            command.Parameters.AddWithValue("$draft", entry.DraftText);
            command.Parameters.AddWithValue("$note", (object?)entry.Note ?? DBNull.Value);
            var id = Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            return entry with { Id = id };
        }
        finally
        {
            _gate.Release();
        }
    }

    public IReadOnlyList<GovernanceEntry> ListGovernance()
    {
        _gate.Wait();
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT id, occurred_utc, case_id, model_version, prompt_version, rules_version, drafter_version,
                       evidence_ids, decision, reviewer, action, draft_text, note
                FROM governance_log
                ORDER BY id;
                """;
            using var reader = command.ExecuteReader();
            var list = new List<GovernanceEntry>();
            while (reader.Read())
            {
                list.Add(new GovernanceEntry
                {
                    Id = reader.GetInt64(0),
                    OccurredUtc = DateTime.Parse(reader.GetString(1), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
                    CaseId = reader.GetString(2),
                    ModelVersion = reader.GetString(3),
                    PromptVersion = reader.GetString(4),
                    RulesVersion = reader.GetString(5),
                    DrafterVersion = reader.GetString(6),
                    EvidenceIds = reader.GetString(7),
                    Decision = reader.GetString(8),
                    Reviewer = reader.GetString(9),
                    Action = reader.GetString(10),
                    DraftText = reader.GetString(11),
                    Note = reader.IsDBNull(12) ? null : reader.GetString(12)
                });
            }

            return list;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose() => _gate.Dispose();

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static void BindCase(SqliteCommand command, StoredCase stored)
    {
        command.Parameters.AddWithValue("$id", stored.Case.Id);
        command.Parameters.AddWithValue("$opened", stored.Case.OpenedUtc.ToString("o", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$due", stored.Case.SlaDueUtc.ToString("o", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$status", stored.Status);
        command.Parameters.AddWithValue("$payload", JsonSerializer.Serialize(stored, DeskJson.Options));
    }

    private static StoredCase ReadCase(string payload, string status)
    {
        var stored = JsonSerializer.Deserialize<StoredCase>(payload, DeskJson.Options)
            ?? throw new InvalidOperationException("A case payload could not be read.");
        stored.Status = status;
        return stored;
    }
}
