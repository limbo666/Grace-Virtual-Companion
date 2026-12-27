using System.Drawing;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using Companion.Core.Models;

namespace Companion.App;

public sealed class AuditEntry
{
    public string AnimationId { get; set; } = string.Empty;
    public string Outfit { get; set; } = string.Empty;
    public string Verdict { get; set; } = "keep"; // keep | adjust | change | rebuild
    public List<string> FramedChain { get; set; } = new();
    public double OriginalFps { get; set; }
    public double SuggestedFps { get; set; }
    public double OriginalSpeedX { get; set; }
    public double SuggestedSpeedX { get; set; }
    public string OriginalAnchor { get; set; } = "BottomCenter";
    public string SuggestedAnchor { get; set; } = "BottomCenter";
    public bool EntryJump { get; set; }
    public bool ExitJump { get; set; }
    public bool PositionDrift { get; set; }
    public bool VisualArtifacts { get; set; }
    public string Notes { get; set; } = string.Empty;
    public string UpdatedUtc { get; set; } = string.Empty;
}

public sealed class AnimationAuditForm : Form
{
    private const string NoneOption = "(None)";
    private readonly CompanionController _controller;
    private readonly Dictionary<string, AuditEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (double Fps, double SpeedX, AnchorMode Anchor)> _baseline = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _reportJsonPath;
    private readonly string _reportMdPath;

    private readonly ComboBox _outfitFilter;
    private readonly ComboBox _statusFilter;
    private readonly TextBox _searchBox;
    private readonly ListBox _animList;
    private readonly Label _statsLabel;

    private readonly Label _headerLabel;
    private readonly Label _metaLabel;
    private readonly ComboBox _entryCombo;
    private readonly ComboBox _exitCombo;
    private readonly Button _playChainBtn;
    private readonly Button _playIsoBtn;
    private readonly Button _pauseBtn;

    private readonly NumericUpDown _fpsInput;
    private readonly NumericUpDown _speedInput;
    private readonly ComboBox _anchorCombo;
    private readonly Button _applyLiveBtn;
    private readonly Button _resetLiveBtn;

    private readonly RadioButton _rbKeep;
    private readonly RadioButton _rbAdjust;
    private readonly RadioButton _rbChange;
    private readonly RadioButton _rbRebuild;
    private readonly CheckBox _chkEntryJump;
    private readonly CheckBox _chkExitJump;
    private readonly CheckBox _chkDrift;
    private readonly CheckBox _chkArtifacts;
    private readonly TextBox _notesBox;
    private readonly Button _prevBtn;
    private readonly Button _saveNextBtn;
    private readonly Button _exportBtn;
    private readonly Label _saveStatusLabel;

    private List<AnimationDefinition> _filtered = new();
    private AnimationDefinition? _current;
    private bool _suppressSelection;

    public AnimationAuditForm(CompanionController controller, Icon? appIcon)
    {
        _controller = controller;
        foreach (var anim in _controller.Package.Manifest.Animations)
            _baseline[anim.Id] = (anim.Fps, anim.MoveSpeedX, anim.Anchor);

        var (jsonPath, mdPath) = ResolveReportPaths();
        _reportJsonPath = jsonPath;
        _reportMdPath = mdPath;
        LoadExistingReport();

        Text = "Grace — Animation Audit Studio (Dev)";
        Icon = appIcon;
        Size = new Size(920, 660);
        MinimumSize = new Size(840, 580);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(24, 26, 32);
        ForeColor = Color.FromArgb(235, 238, 245);
        Font = new Font("Segoe UI", 9.5f);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            SplitterDistance = 320,
            FixedPanel = FixedPanel.Panel1,
            BackColor = Color.FromArgb(36, 39, 48)
        };
        Controls.Add(split);

        // --- LEFT PANEL: Filters & Animation List ---
        var leftPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10), BackColor = Color.FromArgb(24, 26, 32) };
        split.Panel1.Controls.Add(leftPanel);

        var filterRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, WrapContents = false };
        _outfitFilter = new ComboBox { Width = 105, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Color.FromArgb(36, 39, 48), ForeColor = ForeColor };
        _outfitFilter.Items.AddRange(new object[] { "All Outfits", "nun", "black", "red" });
        _outfitFilter.SelectedItem = _controller.CurrentOutfit;
        if (_outfitFilter.SelectedIndex < 0) _outfitFilter.SelectedIndex = 0;

        _statusFilter = new ComboBox { Width = 115, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Color.FromArgb(36, 39, 48), ForeColor = ForeColor };
        _statusFilter.Items.AddRange(new object[] { "All", "Unaudited", "Needs Fix", "Keep" });
        _statusFilter.SelectedIndex = 0;

        filterRow.Controls.Add(_outfitFilter);
        filterRow.Controls.Add(_statusFilter);

        _searchBox = new TextBox
        {
            Dock = DockStyle.Top,
            PlaceholderText = "Search animation id...",
            BackColor = Color.FromArgb(36, 39, 48),
            ForeColor = ForeColor,
            BorderStyle = BorderStyle.FixedSingle
        };

        _statsLabel = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 24,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(165, 175, 195),
            Font = new Font("Segoe UI", 8.5f)
        };

        _animList = new ListBox
        {
            Dock = DockStyle.Fill,
            IntegralHeight = false,
            BackColor = Color.FromArgb(30, 33, 41),
            ForeColor = ForeColor,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Consolas", 9f)
        };

        leftPanel.Controls.Add(_animList);
        leftPanel.Controls.Add(_searchBox);
        leftPanel.Controls.Add(filterRow);
        leftPanel.Controls.Add(_statsLabel);

        // --- RIGHT PANEL: Framing, Live Tuning, Verdict & Notes ---
        var rightPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14), AutoScroll = true, BackColor = Color.FromArgb(24, 26, 32) };
        split.Panel2.Controls.Add(rightPanel);

        int y = 8;
        _headerLabel = new Label { Left = 14, Top = y, Width = 540, Height = 26, Font = new Font("Segoe UI", 12f, FontStyle.Bold), ForeColor = Color.White };
        rightPanel.Controls.Add(_headerLabel);
        y += 28;

        _metaLabel = new Label { Left = 14, Top = y, Width = 540, Height = 20, ForeColor = Color.FromArgb(165, 175, 195) };
        rightPanel.Controls.Add(_metaLabel);
        y += 28;

        // Group 1: Transition Framing
        var grpFrame = CreateGroup("1. Transition Framing (Before -> Target -> After)", 14, y, 540, 134);
        rightPanel.Controls.Add(grpFrame);

        grpFrame.Controls.Add(new Label { Left = 12, Top = 26, Width = 110, Text = "Entry (Before):" });
        _entryCombo = new ComboBox { Left = 128, Top = 23, Width = 395, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Color.FromArgb(36, 39, 48), ForeColor = ForeColor };
        grpFrame.Controls.Add(_entryCombo);

        grpFrame.Controls.Add(new Label { Left = 12, Top = 58, Width = 110, Text = "Exit (After):" });
        _exitCombo = new ComboBox { Left = 128, Top = 55, Width = 395, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Color.FromArgb(36, 39, 48), ForeColor = ForeColor };
        grpFrame.Controls.Add(_exitCombo);

        _playChainBtn = CreateButton("Play Framed Chain", 12, 92, 170, Color.FromArgb(52, 120, 210));
        _playIsoBtn = CreateButton("Play Isolated", 190, 92, 135, Color.FromArgb(72, 82, 102));
        _pauseBtn = CreateButton(_controller.IsPaused ? "Resume" : "Pause", 333, 92, 95, Color.FromArgb(88, 72, 52));
        grpFrame.Controls.AddRange(new Control[] { _playChainBtn, _playIsoBtn, _pauseBtn });
        y += 144;

        // Group 2: Live Tuning
        var grpTune = CreateGroup("2. Live Tuning (Tests immediately in memory)", 14, y, 540, 82);
        rightPanel.Controls.Add(grpTune);

        grpTune.Controls.Add(new Label { Left = 12, Top = 30, Width = 34, Text = "FPS:" });
        _fpsInput = new NumericUpDown { Left = 48, Top = 27, Width = 62, DecimalPlaces = 1, Minimum = 1, Maximum = 60, Increment = 1, BackColor = Color.FromArgb(36, 39, 48), ForeColor = ForeColor };

        grpTune.Controls.Add(new Label { Left = 120, Top = 30, Width = 54, Text = "SpeedX:" });
        _speedInput = new NumericUpDown { Left = 176, Top = 27, Width = 68, DecimalPlaces = 1, Minimum = 0, Maximum = 400, Increment = 2, BackColor = Color.FromArgb(36, 39, 48), ForeColor = ForeColor };

        grpTune.Controls.Add(new Label { Left = 252, Top = 30, Width = 52, Text = "Anchor:" });
        _anchorCombo = new ComboBox { Left = 306, Top = 27, Width = 104, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Color.FromArgb(36, 39, 48), ForeColor = ForeColor };
        _anchorCombo.Items.AddRange(new object[] { "BottomCenter", "LedgeTop", "Center" });

        _applyLiveBtn = CreateButton("Apply", 418, 25, 56, Color.FromArgb(46, 139, 87));
        _resetLiveBtn = CreateButton("Reset", 478, 25, 52, Color.FromArgb(95, 65, 65));
        grpTune.Controls.AddRange(new Control[] { _fpsInput, _speedInput, _anchorCombo, _applyLiveBtn, _resetLiveBtn });
        y += 92;

        // Group 3: Verdict & Notes
        var grpAudit = CreateGroup("3. Audit Verdict & Notes", 14, y, 540, 224);
        rightPanel.Controls.Add(grpAudit);

        _rbKeep = new RadioButton { Left = 12, Top = 26, Width = 120, Text = "Keep / Natural", Checked = true };
        _rbAdjust = new RadioButton { Left = 136, Top = 26, Width = 130, Text = "Adjust Params" };
        _rbChange = new RadioButton { Left = 270, Top = 26, Width = 135, Text = "Change Transition" };
        _rbRebuild = new RadioButton { Left = 408, Top = 26, Width = 124, Text = "Rebuild Video" };
        grpAudit.Controls.AddRange(new Control[] { _rbKeep, _rbAdjust, _rbChange, _rbRebuild });

        _chkEntryJump = new CheckBox { Left = 12, Top = 56, Width = 115, Text = "Entry jump" };
        _chkExitJump = new CheckBox { Left = 132, Top = 56, Width = 110, Text = "Exit jump" };
        _chkDrift = new CheckBox { Left = 248, Top = 56, Width = 135, Text = "Position/ground drift" };
        _chkArtifacts = new CheckBox { Left = 390, Top = 56, Width = 140, Text = "White halo/artifacts" };
        grpAudit.Controls.AddRange(new Control[] { _chkEntryJump, _chkExitJump, _chkDrift, _chkArtifacts });

        grpAudit.Controls.Add(new Label { Left = 12, Top = 86, Width = 180, Text = "Notes for AI / Next Pass:" });
        _notesBox = new TextBox
        {
            Left = 12, Top = 108, Width = 516, Height = 104,
            Multiline = true, ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(36, 39, 48), ForeColor = ForeColor, BorderStyle = BorderStyle.FixedSingle
        };
        grpAudit.Controls.Add(_notesBox);
        y += 234;

        // Footer buttons
        _prevBtn = CreateButton("<- Prev", 14, y, 90, Color.FromArgb(62, 68, 82));
        _saveNextBtn = CreateButton("Save & Next ->", 112, y, 145, Color.FromArgb(46, 139, 87));
        _exportBtn = CreateButton("Export Report", 265, y, 130, Color.FromArgb(52, 120, 210));
        _saveStatusLabel = new Label { Left = 404, Top = y + 6, Width = 155, Height = 20, ForeColor = Color.FromArgb(145, 210, 155), Font = new Font("Segoe UI", 8.5f) };
        rightPanel.Controls.AddRange(new Control[] { _prevBtn, _saveNextBtn, _exportBtn, _saveStatusLabel });

        // Wire events
        _outfitFilter.SelectedIndexChanged += (_, _) => RefreshList();
        _statusFilter.SelectedIndexChanged += (_, _) => RefreshList();
        _searchBox.TextChanged += (_, _) => RefreshList();
        _animList.SelectedIndexChanged += (_, _) => { if (!_suppressSelection) SelectCurrentFromList(); };

        _playChainBtn.Click += (_, _) => PlayFramedChain();
        _playIsoBtn.Click += (_, _) => { if (_current is not null) _controller.PlayAuditIsolated(_current.Id); };
        _pauseBtn.Click += (_, _) => { _controller.IsPaused = !_controller.IsPaused; _pauseBtn.Text = _controller.IsPaused ? "Resume" : "Pause"; };

        _applyLiveBtn.Click += (_, _) => ApplyLiveTweaks();
        _resetLiveBtn.Click += (_, _) => ResetLiveTweaks();

        _prevBtn.Click += (_, _) => StepSelection(-1);
        _saveNextBtn.Click += (_, _) => { SaveCurrentEntry(); StepSelection(1); };
        _exportBtn.Click += (_, _) => { SaveCurrentEntry(); WriteReports(); _saveStatusLabel.Text = "Exported!"; };

        RefreshList();
    }

    private GroupBox CreateGroup(string title, int x, int y, int w, int h) => new()
    {
        Left = x, Top = y, Width = w, Height = h, Text = title,
        ForeColor = Color.FromArgb(190, 200, 220),
        BackColor = Color.FromArgb(24, 26, 32)
    };

    private static Button CreateButton(string text, int x, int y, int w, Color bg) => new()
    {
        Left = x, Top = y, Width = w, Height = 30, Text = text,
        FlatStyle = FlatStyle.Flat, BackColor = bg, ForeColor = Color.White,
        Cursor = Cursors.Hand
    };

    private void RefreshList()
    {
        string outfit = _outfitFilter.SelectedItem?.ToString() ?? "All Outfits";
        string status = _statusFilter.SelectedItem?.ToString() ?? "All";
        string query = _searchBox.Text.Trim();

        _filtered = _controller.Package.Manifest.Animations
            .Where(a => outfit == "All Outfits" || string.Equals(a.Outfit, outfit, StringComparison.OrdinalIgnoreCase))
            .Where(a => string.IsNullOrEmpty(query) || a.Id.Contains(query, StringComparison.OrdinalIgnoreCase) || a.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Where(a =>
            {
                bool has = _entries.TryGetValue(a.Id, out var e);
                return status switch
                {
                    "Unaudited" => !has,
                    "Needs Fix" => has && e!.Verdict != "keep",
                    "Keep" => has && e!.Verdict == "keep",
                    _ => true
                };
            })
            .OrderBy(a => a.Outfit)
            .ThenBy(a => a.Id)
            .ToList();

        _suppressSelection = true;
        _animList.Items.Clear();
        foreach (var a in _filtered)
        {
            string tag = _entries.TryGetValue(a.Id, out var e) ? e.Verdict switch
            {
                "keep" => "[OK]  ",
                "adjust" => "[ADJ] ",
                "change" => "[CHG] ",
                "rebuild" => "[RBLD]",
                _ => "[ ]   "
            } : "[ ]   ";
            _animList.Items.Add($"{tag} {a.Id}");
        }
        _suppressSelection = false;

        int total = _controller.Package.Manifest.Animations.Count;
        int keep = _entries.Values.Count(e => e.Verdict == "keep");
        int fix = _entries.Values.Count(e => e.Verdict != "keep");
        _statsLabel.Text = $"Audited: {_entries.Count}/{total}  |  Keep: {keep}  |  Needs Fix: {fix}";

        if (_filtered.Count > 0)
        {
            int idx = _current is not null ? _filtered.FindIndex(a => a.Id == _current.Id) : 0;
            _animList.SelectedIndex = idx >= 0 ? idx : 0;
        }
    }

    private void SelectCurrentFromList()
    {
        int idx = _animList.SelectedIndex;
        if (idx < 0 || idx >= _filtered.Count) return;

        _current = _filtered[idx];
        _headerLabel.Text = $"{_current.Id}  ({_current.DisplayName})";
        _metaLabel.Text = $"Outfit: {_current.Outfit}  |  Category: {_current.Category}  |  Frames: {_current.FrameCount}  |  Loop: {_current.IsLooping}";

        var outfitAnims = _controller.Package.Manifest.Animations
            .Where(a => string.Equals(a.Outfit, _current.Outfit, StringComparison.OrdinalIgnoreCase))
            .Select(a => a.Id)
            .OrderBy(id => id)
            .ToArray();

        _entryCombo.Items.Clear();
        _entryCombo.Items.Add(NoneOption);
        _entryCombo.Items.AddRange(outfitAnims);

        _exitCombo.Items.Clear();
        _exitCombo.Items.Add(NoneOption);
        _exitCombo.Items.AddRange(outfitAnims);

        var (defEntry, defExit) = SuggestFraming(_current);
        _entryCombo.SelectedItem = defEntry ?? NoneOption;
        _exitCombo.SelectedItem = defExit ?? NoneOption;

        _fpsInput.Value = (decimal)Math.Clamp(_current.Fps, (double)_fpsInput.Minimum, (double)_fpsInput.Maximum);
        _speedInput.Value = (decimal)Math.Clamp(_current.MoveSpeedX, (double)_speedInput.Minimum, (double)_speedInput.Maximum);
        _anchorCombo.SelectedItem = _current.Anchor.ToString();

        if (_entries.TryGetValue(_current.Id, out var existing))
        {
            _rbKeep.Checked = existing.Verdict == "keep";
            _rbAdjust.Checked = existing.Verdict == "adjust";
            _rbChange.Checked = existing.Verdict == "change";
            _rbRebuild.Checked = existing.Verdict == "rebuild";
            _chkEntryJump.Checked = existing.EntryJump;
            _chkExitJump.Checked = existing.ExitJump;
            _chkDrift.Checked = existing.PositionDrift;
            _chkArtifacts.Checked = existing.VisualArtifacts;
            _notesBox.Text = existing.Notes;
        }
        else
        {
            _rbKeep.Checked = true;
            _chkEntryJump.Checked = false;
            _chkExitJump.Checked = false;
            _chkDrift.Checked = false;
            _chkArtifacts.Checked = false;
            _notesBox.Text = string.Empty;
        }
        _saveStatusLabel.Text = string.Empty;
    }

    private (string? Entry, string? Exit) SuggestFraming(AnimationDefinition anim)
    {
        string p = anim.Outfit.ToLowerInvariant();
        string? Has(params string[] suffixes) => suffixes
            .Select(s => $"{p}_{s}")
            .FirstOrDefault(id => _controller.Package.Manifest.AnimationMap.ContainsKey(id) && id != anim.Id);

        string id = anim.Id.ToLowerInvariant();
        if (id.Contains("move_walk")) return (Has("trans_stand_to_walk_v2", "trans_stand_to_walk"), Has("trans_walk_to_stand"));
        if (id.Contains("move_run")) return (Has("trans_walk_to_run"), Has("trans_run_to_walk"));
        if (id.Contains("phone_scroll") || id.Contains("phone_selfie")) return (Has("trans_stand_to_phone"), Has("trans_phone_to_stand"));
        if (id.Contains("sit_ledge")) return (Has("pose_squat_to_ledge"), Has("trans_ledge_to_stand"));
        if (id.Contains("sit_floor_idle") || id.Contains("sit_floor_hair") || id.Contains("yoga_sit_")) return (Has("sit_floor_down"), Has("sit_floor_standup", "sit_floor_standup_v2"));
        if (id.Contains("stand_to_lift_skirt")) return (null, Has("trans_lift_skirt_to_stand"));
        if (id.Contains("stand_to_look_back")) return (null, Has("trans_look_back_to_stand"));
        if (id.Contains("stand_to_bend_tease")) return (null, Has("trans_bend_tease_to_stand"));
        if (id.Contains("stand_to_adjust_stocking")) return (null, Has("trans_adjust_stocking_to_stand"));
        if (id.Contains("stand_to_lollipop")) return (null, Has("trans_lollipop_to_stand"));
        if (id.Contains("stand_to_read_book")) return (null, Has("trans_read_book_to_stand"));
        if (id.Contains("stand_to_hip")) return (null, Has("trans_hip_to_stand"));
        if (id.Contains("stand_to_squat")) return (null, Has("trans_squat_to_stand"));
        if (id.Contains("squat_hip_sway") || id.Contains("yoga_squat_")) return (Has("trans_stand_to_squat"), Has("trans_squat_to_stand"));
        if (id.Contains("state_sleep")) return (Has("state_lie_down"), Has("state_wake_up"));

        return (Has("idle_breathe_blink"), Has("idle_breathe_blink"));
    }

    private List<string> GetCurrentChain()
    {
        var chain = new List<string>();
        if (_current is null) return chain;
        var entry = _entryCombo.SelectedItem?.ToString();
        var exit = _exitCombo.SelectedItem?.ToString();
        if (!string.IsNullOrEmpty(entry) && entry != NoneOption) chain.Add(entry);
        chain.Add(_current.Id);
        if (!string.IsNullOrEmpty(exit) && exit != NoneOption) chain.Add(exit);
        return chain;
    }

    private void PlayFramedChain()
    {
        var chain = GetCurrentChain();
        if (chain.Count > 0)
            _controller.PlayAuditSequence(chain);
    }

    private void ApplyLiveTweaks()
    {
        if (_current is null) return;
        _current.Fps = (double)_fpsInput.Value;
        _current.MoveSpeedX = (double)_speedInput.Value;
        if (Enum.TryParse<AnchorMode>(_anchorCombo.SelectedItem?.ToString(), out var anchor))
            _current.Anchor = anchor;
        _saveStatusLabel.Text = "Applied live!";
    }

    private void ResetLiveTweaks()
    {
        if (_current is null || !_baseline.TryGetValue(_current.Id, out var orig)) return;
        _current.Fps = orig.Fps;
        _current.MoveSpeedX = orig.SpeedX;
        _current.Anchor = orig.Anchor;
        _fpsInput.Value = (decimal)orig.Fps;
        _speedInput.Value = (decimal)orig.SpeedX;
        _anchorCombo.SelectedItem = orig.Anchor.ToString();
        _saveStatusLabel.Text = "Reset to manifest";
    }

    private void SaveCurrentEntry()
    {
        if (_current is null) return;
        ApplyLiveTweaks();
        var orig = _baseline[_current.Id];
        string verdict = _rbAdjust.Checked ? "adjust" : _rbChange.Checked ? "change" : _rbRebuild.Checked ? "rebuild" : "keep";

        _entries[_current.Id] = new AuditEntry
        {
            AnimationId = _current.Id,
            Outfit = _current.Outfit,
            Verdict = verdict,
            FramedChain = GetCurrentChain(),
            OriginalFps = orig.Fps,
            SuggestedFps = _current.Fps,
            OriginalSpeedX = orig.SpeedX,
            SuggestedSpeedX = _current.MoveSpeedX,
            OriginalAnchor = orig.Anchor.ToString(),
            SuggestedAnchor = _current.Anchor.ToString(),
            EntryJump = _chkEntryJump.Checked,
            ExitJump = _chkExitJump.Checked,
            PositionDrift = _chkDrift.Checked,
            VisualArtifacts = _chkArtifacts.Checked,
            Notes = _notesBox.Text.Trim(),
            UpdatedUtc = DateTime.UtcNow.ToString("O")
        };
        WriteReports();
        _saveStatusLabel.Text = "Saved!";
        RefreshList();
    }

    private void StepSelection(int delta)
    {
        if (_filtered.Count == 0) return;
        int next = Math.Clamp(_animList.SelectedIndex + delta, 0, _filtered.Count - 1);
        _animList.SelectedIndex = next;
    }

    private void LoadExistingReport()
    {
        try
        {
            if (!File.Exists(_reportJsonPath)) return;
            var list = JsonSerializer.Deserialize<List<AuditEntry>>(File.ReadAllText(_reportJsonPath));
            if (list is null) return;
            foreach (var e in list)
                _entries[e.AnimationId] = e;
        }
        catch
        {
            // Ignore malformed prior audit file
        }
    }

    private void WriteReports()
    {
        var ordered = _entries.Values.OrderBy(e => e.Outfit).ThenBy(e => e.AnimationId).ToList();
        File.WriteAllText(_reportJsonPath, JsonSerializer.Serialize(ordered, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);

        var sb = new StringBuilder();
        sb.AppendLine("# Grace Animation Audit Report");
        sb.AppendLine($"Updated: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC  |  Total Audited: {ordered.Count}");
        sb.AppendLine();
        sb.AppendLine("| Animation | Outfit | Verdict | FPS | SpeedX | Anchor | Issues | Notes |");
        sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- |");
        foreach (var e in ordered)
        {
            var issues = new List<string>();
            if (e.EntryJump) issues.Add("entry-jump");
            if (e.ExitJump) issues.Add("exit-jump");
            if (e.PositionDrift) issues.Add("drift");
            if (e.VisualArtifacts) issues.Add("artifacts");
            string fpsTxt = Math.Abs(e.SuggestedFps - e.OriginalFps) > 0.01 ? $"{e.OriginalFps}->{e.SuggestedFps}" : $"{e.SuggestedFps}";
            string spdTxt = Math.Abs(e.SuggestedSpeedX - e.OriginalSpeedX) > 0.01 ? $"{e.OriginalSpeedX}->{e.SuggestedSpeedX}" : $"{e.SuggestedSpeedX}";
            string ancTxt = e.SuggestedAnchor != e.OriginalAnchor ? $"{e.OriginalAnchor}->{e.SuggestedAnchor}" : e.SuggestedAnchor;
            sb.AppendLine($"| `{e.AnimationId}` | {e.Outfit} | **{e.Verdict}** | {fpsTxt} | {spdTxt} | {ancTxt} | {string.Join(", ", issues)} | {e.Notes.Replace("|", "/").Replace("\r", " ").Replace("\n", " ")} |");
        }
        File.WriteAllText(_reportMdPath, sb.ToString(), Encoding.UTF8);
    }

    private static (string JsonPath, string MdPath) ResolveReportPaths()
    {
        const string repoRoot = @"d:\Develompent_Working_Folder\05.C#\Grace\Repo\Grace-Virtual-Companion";
        string dir = Directory.Exists(repoRoot) ? repoRoot : AppContext.BaseDirectory;
        return (Path.Combine(dir, "animation_audit_report.json"), Path.Combine(dir, "animation_audit_report.md"));
    }
}
