using System.Collections.Generic;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;

namespace HospitalScheduler.Features;

// Umoznuje interaktivni upravu pravidel za behu (pridavani a odebirani omezeni)
public static class RuleTutor
{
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

    public static void AddDoctorLimit(HospitalConfig config, DoctorLimit limit)
    {
        config.DoctorLimits.Add(limit);
    }

    public static bool RemoveDoctorLimitAt(HospitalConfig config, int index)
    {
        if (index < 0 || index >= config.DoctorLimits.Count)
        {
            return false;
        }

        config.DoctorLimits.RemoveAt(index);
        return true;
    }

    public static void AddPairRule(HospitalConfig config, PairRule rule)
    {
        config.PairRules.Add(rule);
    }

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
