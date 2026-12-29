using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using HospitalScheduler.Database;
using HospitalScheduler.Features;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;
using HospitalScheduler.Storage;

namespace HospitalScheduler.Solver;

// Jedna startovaci vetev ve fronte ukolu
internal class WorkBranch
{
    public int BranchId { get; }
    public Dictionary<string, List<string>> InitialSchedule { get; }

    public WorkBranch(int branchId, Dictionary<string, List<string>> initialSchedule)
    {
        BranchId = branchId;
        InitialSchedule = initialSchedule;
    }
}

// Hlavni koordinator paralelniho vypoctu (sprava vlaken, fronty ukolu, pauza, stop, timeout)
public class SolverCoordinator
{
    private readonly object _resultsLock = new object();
    private readonly List<ScheduleResult> _results = new List<ScheduleResult>();
    private readonly ConcurrentDictionary<int, WorkerStatus> _workerStatuses = new ConcurrentDictionary<int, WorkerStatus>();
    private readonly List<Thread> _threads = new List<Thread>();
    private readonly Stopwatch _stopwatch = new Stopwatch();

    private ConcurrentQueue<WorkBranch> _taskQueue = new ConcurrentQueue<WorkBranch>();
    private ManualResetEventSlim _pauseEvent = new ManualResetEventSlim(true);
    private CancellationTokenSource _cts = new CancellationTokenSource();

    private RunMode _runMode = RunMode.Unlimited;
    private int _limitOrTimeoutValue = 0;
    private DatabaseManager? _databaseManager;
    private long _currentRunId = -1;
    private string _logDirectory = "logs";

    public string State { get; private set; } = "Ceka";
    public bool IsRunning { get; private set; } = false;
    public bool IsPaused { get; private set; } = false;

    public int FoundCount
    {
        get
        {
            lock (_resultsLock)
            {
                return _results.Count;
            }
        }
    }

    public double ElapsedSeconds
    {
        get { return _stopwatch.Elapsed.TotalSeconds; }
    }

    /// <summary>Spusti paralelni vypocet rozpisu na zadanem poctu vlaken.</summary>
    /// <param name="config">Konfigurace nemocnice a pravidel.</param>
    /// <param name="matrix">Matice dostupnosti lekaru.</param>
    /// <param name="runMode">Rezim behu (Unlimited, Limit, Timeout).</param>
    /// <param name="limitOrTimeoutValue">Hodnota N pro Limit nebo pocet sekund pro Timeout.</param>
    /// <param name="workerCount">Pocet pracovnich vlaken.</param>
    /// <param name="databaseManager">Volitelny spravce SQLite databaze.</param>
    /// <param name="logDirectory">Korenova slozka pro ukladani logu vlaken.</param>
    public void Start(
        HospitalConfig config,
        AvailabilityMatrix matrix,
        RunMode runMode,
        int limitOrTimeoutValue,
        int workerCount,
        DatabaseManager? databaseManager = null,
        string logDirectory = "logs")
    {
        if (IsRunning)
        {
            Stop();
        }

        lock (_resultsLock)
        {
            _results.Clear();
        }

        _workerStatuses.Clear();
        _threads.Clear();
        _taskQueue = new ConcurrentQueue<WorkBranch>();
        _pauseEvent = new ManualResetEventSlim(true);
        _cts = new CancellationTokenSource();

        _runMode = runMode;
        _limitOrTimeoutValue = limitOrTimeoutValue;
        _databaseManager = databaseManager;
        string runFolder = "run_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 4);
        _logDirectory = System.IO.Path.Combine(logDirectory, runFolder);
        _currentRunId = -1;

        if (_databaseManager != null)
        {
            _databaseManager.Initialize();
            string modeLabel = runMode.ToString() + " " + limitOrTimeoutValue;
            _currentRunId = _databaseManager.CreateRun(config.Name, modeLabel);
        }

        // Rozdelime pocatecni vetve (prvni 2 smeny = 1. den), aby vlakna mela praci bez duplicit
        RuleEngine prepEngine = new RuleEngine(config, matrix);
        ShiftWorker prepWorker = new ShiftWorker(config, prepEngine);

        int branchDepth = 2;
        if (prepWorker.TotalSlotsCount < branchDepth)
        {
            branchDepth = prepWorker.TotalSlotsCount;
        }

        List<Dictionary<string, List<string>>> initialBranches = prepWorker.GenerateInitialBranches(branchDepth);

        if (initialBranches.Count == 0)
        {
            State = "Dokonceno (0 reseni)";
            IsRunning = false;
            IsPaused = false;
            if (_databaseManager != null && _currentRunId > 0)
            {
                _databaseManager.UpdateRunStatus(_currentRunId, "FINISHED");
            }
            return;
        }

        for (int i = 0; i < initialBranches.Count; i++)
        {
            _taskQueue.Enqueue(new WorkBranch(i + 1, initialBranches[i]));
        }

        if (_runMode == RunMode.Timeout && _limitOrTimeoutValue > 0)
        {
            _cts.CancelAfter(TimeSpan.FromSeconds(_limitOrTimeoutValue));
        }

        IsRunning = true;
        IsPaused = false;
        State = "Bezi";
        _stopwatch.Restart();

        int actualWorkers = workerCount;
        if (actualWorkers < 1)
        {
            actualWorkers = 1;
        }

        // Spustime pracovni vlakna
        for (int w = 0; w < actualWorkers; w++)
        {
            int workerId = w + 1;
            WorkerStatus status = new WorkerStatus(workerId);
            _workerStatuses[workerId] = status;

            Thread thread = new Thread(
                () => RunWorkerLoop(workerId, config, matrix, branchDepth));
            thread.IsBackground = true;
            thread.Name = "ShiftWorker-" + workerId;
            _threads.Add(thread);
            thread.Start();
        }

        // Lehke dohledove vlakno, ktere pozna, ze vsechny workery skoncily
        Thread watcher = new Thread(WatchWorkersCompletion);
        watcher.IsBackground = true;
        watcher.Start();
    }

    private void RunWorkerLoop(
        int workerId,
        HospitalConfig config,
        AvailabilityMatrix matrix,
        int startSlotIndex)
    {
        RuleEngine engine = new RuleEngine(config, matrix);
        ShiftWorker worker = new ShiftWorker(config, engine);
        WorkerStatus status = _workerStatuses[workerId];

        using (CrashLogger logger = new CrashLogger(workerId, _logDirectory))
        {
            logger.LogEvent("START", "Vlakno #" + workerId + " spusteno.");
            SaveDbLogSafe(workerId, "START", "Vlakno spusteno");

            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    _pauseEvent.Wait(_cts.Token);
                    if (_cts.IsCancellationRequested)
                    {
                        break;
                    }

                    if (!_taskQueue.TryDequeue(out WorkBranch? branch))
                    {
                        break;
                    }

                    status.State = "Pracuje";
                    status.CurrentBranch = "Vetev #" + branch.BranchId;
                    logger.LogEvent("BRANCH", "Prevzata vetev #" + branch.BranchId);

                    worker.SolveBranch(
                        branch.InitialSchedule,
                        startSlotIndex,
                        _pauseEvent,
                        _cts.Token,
                        (ScheduleResult result) => HandleSolutionFound(workerId, config, result, logger),
                        (long checkedCount) =>
                        {
                            status.CheckedStates = checkedCount;
                            if (checkedCount % 2000 == 0)
                            {
                                logger.LogEvent("HEARTBEAT", "Zkontrolovano stavu: " + checkedCount);
                            }
                        });

                    status.CheckedStates = worker.CheckedStatesCount;
                }
            }
            catch (OperationCanceledException)
            {
                logger.LogEvent("CANCEL", "Vlakno preruseno.");
            }

            if (_cts.IsCancellationRequested)
            {
                status.State = "Ukonceno";
            }
            else
            {
                status.State = "Hotovo";
            }
            status.CurrentBranch = "-";
            logger.LogEvent("END", "Vlakno skoncilo ve stavu: " + status.State + ", zkontrolovano: " + status.CheckedStates);
            SaveDbLogSafe(workerId, "END", "Stav: " + status.State);
        }
    }

    private void SaveDbLogSafe(int workerId, string eventType, string message)
    {
        if (_databaseManager == null || _currentRunId <= 0)
        {
            return;
        }

        lock (_resultsLock)
        {
            _databaseManager.SaveWorkerLog(_currentRunId, workerId, eventType, message);
        }
    }

    private bool HandleSolutionFound(
        int workerId,
        HospitalConfig config,
        ScheduleResult result,
        CrashLogger logger)
    {
        result.FairnessScore = FairnessScorer.CalculateFairnessScore(config, result);

        lock (_resultsLock)
        {
            if (_runMode == RunMode.Limit && _results.Count >= _limitOrTimeoutValue)
            {
                _cts.Cancel();
                return false;
            }

            _results.Add(result);
            _workerStatuses[workerId].FoundSolutions = _workerStatuses[workerId].FoundSolutions + 1;
            logger.LogEvent("SOLUTION", "Nalezen rozpis #" + _results.Count + " (skore: " + result.FairnessScore.ToString("F2") + ")");

            if (_databaseManager != null && _currentRunId > 0)
            {
                _databaseManager.SaveSchedule(_currentRunId, result.Assignments, result.FairnessScore);
            }

            if (_runMode == RunMode.Limit && _results.Count >= _limitOrTimeoutValue)
            {
                _cts.Cancel();
            }

            return true;
        }
    }

    /// <summary>Seradi nalezene rozpisy od nejferovejsiho podle skore unavy.</summary>
    /// <param name="config">Konfigurace nemocnice pro vypocet skore.</param>
    public void SortResultsByFairness(HospitalConfig config)
    {
        lock (_resultsLock)
        {
            FairnessScorer.SortByFairness(config, _results);
        }
    }

    private void WatchWorkersCompletion()
    {
        foreach (Thread thread in _threads)
        {
            thread.Join();
        }

        _stopwatch.Stop();
        IsRunning = false;
        IsPaused = false;

        if (State == "Bezi" || State == "Pozastaveno")
        {
            if (_cts.IsCancellationRequested && _runMode == RunMode.Timeout)
            {
                State = "Timeout";
            }
            else if (_cts.IsCancellationRequested && _runMode != RunMode.Limit)
            {
                State = "Zastaveno";
            }
            else
            {
                State = "Dokonceno";
            }
        }

        if (_databaseManager != null && _currentRunId > 0)
        {
            _databaseManager.UpdateRunStatus(_currentRunId, State.ToUpperInvariant());
        }
    }

    /// <summary>Pozastavi vsechna pracovni vlakna pomoci ManualResetEventSlim.</summary>
    public void Pause()
    {
        if (!IsRunning || IsPaused)
        {
            return;
        }

        _pauseEvent.Reset();
        IsPaused = true;
        State = "Pozastaveno";

        foreach (KeyValuePair<int, WorkerStatus> pair in _workerStatuses)
        {
            if (pair.Value.State == "Pracuje")
            {
                pair.Value.State = "Pozastaveno";
            }
        }
    }

    /// <summary>Obnovi pozastaveny vypocet.</summary>
    public void Resume()
    {
        if (!IsRunning || !IsPaused)
        {
            return;
        }

        IsPaused = false;
        State = "Bezi";
        _pauseEvent.Set();
    }

    /// <summary>Okamzite ukonci vsechna vlakna a zastavi vypocet.</summary>
    public void Stop()
    {
        if (!IsRunning && _threads.Count == 0)
        {
            return;
        }

        State = "Zastaveno";
        _cts.Cancel();
        _pauseEvent.Set();

        foreach (Thread thread in _threads)
        {
            if (thread.IsAlive)
            {
                thread.Join(2000);
            }
        }

        _stopwatch.Stop();
        IsRunning = false;
        IsPaused = false;
    }

    /// <summary>Blokujici cekani na dokonceni vsech pracovnich vlaken.</summary>
    public void WaitForCompletion()
    {
        foreach (Thread thread in _threads)
        {
            if (thread.IsAlive)
            {
                thread.Join();
            }
        }

        // Kratce pockame, nez watcher aktualizuje stav
        int guard = 0;
        while (IsRunning && guard < 50)
        {
            Thread.Sleep(20);
            guard = guard + 1;
        }
    }

    /// <summary>Vrati bezpecnou kopii aktualniho stavu vsech pracovnich vlaken.</summary>
    /// <returns>Seznam stavu jednotlivych vlaken.</returns>
    public List<WorkerStatus> GetWorkerStatuses()
    {
        List<WorkerStatus> snapshot = new List<WorkerStatus>();
        foreach (KeyValuePair<int, WorkerStatus> pair in _workerStatuses)
        {
            WorkerStatus copy = new WorkerStatus(pair.Value.WorkerId);
            copy.State = pair.Value.State;
            copy.CurrentBranch = pair.Value.CurrentBranch;
            copy.CheckedStates = pair.Value.CheckedStates;
            copy.FoundSolutions = pair.Value.FoundSolutions;
            snapshot.Add(copy);
        }
        return snapshot;
    }

    /// <summary>Vrati bezpecnou kopii dosud nalezenych rozpisu.</summary>
    /// <returns>Seznam nalezenych rozpisu.</returns>
    public List<ScheduleResult> GetResults()
    {
        lock (_resultsLock)
        {
            List<ScheduleResult> copy = new List<ScheduleResult>();
            foreach (ScheduleResult item in _results)
            {
                copy.Add(item);
            }
            return copy;
        }
    }
}
