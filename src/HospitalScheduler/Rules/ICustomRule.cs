using System.Collections.Generic;

namespace HospitalScheduler.Rules;

// Rozhrani pro vlastni jednorazova pravidla (pojistka pro specificke vyjimky)
public interface ICustomRule
{
    bool IsSatisfied(
        Dictionary<(int Day, string ShiftType), List<string>> schedule,
        int day,
        string shiftType,
        List<string> assignedDoctors);
}
