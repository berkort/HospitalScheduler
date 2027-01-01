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
        // 1) Na VU3 je 8 lekaru, takze za Hanu v den, kdy slouzi, musi existovat platny zaskok
        (HospitalConfig vu3Config, AvailabilityMatrix vu3Matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("vu3_qualifications.json"));
        RuleEngine vu3Engine = new RuleEngine(vu3Config, vu3Matrix);
        ShiftWorker vu3Worker = new ShiftWorker(vu3Config, vu3Engine);

        List<ScheduleResult> vu3Results = vu3Worker.Solve(maxResults: 1);
        Assert.AreEqual(1, vu3Results.Count);

        ScheduleResult baseSchedule = vu3Results[0];
        string day0Key = RuleEngine.MakeShiftKey(0, "day");
        string sickDoctor = baseSchedule.Assignments[day0Key][0];

        List<ScheduleResult> replacements = CrisisSolver.FindReplacements(vu3Config, vu3Matrix, baseSchedule, sickDoctor, 0);
        Assert.IsTrue(replacements.Count > 0);

        // Overime, ze v nahradnim rozpisu nemocny lekar v dany den uz neslouzi a ostatni dny zustaly stejne
        Assert.IsFalse(replacements[0].Assignments[day0Key].Contains(sickDoctor));
        for (int day = 1; day < vu3Config.TotalDays; day++)
        {
            string dKey = RuleEngine.MakeShiftKey(day, "day");
            CollectionAssert.AreEqual(baseSchedule.Assignments[dKey], replacements[0].Assignments[dKey]);
        }

        // 2) Na VO1 (jen 2 lekari) neni pri vypadku jednoho z nich mozne najit zaskok
        (HospitalConfig vo1Config, AvailabilityMatrix vo1Matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("vo1_simple.json"));
        RuleEngine vo1Engine = new RuleEngine(vo1Config, vo1Matrix);
        ShiftWorker vo1Worker = new ShiftWorker(vo1Config, vo1Engine);
        List<ScheduleResult> vo1Results = vo1Worker.Solve(maxResults: 1);

        List<ScheduleResult> vo1Replacements = CrisisSolver.FindReplacements(vo1Config, vo1Matrix, vo1Results[0], "Adam", 0);
        Assert.AreEqual(0, vo1Replacements.Count);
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
