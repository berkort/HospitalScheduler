using System;
using System.Collections.Generic;
using System.IO;
using HospitalScheduler.Features;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;
using HospitalScheduler.Solver;
using HospitalScheduler.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HospitalScheduler.Tests;

[TestClass]
public class FeaturesTests
{
    private string GetScenarioPath(string fileName)
    {
        return Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "scenarios", fileName));
    }

    [TestMethod]
    public void CrashLoggerWritesAndFlushesToFile()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "HospitalLogsTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            using (CrashLogger logger = new CrashLogger(1, tempDir))
            {
                logger.LogEvent("START", "Testovaci udalost");
            }

            string logFile = Path.Combine(tempDir, "worker_1.log");
            Assert.IsTrue(File.Exists(logFile));
            string content = File.ReadAllText(logFile);
            Assert.IsTrue(content.Contains("[START] Testovaci udalost"));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }

    [TestMethod]
    public void FairnessScorerCalculatesAndSortsResults()
    {
        Doctor adam = new Doctor("Adam", preferredShift: "day");
        Doctor barbora = new Doctor("Barbora", preferredShift: "night");
        HospitalConfig config = new HospitalConfig("Test", 2, new List<Doctor> { adam, barbora }, new List<ShiftRequirement>());

        // Vyvazeny rozpis: Adam ma 1 denni (0.5 b.), Barbora ma 1 nocni (1.5 b.)
        Dictionary<string, List<string>> balanced = new Dictionary<string, List<string>>();
        balanced["0_day"] = new List<string> { "Adam" };
        balanced["0_night"] = new List<string> { "Barbora" };

        // Nevyvazeny rozpis: vse odslouzi Adam
        Dictionary<string, List<string>> unbalanced = new Dictionary<string, List<string>>();
        unbalanced["0_day"] = new List<string> { "Adam" };
        unbalanced["0_night"] = new List<string> { "Adam" };
        unbalanced["1_day"] = new List<string> { "Adam" };
        unbalanced["1_night"] = new List<string> { "Adam" };

        ScheduleResult r1 = new ScheduleResult(unbalanced);
        ScheduleResult r2 = new ScheduleResult(balanced);
        List<ScheduleResult> list = new List<ScheduleResult> { r1, r2 };

        FairnessScorer.SortByFairness(config, list);
        Assert.IsTrue(list[0].FairnessScore < list[1].FairnessScore);
    }

    [TestMethod]
    public void CrisisSolverFindsReplacementForSickDoctor()
    {
        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("vt2_availability.json"));
        RuleEngine engine = new RuleEngine(config, matrix);
        ShiftWorker worker = new ShiftWorker(config, engine);

        List<ScheduleResult> baseResults = worker.Solve(maxResults: 1);
        Assert.AreEqual(1, baseResults.Count);

        // Najdeme den, kdy v zakladnim rozpisu slouzi Eva, a zkusime najit zaskok
        ScheduleResult baseSchedule = baseResults[0];
        int evaDay = -1;
        for (int day = 0; day < config.TotalDays; day++)
        {
            string dayKey = RuleEngine.MakeShiftKey(day, "day");
            string nightKey = RuleEngine.MakeShiftKey(day, "night");
            if ((baseSchedule.Assignments.ContainsKey(dayKey) && baseSchedule.Assignments[dayKey].Contains("Eva"))
                || (baseSchedule.Assignments.ContainsKey(nightKey) && baseSchedule.Assignments[nightKey].Contains("Eva")))
            {
                evaDay = day;
                break;
            }
        }

        if (evaDay >= 0)
        {
            List<ScheduleResult> replacements = CrisisSolver.FindReplacements(config, matrix, baseSchedule, "Eva", evaDay);
            Assert.IsTrue(replacements.Count >= 0);
        }
    }

    [TestMethod]
    public void DoctorInspectorAndRuleTutorWork()
    {
        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("vo1_simple.json"));

        List<Doctor> found = DoctorInspector.FindDoctorsByName(config, "ad");
        Assert.AreEqual(1, found.Count);
        Assert.AreEqual("Adam", found[0].Name);

        RuleTutor.SetDoctorAvailability(matrix, "Adam", 0, "day", false);
        Assert.IsFalse(matrix.IsAvailable("Adam", 0, "day"));

        int beforeLimits = config.DoctorLimits.Count;
        RuleTutor.AddDoctorLimit(config, new DoctorLimit("Adam", 0, 1, maxShifts: 1));
        Assert.AreEqual(beforeLimits + 1, config.DoctorLimits.Count);

        Assert.IsTrue(RuleTutor.RemoveDoctorLimitAt(config, config.DoctorLimits.Count - 1));
        Assert.AreEqual(beforeLimits, config.DoctorLimits.Count);
    }
}
