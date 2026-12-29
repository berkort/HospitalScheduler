using System.Collections.Generic;
using HospitalScheduler.Models;

namespace HospitalScheduler.Rules;

// Hlavni kontrolor vsech pravidel rozpisu (4 univerzalni kontroly + ICustomRule)
// Rozpis (schedule) je slovnik: klic je "den_smena" (napr. "0_day"), hodnota je seznam jmen lekaru.
public class RuleEngine
{
    private readonly HospitalConfig _config;
    private readonly AvailabilityMatrix _availabilityMatrix;
    private readonly List<ICustomRule> _customRules;
    private readonly Dictionary<string, ShiftRequirement> _requirementsMap;

    public RuleEngine(
        HospitalConfig config,
        AvailabilityMatrix availabilityMatrix,
        List<ICustomRule>? customRules = null)
    {
        _config = config;
        _availabilityMatrix = availabilityMatrix;

        if (customRules == null)
        {
            _customRules = new List<ICustomRule>();
        }
        else
        {
            _customRules = customRules;
        }

        _requirementsMap = new Dictionary<string, ShiftRequirement>();
        foreach (ShiftRequirement req in config.ShiftRequirements)
        {
            string key = MakeShiftKey(req.Day, req.ShiftType);
            _requirementsMap[key] = req;
        }
    }

    /// <summary>Vytvori klic pro slovnik rozpisu ve formatu 'den_smena'.</summary>
    /// <param name="day">Index dne.</param>
    /// <param name="shiftType">Typ smeny ('day' nebo 'night').</param>
    /// <returns>Klic ve formatu napr. '0_day'.</returns>
    public static string MakeShiftKey(int day, string shiftType)
    {
        return day + "_" + shiftType;
    }

    /// <summary>Overi dostupnost jednoho lekare na dane smene.</summary>
    /// <param name="doctorName">Jmeno lekare.</param>
    /// <param name="day">Index dne.</param>
    /// <param name="shiftType">Typ smeny.</param>
    /// <returns>True, pokud je lekar dostupny.</returns>
    public bool CheckAvailability(string doctorName, int day, string shiftType)
    {
        return _availabilityMatrix.IsAvailable(doctorName, day, shiftType);
    }

    /// <summary>Overi pocet lekaru a min/max pocty atestaci na dane smene.</summary>
    /// <param name="day">Index dne.</param>
    /// <param name="shiftType">Typ smeny.</param>
    /// <param name="assignedDoctors">Seznam lekaru prirazenych na tuto smenu.</param>
    /// <returns>True, pokud jsou pozadavky smeny splneny.</returns>
    public bool CheckShiftRequirements(int day, string shiftType, List<string> assignedDoctors)
    {
        string key = MakeShiftKey(day, shiftType);
        if (!_requirementsMap.ContainsKey(key))
        {
            return true;
        }

        ShiftRequirement req = _requirementsMap[key];
        if (assignedDoctors.Count != req.RequiredCount)
        {
            return false;
        }

        // Spocitame kvalifikace prirazenych lekaru
        Dictionary<string, int> counts = new Dictionary<string, int>();
        foreach (string doctorName in assignedDoctors)
        {
            Doctor? doctor = _config.GetDoctorByName(doctorName);
            if (doctor == null)
            {
                return false;
            }

            foreach (string qual in doctor.Qualifications)
            {
                if (!counts.ContainsKey(qual))
                {
                    counts[qual] = 0;
                }
                counts[qual] = counts[qual] + 1;
            }
        }

        foreach (KeyValuePair<string, int> minReq in req.MinQualifications)
        {
            int actual = 0;
            if (counts.ContainsKey(minReq.Key))
            {
                actual = counts[minReq.Key];
            }
            if (actual < minReq.Value)
            {
                return false;
            }
        }

        foreach (KeyValuePair<string, int> maxReq in req.MaxQualifications)
        {
            int actual = 0;
            if (counts.ContainsKey(maxReq.Key))
            {
                actual = counts[maxReq.Key];
            }
            if (actual > maxReq.Value)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Overi osobni limity a odpocinkova pravidla konkretniho lekare.</summary>
    /// <param name="schedule">Aktualni rozpis smen.</param>
    /// <param name="doctorName">Jmeno kontrolovaneho lekare.</param>
    /// <param name="day">Index prave prirazovaneho dne.</param>
    /// <param name="shiftType">Typ smeny.</param>
    /// <param name="isFinalCheck">True pri kontrole kompletniho rozpisu (kontroluje i minima).</param>
    /// <returns>True, pokud nejsou limity poruseny.</returns>
    public bool CheckDoctorLimits(
        Dictionary<string, List<string>> schedule,
        string doctorName,
        int day,
        string shiftType,
        bool isFinalCheck = false)
    {
        foreach (DoctorLimit limit in _config.DoctorLimits)
        {
            if (limit.DoctorName != doctorName)
            {
                continue;
            }

            // 1) Maximalni pocet smen v jednom dni
            int shiftsToday = 0;
            if (HasDoctorOnShift(schedule, day, "day", doctorName))
            {
                shiftsToday = shiftsToday + 1;
            }
            if (HasDoctorOnShift(schedule, day, "night", doctorName))
            {
                shiftsToday = shiftsToday + 1;
            }
            if (shiftsToday > limit.MaxShiftsPerDay)
            {
                return false;
            }

            // 2) Zakaz denni smeny po nocni smene predchoziho dne
            if (limit.NoDayAfterNight && shiftType == "day" && day > 0)
            {
                if (HasDoctorOnShift(schedule, day - 1, "night", doctorName))
                {
                    return false;
                }
            }

            // 3) Zakaz dvou nocnich smen po sobe
            if (limit.NoConsecutiveNights && shiftType == "night" && day > 0)
            {
                if (HasDoctorOnShift(schedule, day - 1, "night", doctorName))
                {
                    return false;
                }
            }

            // 4) Povinne dny volna po nocni smene
            if (limit.RestDaysAfterNight > 0)
            {
                for (int offset = 1; offset <= limit.RestDaysAfterNight; offset++)
                {
                    int prevDay = day - offset;
                    if (prevDay >= 0 && HasDoctorOnShift(schedule, prevDay, "night", doctorName))
                    {
                        return false;
                    }
                }
            }

            // 5) Maximalni pocet po sobe jdoucich dnu v praci
            if (limit.MaxConsecutiveDays.HasValue)
            {
                int streak = CountConsecutiveDays(schedule, doctorName, day);
                if (streak > limit.MaxConsecutiveDays.Value)
                {
                    return false;
                }
            }

            // 6) Min/Max pocet smen v intervalu [StartDay, EndDay]
            int totalInRange = CountShiftsInRange(
                schedule,
                doctorName,
                limit.StartDay,
                limit.EndDay,
                limit.ShiftTypeFilter);

            if (limit.MaxShifts.HasValue && totalInRange > limit.MaxShifts.Value)
            {
                return false;
            }
            if (isFinalCheck && totalInRange < limit.MinShifts)
            {
                return false;
            }

            // Vcasne orezani: pokud jsme na konci intervalu nebo zbyva mene dnu nez chybejicich smen
            if (limit.MinShifts > 0 && day >= limit.StartDay && day <= limit.EndDay)
            {
                int remainingDays = limit.EndDay - day;
                int missingShifts = limit.MinShifts - totalInRange;
                if (missingShifts > remainingDays * limit.MaxShiftsPerDay)
                {
                    return false;
                }
            }

            // 7) Minimalni pocet volnych vikendu (az pri finalni kontrole celeho rozpisu)
            if (isFinalCheck && limit.MinFreeWeekends > 0)
            {
                int freeWeekends = CountFreeWeekends(schedule, doctorName);
                if (freeWeekends < limit.MinFreeWeekends)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Overi parova pravidla mezi lekari na stejne smene.</summary>
    /// <param name="day">Index dne.</param>
    /// <param name="assignedDoctors">Seznam lekaru prirazenych na tuto smenu.</param>
    /// <returns>True, pokud jsou vsechna parova pravidla splnena.</returns>
    public bool CheckPairRules(int day, List<string> assignedDoctors)
    {
        bool isWeekend = (day % 7 == 5) || (day % 7 == 6);

        foreach (PairRule rule in _config.PairRules)
        {
            if (rule.RuleType == "only_together_on")
            {
                int presentCount = CountDoctorsInShift(rule.Doctors, assignedDoctors);
                if (presentCount > 1)
                {
                    if (rule.DayFilter == "weekend" && !isWeekend)
                    {
                        return false;
                    }
                    if (rule.DayFilter == "weekday" && isWeekend)
                    {
                        return false;
                    }
                }
                continue;
            }

            if (rule.DayFilter == "weekday" && isWeekend)
            {
                continue;
            }
            if (rule.DayFilter == "weekend" && !isWeekend)
            {
                continue;
            }

            if (rule.RuleType == "forbidden_together")
            {
                int presentCount = CountDoctorsInShift(rule.Doctors, assignedDoctors);
                if (presentCount > 1)
                {
                    return false;
                }
            }
            else if (rule.RuleType == "requires_one_of")
            {
                string targetDoctor = rule.Doctors[0];
                if (assignedDoctors.Contains(targetDoctor))
                {
                    bool foundPartner = false;
                    foreach (string partner in rule.AllowedPartners)
                    {
                        if (assignedDoctors.Contains(partner))
                        {
                            foundPartner = true;
                            break;
                        }
                    }

                    if (!foundPartner)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    /// <summary>Provede kompletni kontrolu jedne smeny (dostupnost, atestace, pary, limity, vlastni pravidla).</summary>
    /// <param name="schedule">Aktualni rozpis smen.</param>
    /// <param name="day">Index dne.</param>
    /// <param name="shiftType">Typ smeny.</param>
    /// <param name="assignedDoctors">Skupina lekaru na smene.</param>
    /// <param name="isFinalCheck">True pri zaverecne kontrole celeho rozpisu.</param>
    /// <returns>True, pokud je prirazeni smeny platne.</returns>
    public bool IsShiftValid(
        Dictionary<string, List<string>> schedule,
        int day,
        string shiftType,
        List<string> assignedDoctors,
        bool isFinalCheck = false)
    {
        foreach (string doctorName in assignedDoctors)
        {
            if (!CheckAvailability(doctorName, day, shiftType))
            {
                return false;
            }
        }

        if (!CheckShiftRequirements(day, shiftType, assignedDoctors))
        {
            return false;
        }

        if (!CheckPairRules(day, assignedDoctors))
        {
            return false;
        }

        foreach (string doctorName in assignedDoctors)
        {
            if (!CheckDoctorLimits(schedule, doctorName, day, shiftType, isFinalCheck))
            {
                return false;
            }
        }

        foreach (ICustomRule customRule in _customRules)
        {
            if (!customRule.IsSatisfied(schedule, day, shiftType, assignedDoctors))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Vcasna kontrola minim pro vsechny lekare (i ty, kteri zrovna neslouzi).</summary>
    /// <param name="schedule">Aktualni rozpis smen.</param>
    /// <param name="day">Index prave dokonceneho dne.</param>
    /// <param name="shiftType">Typ prave dokoncene smeny.</param>
    /// <returns>True, pokud vsichni lekari stale mohou splnit sve minimalni pocty smen.</returns>
    public bool CheckEarlyMinLimits(Dictionary<string, List<string>> schedule, int day, string shiftType)
    {
        foreach (DoctorLimit limit in _config.DoctorLimits)
        {
            if (limit.MinShifts <= 0)
            {
                continue;
            }
            if (day < limit.StartDay || day > limit.EndDay)
            {
                continue;
            }

            int totalInRange = CountShiftsInRange(
                schedule,
                limit.DoctorName,
                limit.StartDay,
                limit.EndDay,
                limit.ShiftTypeFilter);

            int missingShifts = limit.MinShifts - totalInRange;
            if (missingShifts <= 0)
            {
                continue;
            }

            int remainingDays = limit.EndDay - day;
            int maxPossibleRemaining = remainingDays * limit.MaxShiftsPerDay;

            // Pokud je filtr jen na denni smeny a prave jsme naplanovali denni smenu v poslednim dni, uz zadna denni nepribyde
            if (limit.ShiftTypeFilter == "day" && shiftType == "day")
            {
                maxPossibleRemaining = remainingDays;
            }
            else if (limit.ShiftTypeFilter == "any" && shiftType == "day")
            {
                // Dnes jeste zbyva nocni smena
                maxPossibleRemaining = remainingDays * limit.MaxShiftsPerDay + 1;
            }

            if (missingShifts > maxPossibleRemaining)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Zkontroluje celkove limity (min smen, volne vikendy) pro vsechny lekare na konci rozpisu.</summary>
    /// <param name="schedule">Kompletni rozpis smen.</param>
    /// <returns>True, pokud vsichni lekari splnuji sve celkove limity.</returns>
    public bool CheckFinalLimits(Dictionary<string, List<string>> schedule)
    {
        foreach (DoctorLimit limit in _config.DoctorLimits)
        {
            int totalInRange = CountShiftsInRange(
                schedule,
                limit.DoctorName,
                limit.StartDay,
                limit.EndDay,
                limit.ShiftTypeFilter);

            if (totalInRange < limit.MinShifts)
            {
                return false;
            }

            if (limit.MaxShifts.HasValue && totalInRange > limit.MaxShifts.Value)
            {
                return false;
            }

            if (limit.MinFreeWeekends > 0)
            {
                int freeWeekends = CountFreeWeekends(schedule, limit.DoctorName);
                if (freeWeekends < limit.MinFreeWeekends)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool HasDoctorOnShift(
        Dictionary<string, List<string>> schedule,
        int day,
        string shiftType,
        string doctorName)
    {
        string key = MakeShiftKey(day, shiftType);
        if (!schedule.ContainsKey(key))
        {
            return false;
        }

        return schedule[key].Contains(doctorName);
    }

    private int CountDoctorsInShift(List<string> ruleDoctors, List<string> assignedDoctors)
    {
        int count = 0;
        foreach (string doctorName in ruleDoctors)
        {
            if (assignedDoctors.Contains(doctorName))
            {
                count = count + 1;
            }
        }
        return count;
    }

    private int CountConsecutiveDays(
        Dictionary<string, List<string>> schedule,
        string doctorName,
        int currentDay)
    {
        int streak = 0;
        int day = currentDay;

        while (day >= 0)
        {
            bool workedDay = HasDoctorOnShift(schedule, day, "day", doctorName);
            bool workedNight = HasDoctorOnShift(schedule, day, "night", doctorName);

            if (workedDay || workedNight)
            {
                streak = streak + 1;
                day = day - 1;
            }
            else
            {
                break;
            }
        }

        return streak;
    }

    private int CountShiftsInRange(
        Dictionary<string, List<string>> schedule,
        string doctorName,
        int startDay,
        int endDay,
        string shiftFilter)
    {
        int total = 0;

        for (int day = startDay; day <= endDay; day++)
        {
            if (shiftFilter == "any" || shiftFilter == "day")
            {
                if (HasDoctorOnShift(schedule, day, "day", doctorName))
                {
                    total = total + 1;
                }
            }

            if (shiftFilter == "any" || shiftFilter == "night")
            {
                if (HasDoctorOnShift(schedule, day, "night", doctorName))
                {
                    total = total + 1;
                }
            }
        }

        return total;
    }

    private int CountFreeWeekends(
        Dictionary<string, List<string>> schedule,
        string doctorName)
    {
        int freeWeekends = 0;
        int day = 5;

        while (day < _config.TotalDays)
        {
            bool satBusy = HasDoctorOnShift(schedule, day, "day", doctorName)
                || HasDoctorOnShift(schedule, day, "night", doctorName);

            bool sunBusy = false;
            if (day + 1 < _config.TotalDays)
            {
                sunBusy = HasDoctorOnShift(schedule, day + 1, "day", doctorName)
                    || HasDoctorOnShift(schedule, day + 1, "night", doctorName);
            }

            if (!satBusy && !sunBusy)
            {
                freeWeekends = freeWeekends + 1;
            }

            day = day + 7;
        }

        return freeWeekends;
    }
}
