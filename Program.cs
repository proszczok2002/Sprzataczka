namespace Sprzataczka;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // The native app host requests elevation. Keep the same requirement if started through dotnet.
        if (!SystemTools.IsAdmin)
            return 740; // ERROR_ELEVATION_REQUIRED
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var (ready, failed) = UpdateInstaller.StartupArguments(args);
        using (ready)
        using (var form = new MainForm(CleanupEngine.ForCurrentUser(), AppContext.BaseDirectory,
            UpdateService.ForCurrentExecutable(), failed))
        {
            if (ready is not null)
                form.Shown += (_, _) => ready.Set();
            Application.Run(form);
        }
        return 0;
    }
}
