using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;

namespace HospitalScheduler.Database;

// Jednoduchy zaznam pro dotazovani rozpisu konkretniho lekare
public class DoctorShiftRecord
{
    public long ScheduleId { get; set; }
    public double FairnessScore { get; set; }
    public int Day { get; set; }
    public string ShiftType { get; set; } = "";
}

// Spravuje pripojeni k SQLite databazi a ukladani rozpisu a logu
public class DatabaseManager
{
    private readonly string _connectionString;
    private readonly string _schemaPath;

    /// <summary>Inicializuje spravce databaze pro zadany soubor DB a SQL schema.</summary>
    /// <param name="dbPath">Cesta k SQLite databazovemu souboru.</param>
    /// <param name="schemaPath">Volitelna cesta k souboru schema.sql.</param>
    public DatabaseManager(string dbPath = "hospital.db", string? schemaPath = null)
    {
        _connectionString = "Data Source=" + dbPath;

        if (schemaPath == null)
        {
            string baseDir = AppContext.BaseDirectory;
            _schemaPath = Path.Combine(baseDir, "Database", "schema.sql");
        }
        else
        {
            _schemaPath = schemaPath;
        }
    }

    private SqliteConnection Connect()
    {
        SqliteConnection connection = new SqliteConnection(_connectionString);
        connection.Open();

        using (SqliteCommand pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = ON;";
            pragma.ExecuteNonQuery();
        }

        return connection;
    }

    /// <summary>Vytvori tabulky v databazi podle souboru schema.sql, pokud jeste neexistuji.</summary>
    public void Initialize()
    {
        if (!File.Exists(_schemaPath))
        {
            throw new FileNotFoundException("Schema file not found: " + _schemaPath);
        }

        string sqlScript = File.ReadAllText(_schemaPath);

        using (SqliteConnection connection = Connect())
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText = sqlScript;
            command.ExecuteNonQuery();
        }
    }

    /// <summary>Zalozi novy zaznam behu vypoctu a vrati jeho ID.</summary>
    /// <param name="hospitalName">Nazev nemocnice.</param>
    /// <param name="runMode">Textovy popis rezimu vypoctu.</param>
    /// <returns>Pridelene ID behu v databazi.</returns>
    public long CreateRun(string hospitalName, string runMode)
    {
        string nowText = DateTime.Now.ToString("O");

        using (SqliteConnection connection = Connect())
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText =
                "INSERT INTO runs (hospital_name, run_mode, started_at, status) VALUES (@name, @mode, @started, @status); " +
                "SELECT last_insert_rowid();";
            command.Parameters.AddWithValue("@name", hospitalName);
            command.Parameters.AddWithValue("@mode", runMode);
            command.Parameters.AddWithValue("@started", nowText);
            command.Parameters.AddWithValue("@status", "RUNNING");

            object? result = command.ExecuteScalar();
            return Convert.ToInt64(result);
        }
    }

    /// <summary>Aktualizuje stav beziciho nebo ukonceneho vypoctu.</summary>
    /// <param name="runId">ID behu v tabulce runs.</param>
    /// <param name="status">Novy stav (napr. RUNNING, FINISHED, STOPPED).</param>
    public void UpdateRunStatus(long runId, string status)
    {
        using (SqliteConnection connection = Connect())
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE runs SET status = @status WHERE id = @id;";
            command.Parameters.AddWithValue("@status", status);
            command.Parameters.AddWithValue("@id", runId);
            command.ExecuteNonQuery();
        }
    }

    /// <summary>Ulozi kompletni rozpis i jeho jednotlive smeny v jedne databazove transakci.</summary>
    /// <param name="runId">ID behu, ke kteremu rozpis patri.</param>
    /// <param name="scheduleDict">Slovnik smen rozpisu.</param>
    /// <param name="fairnessScore">Vypoctene skore ferovosti.</param>
    /// <returns>Pridelene ID ulozeneho rozpisu.</returns>
    public long SaveSchedule(long runId, Dictionary<string, List<string>> scheduleDict, double fairnessScore = 0.0)
    {
        string nowText = DateTime.Now.ToString("O");

        using (SqliteConnection connection = Connect())
        using (SqliteTransaction transaction = connection.BeginTransaction())
        {
            long scheduleId;
            using (SqliteCommand insertSchedule = connection.CreateCommand())
            {
                insertSchedule.Transaction = transaction;
                insertSchedule.CommandText =
                    "INSERT INTO schedules (run_id, fairness_score, created_at) VALUES (@runId, @score, @createdAt); " +
                    "SELECT last_insert_rowid();";
                insertSchedule.Parameters.AddWithValue("@runId", runId);
                insertSchedule.Parameters.AddWithValue("@score", fairnessScore);
                insertSchedule.Parameters.AddWithValue("@createdAt", nowText);
                scheduleId = Convert.ToInt64(insertSchedule.ExecuteScalar());
            }

            foreach (KeyValuePair<string, List<string>> entry in scheduleDict)
            {
                // Klic ma tvar "den_smena", napr. "0_day"
                string[] parts = entry.Key.Split('_');
                int day = int.Parse(parts[0]);
                string shiftType = parts[1];

                foreach (string doctorName in entry.Value)
                {
                    using (SqliteCommand insertShift = connection.CreateCommand())
                    {
                        insertShift.Transaction = transaction;
                        insertShift.CommandText =
                            "INSERT INTO shift_assignments (schedule_id, day, shift_type, doctor_name) " +
                            "VALUES (@scheduleId, @day, @shiftType, @doctorName);";
                        insertShift.Parameters.AddWithValue("@scheduleId", scheduleId);
                        insertShift.Parameters.AddWithValue("@day", day);
                        insertShift.Parameters.AddWithValue("@shiftType", shiftType);
                        insertShift.Parameters.AddWithValue("@doctorName", doctorName);
                        insertShift.ExecuteNonQuery();
                    }
                }
            }

            transaction.Commit();
            return scheduleId;
        }
    }

    /// <summary>Vrati vsechny ulozene smeny konkretniho lekare v ramci daneho behu.</summary>
    /// <param name="runId">ID behu.</param>
    /// <param name="doctorName">Jmeno lekare.</param>
    /// <returns>Seznam smen lekare serazeny podle rozpisu a dne.</returns>
    public List<DoctorShiftRecord> GetSchedulesForDoctor(long runId, string doctorName)
    {
        List<DoctorShiftRecord> records = new List<DoctorShiftRecord>();

        using (SqliteConnection connection = Connect())
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText =
                "SELECT s.id, s.fairness_score, sa.day, sa.shift_type " +
                "FROM schedules s " +
                "JOIN shift_assignments sa ON s.id = sa.schedule_id " +
                "WHERE s.run_id = @runId AND sa.doctor_name = @doctorName " +
                "ORDER BY s.id, sa.day, sa.shift_type;";
            command.Parameters.AddWithValue("@runId", runId);
            command.Parameters.AddWithValue("@doctorName", doctorName);

            using (SqliteDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    DoctorShiftRecord item = new DoctorShiftRecord();
                    item.ScheduleId = reader.GetInt64(0);
                    item.FairnessScore = reader.GetDouble(1);
                    item.Day = reader.GetInt32(2);
                    item.ShiftType = reader.GetString(3);
                    records.Add(item);
                }
            }
        }

        return records;
    }

    /// <summary>Ulozi udalost pracovniho vlakna do databaze.</summary>
    /// <param name="runId">ID behu.</param>
    /// <param name="workerId">Cislo vlakna.</param>
    /// <param name="eventType">Typ udalosti (napr. START, END).</param>
    /// <param name="message">Popis udalosti.</param>
    public void SaveWorkerLog(long runId, int workerId, string eventType, string message)
    {
        string nowText = DateTime.Now.ToString("O");

        using (SqliteConnection connection = Connect())
        using (SqliteCommand command = connection.CreateCommand())
        {
            command.CommandText =
                "INSERT INTO worker_logs (run_id, worker_id, event_type, message, created_at) " +
                "VALUES (@runId, @workerId, @eventType, @message, @createdAt);";
            command.Parameters.AddWithValue("@runId", runId);
            command.Parameters.AddWithValue("@workerId", workerId);
            command.Parameters.AddWithValue("@eventType", eventType);
            command.Parameters.AddWithValue("@message", message);
            command.Parameters.AddWithValue("@createdAt", nowText);
            command.ExecuteNonQuery();
        }
    }
}
