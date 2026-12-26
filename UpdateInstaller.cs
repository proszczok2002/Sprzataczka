using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Sprzataczka;

internal static class UpdateInstaller
{
    internal const string ReadyArgument = "--sprzataczka-update-ready";
    internal const string FailedArgument = "--sprzataczka-update-failed";

    internal static (EventWaitHandle? Ready, bool Failed) StartupArguments(string[] args)
    {
        if (args is [ReadyArgument, string token] && Guid.TryParseExact(token, "N", out _) &&
            EventWaitHandle.TryOpenExisting($@"Local\Sprzataczka.Update.Ready.{token}", out var ready))
            return (ready, false);
        return (null, args is [FailedArgument]);
    }

    internal static void Start(string executable, string staged, ReleaseUpdate update, string failureMessage)
    {
        using var current = Process.GetCurrentProcess();
        using var worker = Process.Start(CreateStartInfo(executable, staged, update,
            current.Id, current.StartTime.ToUniversalTime().Ticks, failureMessage)) ??
            throw new InvalidOperationException("Could not start the update installer.");
    }

    internal static ProcessStartInfo CreateStartInfo(string executable, string staged, ReleaseUpdate update,
        int parentId, long parentStart, string failureMessage)
    {
        using var stream = typeof(UpdateInstaller).Assembly.GetManifestResourceStream("Sprzataczka.ApplyUpdate.ps1")!;
        using var reader = new StreamReader(stream);
        string script = Convert.ToBase64String(Encoding.Unicode.GetBytes(reader.ReadToEnd()));
        string powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        var start = new ProcessStartInfo(powershell)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(executable)!
        };
        foreach (string argument in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", script })
            start.ArgumentList.Add(argument);
        start.Environment["SPRZATACZKA_UPDATE_TARGET"] = executable;
        start.Environment["SPRZATACZKA_UPDATE_STAGE"] = staged;
        start.Environment["SPRZATACZKA_UPDATE_VERSION"] = update.Version.ToString(4);
        start.Environment["SPRZATACZKA_UPDATE_HASH"] = update.Sha256;
        start.Environment["SPRZATACZKA_UPDATE_SIZE"] = update.Size.ToString(CultureInfo.InvariantCulture);
        start.Environment["SPRZATACZKA_UPDATE_PARENT"] = parentId.ToString(CultureInfo.InvariantCulture);
        start.Environment["SPRZATACZKA_UPDATE_STARTED"] = parentStart.ToString(CultureInfo.InvariantCulture);
        start.Environment["SPRZATACZKA_UPDATE_MESSAGE"] = failureMessage;
        start.Environment["SPRZATACZKA_UPDATE_MUTEX"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(executable.ToUpperInvariant())));
        return start;
    }
}
