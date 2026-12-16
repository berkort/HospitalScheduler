using System;
using System.Collections.Generic;
using System.IO;
using HospitalScheduler.Database;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;
using HospitalScheduler.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HospitalScheduler.Tests;

[TestClass]
public class RuleEngineTests
{
    [TestMethod]
    public void DoctorValidationAndQualificationWorks()
    {
        Doctor doc = new Doctor("Adam", new List<string> { "surgery" });
        Assert.IsTrue(doc.HasQualification("surgery"));
        Assert.IsFalse(doc.HasQualification("anesthesia"));

        Assert.ThrowsException<ArgumentException>(() => new Doctor("   "));
        Assert.ThrowsException<ArgumentNullException>(() => new Doctor(null!));
    }

    [TestMethod]
    public void AvailabilityMatrixBlockingWorks()
    {
        List<Doctor> doctors = new List<Doctor> { new Doctor("Adam"), new Doctor("Barbora") };
        AvailabilityMatrix matrix = new AvailabilityMatrix(doctors, 3);

        Assert.IsTrue(matrix.IsAvailable("Adam", 0, "day"));
        matrix.BlockDay("Adam", 0);
        Assert.IsFalse(matrix.IsAvailable("Adam", 0, "day"));
        Assert.IsFalse(matrix.IsAvailable("Adam", 0, "night"));
        Assert.IsTrue(matrix.IsAvailable("Barbora", 0, "day"));
    }

    [TestMethod]
    public void ShiftRequirementsAndPairRulesWork()
    {
        Doctor adam = new Doctor("Adam", new List<string> { "surgery" });
        Doctor david = new Doctor("David");
        Doctor barbora = new Doctor("Barbora", new List<string> { "surgery" });
        Doctor cyril = new Doctor("Cyril", new List<string> { "surgery" });

        ShiftRequirement req = new ShiftRequirement(
            0,
            "day",
            2,
            minQualifications: new Dictionary<string, int> { { "surgery", 1 } });

        PairRule pairForbid = new PairRule("forbidden_together", new List<string> { "Barbora", "Cyril" });
        PairRule pairRequire = new PairRule(
            "requires_one_of",
            new List<string> { "David" },
            allowedPartners: new List<string> { "Adam" });

        HospitalConfig config = new HospitalConfig(
            "Test Hospital",
            2,
            new List<Doctor> { adam, david, barbora, cyril },
            new List<ShiftRequirement> { req },
            pairRules: new List<PairRule> { pairForbid, pairRequire });

        AvailabilityMatrix matrix = new AvailabilityMatrix(config.Doctors, 2);
        RuleEngine engine = new RuleEngine(config, matrix);

        Dictionary<(int Day, string ShiftType), List<string>> emptySchedule =
            new Dictionary<(int Day, string ShiftType), List<string>>();

        // David + Adam ma 1 chirurga a splnuje requires_one_of -> true
        Assert.IsTrue(engine.IsShiftValid(emptySchedule, 0, "day", new List<string> { "David", "Adam" }));

        // David + Cyril nema Adama -> false
        Assert.IsFalse(engine.IsShiftValid(emptySchedule, 0, "day", new List<string> { "David", "Cyril" }));

        // Barbora + Cyril nesmi byt spolu -> false
        Assert.IsFalse(engine.IsShiftValid(emptySchedule, 0, "day", new List<string> { "Barbora", "Cyril" }));
    }

    [TestMethod]
    public void NoDayAfterNightLimitWorks()
    {
        Doctor adam = new Doctor("Adam");
        DoctorLimit limit = new DoctorLimit("Adam", 0, 2, noDayAfterNight: true, maxShiftsPerDay: 1);

        HospitalConfig config = new HospitalConfig(
            "Test",
            3,
            new List<Doctor> { adam },
            new List<ShiftRequirement>(),
            doctorLimits: new List<DoctorLimit> { limit });

        AvailabilityMatrix matrix = new AvailabilityMatrix(config.Doctors, 3);
        RuleEngine engine = new RuleEngine(config, matrix);

        Dictionary<(int Day, string ShiftType), List<string>> schedule =
            new Dictionary<(int Day, string ShiftType), List<string>>();
        schedule[(0, "night")] = new List<string> { "Adam" };
        schedule[(1, "day")] = new List<string> { "Adam" };

        Assert.IsFalse(engine.CheckDoctorLimits(schedule, "Adam", 1, "day"));
    }

    [TestMethod]
    public void ConfigLoaderLoadsVo1Scenario()
    {
        string scenarioPath = Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "scenarios", "vo1_simple.json"));

        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(scenarioPath);

        Assert.AreEqual(2, config.TotalDays);
        Assert.AreEqual(2, config.Doctors.Count);
        Assert.IsTrue(matrix.IsAvailable("Adam", 1, "night"));
    }

    [TestMethod]
    public void DatabaseManagerSaveAndQueryWorks()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "HospitalSchedulerTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            string dbPath = Path.Combine(tempDir, "test_hospital.db");
            string schemaPath = Path.Combine(AppContext.BaseDirectory, "Database", "schema.sql");

            DatabaseManager db = new DatabaseManager(dbPath, schemaPath);
            db.Initialize();

            long runId = db.CreateRun("Test Hospital", "LIMIT 1");
            Dictionary<(int Day, string ShiftType), List<string>> schedule =
                new Dictionary<(int Day, string ShiftType), List<string>>();
            schedule[(0, "day")] = new List<string> { "Adam" };
            schedule[(0, "night")] = new List<string> { "Barbora" };

            db.SaveSchedule(runId, schedule, fairnessScore: 1.5);

            List<DoctorShiftRecord> rows = db.GetSchedulesForDoctor(runId, "Adam");
            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual(0, rows[0].Day);
            Assert.AreEqual("day", rows[0].ShiftType);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                // Uvolnime SQLite connection pool pred smazanim docasneho souboru
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                Directory.Delete(tempDir, true);
            }
        }
    }
}
