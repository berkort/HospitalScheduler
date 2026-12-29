using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using HospitalScheduler.Database;
using HospitalScheduler.Features;
using HospitalScheduler.Models;
using HospitalScheduler.Rules;
using HospitalScheduler.Solver;
using HospitalScheduler.Storage;

namespace HospitalScheduler.UI;

// Hlavni okno aplikace pro ovladani vypoctu a zobrazeni stavu vlaken i rozpisu
public class HospitalForm : Form
{
    private readonly SolverCoordinator _coordinator;
    private readonly DatabaseManager _databaseManager;
    private readonly System.Windows.Forms.Timer _uiTimer;

    private HospitalConfig? _loadedConfig;
    private AvailabilityMatrix? _loadedMatrix;

    private TextBox _scenarioPathBox = null!;
    private Button _loadScenarioButton = null!;
    private ComboBox _runModeCombo = null!;
    private NumericUpDown _modeValueInput = null!;
    private NumericUpDown _workerCountInput = null!;

    private Button _startButton = null!;
    private Button _pauseButton = null!;
    private Button _resumeButton = null!;
    private Button _restartButton = null!;
    private Button _stopButton = null!;
    private Button _doctorDetailButton = null!;
    private Button _ruleTutorButton = null!;
    private Button _sortFairnessButton = null!;

    private Label _statusLabel = null!;
    private Label _foundLabel = null!;
    private Label _timeLabel = null!;

    private DataGridView _workersGrid = null!;
    private ListBox _schedulesList = null!;
    private TextBox _scheduleDetailBox = null!;

    /// <summary>Inicializuje hlavni okno aplikace, databazi a casovac pro aktualizaci stavu vlaken.</summary>
    public HospitalForm()
    {
        _coordinator = new SolverCoordinator();
        _databaseManager = new DatabaseManager("hospital.db");

        InitializeControls();

        // Casovac kazdych 200 ms aktualizuje stav vlaken a nalezene rozpisy v UI
        _uiTimer = new System.Windows.Forms.Timer();
        _uiTimer.Interval = 200;
        _uiTimer.Tick += OnUiTimerTick;
        _uiTimer.Start();

        FormClosing += OnFormClosing;
    }

    private void InitializeControls()
    {
        Text = "Planovani sluzeb lekaru";
        Size = new Size(1050, 700);
        StartPosition = FormStartPosition.CenterScreen;

        // 1) Horni panel - nacteni scenare a nastaveni
        Label scenarioLabel = new Label();
        scenarioLabel.Text = "Scenar (JSON):";
        scenarioLabel.Location = new Point(15, 18);
        scenarioLabel.AutoSize = true;
        Controls.Add(scenarioLabel);

        _scenarioPathBox = new TextBox();
        _scenarioPathBox.Location = new Point(110, 15);
        _scenarioPathBox.Size = new Size(340, 23);
        _scenarioPathBox.ReadOnly = true;
        Controls.Add(_scenarioPathBox);

        _loadScenarioButton = new Button();
        _loadScenarioButton.Text = "Nacist scenar...";
        _loadScenarioButton.Location = new Point(460, 13);
        _loadScenarioButton.Size = new Size(120, 27);
        _loadScenarioButton.Click += OnLoadScenarioClick;
        Controls.Add(_loadScenarioButton);

        Label modeLabel = new Label();
        modeLabel.Text = "Rezim:";
        modeLabel.Location = new Point(595, 18);
        modeLabel.AutoSize = true;
        Controls.Add(modeLabel);

        _runModeCombo = new ComboBox();
        _runModeCombo.Location = new Point(645, 15);
        _runModeCombo.Size = new Size(110, 23);
        _runModeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
        _runModeCombo.Items.Add("Unlimited");
        _runModeCombo.Items.Add("Limit");
        _runModeCombo.Items.Add("Timeout");
        _runModeCombo.SelectedIndex = 1;
        Controls.Add(_runModeCombo);

        Label valueLabel = new Label();
        valueLabel.Text = "N / sek:";
        valueLabel.Location = new Point(765, 18);
        valueLabel.AutoSize = true;
        Controls.Add(valueLabel);

        _modeValueInput = new NumericUpDown();
        _modeValueInput.Location = new Point(820, 15);
        _modeValueInput.Size = new Size(65, 23);
        _modeValueInput.Minimum = 1;
        _modeValueInput.Maximum = 100000;
        _modeValueInput.Value = 10;
        Controls.Add(_modeValueInput);

        Label workersLabel = new Label();
        workersLabel.Text = "Vlakna:";
        workersLabel.Location = new Point(895, 18);
        workersLabel.AutoSize = true;
        Controls.Add(workersLabel);

        _workerCountInput = new NumericUpDown();
        _workerCountInput.Location = new Point(950, 15);
        _workerCountInput.Size = new Size(60, 23);
        _workerCountInput.Minimum = 1;
        _workerCountInput.Maximum = 32;
        _workerCountInput.Value = Environment.ProcessorCount;
        Controls.Add(_workerCountInput);

        // 2) Ovladaci tlacitka
        _startButton = CreateActionButton("Start", 15, 55, OnStartClick);
        _pauseButton = CreateActionButton("Pauza", 120, 55, OnPauseClick);
        _resumeButton = CreateActionButton("Pokracovat", 225, 55, OnResumeClick);
        _restartButton = CreateActionButton("Restart", 330, 55, OnRestartClick);
        _stopButton = CreateActionButton("Ukoncit", 435, 55, OnStopClick);

        _doctorDetailButton = CreateActionButton("Lekari / Vypadek", 15, 93, OnDoctorDetailClick);
        _doctorDetailButton.Size = new Size(135, 28);
        _ruleTutorButton = CreateActionButton("Sprava pravidel", 160, 93, OnRuleTutorClick);
        _ruleTutorButton.Size = new Size(130, 28);
        _sortFairnessButton = CreateActionButton("Seradit dle ferovosti", 300, 93, OnSortFairnessClick);
        _sortFairnessButton.Size = new Size(155, 28);

        // 3) Stavovy radek
        _statusLabel = new Label();
        _statusLabel.Text = "Stav: Ceka na pokyn";
        _statusLabel.Location = new Point(555, 62);
        _statusLabel.Size = new Size(210, 20);
        Controls.Add(_statusLabel);

        _foundLabel = new Label();
        _foundLabel.Text = "Nalezeno: 0";
        _foundLabel.Location = new Point(775, 62);
        _foundLabel.Size = new Size(115, 20);
        Controls.Add(_foundLabel);

        _timeLabel = new Label();
        _timeLabel.Text = "Cas: 0.0 s";
        _timeLabel.Location = new Point(900, 62);
        _timeLabel.Size = new Size(110, 20);
        Controls.Add(_timeLabel);

        // 4) Tabulka stavu vlaken (Workers)
        Label workersTitle = new Label();
        workersTitle.Text = "Cinnost vypocetnich vlaken:";
        workersTitle.Location = new Point(15, 130);
        workersTitle.AutoSize = true;
        Controls.Add(workersTitle);

        _workersGrid = new DataGridView();
        _workersGrid.Location = new Point(15, 152);
        _workersGrid.Size = new Size(995, 150);
        _workersGrid.ReadOnly = true;
        _workersGrid.AllowUserToAddRows = false;
        _workersGrid.RowHeadersVisible = false;
        _workersGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _workersGrid.Columns.Add("WorkerId", "Vlakno");
        _workersGrid.Columns.Add("State", "Stav");
        _workersGrid.Columns.Add("Branch", "Aktualni vetev");
        _workersGrid.Columns.Add("Checked", "Zkontrolovano stavu");
        _workersGrid.Columns.Add("Found", "Nalezeno");
        Controls.Add(_workersGrid);

        // 5) Seznam nalezenych rozpisu (vlevo) a detail rozpisu (vpravo)
        Label listTitle = new Label();
        listTitle.Text = "Nalezene rozpisy:";
        listTitle.Location = new Point(15, 305);
        listTitle.AutoSize = true;
        Controls.Add(listTitle);

        _schedulesList = new ListBox();
        _schedulesList.Location = new Point(15, 327);
        _schedulesList.Size = new Size(250, 315);
        _schedulesList.SelectedIndexChanged += OnScheduleSelected;
        Controls.Add(_schedulesList);

        Label detailTitle = new Label();
        detailTitle.Text = "Detail vybraneho rozpisu:";
        detailTitle.Location = new Point(280, 305);
        detailTitle.AutoSize = true;
        Controls.Add(detailTitle);

        _scheduleDetailBox = new TextBox();
        _scheduleDetailBox.Location = new Point(280, 327);
        _scheduleDetailBox.Size = new Size(730, 315);
        _scheduleDetailBox.Multiline = true;
        _scheduleDetailBox.ReadOnly = true;
        _scheduleDetailBox.ScrollBars = ScrollBars.Vertical;
        _scheduleDetailBox.Font = new Font("Consolas", 10);
        Controls.Add(_scheduleDetailBox);
    }

    private Button CreateActionButton(string text, int x, int y, EventHandler onClick)
    {
        Button button = new Button();
        button.Text = text;
        button.Location = new Point(x, y);
        button.Size = new Size(100, 32);
        button.Click += onClick;
        Controls.Add(button);
        return button;
    }

    private void OnLoadScenarioClick(object? sender, EventArgs e)
    {
        OpenFileDialog dialog = new OpenFileDialog();
        dialog.Filter = "JSON soubory (*.json)|*.json|Vsechny soubory (*.*)|*.*";
        dialog.Title = "Vyberte konfiguracni soubor nemocnice";

        if (dialog.ShowDialog() == DialogResult.OK)
        {
            try
            {
                (HospitalConfig config, AvailabilityMatrix matrix) = ConfigLoader.LoadFromFile(dialog.FileName);
                _loadedConfig = config;
                _loadedMatrix = matrix;
                _scenarioPathBox.Text = dialog.FileName;
                _scheduleDetailBox.Text = "Nacten scenar: " + config.Name + Environment.NewLine
                    + "Pocet lekaru: " + config.Doctors.Count + Environment.NewLine
                    + "Pocet dnu: " + config.TotalDays;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Chyba pri nacitani scenare: " + ex.Message, "Chyba", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private RunMode GetSelectedRunMode()
    {
        string selected = _runModeCombo.SelectedItem?.ToString() ?? "Limit";
        if (selected == "Unlimited")
        {
            return RunMode.Unlimited;
        }
        if (selected == "Timeout")
        {
            return RunMode.Timeout;
        }
        return RunMode.Limit;
    }

    private void OnStartClick(object? sender, EventArgs e)
    {
        if (_loadedConfig == null || _loadedMatrix == null)
        {
            MessageBox.Show("Nejprve nactete JSON scenar.", "Upozorneni", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _schedulesList.Items.Clear();
        _scheduleDetailBox.Clear();

        RunMode mode = GetSelectedRunMode();
        int value = (int)_modeValueInput.Value;
        int workers = (int)_workerCountInput.Value;

        _coordinator.Start(_loadedConfig, _loadedMatrix, mode, value, workers, _databaseManager);
    }

    private void OnPauseClick(object? sender, EventArgs e)
    {
        _coordinator.Pause();
    }

    private void OnResumeClick(object? sender, EventArgs e)
    {
        _coordinator.Resume();
    }

    private void OnRestartClick(object? sender, EventArgs e)
    {
        if (_loadedConfig == null || _loadedMatrix == null)
        {
            return;
        }

        _coordinator.Stop();
        OnStartClick(sender, e);
    }

    private void OnStopClick(object? sender, EventArgs e)
    {
        _coordinator.Stop();
    }

    private void OnUiTimerTick(object? sender, EventArgs e)
    {
        _statusLabel.Text = "Stav: " + _coordinator.State;
        _foundLabel.Text = "Nalezeno: " + _coordinator.FoundCount;
        _timeLabel.Text = "Cas: " + _coordinator.ElapsedSeconds.ToString("F1") + " s";

        // Aktualizace tabulky vlaken
        List<WorkerStatus> statuses = _coordinator.GetWorkerStatuses();
        _workersGrid.Rows.Clear();
        foreach (WorkerStatus status in statuses)
        {
            _workersGrid.Rows.Add(
                "#" + status.WorkerId,
                status.State,
                status.CurrentBranch,
                status.CheckedStates,
                status.FoundSolutions);
        }

        // Doplnime nove nalezene rozpisy do seznamu (max prvnich 200 v UI pro plynulost)
        int currentCount = _schedulesList.Items.Count;
        int totalFound = _coordinator.FoundCount;
        if (totalFound > currentCount && currentCount < 200)
        {
            int limitToAdd = totalFound;
            if (limitToAdd > 200)
            {
                limitToAdd = 200;
            }
            for (int i = currentCount; i < limitToAdd; i++)
            {
                _schedulesList.Items.Add("Rozpis #" + (i + 1));
            }
        }
    }

    private void OnScheduleSelected(object? sender, EventArgs e)
    {
        int index = _schedulesList.SelectedIndex;
        if (index < 0 || _loadedConfig == null)
        {
            return;
        }

        List<ScheduleResult> results = _coordinator.GetResults();
        if (index >= results.Count)
        {
            return;
        }

        ScheduleResult selected = results[index];
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("=== " + _loadedConfig.Name + " | Rozpis #" + (index + 1) + " | Skore ferovosti: " + selected.FairnessScore.ToString("F2") + " ===");
        sb.AppendLine();

        for (int day = 0; day < _loadedConfig.TotalDays; day++)
        {
            string dayKey = RuleEngine.MakeShiftKey(day, "day");
            string nightKey = RuleEngine.MakeShiftKey(day, "night");

            string dayDoctors = "-";
            if (selected.Assignments.ContainsKey(dayKey))
            {
                dayDoctors = string.Join(", ", selected.Assignments[dayKey]);
            }

            string nightDoctors = "-";
            if (selected.Assignments.ContainsKey(nightKey))
            {
                nightDoctors = string.Join(", ", selected.Assignments[nightKey]);
            }

            sb.AppendLine("Den " + (day + 1).ToString().PadLeft(2) + " | Denni: " + dayDoctors.PadRight(28) + " | Nocni: " + nightDoctors);
        }

        _scheduleDetailBox.Text = sb.ToString();
    }

    private void OnDoctorDetailClick(object? sender, EventArgs e)
    {
        if (_loadedConfig == null || _loadedMatrix == null)
        {
            MessageBox.Show("Nejprve nactete JSON scenar.", "Upozorneni");
            return;
        }

        ScheduleResult? selected = null;
        int index = _schedulesList.SelectedIndex;
        List<ScheduleResult> results = _coordinator.GetResults();
        if (index >= 0 && index < results.Count)
        {
            selected = results[index];
        }

        DoctorDetailForm form = new DoctorDetailForm(_loadedConfig, _loadedMatrix, selected);
        form.ShowDialog(this);
    }

    private void OnRuleTutorClick(object? sender, EventArgs e)
    {
        if (_loadedConfig == null)
        {
            MessageBox.Show("Nejprve nactete JSON scenar.", "Upozorneni");
            return;
        }

        RuleTutorForm form = new RuleTutorForm(_loadedConfig);
        form.ShowDialog(this);
    }

    private void OnSortFairnessClick(object? sender, EventArgs e)
    {
        if (_loadedConfig == null || _coordinator.FoundCount == 0)
        {
            return;
        }

        _coordinator.SortResultsByFairness(_loadedConfig);
        List<ScheduleResult> sorted = _coordinator.GetResults();
        _schedulesList.Items.Clear();

        int maxToShow = sorted.Count > 200 ? 200 : sorted.Count;
        for (int i = 0; i < maxToShow; i++)
        {
            _schedulesList.Items.Add("Rozpis #" + (i + 1) + " (skore " + sorted[i].FairnessScore.ToString("F2") + ")");
        }

        if (_schedulesList.Items.Count > 0)
        {
            _schedulesList.SelectedIndex = 0;
        }
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        _uiTimer.Stop();
        _coordinator.Stop();
    }
}
