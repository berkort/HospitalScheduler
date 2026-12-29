using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using HospitalScheduler.Features;
using HospitalScheduler.Models;

namespace HospitalScheduler.UI;

// Jednoduche okno pro zivou spravu a pridavani pravidel za behu
public class RuleTutorForm : Form
{
    private readonly HospitalConfig _config;

    private ListBox _limitsList = null!;
    private ListBox _pairRulesList = null!;

    private ComboBox _limitDoctorCombo = null!;
    private NumericUpDown _minShiftsInput = null!;
    private NumericUpDown _maxShiftsInput = null!;
    private CheckBox _noDayAfterNightCheck = null!;

    private ComboBox _pairTypeCombo = null!;
    private ComboBox _pairDoc1Combo = null!;
    private ComboBox _pairDoc2Combo = null!;

    /// <summary>Otevre dialog pro zive pridavani a odebirani limitu a parovych pravidel.</summary>
    /// <param name="config">Aktivni konfigurace nemocnice.</param>
    public RuleTutorForm(HospitalConfig config)
    {
        _config = config;
        InitializeControls();
        RefreshLists();
    }

    private void InitializeControls()
    {
        Text = "Ziva sprava pravidel (Rule Tutor)";
        Size = new Size(720, 500);
        StartPosition = FormStartPosition.CenterParent;

        // 1) Sekce limitu lekaru
        Label limitsTitle = new Label();
        limitsTitle.Text = "Aktualni limity lekaru:";
        limitsTitle.Location = new Point(15, 15);
        limitsTitle.AutoSize = true;
        Controls.Add(limitsTitle);

        _limitsList = new ListBox();
        _limitsList.Location = new Point(15, 38);
        _limitsList.Size = new Size(560, 110);
        Controls.Add(_limitsList);

        Button removeLimitBtn = new Button();
        removeLimitBtn.Text = "Odebrat limit";
        removeLimitBtn.Location = new Point(585, 38);
        removeLimitBtn.Size = new Size(105, 28);
        removeLimitBtn.Click += OnRemoveLimitClick;
        Controls.Add(removeLimitBtn);

        _limitDoctorCombo = new ComboBox();
        _limitDoctorCombo.Location = new Point(15, 160);
        _limitDoctorCombo.Size = new Size(130, 23);
        _limitDoctorCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(_limitDoctorCombo);

        Label minLbl = new Label();
        minLbl.Text = "Min:";
        minLbl.Location = new Point(155, 163);
        minLbl.AutoSize = true;
        Controls.Add(minLbl);

        _minShiftsInput = new NumericUpDown();
        _minShiftsInput.Location = new Point(190, 160);
        _minShiftsInput.Size = new Size(55, 23);
        _minShiftsInput.Minimum = 0;
        _minShiftsInput.Maximum = 100;
        Controls.Add(_minShiftsInput);

        Label maxLbl = new Label();
        maxLbl.Text = "Max:";
        maxLbl.Location = new Point(255, 163);
        maxLbl.AutoSize = true;
        Controls.Add(maxLbl);

        _maxShiftsInput = new NumericUpDown();
        _maxShiftsInput.Location = new Point(292, 160);
        _maxShiftsInput.Size = new Size(55, 23);
        _maxShiftsInput.Minimum = 0;
        _maxShiftsInput.Maximum = 100;
        _maxShiftsInput.Value = 10;
        Controls.Add(_maxShiftsInput);

        _noDayAfterNightCheck = new CheckBox();
        _noDayAfterNightCheck.Text = "Ne denni po nocni";
        _noDayAfterNightCheck.Location = new Point(360, 162);
        _noDayAfterNightCheck.AutoSize = true;
        Controls.Add(_noDayAfterNightCheck);

        Button addLimitBtn = new Button();
        addLimitBtn.Text = "Pridat limit";
        addLimitBtn.Location = new Point(585, 158);
        addLimitBtn.Size = new Size(105, 28);
        addLimitBtn.Click += OnAddLimitClick;
        Controls.Add(addLimitBtn);

        // 2) Sekce parovych pravidel
        Label pairTitle = new Label();
        pairTitle.Text = "Aktualni parova pravidla:";
        pairTitle.Location = new Point(15, 215);
        pairTitle.AutoSize = true;
        Controls.Add(pairTitle);

        _pairRulesList = new ListBox();
        _pairRulesList.Location = new Point(15, 238);
        _pairRulesList.Size = new Size(560, 110);
        Controls.Add(_pairRulesList);

        Button removePairBtn = new Button();
        removePairBtn.Text = "Odebrat pravidlo";
        removePairBtn.Location = new Point(585, 238);
        removePairBtn.Size = new Size(105, 28);
        removePairBtn.Click += OnRemovePairClick;
        Controls.Add(removePairBtn);

        _pairTypeCombo = new ComboBox();
        _pairTypeCombo.Location = new Point(15, 360);
        _pairTypeCombo.Size = new Size(150, 23);
        _pairTypeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _pairTypeCombo.Items.Add("forbidden_together");
        _pairTypeCombo.Items.Add("requires_one_of");
        _pairTypeCombo.Items.Add("only_together_on");
        _pairTypeCombo.SelectedIndex = 0;
        Controls.Add(_pairTypeCombo);

        _pairDoc1Combo = new ComboBox();
        _pairDoc1Combo.Location = new Point(180, 360);
        _pairDoc1Combo.Size = new Size(130, 23);
        _pairDoc1Combo.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(_pairDoc1Combo);

        _pairDoc2Combo = new ComboBox();
        _pairDoc2Combo.Location = new Point(325, 360);
        _pairDoc2Combo.Size = new Size(130, 23);
        _pairDoc2Combo.DropDownStyle = ComboBoxStyle.DropDownList;
        Controls.Add(_pairDoc2Combo);

        Button addPairBtn = new Button();
        addPairBtn.Text = "Pridat pravidlo";
        addPairBtn.Location = new Point(585, 358);
        addPairBtn.Size = new Size(105, 28);
        addPairBtn.Click += OnAddPairClick;
        Controls.Add(addPairBtn);

        foreach (Doctor doc in _config.Doctors)
        {
            _limitDoctorCombo.Items.Add(doc.Name);
            _pairDoc1Combo.Items.Add(doc.Name);
            _pairDoc2Combo.Items.Add(doc.Name);
        }

        if (_config.Doctors.Count > 0)
        {
            _limitDoctorCombo.SelectedIndex = 0;
            _pairDoc1Combo.SelectedIndex = 0;
            _pairDoc2Combo.SelectedIndex = _config.Doctors.Count > 1 ? 1 : 0;
        }
    }

    private void RefreshLists()
    {
        _limitsList.Items.Clear();
        foreach (DoctorLimit limit in _config.DoctorLimits)
        {
            _limitsList.Items.Add(
                limit.DoctorName + " | dny " + (limit.StartDay + 1) + "-" + (limit.EndDay + 1)
                + " | min=" + limit.MinShifts
                + ", max=" + (limit.MaxShifts.HasValue ? limit.MaxShifts.Value.ToString() : "-")
                + ", po nocni ne denni=" + limit.NoDayAfterNight);
        }

        _pairRulesList.Items.Clear();
        foreach (PairRule rule in _config.PairRules)
        {
            _pairRulesList.Items.Add(
                rule.RuleType + " | lekari: " + string.Join(", ", rule.Doctors)
                + (rule.AllowedPartners.Count > 0 ? " | partneri: " + string.Join(", ", rule.AllowedPartners) : "")
                + " | filtr: " + rule.DayFilter);
        }
    }

    private void OnAddLimitClick(object? sender, EventArgs e)
    {
        string? doctorName = _limitDoctorCombo.SelectedItem?.ToString();
        if (doctorName == null)
        {
            return;
        }

        int minShifts = (int)_minShiftsInput.Value;
        int maxShifts = (int)_maxShiftsInput.Value;
        int? maxOpt = maxShifts > 0 ? maxShifts : null;

        DoctorLimit limit = new DoctorLimit(
            doctorName,
            0,
            _config.TotalDays - 1,
            minShifts: minShifts,
            maxShifts: maxOpt,
            noDayAfterNight: _noDayAfterNightCheck.Checked);

        RuleTutor.AddDoctorLimit(_config, limit);
        RefreshLists();
    }

    private void OnRemoveLimitClick(object? sender, EventArgs e)
    {
        if (RuleTutor.RemoveDoctorLimitAt(_config, _limitsList.SelectedIndex))
        {
            RefreshLists();
        }
    }

    private void OnAddPairClick(object? sender, EventArgs e)
    {
        string ruleType = _pairTypeCombo.SelectedItem?.ToString() ?? "forbidden_together";
        string? doc1 = _pairDoc1Combo.SelectedItem?.ToString();
        string? doc2 = _pairDoc2Combo.SelectedItem?.ToString();
        if (doc1 == null || doc2 == null || doc1 == doc2)
        {
            MessageBox.Show("Vyberte dva ruzne lekare.", "Upozorneni");
            return;
        }

        PairRule rule;
        if (ruleType == "requires_one_of")
        {
            rule = new PairRule(ruleType, new List<string> { doc1 }, allowedPartners: new List<string> { doc2 });
        }
        else if (ruleType == "only_together_on")
        {
            rule = new PairRule(ruleType, new List<string> { doc1, doc2 }, dayFilter: "weekend");
        }
        else
        {
            rule = new PairRule(ruleType, new List<string> { doc1, doc2 });
        }

        RuleTutor.AddPairRule(_config, rule);
        RefreshLists();
    }

    private void OnRemovePairClick(object? sender, EventArgs e)
    {
        if (RuleTutor.RemovePairRuleAt(_config, _pairRulesList.SelectedIndex))
        {
            RefreshLists();
        }
    }
}
