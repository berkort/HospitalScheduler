using System.Collections.Generic;

namespace HospitalScheduler.Models;

// Uchovava jeden nalezeny platny rozpis a jeho skore ferovosti
public class ScheduleResult
{
    public Dictionary<string, List<string>> Assignments { get; }
    public double FairnessScore { get; set; }

    /// <summary>Vytvori klonovani rozpisu s novym skore ferovosti.</summary>
    /// <param name="assignments">Slovnik prirazenych smen ("den_smena" -> seznam lekaru).</param>
    /// <param name="fairnessScore">Vypoctene skore ferovosti.</param>
    public ScheduleResult(Dictionary<string, List<string>> assignments, double fairnessScore = 0.0)
    {
        Assignments = CloneAssignments(assignments);
        FairnessScore = fairnessScore;
    }

    /// <summary>Vytvori hlubokou kopii slovniku prirazenych smen.</summary>
    /// <param name="source">Zdrojovy slovnik smen.</param>
    /// <returns>Nezavisla kopie slovniku.</returns>
    public static Dictionary<string, List<string>> CloneAssignments(Dictionary<string, List<string>> source)
    {
        Dictionary<string, List<string>> copy = new Dictionary<string, List<string>>();

        foreach (KeyValuePair<string, List<string>> pair in source)
        {
            List<string> doctorsCopy = new List<string>();
            foreach (string doc in pair.Value)
            {
                doctorsCopy.Add(doc);
            }
            copy[pair.Key] = doctorsCopy;
        }

        return copy;
    }
}
