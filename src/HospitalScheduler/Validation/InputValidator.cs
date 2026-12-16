using System;
using System.Collections.Generic;

namespace HospitalScheduler.Validation;

// Pomocna trida pro validaci vstupu (princip DRY - spolecna kontrola na jednom miste)
public static class InputValidator
{
    public static string ValidateNonEmptyString(string value, string fieldName)
    {
        if (value == null)
        {
            throw new ArgumentNullException(fieldName, fieldName + " must not be null");
        }

        string cleaned = value.Trim();
        if (cleaned.Length == 0)
        {
            throw new ArgumentException(fieldName + " must not be empty", fieldName);
        }

        return cleaned;
    }

    public static int ValidateNonNegativeInt(int value, string fieldName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(fieldName, fieldName + " must be 0 or greater");
        }

        return value;
    }

    public static int ValidatePositiveInt(int value, string fieldName)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(fieldName, fieldName + " must be greater than 0");
        }

        return value;
    }

    public static string ValidateShiftType(string shiftType)
    {
        string cleaned = ValidateNonEmptyString(shiftType, "shiftType");
        if (cleaned != "day" && cleaned != "night")
        {
            throw new ArgumentException("shiftType must be 'day' or 'night'", nameof(shiftType));
        }

        return cleaned;
    }

    public static List<string> ValidateStringList(List<string>? items, string fieldName)
    {
        List<string> result = new List<string>();
        if (items == null)
        {
            return result;
        }

        foreach (string item in items)
        {
            string cleaned = ValidateNonEmptyString(item, fieldName + " item");
            if (!result.Contains(cleaned))
            {
                result.Add(cleaned);
            }
        }

        return result;
    }
}
