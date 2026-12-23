using System.Collections.Generic;

namespace HospitalScheduler.Models;

// Uchovava jeden nalezeny platny rozpis a jeho skore ferovosti
public class ScheduleResult
{
    public Dictionary<string, List<string>> Assignments { get; }
    public double FairnessScore { get; set; }

    public ScheduleResult(Dictionary<string, List<string>> assignments, double fairnessScore = 0.0)
    {
        Assignments = CloneAssignments(assignments);
        FairnessScore = fairnessScore;
    }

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
