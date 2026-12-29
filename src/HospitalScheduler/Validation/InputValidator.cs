using System;
using System.Collections.Generic;

namespace HospitalScheduler.Validation;

// Pomocna trida pro validaci vstupu (princip DRY - spolecna kontrola na jednom miste)
public static class InputValidator
{
    /// <summary>Overi, ze text neni null ani prazdny a ostriha okrajove mezery.</summary>
    /// <param name="value">Kontrolovany textovy retezec.</param>
    /// <param name="fieldName">Nazev pole pro pripadnou chybovou hlasku.</param>
    /// <returns>Ocisteny neprázdny retezec.</returns>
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

    /// <summary>Overi, ze cele cislo je vetsi nebo rovno nule.</summary>
    /// <param name="value">Kontrolovane cislo.</param>
    /// <param name="fieldName">Nazev pole pro pripadnou chybovou hlasku.</param>
    /// <returns>Overene nezaporne cislo.</returns>
    public static int ValidateNonNegativeInt(int value, string fieldName)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(fieldName, fieldName + " must be 0 or greater");
        }

        return value;
    }

    /// <summary>Overi, ze cele cislo je kladne (vetsi nez nula).</summary>
    /// <param name="value">Kontrolovane cislo.</param>
    /// <param name="fieldName">Nazev pole pro pripadnou chybovou hlasku.</param>
    /// <returns>Overene kladne cislo.</returns>
    public static int ValidatePositiveInt(int value, string fieldName)
    {
        if (value <= 0)
        {
            throw new ArgumentOutOfRangeException(fieldName, fieldName + " must be greater than 0");
        }

        return value;
    }

    /// <summary>Overi, ze typ smeny je 'day' nebo 'night'.</summary>
    /// <param name="shiftType">Typ smeny.</param>
    /// <returns>Validovany typ smeny.</returns>
    public static string ValidateShiftType(string shiftType)
    {
        string cleaned = ValidateNonEmptyString(shiftType, "shiftType");
        if (cleaned != "day" && cleaned != "night")
        {
            throw new ArgumentException("shiftType must be 'day' or 'night'", nameof(shiftType));
        }

        return cleaned;
    }

    /// <summary>Ocisti seznam retezcu od mezer a odstrani duplicity.</summary>
    /// <param name="items">Vstupni seznam retezcu (muze byt null).</param>
    /// <param name="fieldName">Nazev pole pro chybovou hlasku.</param>
    /// <returns>Novy seznam unikatnich neprazdnych retezcu.</returns>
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
