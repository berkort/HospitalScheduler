using System.Collections.Generic;
using HospitalScheduler.Validation;

namespace HospitalScheduler.Models;

// Definuje pozadavky na jednu smenu (pocet lekaru a min/max pocty kvalifikaci)
public class ShiftRequirement
{
    public int Day { get; }
    public string ShiftType { get; }
    public int RequiredCount { get; }
    public Dictionary<string, int> MinQualifications { get; }
    public Dictionary<string, int> MaxQualifications { get; }

    /// <summary>Vytvori pozadavek na jednu konkretni smenu.</summary>
    /// <param name="day">Index dne (od 0).</param>
    /// <param name="shiftType">Typ smeny ('day' nebo 'night').</param>
    /// <param name="requiredCount">Pozadovany pocet lekaru na smene.</param>
    /// <param name="minQualifications">Minimalni pocty atestaci (slovnik atestace -> pocet).</param>
    /// <param name="maxQualifications">Maximalni pocty atestaci (slovnik atestace -> pocet).</param>
    public ShiftRequirement(
        int day,
        string shiftType,
        int requiredCount,
        Dictionary<string, int>? minQualifications = null,
        Dictionary<string, int>? maxQualifications = null)
    {
        Day = InputValidator.ValidateNonNegativeInt(day, "day");
        ShiftType = InputValidator.ValidateShiftType(shiftType);
        RequiredCount = InputValidator.ValidatePositiveInt(requiredCount, "requiredCount");
        MinQualifications = ValidateQualificationDict(minQualifications, "minQualifications");
        MaxQualifications = ValidateQualificationDict(maxQualifications, "maxQualifications");
    }

    private Dictionary<string, int> ValidateQualificationDict(Dictionary<string, int>? data, string fieldName)
    {
        Dictionary<string, int> result = new Dictionary<string, int>();
        if (data == null)
        {
            return result;
        }

        foreach (KeyValuePair<string, int> pair in data)
        {
            string cleanKey = InputValidator.ValidateNonEmptyString(pair.Key, fieldName + " key");
            int cleanValue = InputValidator.ValidateNonNegativeInt(pair.Value, fieldName + " value");
            result[cleanKey] = cleanValue;
        }

        return result;
    }
}
