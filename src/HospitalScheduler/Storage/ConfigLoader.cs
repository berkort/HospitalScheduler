using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;

namespace HospitalScheduler.Storage;

// Pomocne DTO tridy pro ciste nacteni JSON souboru
internal class ConfigJsonDto
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("total_days")]
    public int TotalDays { get; set; }

    [JsonPropertyName("doctors")]
    public List<DoctorJsonDto> Doctors { get; set; } = new List<DoctorJsonDto>();

    [JsonPropertyName("shift_requirements")]
    public List<ShiftRequirementJsonDto> ShiftRequirements { get; set; } = new List<ShiftRequirementJsonDto>();

    [JsonPropertyName("doctor_limits")]
    public List<DoctorLimitJsonDto> DoctorLimits { get; set; } = new List<DoctorLimitJsonDto>();

    [JsonPropertyName("pair_rules")]
    public List<PairRuleJsonDto> PairRules { get; set; } = new List<PairRuleJsonDto>();

    [JsonPropertyName("availability_rules")]
    public List<AvailabilityJsonDto> AvailabilityRules { get; set; } = new List<AvailabilityJsonDto>();
}

internal class DoctorJsonDto
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("qualifications")]
    public List<string> Qualifications { get; set; } = new List<string>();

    [JsonPropertyName("preferred_shift")]
    public string? PreferredShift { get; set; }
}

internal class ShiftRequirementJsonDto
{
    [JsonPropertyName("day")]
    public int Day { get; set; }

    [JsonPropertyName("shift_type")]
    public string ShiftType { get; set; } = "";

    [JsonPropertyName("required_count")]
    public int RequiredCount { get; set; }

    [JsonPropertyName("min_qualifications")]
    public Dictionary<string, int>? MinQualifications { get; set; }

    [JsonPropertyName("max_qualifications")]
    public Dictionary<string, int>? MaxQualifications { get; set; }
}

internal class DoctorLimitJsonDto
{
    [JsonPropertyName("doctor_name")]
    public string DoctorName { get; set; } = "";

    [JsonPropertyName("start_day")]
    public int StartDay { get; set; } = 0;

    [JsonPropertyName("end_day")]
    public int? EndDay { get; set; }

    [JsonPropertyName("min_shifts")]
    public int MinShifts { get; set; } = 0;

    [JsonPropertyName("max_shifts")]
    public int? MaxShifts { get; set; }

    [JsonPropertyName("shift_type_filter")]
    public string ShiftTypeFilter { get; set; } = "any";

    [JsonPropertyName("max_consecutive_days")]
    public int? MaxConsecutiveDays { get; set; }

    [JsonPropertyName("max_shifts_per_day")]
    public int MaxShiftsPerDay { get; set; } = 1;

    [JsonPropertyName("no_day_after_night")]
    public bool NoDayAfterNight { get; set; } = false;

    [JsonPropertyName("no_consecutive_nights")]
    public bool NoConsecutiveNights { get; set; } = false;

    [JsonPropertyName("rest_days_after_night")]
    public int RestDaysAfterNight { get; set; } = 0;

    [JsonPropertyName("min_free_weekends")]
    public int MinFreeWeekends { get; set; } = 0;
}

internal class PairRuleJsonDto
{
    [JsonPropertyName("rule_type")]
    public string RuleType { get; set; } = "";

    [JsonPropertyName("doctors")]
    public List<string> Doctors { get; set; } = new List<string>();

    [JsonPropertyName("allowed_partners")]
    public List<string>? AllowedPartners { get; set; }

    [JsonPropertyName("day_filter")]
    public string DayFilter { get; set; } = "any";
}

internal class AvailabilityJsonDto
{
    [JsonPropertyName("doctor_name")]
    public string DoctorName { get; set; } = "";

    [JsonPropertyName("day")]
    public int Day { get; set; }

    [JsonPropertyName("shift_type")]
    public string ShiftType { get; set; } = "both";

    [JsonPropertyName("is_available")]
    public bool IsAvailable { get; set; } = false;
}

// Nacita konfiguraci nemocnice z JSON souboru do objektu HospitalConfig a AvailabilityMatrix
public static class ConfigLoader
{
    /// <summary>Nacte konfiguraci nemocnice a matici dostupnosti ze zadaneho JSON souboru.</summary>
    /// <param name="filePath">Cesta k JSON souboru se scenarem.</param>
    /// <returns>Dvojice (HospitalConfig, AvailabilityMatrix).</returns>
    public static (HospitalConfig Config, AvailabilityMatrix Matrix) LoadFromFile(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Config file not found: " + filePath);
        }

        string jsonText = File.ReadAllText(filePath);
        ConfigJsonDto? data = JsonSerializer.Deserialize<ConfigJsonDto>(jsonText);
        if (data == null)
        {
            throw new InvalidOperationException("Failed to parse JSON config.");
        }

        List<Doctor> doctors = new List<Doctor>();
        foreach (DoctorJsonDto docDto in data.Doctors)
        {
            Doctor doctor = new Doctor(docDto.Name, docDto.Qualifications, docDto.PreferredShift);
            doctors.Add(doctor);
        }

        List<ShiftRequirement> requirements = new List<ShiftRequirement>();
        foreach (ShiftRequirementJsonDto reqDto in data.ShiftRequirements)
        {
            ShiftRequirement req = new ShiftRequirement(
                reqDto.Day,
                reqDto.ShiftType,
                reqDto.RequiredCount,
                reqDto.MinQualifications,
                reqDto.MaxQualifications);
            requirements.Add(req);
        }

        List<DoctorLimit> limits = new List<DoctorLimit>();
        foreach (DoctorLimitJsonDto limDto in data.DoctorLimits)
        {
            int endDay = limDto.EndDay ?? (data.TotalDays - 1);
            DoctorLimit limit = new DoctorLimit(
                limDto.DoctorName,
                limDto.StartDay,
                endDay,
                limDto.MinShifts,
                limDto.MaxShifts,
                limDto.ShiftTypeFilter,
                limDto.MaxConsecutiveDays,
                limDto.MaxShiftsPerDay,
                limDto.NoDayAfterNight,
                limDto.NoConsecutiveNights,
                limDto.RestDaysAfterNight,
                limDto.MinFreeWeekends);
            limits.Add(limit);
        }

        List<PairRule> pairRules = new List<PairRule>();
        foreach (PairRuleJsonDto pairDto in data.PairRules)
        {
            PairRule rule = new PairRule(
                pairDto.RuleType,
                pairDto.Doctors,
                pairDto.AllowedPartners,
                pairDto.DayFilter);
            pairRules.Add(rule);
        }

        List<AvailabilityRuleEntry> availabilityRules = new List<AvailabilityRuleEntry>();
        foreach (AvailabilityJsonDto avDto in data.AvailabilityRules)
        {
            AvailabilityRuleEntry entry = new AvailabilityRuleEntry();
            entry.DoctorName = avDto.DoctorName;
            entry.Day = avDto.Day;
            entry.ShiftType = avDto.ShiftType;
            entry.IsAvailable = avDto.IsAvailable;
            availabilityRules.Add(entry);
        }

        HospitalConfig config = new HospitalConfig(
            data.Name,
            data.TotalDays,
            doctors,
            requirements,
            limits,
            pairRules,
            availabilityRules);

        AvailabilityMatrix matrix = new AvailabilityMatrix(doctors, data.TotalDays);
        foreach (AvailabilityRuleEntry entry in availabilityRules)
        {
            if (entry.ShiftType == "both")
            {
                matrix.SetAvailable(entry.DoctorName, entry.Day, "day", entry.IsAvailable);
                matrix.SetAvailable(entry.DoctorName, entry.Day, "night", entry.IsAvailable);
            }
            else
            {
                matrix.SetAvailable(entry.DoctorName, entry.Day, entry.ShiftType, entry.IsAvailable);
            }
        }

        return (config, matrix);
    }
}
