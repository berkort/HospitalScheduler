using System;
using System.Collections.Generic;
using HospitalScheduler.Validation;

namespace HospitalScheduler.Models;

// Vztah mezi skupinou lekaru na stejne smene
// Podporovane typy: 'forbidden_together', 'requires_one_of', 'only_together_on'
public class PairRule
{
    public string RuleType { get; }
    public List<string> Doctors { get; }
    public List<string> AllowedPartners { get; }
    public string DayFilter { get; }

    public PairRule(
        string ruleType,
        List<string> doctors,
        List<string>? allowedPartners = null,
        string dayFilter = "any")
    {
        if (ruleType != "forbidden_together" && ruleType != "requires_one_of" && ruleType != "only_together_on")
        {
            throw new ArgumentException("Unsupported pair ruleType: " + ruleType);
        }
        RuleType = ruleType;

        Doctors = InputValidator.ValidateStringList(doctors, "doctors");
        if (Doctors.Count == 0)
        {
            throw new ArgumentException("doctors list must not be empty");
        }

        AllowedPartners = InputValidator.ValidateStringList(allowedPartners, "allowedPartners");

        if (dayFilter != "any" && dayFilter != "weekday" && dayFilter != "weekend")
        {
            throw new ArgumentException("dayFilter must be 'any', 'weekday' or 'weekend'");
        }
        DayFilter = dayFilter;
    }
}
