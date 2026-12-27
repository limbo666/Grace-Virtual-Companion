using System.Drawing;
using System.Windows.Forms;
using Companion.Core.Engine;
using SkiaSharp;

namespace Companion.App;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly List<CompanionPackage> _companions;
    private readonly NotifyIcon _trayIcon;
    private readonly ContextMenuStrip _menu;
    private readonly AppSettings _settings;
    private readonly Icon? _appIcon;
    private CompanionController _controller;
    private AboutForm? _aboutForm;
    private AnimationAuditForm? _auditForm;

    public TrayApplicationContext(List<CompanionPackage> companions)
    {
        _companions = companions;
        _settings = AppSettings.Load();
        var initial = companions[0];
        int startHeight = initial.Manifest.ScalePresets.ContainsValue(_settings.HeightPreset)
            ? _settings.HeightPreset
            : initial.Manifest.DefaultHeightPx;
        _controller = new CompanionController(initial, startHeight, _settings.Outfit);
        _controller.AutoRoamEnabled = _settings.AutoRoamEnabled;
        _controller.CrossMonitorRoamEnabled = _settings.CrossMonitorRoamEnabled;
        _controller.WindowLandingEnabled = _settings.WindowLandingEnabled;
        _controller.AlwaysOnTop = _settings.AlwaysOnTop;

        _appIcon = LoadAppIcon();
        _menu = new ContextMenuStrip();
        _trayIcon = new NotifyIcon
        {
            Text = $"{initial.Manifest.DisplayName} Virtual Companion",
            Icon = _appIcon ?? BuildTrayIcon(initial),
            ContextMenuStrip = _menu,
            Visible = true
        };

        _trayIcon.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                _controller.TriggerAction($"{_controller.CurrentOutfit}_react_wave_greet");
        };
        _trayIcon.MouseDown += (_, e) =>
        {
            if (e.Button == MouseButtons.Right)
                RebuildMenu(Control.ModifierKeys.HasFlag(Keys.Control));
        };

        WireControllerEvents();
        RebuildMenu();
    }

    private void WireControllerEvents()
    {
        _controller.ContextMenuRequested += pt =>
        {
            RebuildMenu(Control.ModifierKeys.HasFlag(Keys.Control));
            _menu.Show(pt);
        };
        _controller.OutfitChanged += outfit =>
        {
            _settings.Outfit = outfit;
            _settings.Save();
            RebuildMenu();
        };
    }

    private void SwitchCompanion(CompanionPackage pkg)
    {
        if (pkg.Manifest.Id == _controller.Package.Manifest.Id)
            return;

        _auditForm?.Close();
        int currentHeight = _controller.CurrentHeightPreset;
        string currentOutfit = _controller.CurrentOutfit;
        _controller.Dispose();
        _controller = new CompanionController(pkg, currentHeight, currentOutfit);
        _controller.AutoRoamEnabled = _settings.AutoRoamEnabled;
        _controller.CrossMonitorRoamEnabled = _settings.CrossMonitorRoamEnabled;
        _controller.WindowLandingEnabled = _settings.WindowLandingEnabled;
        _controller.AlwaysOnTop = _settings.AlwaysOnTop;
        _trayIcon.Text = $"{pkg.Manifest.DisplayName} Virtual Companion";
        _trayIcon.Icon = _appIcon ?? BuildTrayIcon(pkg);
        WireControllerEvents();
        RebuildMenu();
    }

    private void RebuildMenu(bool includeDevAudit = false)
    {
        _menu.Items.Clear();

        // Companion switcher (extensible for future companions)
        var compMenu = new ToolStripMenuItem("Companion");
        foreach (var pkg in _companions)
        {
            var item = new ToolStripMenuItem(pkg.Manifest.DisplayName)
            {
                Checked = pkg.Manifest.Id == _controller.Package.Manifest.Id
            };
            item.Click += (_, _) => SwitchCompanion(pkg);
            compMenu.DropDownItems.Add(item);
        }
        _menu.Items.Add(compMenu);

        // Size presets (200 / 280 [Default] / 380)
        var sizeMenu = new ToolStripMenuItem("Size");
        foreach (var kv in _controller.Package.Manifest.ScalePresets.OrderBy(x => x.Value))
        {
            var item = new ToolStripMenuItem($"{kv.Key} ({kv.Value}px)")
            {
                Checked = _controller.CurrentHeightPreset == kv.Value
            };
            int targetH = kv.Value;
            item.Click += (_, _) =>
            {
                _controller.SetHeightPreset(targetH);
                _settings.HeightPreset = targetH;
                _settings.Save();
                RebuildMenu();
            };
            sizeMenu.DropDownItems.Add(item);
        }
        _menu.Items.Add(sizeMenu);

        // Outfit switcher (automatically shows all outfits present in the active companion pack)
        var outfitMenu = new ToolStripMenuItem("Outfit");
        var availableOutfits = _controller.Package.Manifest.Animations
            .Select(a => a.Outfit?.ToLowerInvariant())
            .Where(o => !string.IsNullOrWhiteSpace(o) && o != "shared" && o != "white")
            .Distinct()
            .OrderBy(o => o switch { "black" => 0, "red" => 1, "nun" => 2, _ => 3 })
            .ThenBy(o => o)
            .ToList();
        foreach (var outfit in availableOutfits)
        {
            if (outfit is null) continue;
            var label = char.ToUpperInvariant(outfit[0]) + outfit[1..];
            var item = new ToolStripMenuItem(label)
            {
                Checked = string.Equals(_controller.CurrentOutfit, outfit, StringComparison.OrdinalIgnoreCase)
            };
            string targetOutfit = outfit;
            item.Click += (_, _) =>
            {
                _controller.SetOutfit(targetOutfit);
                _settings.Outfit = targetOutfit;
                _settings.Save();
                RebuildMenu();
            };
            outfitMenu.DropDownItems.Add(item);
        }
        _menu.Items.Add(outfitMenu);

        // Quick Actions (strictly scoped to the currently selected outfit)
        var actionsMenu = new ToolStripMenuItem("Actions");
        var quickActions = new (string Label, string Suffix)[]
        {
            ("Wave / Greet", "react_wave_greet"),
            ("Blow Kiss", "emote_blow_kiss"),
            ("Knock Glass (Attention)", "emote_knock_glass"),
            ("Happy Hops", "emote_happy_hops"),
            ("Hop Left / Right", "emote_hop_left_right"),
            ("Happy Claps", "react_happy_claps"),
            ("Clap Happy", "react_clap_happy"),
            ("Dance", "emote_dance"),
            ("Turn Tease 360", "emote_turn_tease_360"),
            ("Playful Twerk & Wink", "emote_playful_twerk_wink"),
            ("Hair Flip & Wink", "idle_hair_flip"),
            ("Look Back Tease", "emote_look_back_tease"),
            ("Adjust Garter", "emote_adjust_garter"),
            ("Lift Leg Adjust Garters", "emote_lift_leg_adjust_garters"),
            ("Lift Leg Adjust Garter", "emote_lift_leg_adjust_garter"),
            ("Adjust Bra Fit", "emote_adjust_bra_fit"),
            ("Adjust Waistband", "emote_adjust_waistband"),
            ("Touch Knees Stretch", "emote_touch_knees_stretch"),
            ("Playful Sway Tease", "emote_playful_sway_tease"),
            ("Hip Turn 360", "emote_hip_turn_tease_360"),
            ("Playful Hip Tap", "emote_playful_hip_tap"),
            ("Squat Hip Sway", "emote_squat_hip_sway"),
            ("Stretch Arms", "idle_stretch_arms"),
            ("Angry Stomp", "react_angry_scold"),
            ("Shy Cover Mouth", "idle_shy_cover_mouth"),
            ("Bend Tease", "emote_bend_tease_loop"),
            ("Bend Tease", "trans_stand_to_bend_tease"),
            ("Bend Wink", "trans_stand_to_bend_wink"),
            ("Lift Skirt Tease", "trans_stand_to_lift_skirt"),
            ("Look Back Tease", "trans_stand_to_look_back"),
            ("Adjust Stocking", "trans_stand_to_adjust_stocking"),
            ("Lollipop Tease", "trans_stand_to_lollipop"),
            ("Read Book", "trans_stand_to_read_book"),
            ("Happy Arms Up", "trans_stand_to_happy_arms"),
            ("Play Rosary", "idle_crossed_play_rosary"),
            ("Fix Veil & Hair", "idle_fix_veil_hair"),
            ("Smooth Dress Ties", "idle_smooth_dress_ties"),
            ("Hip Adjust Veil", "idle_hip_adjust_veil"),
            ("Side Lean", "trans_stand_to_lean_wall"),
            ("Hang Ledge", "idle_hang_ledge"),
            ("Phone Scroll", "idle_phone_scroll"),
            ("Phone Selfie", "emote_phone_selfie"),
            ("Sit on Floor", "sit_floor_down"),
            ("Sit Floor Lean", "idle_sit_floor_lean"),
            ("Pray Kneel", "idle_pray_kneel"),
            ("Kneel Pose", "trans_sit_to_kneel"),
            ("All Fours", "trans_kneel_to_all_fours"),
            ("Yoga: Cat-Cow", "yoga_cat_cow"),
            ("Yoga: All-Fours Leg Lift", "yoga_all_fours_leg_lift"),
            ("Yoga: Squat Side Reach", "yoga_squat_side_reach"),
            ("Yoga: Squat Pulse", "yoga_squat_pulse_breath"),
            ("Yoga: Sit Side Stretch", "yoga_sit_side_stretch"),
            ("Yoga: Sit Shoulder Twist", "yoga_sit_shoulder_twist"),
            ("Recline Side", "trans_sit_to_recline_side"),
            ("Sit on Ledge", "sit_ledge_dangle"),
            ("Ledge Hair Flip", "sit_ledge_hair_flip"),
            ("Ledge Cross Legs", "sit_ledge_cross_legs"),
            ("Sleep", "state_sleep"),
        };
        string outfitPrefix = _controller.CurrentOutfit.ToLowerInvariant();
        foreach (var (label, suffix) in quickActions)
        {
            string id = $"{outfitPrefix}_{suffix}";
            if (!_controller.Package.Manifest.AnimationMap.ContainsKey(id))
                continue;
            var item = new ToolStripMenuItem(label);
            string resolvedId = id;
            item.Click += (_, _) => _controller.TriggerAction(resolvedId);
            actionsMenu.DropDownItems.Add(item);
        }
        _menu.Items.Add(actionsMenu);

        _menu.Items.Add(new ToolStripSeparator());

        // Behavior toggles
        var roamItem = new ToolStripMenuItem("Auto-Roam") { Checked = _controller.AutoRoamEnabled };
        roamItem.Click += (_, _) =>
        {
            _controller.AutoRoamEnabled = !_controller.AutoRoamEnabled;
            _settings.AutoRoamEnabled = _controller.AutoRoamEnabled;
            _settings.Save();
            RebuildMenu();
        };
        _menu.Items.Add(roamItem);

        var crossMonItem = new ToolStripMenuItem("Walk Across Monitors") { Checked = _controller.CrossMonitorRoamEnabled };
        crossMonItem.Click += (_, _) =>
        {
            _controller.CrossMonitorRoamEnabled = !_controller.CrossMonitorRoamEnabled;
            _settings.CrossMonitorRoamEnabled = _controller.CrossMonitorRoamEnabled;
            _settings.Save();
            RebuildMenu();
        };
        _menu.Items.Add(crossMonItem);

        var winLandItem = new ToolStripMenuItem("Land on Windows") { Checked = _controller.WindowLandingEnabled };
        winLandItem.Click += (_, _) =>
        {
            _controller.WindowLandingEnabled = !_controller.WindowLandingEnabled;
            _settings.WindowLandingEnabled = _controller.WindowLandingEnabled;
            _settings.Save();
            RebuildMenu();
        };
        _menu.Items.Add(winLandItem);

        var topItem = new ToolStripMenuItem("Always on Top") { Checked = _controller.AlwaysOnTop };
        topItem.Click += (_, _) =>
        {
            _controller.AlwaysOnTop = !_controller.AlwaysOnTop;
            _settings.AlwaysOnTop = _controller.AlwaysOnTop;
            _settings.Save();
            RebuildMenu();
        };
        _menu.Items.Add(topItem);

        var pauseItem = new ToolStripMenuItem(_controller.IsPaused ? "Resume" : "Pause");
        pauseItem.Click += (_, _) => { _controller.IsPaused = !_controller.IsPaused; RebuildMenu(); };
        _menu.Items.Add(pauseItem);

        var aboutItem = new ToolStripMenuItem("About...");
        aboutItem.Click += (_, _) => ShowAbout();
        _menu.Items.Add(aboutItem);

        if (includeDevAudit)
        {
            var auditItem = new ToolStripMenuItem("Animation Audit Studio (Dev)...");
            auditItem.Click += (_, _) => ShowAuditStudio();
            _menu.Items.Add(auditItem);
        }

        _menu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => ExitThread();
        _menu.Items.Add(exitItem);
    }

    private void ShowAuditStudio()
    {
        if (_auditForm is { IsDisposed: false })
        {
            _auditForm.BringToFront();
            _auditForm.Activate();
            return;
        }
        _auditForm = new AnimationAuditForm(_controller, _appIcon);
        _auditForm.Show();
    }

    private void ShowAbout()
    {
        if (_aboutForm is { IsDisposed: false })
        {
            _aboutForm.BringToFront();
            _aboutForm.Activate();
            return;
        }
        _aboutForm = new AboutForm(_appIcon);
        _aboutForm.Show();
    }

    private static Icon? LoadAppIcon()
    {
        try
        {
            var path = AboutForm.FindAssetPath("app.ico");
            if (path is not null)
                return new Icon(path);
        }
        catch
        {
            // Fall back to generated Skia icon if file load fails
        }
        return null;
    }

    private static Icon BuildTrayIcon(CompanionPackage pkg)
    {
        try
        {
            var samplePath = pkg.GetSpritePath(200, "black_idle_breathe_blink.png");
            if (File.Exists(samplePath))
            {
                using var strip = SKBitmap.Decode(samplePath);
                if (strip is not null)
                {
                    int frameW = strip.Width / 16;
                    using var iconBmp = new SKBitmap(32, 32, SKColorType.Bgra8888, SKAlphaType.Premul);
                    using (var canvas = new SKCanvas(iconBmp))
                    {
                        canvas.Clear(SKColors.Transparent);
                        // Crop upper body/portrait for a recognizable tray icon
                        var src = new SKRect(0, 0, frameW, Math.Min(strip.Height, frameW));
                        var dst = new SKRect(0, 0, 32, 32);
                        using var paint = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High };
                        canvas.DrawBitmap(strip, src, dst, paint);
                    }
                    using var gdiBmp = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                    var bmpData = gdiBmp.LockBits(new Rectangle(0, 0, 32, 32), System.Drawing.Imaging.ImageLockMode.WriteOnly, gdiBmp.PixelFormat);
                    unsafe
                    {
                        Buffer.MemoryCopy((void*)iconBmp.GetPixels(), (void*)bmpData.Scan0, 32 * 32 * 4, 32 * 32 * 4);
                    }
                    gdiBmp.UnlockBits(bmpData);
                    return Icon.FromHandle(gdiBmp.GetHicon());
                }
            }
        }
        catch
        {
            // Fallback to default system icon
        }
        return SystemIcons.Application;
    }

    protected override void ExitThreadCore()
    {
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _menu.Dispose();
        _controller.Dispose();
        base.ExitThreadCore();
    }
}
