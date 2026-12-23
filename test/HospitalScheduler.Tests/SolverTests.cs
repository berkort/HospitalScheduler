using System;
using System.Collections.Generic;
using System.IO;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;
using HospitalScheduler.Solver;
using HospitalScheduler.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HospitalScheduler.Tests;

[TestClass]
public class SolverTests
{
    private string GetScenarioPath(string fileName)
    {
        return Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "scenarios", fileName));
    }

    [TestMethod]
    public void Vo1FindsAllFourValidSchedules()
    {
        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("vo1_simple.json"));
        RuleEngine engine = new RuleEngine(config, matrix);
        ShiftWorker worker = new ShiftWorker(config, engine);

        List<ScheduleResult> results = worker.Solve();
        Assert.AreEqual(4, results.Count);
    }

    [TestMethod]
    public void Vt2FindsValidSchedules()
    {
        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("vt2_availability.json"));
        RuleEngine engine = new RuleEngine(config, matrix);
        ShiftWorker worker = new ShiftWorker(config, engine);

        List<ScheduleResult> results = worker.Solve(maxResults: 50);
        Assert.AreEqual(50, results.Count);
    }

    [TestMethod]
    public void Vu3FindsTenDifferentSchedules()
    {
        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("vu3_qualifications.json"));
        RuleEngine engine = new RuleEngine(config, matrix);
        ShiftWorker worker = new ShiftWorker(config, engine);

        List<ScheduleResult> results = worker.Solve(maxResults: 10);
        Assert.AreEqual(10, results.Count);
    }

    [TestMethod]
    public void O4vFindsOneValidMonthSchedule()
    {
        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("o4v_month_changes.json"));
        RuleEngine engine = new RuleEngine(config, matrix);
        ShiftWorker worker = new ShiftWorker(config, engine);

        List<ScheduleResult> results = worker.Solve(maxResults: 1);
        Assert.AreEqual(1, results.Count);

        // Overime, ze v nalezenem rozpisu ma David nejvyse 8 smen
        int davidShifts = 0;
        foreach (KeyValuePair<string, List<string>> entry in results[0].Assignments)
        {
            if (entry.Value.Contains("David"))
            {
                davidShifts = davidShifts + 1;
            }
        }
        Assert.IsTrue(davidShifts <= 8);
    }

    [TestMethod]
    public void R5xReturnsZeroBecauseOfFridayShortage()
    {
        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("r5x_staff_shortage.json"));
        RuleEngine engine = new RuleEngine(config, matrix);
        ShiftWorker worker = new ShiftWorker(config, engine);

        List<ScheduleResult> results = worker.Solve();
        Assert.AreEqual(0, results.Count);
    }
}
