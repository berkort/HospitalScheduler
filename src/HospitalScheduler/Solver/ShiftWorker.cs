using System;
using System.Collections.Generic;
using System.Threading;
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

// Zakladni resic vyuzivajici jednoduchy backtracking (podporuje i pauzu a preruseni z vice vlaken)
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

    public int TotalSlotsCount
    {
        get { return _slots.Count; }
    }

    /// <summary>Synchronne vyhleda platne rozpisy (pouziva se pro testy a jednoduche spusteni).</summary>
    /// <param name="initialSchedule">Volitelny predvyplneny castecny rozpis.</param>
    /// <param name="startSlotIndex">Index smeny, od ktere se ma pokracovat.</param>
    /// <param name="maxResults">Maximalni pocet hledanych rozpisu (null = bez omezeni).</param>
    /// <returns>Seznam nalezenych platnych rozpisu.</returns>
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

        Backtrack(
            currentSchedule,
            startSlotIndex,
            _slots.Count,
            maxResults,
            results,
            null,
            CancellationToken.None,
            null,
            null);

        return results;
    }

    /// <summary>Vygeneruje vsechny platne castecne rozvrhy do urcite hloubky pro rozdeleni mezi vlakna.</summary>
    /// <param name="depthSlots">Pocet uvodnich smen, ktere se maji predpocitat.</param>
    /// <returns>Seznam startovacich vetvi pro frontu ukolu.</returns>
    public List<Dictionary<string, List<string>>> GenerateInitialBranches(int depthSlots)
    {
        List<Dictionary<string, List<string>>> branches = new List<Dictionary<string, List<string>>>();

        if (!HasEnoughAvailableDoctorsForAllDays())
        {
            return branches;
        }

        int targetDepth = depthSlots;
        if (targetDepth > _slots.Count)
        {
            targetDepth = _slots.Count;
        }

        List<ScheduleResult> tempResults = new List<ScheduleResult>();
        Backtrack(
            new Dictionary<string, List<string>>(),
            0,
            targetDepth,
            null,
            tempResults,
            null,
            CancellationToken.None,
            null,
            null);

        foreach (ScheduleResult item in tempResults)
        {
            branches.Add(item.Assignments);
        }

        return branches;
    }

    /// <summary>Spusti paralelni vypocet nad jednou startovaci vetvi s podporou pauzy a stornovani.</summary>
    /// <param name="initialSchedule">Startovaci castecny rozpis.</param>
    /// <param name="startSlotIndex">Index smeny, kde ma vlakno pokracovat.</param>
    /// <param name="pauseEvent">Synchronizacni zavora pro pozastaveni.</param>
    /// <param name="cancellationToken">Token pro okamzite ukonceni.</param>
    /// <param name="onSolutionFound">Callback volany pri nalezeni platneho rozpisu.</param>
    /// <param name="onProgress">Callback pro hlaseni poctu zkontrolovanych stavu.</param>
    public void SolveBranch(
        Dictionary<string, List<string>> initialSchedule,
        int startSlotIndex,
        ManualResetEventSlim pauseEvent,
        CancellationToken cancellationToken,
        Func<ScheduleResult, bool> onSolutionFound,
        Action<long>? onProgress)
    {
        Dictionary<string, List<string>> currentSchedule = ScheduleResult.CloneAssignments(initialSchedule);
        List<ScheduleResult> dummyList = new List<ScheduleResult>();

        try
        {
            Backtrack(
                currentSchedule,
                startSlotIndex,
                _slots.Count,
                null,
                dummyList,
                pauseEvent,
                cancellationToken,
                onSolutionFound,
                onProgress);
        }
        catch (OperationCanceledException)
        {
            // Normalni ukonceni pri stornovani behem pauzy
        }
    }

    /// <summary>Predbezna kontrola, zda ma kazda smena i cely den dostatek dostupnych lekaru.</summary>
    /// <returns>True, pokud zakladni pocty lekaru vychazeji, jinak false.</returns>
    public bool HasEnoughAvailableDoctorsForAllDays()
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
        int targetSlotCount,
        int? maxResults,
        List<ScheduleResult> results,
        ManualResetEventSlim? pauseEvent,
        CancellationToken cancellationToken,
        Func<ScheduleResult, bool>? onSolutionFound,
        Action<long>? onProgress)
    {
        // Kontrola stornovani a pozastaveni (pauza)
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        if (pauseEvent != null)
        {
            pauseEvent.Wait(cancellationToken);
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }
        }

        if (maxResults.HasValue && results.Count >= maxResults.Value)
        {
            return;
        }

        // Dosazeni cilove hloubky (bud celeho rozpisu, nebo startovaci vetve)
        if (slotIndex >= targetSlotCount)
        {
            bool isFullSchedule = (targetSlotCount == _slots.Count);
            if (!isFullSchedule || CheckFinalSchedule(schedule))
            {
                ScheduleResult result = new ScheduleResult(schedule);
                if (onSolutionFound != null)
                {
                    onSolutionFound(result);
                }
                else
                {
                    results.Add(result);
                }
            }
            return;
        }

        ShiftSlot slot = _slots[slotIndex];
        string key = RuleEngine.MakeShiftKey(slot.Day, slot.ShiftType);

        List<string> candidateDoctors = GetAvailableDoctors(slot.Day, slot.ShiftType);
        if (candidateDoctors.Count < slot.RequiredCount)
        {
            return;
        }

        List<List<string>> combinations = new List<List<string>>();
        BuildCombinations(candidateDoctors, slot.RequiredCount, 0, new List<string>(), combinations);

        foreach (List<string> group in combinations)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            if (maxResults.HasValue && results.Count >= maxResults.Value)
            {
                return;
            }

            CheckedStatesCount = CheckedStatesCount + 1;
            if (onProgress != null && CheckedStatesCount % 250 == 0)
            {
                onProgress(CheckedStatesCount);
            }

            schedule[key] = group;

            if (_ruleEngine.IsShiftValid(schedule, slot.Day, slot.ShiftType, group, isFinalCheck: false)
                && _ruleEngine.CheckEarlyMinLimits(schedule, slot.Day, slot.ShiftType))
            {
                Backtrack(
                    schedule,
                    slotIndex + 1,
                    targetSlotCount,
                    maxResults,
                    results,
                    pauseEvent,
                    cancellationToken,
                    onSolutionFound,
                    onProgress);
            }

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
