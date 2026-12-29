using System;
using HospitalScheduler.Validation;

namespace HospitalScheduler.Models;

// Ciselne limity a pravidla odpocinku pro konkretniho lekare v danem obdobi
public class DoctorLimit
{
    public string DoctorName { get; }
    public int StartDay { get; }
    public int EndDay { get; }
    public int MinShifts { get; }
    public int? MaxShifts { get; }
    public string ShiftTypeFilter { get; }
    public int? MaxConsecutiveDays { get; }
    public int MaxShiftsPerDay { get; }
    public bool NoDayAfterNight { get; }
    public bool NoConsecutiveNights { get; }
    public int RestDaysAfterNight { get; }
    public int MinFreeWeekends { get; }

    /// <summary>Vytvori sadu ciselnych a odpocinkovych limitu pro jednoho lekare.</summary>
    /// <param name="doctorName">Jmeno lekare.</param>
    /// <param name="startDay">Pocatecni den intervalu (vcetne).</param>
    /// <param name="endDay">Koncovy den intervalu (vcetne).</param>
    /// <param name="minShifts">Minimalni pocet smen v intervalu.</param>
    /// <param name="maxShifts">Maximalni pocet smen v intervalu (null = bez limitu).</param>
    /// <param name="shiftTypeFilter">Filtr smen ('any', 'day' nebo 'night').</param>
    /// <param name="maxConsecutiveDays">Maximalni pocet po sobe jdoucich dnu v praci.</param>
    /// <param name="maxShiftsPerDay">Maximalni pocet smen za jeden den.</param>
    /// <param name="noDayAfterNight">Zakaz denni smeny ihned po nocni.</param>
    /// <param name="noConsecutiveNights">Zakaz dvou nocnich smen po sobe.</param>
    /// <param name="restDaysAfterNight">Pocet povinnych dnu volna po nocni smene.</param>
    /// <param name="minFreeWeekends">Minimalni pocet volnych vikendu za obdobi.</param>
    public DoctorLimit(
        string doctorName,
        int startDay,
        int endDay,
        int minShifts = 0,
        int? maxShifts = null,
        string shiftTypeFilter = "any",
        int? maxConsecutiveDays = null,
        int maxShiftsPerDay = 1,
        bool noDayAfterNight = false,
        bool noConsecutiveNights = false,
        int restDaysAfterNight = 0,
        int minFreeWeekends = 0)
    {
        DoctorName = InputValidator.ValidateNonEmptyString(doctorName, "doctorName");
        StartDay = InputValidator.ValidateNonNegativeInt(startDay, "startDay");
        EndDay = InputValidator.ValidateNonNegativeInt(endDay, "endDay");

        if (EndDay < StartDay)
        {
            throw new ArgumentException("endDay must be greater than or equal to startDay");
        }

        MinShifts = InputValidator.ValidateNonNegativeInt(minShifts, "minShifts");

        if (maxShifts.HasValue)
        {
            MaxShifts = InputValidator.ValidateNonNegativeInt(maxShifts.Value, "maxShifts");
        }
        else
        {
            MaxShifts = null;
        }

        if (shiftTypeFilter != "any" && shiftTypeFilter != "day" && shiftTypeFilter != "night")
        {
            throw new ArgumentException("shiftTypeFilter must be 'any', 'day' or 'night'");
        }
        ShiftTypeFilter = shiftTypeFilter;

        if (maxConsecutiveDays.HasValue)
        {
            MaxConsecutiveDays = InputValidator.ValidatePositiveInt(maxConsecutiveDays.Value, "maxConsecutiveDays");
        }
        else
        {
            MaxConsecutiveDays = null;
        }

        MaxShiftsPerDay = InputValidator.ValidatePositiveInt(maxShiftsPerDay, "maxShiftsPerDay");
        NoDayAfterNight = noDayAfterNight;
        NoConsecutiveNights = noConsecutiveNights;
        RestDaysAfterNight = InputValidator.ValidateNonNegativeInt(restDaysAfterNight, "restDaysAfterNight");
        MinFreeWeekends = InputValidator.ValidateNonNegativeInt(minFreeWeekends, "minFreeWeekends");
    }
}
