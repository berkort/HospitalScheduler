using System;
using System.Collections.Generic;
using HospitalScheduler.Models;
using HospitalScheduler.Validation;

namespace HospitalScheduler.Rules;

// Hlida dostupnost lekaru pomoci jednoduche mnoziny zablokovanych smen.
// Klic ma tvar "JmenoLekare_Den_TypSmeny", napr. "Adam_0_day".
// Co neni v mnozine _blockedShifts, to je povolene (true).
public class AvailabilityMatrix
{
    public int TotalDays { get; }
    private readonly List<string> _knownDoctors;
    private readonly HashSet<string> _blockedShifts;

    /// <summary>Inicializuje matici dostupnosti pro zadane lekare a pocet dnu.</summary>
    /// <param name="doctors">Seznam lekaru.</param>
    /// <param name="totalDays">Pocet planovanych dnu.</param>
    public AvailabilityMatrix(List<Doctor> doctors, int totalDays)
    {
        TotalDays = InputValidator.ValidatePositiveInt(totalDays, "totalDays");
        _knownDoctors = new List<string>();
        _blockedShifts = new HashSet<string>();

        foreach (Doctor doctor in doctors)
        {
            _knownDoctors.Add(doctor.Name);
        }
    }

    private string MakeKey(string doctorName, int day, string shiftType)
    {
        return doctorName + "_" + day + "_" + shiftType;
    }

    /// <summary>Nastavi, zda je lekar v konkretni den a smenu dostupny.</summary>
    /// <param name="doctorName">Jmeno lekare.</param>
    /// <param name="day">Index dne (od 0).</param>
    /// <param name="shiftType">Typ smeny ('day' nebo 'night').</param>
    /// <param name="isAvailable">True pro povoleni, false pro zablokovani.</param>
    public void SetAvailable(string doctorName, int day, string shiftType, bool isAvailable)
    {
        if (!_knownDoctors.Contains(doctorName))
        {
            throw new ArgumentException("Unknown doctor: " + doctorName);
        }
        if (day < 0 || day >= TotalDays)
        {
            throw new ArgumentOutOfRangeException(nameof(day), "Day out of range: " + day);
        }

        string cleanShift = InputValidator.ValidateShiftType(shiftType);
        string key = MakeKey(doctorName, day, cleanShift);

        if (isAvailable)
        {
            _blockedShifts.Remove(key);
        }
        else
        {
            _blockedShifts.Add(key);
        }
    }

    /// <summary>Zablokuje lekari denni i nocni smenu v dany den.</summary>
    /// <param name="doctorName">Jmeno lekare.</param>
    /// <param name="day">Index dne (od 0).</param>
    public void BlockDay(string doctorName, int day)
    {
        SetAvailable(doctorName, day, "day", false);
        SetAvailable(doctorName, day, "night", false);
    }

    /// <summary>Overi, zda muze lekar nastoupit na zadanou smenu.</summary>
    /// <param name="doctorName">Jmeno lekare.</param>
    /// <param name="day">Index dne (od 0).</param>
    /// <param name="shiftType">Typ smeny ('day' nebo 'night').</param>
    /// <returns>True, pokud neni smena zablokovana.</returns>
    public bool IsAvailable(string doctorName, int day, string shiftType)
    {
        if (!_knownDoctors.Contains(doctorName))
        {
            return false;
        }
        if (day < 0 || day >= TotalDays)
        {
            return false;
        }
        if (shiftType != "day" && shiftType != "night")
        {
            return false;
        }

        string key = MakeKey(doctorName, day, shiftType);
        if (_blockedShifts.Contains(key))
        {
            return false;
        }

        return true;
    }
}
