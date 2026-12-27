using System;
using System.Collections.Generic;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;

namespace HospitalScheduler.Features;

// Vyhledavani lekaru podle jmena a zobrazeni jejich rozpisu i aktivnich pravidel
public static class DoctorInspector
{
    public static List<Doctor> FindDoctorsByName(HospitalConfig config, string searchText)
    {
        List<Doctor> matches = new List<Doctor>();
        if (searchText == null)
        {
            return matches;
        }

        string needle = searchText.Trim().ToLowerInvariant();
        foreach (Doctor doctor in config.Doctors)
        {
            if (needle.Length == 0 || doctor.Name.ToLowerInvariant().Contains(needle))
            {
                matches.Add(doctor);
            }
        }

        return matches;
    }

    public static List<string> GetDoctorShifts(
        ScheduleResult schedule,
        string doctorName,
        int totalDays)
    {
        List<string> lines = new List<string>();

        for (int day = 0; day < totalDays; day++)
        {
            string dayKey = RuleEngine.MakeShiftKey(day, "day");
            if (schedule.Assignments.ContainsKey(dayKey) && schedule.Assignments[dayKey].Contains(doctorName))
            {
                lines.Add("Den " + (day + 1) + ": Denni smena");
            }

            string nightKey = RuleEngine.MakeShiftKey(day, "night");
            if (schedule.Assignments.ContainsKey(nightKey) && schedule.Assignments[nightKey].Contains(doctorName))
            {
                lines.Add("Den " + (day + 1) + ": Nocni smena");
            }
        }

        return lines;
    }

    public static List<DoctorLimit> GetLimitsForDoctor(HospitalConfig config, string doctorName)
    {
        List<DoctorLimit> limits = new List<DoctorLimit>();
        foreach (DoctorLimit limit in config.DoctorLimits)
        {
            if (limit.DoctorName == doctorName)
            {
                limits.Add(limit);
            }
        }
        return limits;
    }

    public static List<PairRule> GetPairRulesForDoctor(HospitalConfig config, string doctorName)
    {
        List<PairRule> rules = new List<PairRule>();
        foreach (PairRule rule in config.PairRules)
        {
            if (rule.Doctors.Contains(doctorName) || rule.AllowedPartners.Contains(doctorName))
            {
                rules.Add(rule);
            }
        }
        return rules;
    }
}
