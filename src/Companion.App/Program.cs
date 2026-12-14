using System.Windows.Forms;
using Companion.Core.Engine;

namespace Companion.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var singleInstance = new Mutex(true, "GraceVirtualCompanion_SingleInstance", out bool createdNew);
        if (!createdNew)
            return;

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        string? companionsRoot = FindCompanionsRoot(AppContext.BaseDirectory);
        if (companionsRoot is null)
        {
            MessageBox.Show(
                "Could not locate the 'Companions' directory.",
                "Grace Virtual Companion",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        var companions = CompanionLoader.DiscoverCompanions(companionsRoot);
        if (companions.Count == 0)
        {
            MessageBox.Show(
                $"No companion packs found in:\n{companionsRoot}",
                "Grace Virtual Companion",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        Application.Run(new TrayApplicationContext(companions));
    }

    private static string? FindCompanionsRoot(string startDir)
    {
        var dir = new DirectoryInfo(startDir);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Companions");
            if (Directory.Exists(candidate))
                return candidate;
            dir = dir.Parent;
        }
        return null;
    }
}
