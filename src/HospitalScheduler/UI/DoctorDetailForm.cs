using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using HospitalScheduler.Features;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;

namespace HospitalScheduler.UI;

// Okno pro vyhledani lekare podle jmena, zobrazeni jeho smen/pravidel a simulaci krizoveho vypadku
public class DoctorDetailForm : Form
{
    private readonly HospitalConfig _config;
    private readonly AvailabilityMatrix _matrix;
    private readonly ScheduleResult? _selectedSchedule;

    private TextBox _searchBox = null!;
    private ListBox _doctorsList = null!;
    private TextBox _detailBox = null!;
    private NumericUpDown _dayInput = null!;
    private ComboBox _shiftCombo = null!;
    private Button _blockButton = null!;
    private Button _unblockButton = null!;
    private Button _crisisButton = null!;

    /// <summary>Otevre dialog pro detail lekare, upravu jeho dostupnosti a simulaci vypadku.</summary>
    /// <param name="config">Aktivni konfigurace nemocnice.</param>
    /// <param name="matrix">Aktivni matice dostupnosti.</param>
    /// <param name="selectedSchedule">Aktualne vybrany platny rozpis (muze byt null).</param>
    public DoctorDetailForm(
        HospitalConfig config,
        AvailabilityMatrix matrix,
        ScheduleResult? selectedSchedule)
    {
        _config = config;
        _matrix = matrix;
        _selectedSchedule = selectedSchedule;

        InitializeControls();
        RefreshDoctorsList("");
    }

    private void InitializeControls()
    {
        Text = "Detail lekare a krizovy vypadek";
        Size = new Size(760, 520);
        StartPosition = FormStartPosition.CenterParent;

        Label searchLabel = new Label();
        searchLabel.Text = "Hledat jmeno:";
        searchLabel.Location = new Point(15, 18);
        searchLabel.AutoSize = true;
        Controls.Add(searchLabel);

        _searchBox = new TextBox();
        _searchBox.Location = new Point(105, 15);
        _searchBox.Size = new Size(180, 23);
        _searchBox.TextChanged += OnSearchTextChanged;
        Controls.Add(_searchBox);

        _doctorsList = new ListBox();
        _doctorsList.Location = new Point(15, 48);
        _doctorsList.Size = new Size(270, 320);
        _doctorsList.SelectedIndexChanged += OnDoctorSelected;
        Controls.Add(_doctorsList);

        _detailBox = new TextBox();
        _detailBox.Location = new Point(300, 15);
        _detailBox.Size = new Size(430, 353);
        _detailBox.Multiline = true;
        _detailBox.ReadOnly = true;
        _detailBox.ScrollBars = ScrollBars.Vertical;
        _detailBox.Font = new Font("Consolas", 9.5f);
        Controls.Add(_detailBox);

        // Spodni ovladaci panel pro rychlou upravu dostupnosti a krizovy vypadek
        Label dayLabel = new Label();
        dayLabel.Text = "Den (1.." + _config.TotalDays + "):";
        dayLabel.Location = new Point(15, 390);
        dayLabel.AutoSize = true;
        Controls.Add(dayLabel);

        _dayInput = new NumericUpDown();
        _dayInput.Location = new Point(105, 387);
        _dayInput.Size = new Size(65, 23);
        _dayInput.Minimum = 1;
        _dayInput.Maximum = _config.TotalDays;
        Controls.Add(_dayInput);

        _shiftCombo = new ComboBox();
        _shiftCombo.Location = new Point(180, 387);
        _shiftCombo.Size = new Size(90, 23);
        _shiftCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _shiftCombo.Items.Add("both");
        _shiftCombo.Items.Add("day");
        _shiftCombo.Items.Add("night");
        _shiftCombo.SelectedIndex = 0;
        Controls.Add(_shiftCombo);

        _blockButton = new Button();
        _blockButton.Text = "Zablokovat den";
        _blockButton.Location = new Point(280, 385);
        _blockButton.Size = new Size(115, 28);
        _blockButton.Click += OnBlockClick;
        Controls.Add(_blockButton);

        _unblockButton = new Button();
        _unblockButton.Text = "Povolit den";
        _unblockButton.Location = new Point(405, 385);
        _unblockButton.Size = new Size(105, 28);
        _unblockButton.Click += OnUnblockClick;
        Controls.Add(_unblockButton);

        _crisisButton = new Button();
        _crisisButton.Text = "Simulovat vypadek (zaskok)";
        _crisisButton.Location = new Point(520, 385);
        _crisisButton.Size = new Size(210, 28);
        _crisisButton.Click += OnCrisisClick;
        Controls.Add(_crisisButton);
    }

    private void RefreshDoctorsList(string filter)
    {
        _doctorsList.Items.Clear();
        List<Doctor> matches = DoctorInspector.FindDoctorsByName(_config, filter);
        foreach (Doctor doc in matches)
        {
            _doctorsList.Items.Add(doc.Name);
        }
        if (_doctorsList.Items.Count > 0)
        {
            _doctorsList.SelectedIndex = 0;
        }
    }

    private void OnSearchTextChanged(object? sender, EventArgs e)
    {
        RefreshDoctorsList(_searchBox.Text);
    }

    private void OnDoctorSelected(object? sender, EventArgs e)
    {
        ShowSelectedDoctorInfo();
    }

    private void ShowSelectedDoctorInfo()
    {
        string? doctorName = _doctorsList.SelectedItem?.ToString();
        if (doctorName == null)
        {
            return;
        }

        Doctor? doctor = _config.GetDoctorByName(doctorName);
        if (doctor == null)
        {
            return;
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== Lekar: " + doctor.Name + " ===");
        string quals = doctor.Qualifications.Count > 0 ? string.Join(", ", doctor.Qualifications) : "zadne";
        sb.AppendLine("Atestace: " + quals);
        sb.AppendLine("Preference: " + (doctor.PreferredShift ?? "zadna"));
        sb.AppendLine();

        sb.AppendLine("Limity:");
        List<DoctorLimit> limits = DoctorInspector.GetLimitsForDoctor(_config, doctorName);
        if (limits.Count == 0)
        {
            sb.AppendLine("  (zadne specialni limity)");
        }
        foreach (DoctorLimit limit in limits)
        {
            sb.AppendLine("  Dny " + (limit.StartDay + 1) + "-" + (limit.EndDay + 1)
                + " | min=" + limit.MinShifts
                + ", max=" + (limit.MaxShifts.HasValue ? limit.MaxShifts.Value.ToString() : "bez limitu")
                + ", po nocni ne denni=" + limit.NoDayAfterNight);
        }

        sb.AppendLine();
        sb.AppendLine("Parova pravidla:");
        List<PairRule> pairRules = DoctorInspector.GetPairRulesForDoctor(_config, doctorName);
        if (pairRules.Count == 0)
        {
            sb.AppendLine("  (zadna parova pravidla)");
        }
        foreach (PairRule rule in pairRules)
        {
            sb.AppendLine("  " + rule.RuleType + ": " + string.Join(", ", rule.Doctors)
                + (rule.AllowedPartners.Count > 0 ? " -> s: " + string.Join(", ", rule.AllowedPartners) : ""));
        }

        if (_selectedSchedule != null)
        {
            sb.AppendLine();
            sb.AppendLine("Prirazene smeny ve vybranem rozpisu:");
            List<string> shifts = DoctorInspector.GetDoctorShifts(_selectedSchedule, doctorName, _config.TotalDays);
            if (shifts.Count == 0)
            {
                sb.AppendLine("  (zadne smeny)");
            }
            foreach (string line in shifts)
            {
                sb.AppendLine("  " + line);
            }
        }

        _detailBox.Text = sb.ToString();
    }

    private void OnBlockClick(object? sender, EventArgs e)
    {
        string? doctorName = _doctorsList.SelectedItem?.ToString();
        if (doctorName == null)
        {
            return;
        }

        int day = (int)_dayInput.Value - 1;
        string shiftType = _shiftCombo.SelectedItem?.ToString() ?? "both";
        RuleTutor.SetDoctorAvailability(_matrix, doctorName, day, shiftType, false);
        MessageBox.Show("Zablokovano: " + doctorName + ", den " + (day + 1) + " (" + shiftType + "). Restartujte vypocet pro projeveni.", "Hotovo");
    }

    private void OnUnblockClick(object? sender, EventArgs e)
    {
        string? doctorName = _doctorsList.SelectedItem?.ToString();
        if (doctorName == null)
        {
            return;
        }

        int day = (int)_dayInput.Value - 1;
        string shiftType = _shiftCombo.SelectedItem?.ToString() ?? "both";
        RuleTutor.SetDoctorAvailability(_matrix, doctorName, day, shiftType, true);
        MessageBox.Show("Povoleno: " + doctorName + ", den " + (day + 1) + " (" + shiftType + ").", "Hotovo");
    }

    private void OnCrisisClick(object? sender, EventArgs e)
    {
        if (_selectedSchedule == null)
        {
            MessageBox.Show("Nejprve v hlavnim okne vyberte konkretni nalezeny rozpis.", "Upozorneni");
            return;
        }

        string? doctorName = _doctorsList.SelectedItem?.ToString();
        if (doctorName == null)
        {
            return;
        }

        int sickDay = (int)_dayInput.Value - 1;
        List<ScheduleResult> replacements = CrisisSolver.FindReplacements(
            _config,
            _matrix,
            _selectedSchedule,
            doctorName,
            sickDay);

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== Simulace vypadku: " + doctorName + " (Den " + (sickDay + 1) + ") ===");
        sb.AppendLine("Nalezeno moznych zaskoku: " + replacements.Count);
        sb.AppendLine();

        if (replacements.Count == 0)
        {
            sb.AppendLine("Zadny lekar nemuze zaskocit bez poruseni pravidel!");
        }
        else
        {
            string dayKey = RuleEngine.MakeShiftKey(sickDay, "day");
            string nightKey = RuleEngine.MakeShiftKey(sickDay, "night");

            for (int i = 0; i < replacements.Count; i++)
            {
                ScheduleResult rep = replacements[i];
                string dayDocs = rep.Assignments.ContainsKey(dayKey) ? string.Join(", ", rep.Assignments[dayKey]) : "-";
                string nightDocs = rep.Assignments.ContainsKey(nightKey) ? string.Join(", ", rep.Assignments[nightKey]) : "-";
                sb.AppendLine("Varianta #" + (i + 1) + " (skore " + rep.FairnessScore.ToString("F2") + "): Denni=[" + dayDocs + "] | Nocni=[" + nightDocs + "]");
            }
        }

        _detailBox.Text = sb.ToString();
    }
}
