using System;
using System.Collections.Generic;
using HospitalScheduler.Validation;

namespace HospitalScheduler.Models;

// Pomocny zaznam pro pravidlo dostupnosti nactene z JSONu
public class AvailabilityRuleEntry
{
    public string DoctorName { get; set; } = "";
    public int Day { get; set; }
    public string ShiftType { get; set; } = "both";
    public bool IsAvailable { get; set; }
}

// Drzi kompletni zadani pro jednu nemocnici (lekare, pocet dnu, pozadavky, limity, vztahy)
public class HospitalConfig
{
    public string Name { get; }
    public int TotalDays { get; }
    public List<Doctor> Doctors { get; }
    public List<ShiftRequirement> ShiftRequirements { get; }
    public List<DoctorLimit> DoctorLimits { get; }
    public List<PairRule> PairRules { get; }
    public List<AvailabilityRuleEntry> AvailabilityRules { get; }

    /// <summary>Vytvori kompletni konfiguraci nemocnice a pravidel.</summary>
    /// <param name="name">Nazev nemocnice nebo scenare.</param>
    /// <param name="totalDays">Celkovy pocet planovanych dnu.</param>
    /// <param name="doctors">Seznam lekaru.</param>
    /// <param name="shiftRequirements">Pozadavky na jednotlive smeny.</param>
    /// <param name="doctorLimits">Limity jednotlivych lekaru.</param>
    /// <param name="pairRules">Parova pravidla mezi lekari.</param>
    /// <param name="availabilityRules">Zaznamy dostupnosti nactene ze scenare.</param>
    public HospitalConfig(
        string name,
        int totalDays,
        List<Doctor> doctors,
        List<ShiftRequirement> shiftRequirements,
        List<DoctorLimit>? doctorLimits = null,
        List<PairRule>? pairRules = null,
        List<AvailabilityRuleEntry>? availabilityRules = null)
    {
        Name = InputValidator.ValidateNonEmptyString(name, "hospital name");
        TotalDays = InputValidator.ValidatePositiveInt(totalDays, "totalDays");

        if (doctors == null || doctors.Count == 0)
        {
            throw new ArgumentException("doctors must be a non-empty list");
        }
        Doctors = doctors;

        if (shiftRequirements == null)
        {
            throw new ArgumentNullException(nameof(shiftRequirements));
        }
        ShiftRequirements = shiftRequirements;

        if (doctorLimits == null)
        {
            DoctorLimits = new List<DoctorLimit>();
        }
        else
        {
            DoctorLimits = doctorLimits;
        }

        if (pairRules == null)
        {
            PairRules = new List<PairRule>();
        }
        else
        {
            PairRules = pairRules;
        }

        if (availabilityRules == null)
        {
            AvailabilityRules = new List<AvailabilityRuleEntry>();
        }
        else
        {
            AvailabilityRules = availabilityRules;
        }
    }

    /// <summary>Vyhleda objekt lekare podle presneho jmena.</summary>
    /// <param name="name">Jmeno lekare.</param>
    /// <returns>Objekt Doctor nebo null, pokud lekar neexistuje.</returns>
    public Doctor? GetDoctorByName(string name)
    {
        foreach (Doctor doctor in Doctors)
        {
            if (doctor.Name == name)
            {
                return doctor;
            }
        }

        return null;
    }
}
