using System.Collections.Generic;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;

namespace HospitalScheduler.Features;

// Extra funkce #1: Hleda minimalni zaskok za nemocneho lekare v konkretnim dni
public static class CrisisSolver
{
    /// <summary>Najde vsechny mozne nahradniky za nemocneho lekare v zadanem dni bez poruseni pravidel.</summary>
    /// <param name="config">Konfigurace nemocnice.</param>
    /// <param name="matrix">Aktualni matice dostupnosti.</param>
    /// <param name="baseSchedule">Puvodni platny rozpis.</param>
    /// <param name="sickDoctorName">Jmeno nemocneho lekare.</param>
    /// <param name="sickDay">Index dne vypadku (od 0).</param>
    /// <returns>Seznam upravenych platnych rozpisu se zaskokem.</returns>
    public static List<ScheduleResult> FindReplacements(
        HospitalConfig config,
        AvailabilityMatrix matrix,
        ScheduleResult baseSchedule,
        string sickDoctorName,
        int sickDay)
    {
        List<ScheduleResult> replacements = new List<ScheduleResult>();

        string dayKey = RuleEngine.MakeShiftKey(sickDay, "day");
        string nightKey = RuleEngine.MakeShiftKey(sickDay, "night");

        bool worksDay = baseSchedule.Assignments.ContainsKey(dayKey)
            && baseSchedule.Assignments[dayKey].Contains(sickDoctorName);
        bool worksNight = baseSchedule.Assignments.ContainsKey(nightKey)
            && baseSchedule.Assignments[nightKey].Contains(sickDoctorName);

        if (!worksDay && !worksNight)
        {
            replacements.Add(new ScheduleResult(baseSchedule.Assignments));
            return replacements;
        }

        // Vytvorime docasnou matici dostupnosti, kde je nemocny lekar v dany den zablokovany
        AvailabilityMatrix tempMatrix = CloneMatrixWithBlockedDay(config, matrix, sickDoctorName, sickDay);
        RuleEngine engine = new RuleEngine(config, tempMatrix);

        if (worksDay && !worksNight)
        {
            TryReplaceOnSingleShift(config, engine, baseSchedule.Assignments, sickDoctorName, sickDay, "day", replacements);
        }
        else if (!worksDay && worksNight)
        {
            TryReplaceOnSingleShift(config, engine, baseSchedule.Assignments, sickDoctorName, sickDay, "night", replacements);
        }
        else
        {
            // Pokud mel lekar vyjimkou obe smeny v jednom dni, zkusime nahradit nejprve denni a pak nocni
            List<ScheduleResult> afterDay = new List<ScheduleResult>();
            TryReplaceOnSingleShift(config, engine, baseSchedule.Assignments, sickDoctorName, sickDay, "day", afterDay);
            foreach (ScheduleResult partial in afterDay)
            {
                TryReplaceOnSingleShift(config, engine, partial.Assignments, sickDoctorName, sickDay, "night", replacements);
            }
        }

        return replacements;
    }

    private static void TryReplaceOnSingleShift(
        HospitalConfig config,
        RuleEngine engine,
        Dictionary<string, List<string>> baseAssignments,
        string sickDoctorName,
        int sickDay,
        string targetShift,
        List<ScheduleResult> replacements)
    {
        string targetKey = RuleEngine.MakeShiftKey(sickDay, targetShift);
        List<string> originalGroup = baseAssignments[targetKey];

        foreach (Doctor candidate in config.Doctors)
        {
            if (candidate.Name == sickDoctorName)
            {
                continue;
            }
            if (originalGroup.Contains(candidate.Name))
            {
                continue;
            }

            // Sestavime novou skupinu pro danou smenu: puvodni lekari krome nemocneho + nahradnik
            List<string> newGroup = new List<string>();
            foreach (string doc in originalGroup)
            {
                if (doc != sickDoctorName)
                {
                    newGroup.Add(doc);
                }
            }
            newGroup.Add(candidate.Name);

            Dictionary<string, List<string>> candidateSchedule = ScheduleResult.CloneAssignments(baseAssignments);
            candidateSchedule[targetKey] = newGroup;

            if (IsWholeScheduleValid(config, engine, candidateSchedule))
            {
                ScheduleResult result = new ScheduleResult(candidateSchedule);
                result.FairnessScore = FairnessScorer.CalculateFairnessScore(config, result);
                replacements.Add(result);
            }
        }
    }

    private static AvailabilityMatrix CloneMatrixWithBlockedDay(
        HospitalConfig config,
        AvailabilityMatrix source,
        string blockedDoctor,
        int blockedDay)
    {
        AvailabilityMatrix copy = new AvailabilityMatrix(config.Doctors, config.TotalDays);
        for (int day = 0; day < config.TotalDays; day++)
        {
            foreach (Doctor doc in config.Doctors)
            {
                if (!source.IsAvailable(doc.Name, day, "day"))
                {
                    copy.SetAvailable(doc.Name, day, "day", false);
                }
                if (!source.IsAvailable(doc.Name, day, "night"))
                {
                    copy.SetAvailable(doc.Name, day, "night", false);
                }
            }
        }

        copy.BlockDay(blockedDoctor, blockedDay);
        return copy;
    }

    private static bool IsWholeScheduleValid(
        HospitalConfig config,
        RuleEngine engine,
        Dictionary<string, List<string>> schedule)
    {
        for (int day = 0; day < config.TotalDays; day++)
        {
            string dayKey = RuleEngine.MakeShiftKey(day, "day");
            if (schedule.ContainsKey(dayKey))
            {
                if (!engine.IsShiftValid(schedule, day, "day", schedule[dayKey], isFinalCheck: false))
                {
                    return false;
                }
            }

            string nightKey = RuleEngine.MakeShiftKey(day, "night");
            if (schedule.ContainsKey(nightKey))
            {
                if (!engine.IsShiftValid(schedule, day, "night", schedule[nightKey], isFinalCheck: false))
                {
                    return false;
                }
            }
        }

        return engine.CheckFinalLimits(schedule);
    }
}
