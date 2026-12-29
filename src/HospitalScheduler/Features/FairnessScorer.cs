using System.Collections.Generic;
using HospitalScheduler.Models;

namespace HospitalScheduler.Features;

// Pocita skore unavy a ferovosti rozpisu (cim nizsi skore, tim vyvazenejsi rozpis)
public static class FairnessScorer
{
    /// <summary>Spocita body unavy pro kazdeho lekare v danem rozpisu.</summary>
    /// <param name="config">Konfigurace nemocnice (obsahuje seznam lekaru a preference).</param>
    /// <param name="schedule">Hodnoceny rozpis smen.</param>
    /// <returns>Slovnik jmeno lekare -> celkova unava v bodech.</returns>
    public static Dictionary<string, double> GetDoctorFatigueBreakdown(
        HospitalConfig config,
        ScheduleResult schedule)
    {
        Dictionary<string, double> fatigueMap = new Dictionary<string, double>();
        foreach (Doctor doctor in config.Doctors)
        {
            fatigueMap[doctor.Name] = 0.0;
        }

        foreach (KeyValuePair<string, List<string>> entry in schedule.Assignments)
        {
            string[] parts = entry.Key.Split('_');
            int day = int.Parse(parts[0]);
            string shiftType = parts[1];
            bool isWeekend = (day % 7 == 5) || (day % 7 == 6);

            foreach (string doctorName in entry.Value)
            {
                if (!fatigueMap.ContainsKey(doctorName))
                {
                    fatigueMap[doctorName] = 0.0;
                }

                double points = 1.0;
                if (shiftType == "night")
                {
                    points = 2.0;
                }
                if (isWeekend)
                {
                    points = points + 1.0;
                }

                // Bonus (snizeni unavy), pokud lekar dostal preferovanou smenu
                Doctor? doc = config.GetDoctorByName(doctorName);
                if (doc != null && doc.PreferredShift != null && doc.PreferredShift == shiftType)
                {
                    points = points - 0.5;
                }

                fatigueMap[doctorName] = fatigueMap[doctorName] + points;
            }
        }

        return fatigueMap;
    }

    /// <summary>Vypocte celkove skore ferovosti rozpisu (cim nizsi, tim vyvazenejsi).</summary>
    /// <param name="config">Konfigurace nemocnice.</param>
    /// <param name="schedule">Hodnoceny rozpis.</param>
    /// <returns>Ciselne skore ferovosti.</returns>
    public static double CalculateFairnessScore(HospitalConfig config, ScheduleResult schedule)
    {
        Dictionary<string, double> fatigueMap = GetDoctorFatigueBreakdown(config, schedule);
        if (fatigueMap.Count == 0)
        {
            return 0.0;
        }

        double minFatigue = double.MaxValue;
        double maxFatigue = double.MinValue;
        double totalFatigue = 0.0;

        foreach (KeyValuePair<string, double> pair in fatigueMap)
        {
            if (pair.Value < minFatigue)
            {
                minFatigue = pair.Value;
            }
            if (pair.Value > maxFatigue)
            {
                maxFatigue = pair.Value;
            }
            totalFatigue = totalFatigue + pair.Value;
        }

        // Rozdil mezi nejvice a nejmane vytizenym lekarem + maly podil celkove unavy
        double spread = maxFatigue - minFatigue;
        double score = spread * 10.0 + (totalFatigue / fatigueMap.Count);
        return score;
    }

    /// <summary>Ohodnoti vsechny rozpisy v seznamu a seradi je vzestupne od nejferovejsiho.</summary>
    /// <param name="config">Konfigurace nemocnice.</param>
    /// <param name="results">Seznam rozpisu k serazeni.</param>
    public static void SortByFairness(HospitalConfig config, List<ScheduleResult> results)
    {
        foreach (ScheduleResult item in results)
        {
            item.FairnessScore = CalculateFairnessScore(config, item);
        }

        // Jednoduche razeni (selection sort) podle FairnessScore vzestupne
        for (int i = 0; i < results.Count - 1; i++)
        {
            int minIndex = i;
            for (int j = i + 1; j < results.Count; j++)
            {
                if (results[j].FairnessScore < results[minIndex].FairnessScore)
                {
                    minIndex = j;
                }
            }

            if (minIndex != i)
            {
                ScheduleResult temp = results[i];
                results[i] = results[minIndex];
                results[minIndex] = temp;
            }
        }
    }
}
