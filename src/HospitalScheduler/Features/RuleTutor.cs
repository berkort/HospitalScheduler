using System.Collections.Generic;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;

namespace HospitalScheduler.Features;

// Umoznuje interaktivni upravu pravidel za behu (pridavani a odebirani omezeni)
public static class RuleTutor
{
    /// <summary>Nastavi dostupnost lekare pro denni, nocni nebo obe smeny v danem dni.</summary>
    /// <param name="matrix">Matice dostupnosti.</param>
    /// <param name="doctorName">Jmeno lekare.</param>
    /// <param name="day">Index dne.</param>
    /// <param name="shiftType">Typ smeny ('day', 'night' nebo 'both').</param>
    /// <param name="isAvailable">True pro povoleni, false pro blokaci.</param>
    public static void SetDoctorAvailability(
        AvailabilityMatrix matrix,
        string doctorName,
        int day,
        string shiftType,
        bool isAvailable)
    {
        if (shiftType == "both")
        {
            matrix.SetAvailable(doctorName, day, "day", isAvailable);
            matrix.SetAvailable(doctorName, day, "night", isAvailable);
        }
        else
        {
            matrix.SetAvailable(doctorName, day, shiftType, isAvailable);
        }
    }

    /// <summary>Prida novy limit lekare do aktivni konfigurace.</summary>
    /// <param name="config">Konfigurace nemocnice.</param>
    /// <param name="limit">Novy limit lekare.</param>
    public static void AddDoctorLimit(HospitalConfig config, DoctorLimit limit)
    {
        config.DoctorLimits.Add(limit);
    }

    /// <summary>Odebere limit lekare na zadanem indexu.</summary>
    /// <param name="config">Konfigurace nemocnice.</param>
    /// <param name="index">Index limitu v seznamu.</param>
    /// <returns>True, pokud byl limit odebran.</returns>
    public static bool RemoveDoctorLimitAt(HospitalConfig config, int index)
    {
        if (index < 0 || index >= config.DoctorLimits.Count)
        {
            return false;
        }

        config.DoctorLimits.RemoveAt(index);
        return true;
    }

    /// <summary>Prida nove parove pravidlo do aktivni konfigurace.</summary>
    /// <param name="config">Konfigurace nemocnice.</param>
    /// <param name="rule">Nove parove pravidlo.</param>
    public static void AddPairRule(HospitalConfig config, PairRule rule)
    {
        config.PairRules.Add(rule);
    }

    /// <summary>Odebere parove pravidlo na zadanem indexu.</summary>
    /// <param name="config">Konfigurace nemocnice.</param>
    /// <param name="index">Index pravidla v seznamu.</param>
    /// <returns>True, pokud bylo pravidlo odebrano.</returns>
    public static bool RemovePairRuleAt(HospitalConfig config, int index)
    {
        if (index < 0 || index >= config.PairRules.Count)
        {
            return false;
        }

        config.PairRules.RemoveAt(index);
        return true;
    }
}
