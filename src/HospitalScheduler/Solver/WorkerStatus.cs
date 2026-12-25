namespace HospitalScheduler.Solver;

// Rezim behu vypoctu
public enum RunMode
{
    Unlimited,
    Limit,
    Timeout
}

// Uchovava aktualni stav jednoho vypocetniho vlakna pro zobrazeni v UI
public class WorkerStatus
{
    public int WorkerId { get; }
    public string State { get; set; }
    public string CurrentBranch { get; set; }
    public long CheckedStates { get; set; }
    public int FoundSolutions { get; set; }

    public WorkerStatus(int workerId)
    {
        WorkerId = workerId;
        State = "Ceka";
        CurrentBranch = "-";
        CheckedStates = 0;
        FoundSolutions = 0;
    }
}
