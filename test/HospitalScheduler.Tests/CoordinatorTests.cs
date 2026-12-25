using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;
using HospitalScheduler.Solver;
using HospitalScheduler.Storage;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace HospitalScheduler.Tests;

[TestClass]
public class CoordinatorTests
{
    private string GetScenarioPath(string fileName)
    {
        return Path.GetFullPath(
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "scenarios", fileName));
    }

    [TestMethod]
    public void CoordinatorFindsAllFourForVo1InParallel()
    {
        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("vo1_simple.json"));
        SolverCoordinator coordinator = new SolverCoordinator();

        coordinator.Start(config, matrix, RunMode.Unlimited, 0, workerCount: 4);
        coordinator.WaitForCompletion();

        Assert.AreEqual(4, coordinator.FoundCount);
        Assert.AreEqual("Dokonceno", coordinator.State);
    }

    [TestMethod]
    public void CoordinatorRespectsLimitModeOnVu3()
    {
        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("vu3_qualifications.json"));
        SolverCoordinator coordinator = new SolverCoordinator();

        coordinator.Start(config, matrix, RunMode.Limit, 10, workerCount: 4);
        coordinator.WaitForCompletion();

        Assert.AreEqual(10, coordinator.FoundCount);
        Assert.IsFalse(coordinator.IsRunning);
    }

    [TestMethod]
    public void CoordinatorSupportsPauseResumeAndStop()
    {
        (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(GetScenarioPath("vt2_availability.json"));
        SolverCoordinator coordinator = new SolverCoordinator();

        coordinator.Start(config, matrix, RunMode.Unlimited, 0, workerCount: 2);
        Thread.Sleep(50);

        coordinator.Pause();
        Assert.IsTrue(coordinator.IsPaused);
        Assert.AreEqual("Pozastaveno", coordinator.State);

        coordinator.Resume();
        Assert.IsFalse(coordinator.IsPaused);

        coordinator.Stop();
        Assert.IsFalse(coordinator.IsRunning);
        Assert.AreEqual("Zastaveno", coordinator.State);
    }
}
