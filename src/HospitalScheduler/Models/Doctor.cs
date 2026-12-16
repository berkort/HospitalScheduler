using System.Collections.Generic;
using HospitalScheduler.Validation;

namespace HospitalScheduler.Models;

// Reprezentuje jednoho lekare, jeho kvalifikace a volitelnou preferenci smen
public class Doctor
{
    public string Name { get; }
    public List<string> Qualifications { get; }
    public string? PreferredShift { get; }

    public Doctor(string name, List<string>? qualifications = null, string? preferredShift = null)
    {
        Name = InputValidator.ValidateNonEmptyString(name, "doctor name");
        Qualifications = InputValidator.ValidateStringList(qualifications, "qualifications");

        if (preferredShift == null)
        {
            PreferredShift = null;
        }
        else
        {
            PreferredShift = InputValidator.ValidateShiftType(preferredShift);
        }
    }

    public bool HasQualification(string qualification)
    {
        foreach (string item in Qualifications)
        {
            if (item == qualification)
            {
                return true;
            }
        }

        return false;
    }
}
