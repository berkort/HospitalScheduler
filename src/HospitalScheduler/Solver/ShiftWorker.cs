using System.Collections.Generic;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;

namespace HospitalScheduler.Solver;

// Reprezentuje jednu konkretni smenu, kterou je potreba obsadit
public class ShiftSlot
{
    public int Day { get; }
    public string ShiftType { get; }
    public int RequiredCount { get; }

    public ShiftSlot(int day, string shiftType, int requiredCount)
    {
        Day = day;
        ShiftType = shiftType;
        RequiredCount = requiredCount;
    }
}

// Zakladni resic vyuzivajici jednoduchy backtracking (prohledavani do hloubky s orezavanim)
public class ShiftWorker
{
    private readonly HospitalConfig _config;
    private readonly RuleEngine _ruleEngine;
    private readonly List<ShiftSlot> _slots;

    public long CheckedStatesCount { get; private set; }

    public ShiftWorker(HospitalConfig config, RuleEngine ruleEngine)
    {
        _config = config;
        _ruleEngine = ruleEngine;
        _slots = BuildSlots(config);
        CheckedStatesCount = 0;
    }

    public List<ScheduleResult> Solve(
        Dictionary<string, List<string>>? initialSchedule = null,
        int startSlotIndex = 0,
        int? maxResults = null)
    {
        List<ScheduleResult> results = new List<ScheduleResult>();

        if (!HasEnoughAvailableDoctorsForAllDays())
        {
            return results;
        }

        Dictionary<string, List<string>> currentSchedule;

        if (initialSchedule == null)
        {
            currentSchedule = new Dictionary<string, List<string>>();
        }
        else
        {
            currentSchedule = ScheduleResult.CloneAssignments(initialSchedule);
        }

        Backtrack(currentSchedule, startSlotIndex, maxResults, results);
        return results;
    }

    // Rychla predbezna kontrola: ma kazda smena i cely den dostatek dostupnych lekaru?
    private bool HasEnoughAvailableDoctorsForAllDays()
    {
        for (int day = 0; day < _config.TotalDays; day++)
        {
            int dayRequired = 0;
            int nightRequired = 0;

            foreach (ShiftSlot slot in _slots)
            {
                if (slot.Day == day && slot.ShiftType == "day")
                {
                    dayRequired = slot.RequiredCount;
                }
                if (slot.Day == day && slot.ShiftType == "night")
                {
                    nightRequired = slot.RequiredCount;
                }
            }

            List<string> dayAvailable = GetAvailableDoctors(day, "day");
            List<string> nightAvailable = GetAvailableDoctors(day, "night");

            if (dayAvailable.Count < dayRequired || nightAvailable.Count < nightRequired)
            {
                return false;
            }

            // Spocitame unikatni lekare dostupne aspon na jednu smenu v tomto dni
            HashSet<string> uniqueAvailable = new HashSet<string>();
            foreach (string doc in dayAvailable)
            {
                uniqueAvailable.Add(doc);
            }
            foreach (string doc in nightAvailable)
            {
                uniqueAvailable.Add(doc);
            }

            if (uniqueAvailable.Count < dayRequired + nightRequired)
            {
                // Pokud ma nekdo povolene 2 smeny za den, muze pokryt obe; jinak neexistuje reseni
                bool anyoneCanDoubleShift = false;
                foreach (Doctor doctor in _config.Doctors)
                {
                    int maxPerDay = 1;
                    foreach (DoctorLimit limit in _config.DoctorLimits)
                    {
                        if (limit.DoctorName == doctor.Name)
                        {
                            maxPerDay = limit.MaxShiftsPerDay;
                        }
                    }
                    if (maxPerDay > 1)
                    {
                        anyoneCanDoubleShift = true;
                        break;
                    }
                }

                if (!anyoneCanDoubleShift)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void Backtrack(
        Dictionary<string, List<string>> schedule,
        int slotIndex,
        int? maxResults,
        List<ScheduleResult> results)
    {
        if (maxResults.HasValue && results.Count >= maxResults.Value)
        {
            return;
        }

        // Pokud jsme obsadili vsechny smeny, provedeme finalni kontrolu (min smeny, volne vikendy)
        if (slotIndex >= _slots.Count)
        {
            if (CheckFinalSchedule(schedule))
            {
                results.Add(new ScheduleResult(schedule));
            }
            return;
        }

        ShiftSlot slot = _slots[slotIndex];
        string key = RuleEngine.MakeShiftKey(slot.Day, slot.ShiftType);

        // Vybereme jen lekare, kteri jsou v tento den a smenu dostupni
        List<string> candidateDoctors = GetAvailableDoctors(slot.Day, slot.ShiftType);
        if (candidateDoctors.Count < slot.RequiredCount)
        {
            return;
        }

        List<List<string>> combinations = new List<List<string>>();
        BuildCombinations(candidateDoctors, slot.RequiredCount, 0, new List<string>(), combinations);

        foreach (List<string> group in combinations)
        {
            if (maxResults.HasValue && results.Count >= maxResults.Value)
            {
                return;
            }

            CheckedStatesCount = CheckedStatesCount + 1;
            schedule[key] = group;

            if (_ruleEngine.IsShiftValid(schedule, slot.Day, slot.ShiftType, group, isFinalCheck: false)
                && _ruleEngine.CheckEarlyMinLimits(schedule, slot.Day, slot.ShiftType))
            {
                Backtrack(schedule, slotIndex + 1, maxResults, results);
            }

            // Navrat zpet (backtrack) - odebereme smenu a zkusime dalsi kombinaci
            schedule.Remove(key);
        }
    }

    private bool CheckFinalSchedule(Dictionary<string, List<string>> schedule)
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            ShiftSlot slot = _slots[i];
            string key = RuleEngine.MakeShiftKey(slot.Day, slot.ShiftType);
            if (!schedule.ContainsKey(key))
            {
                return false;
            }
        }

        return _ruleEngine.CheckFinalLimits(schedule);
    }

    private List<string> GetAvailableDoctors(int day, string shiftType)
    {
        List<string> available = new List<string>();
        foreach (Doctor doctor in _config.Doctors)
        {
            if (_ruleEngine.CheckAvailability(doctor.Name, day, shiftType))
            {
                available.Add(doctor.Name);
            }
        }
        return available;
    }

    private void BuildCombinations(
        List<string> doctors,
        int neededCount,
        int startIndex,
        List<string> current,
        List<List<string>> results)
    {
        if (current.Count == neededCount)
        {
            List<string> copy = new List<string>();
            foreach (string doc in current)
            {
                copy.Add(doc);
            }
            results.Add(copy);
            return;
        }

        for (int i = startIndex; i < doctors.Count; i++)
        {
            current.Add(doctors[i]);
            BuildCombinations(doctors, neededCount, i + 1, current, results);
            current.RemoveAt(current.Count - 1);
        }
    }

    private List<ShiftSlot> BuildSlots(HospitalConfig config)
    {
        List<ShiftSlot> slots = new List<ShiftSlot>();

        Dictionary<string, ShiftRequirement> reqMap = new Dictionary<string, ShiftRequirement>();
        foreach (ShiftRequirement req in config.ShiftRequirements)
        {
            string key = RuleEngine.MakeShiftKey(req.Day, req.ShiftType);
            reqMap[key] = req;
        }

        for (int day = 0; day < config.TotalDays; day++)
        {
            string dayKey = RuleEngine.MakeShiftKey(day, "day");
            if (reqMap.ContainsKey(dayKey))
            {
                slots.Add(new ShiftSlot(day, "day", reqMap[dayKey].RequiredCount));
            }
            else
            {
                slots.Add(new ShiftSlot(day, "day", 1));
            }

            string nightKey = RuleEngine.MakeShiftKey(day, "night");
            if (reqMap.ContainsKey(nightKey))
            {
                slots.Add(new ShiftSlot(day, "night", reqMap[nightKey].RequiredCount));
            }
            else
            {
                slots.Add(new ShiftSlot(day, "night", 1));
            }
        }

        return slots;
    }
}
