using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace Companion.App;

public sealed class AboutForm : Form
{
    public AboutForm(Icon? appIcon)
    {
        Text = "About Grace Virtual Companion";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(24, 26, 34);
        ForeColor = Color.FromArgb(238, 240, 246);
        ClientSize = new Size(460, 645);
        Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        if (appIcon is not null)
            Icon = appIcon;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 10,
            Padding = new Padding(24, 18, 24, 18),
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 265)); // Full-body logo image
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Version (own centered row)
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Title
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // License
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 10));  // Spacer
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Creator
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Hand Water Pump link
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // Vibe coded note
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f)); // Disclaimer
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));  // Close button

        // Centered full-body Grace image
        var pic = new PictureBox
        {
            Dock = DockStyle.Fill,
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 6)
        };
        string? imgPath = FindAssetPath("about_grace.png");
        if (imgPath is not null)
        {
            using var fs = File.OpenRead(imgPath);
            pic.Image = Image.FromStream(fs);
        }
        layout.Controls.Add(pic, 0, 0);

        var versionStr = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString(4)
            ?? "1.0.0.1";

        var versionLabel = new Label
        {
            Text = $"Version {versionStr}",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            ForeColor = Color.FromArgb(185, 192, 212),
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 4)
        };
        layout.Controls.Add(versionLabel, 0, 1);

        var title = new Label
        {
            Text = "Grace Virtual Companion",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Padding = new Padding(0, 2, 0, 2)
        };
        layout.Controls.Add(title, 0, 2);

        var license = new Label
        {
            Text = "Free to Use  ·  Open Source  ·  MIT License",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 9f, FontStyle.Regular),
            ForeColor = Color.FromArgb(220, 95, 115),
            AutoSize = true,
            Padding = new Padding(0, 0, 0, 4)
        };
        layout.Controls.Add(license, 0, 3);

        layout.Controls.Add(new Panel { Height = 1, Dock = DockStyle.Fill, BackColor = Color.FromArgb(50, 54, 68), Margin = new Padding(40, 4, 40, 4) }, 0, 4);

        var creator = new Label
        {
            Text = "Creator: Nikos Georgousis",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(230, 232, 240),
            AutoSize = true,
            Padding = new Padding(0, 4, 0, 2)
        };
        layout.Controls.Add(creator, 0, 5);

        var link = new LinkLabel
        {
            Text = "for Hand Water Pump  (www.georgousis.info)",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
            LinkColor = Color.FromArgb(120, 185, 255),
            ActiveLinkColor = Color.FromArgb(170, 215, 255),
            VisitedLinkColor = Color.FromArgb(120, 185, 255),
            AutoSize = true,
            Padding = new Padding(0, 2, 0, 2)
        };
        link.LinkArea = new LinkArea(4, link.Text.Length - 4);
        link.LinkClicked += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://www.georgousis.info") { UseShellExecute = true });
            }
            catch
            {
                // Ignore if default browser cannot be launched
            }
        };
        layout.Controls.Add(link, 0, 6);

        var vibe = new Label
        {
            Text = "A vibe-designed and coded project",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 9f, FontStyle.Italic),
            ForeColor = Color.FromArgb(170, 175, 192),
            AutoSize = true,
            Padding = new Padding(0, 2, 0, 6)
        };
        layout.Controls.Add(vibe, 0, 7);

        var disclaimer = new Label
        {
            Text = "Inspired by the classic Desktop Pet and reimagined as a stylized adult-themed desktop companion. Grace is a purely fictional character and bears no relation to any real person, living or otherwise.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            Font = new Font("Segoe UI", 8.75f, FontStyle.Regular),
            ForeColor = Color.FromArgb(180, 184, 198),
            Padding = new Padding(8, 4, 8, 8)
        };
        layout.Controls.Add(disclaimer, 0, 8);

        var closeBtn = new Button
        {
            Text = "Close",
            Width = 110,
            Height = 32,
            Anchor = AnchorStyles.None,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(44, 48, 62),
            ForeColor = Color.White,
            Cursor = Cursors.Hand
        };
        closeBtn.FlatAppearance.BorderColor = Color.FromArgb(80, 86, 108);
        closeBtn.Click += (_, _) => Close();
        layout.Controls.Add(closeBtn, 0, 9);

        AcceptButton = closeBtn;
        CancelButton = closeBtn;
        Controls.Add(layout);
    }

    public static string? FindAssetPath(string fileName)
    {
        var local = Path.Combine(AppContext.BaseDirectory, "Assets", fileName);
        if (File.Exists(local))
            return local;

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Assets", fileName);
            if (File.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        return null;
    }
}
