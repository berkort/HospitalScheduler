using System.Collections.Generic;

namespace HospitalScheduler.Rules;

// Rozhrani pro vlastni jednorazova pravidla (pojistka pro specificke vyjimky)
public interface ICustomRule
{
    bool IsSatisfied(
        Dictionary<string, List<string>> schedule,
        int day,
        string shiftType,
        List<string> assignedDoctors);
}
