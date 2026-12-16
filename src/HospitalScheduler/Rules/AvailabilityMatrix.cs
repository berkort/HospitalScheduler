using System;
using System.Collections.Generic;
using HospitalScheduler.Models;
using HospitalScheduler.Validation;

namespace HospitalScheduler.Rules;

// Matice dostupnosti lekaru: [doctorName][day][shiftType] -> true nebo false
public class AvailabilityMatrix
{
    public int TotalDays { get; }
    private readonly Dictionary<string, Dictionary<int, Dictionary<string, bool>>> _matrix;

    public AvailabilityMatrix(List<Doctor> doctors, int totalDays)
    {
        TotalDays = InputValidator.ValidatePositiveInt(totalDays, "totalDays");
        _matrix = new Dictionary<string, Dictionary<int, Dictionary<string, bool>>>();

        foreach (Doctor doctor in doctors)
        {
            Dictionary<int, Dictionary<string, bool>> dayMap = new Dictionary<int, Dictionary<string, bool>>();
            for (int day = 0; day < TotalDays; day++)
            {
                Dictionary<string, bool> shiftMap = new Dictionary<string, bool>();
                shiftMap["day"] = true;
                shiftMap["night"] = true;
                dayMap[day] = shiftMap;
            }
            _matrix[doctor.Name] = dayMap;
        }
    }

    public void SetAvailable(string doctorName, int day, string shiftType, bool isAvailable)
    {
        if (!_matrix.ContainsKey(doctorName))
        {
            throw new ArgumentException("Unknown doctor: " + doctorName);
        }
        if (day < 0 || day >= TotalDays)
        {
            throw new ArgumentOutOfRangeException(nameof(day), "Day out of range: " + day);
        }

        string cleanShift = InputValidator.ValidateShiftType(shiftType);
        _matrix[doctorName][day][cleanShift] = isAvailable;
    }

    public void BlockDay(string doctorName, int day)
    {
        SetAvailable(doctorName, day, "day", false);
        SetAvailable(doctorName, day, "night", false);
    }

    public bool IsAvailable(string doctorName, int day, string shiftType)
    {
        if (!_matrix.ContainsKey(doctorName))
        {
            return false;
        }
        if (day < 0 || day >= TotalDays)
        {
            return false;
        }
        if (!_matrix[doctorName][day].ContainsKey(shiftType))
        {
            return false;
        }

        return _matrix[doctorName][day][shiftType];
    }
}
