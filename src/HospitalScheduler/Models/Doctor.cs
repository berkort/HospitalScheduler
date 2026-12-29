using System.Collections.Generic;
using HospitalScheduler.Validation;

namespace HospitalScheduler.Models;

// Reprezentuje jednoho lekare, jeho kvalifikace a volitelnou preferenci smen
public class Doctor
{
    public string Name { get; }
    public List<string> Qualifications { get; }
    public string? PreferredShift { get; }

    /// <summary>Vytvori noveho lekare s volitelnymi atestacemi a preferenci smeny.</summary>
    /// <param name="name">Jmeno lekare.</param>
    /// <param name="qualifications">Seznam atestaci (muze byt null).</param>
    /// <param name="preferredShift">Preferovana smena ('day', 'night' nebo null).</param>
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

    /// <summary>Zkontroluje, zda ma lekar zadanou atestaci.</summary>
    /// <param name="qualification">Nazev hledane atestace.</param>
    /// <returns>True, pokud lekar atestaci ma, jinak false.</returns>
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
