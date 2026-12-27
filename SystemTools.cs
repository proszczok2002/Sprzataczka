using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using static Sprzataczka.UiText;

namespace Sprzataczka;

internal sealed record CommandResult(int Code, string StandardOutput, string StandardError = "")
{
    internal bool Success => Code is 0 or 3010;
    internal string Output => StandardError.Length == 0 ? StandardOutput
        : StandardOutput.Length == 0 ? StandardError : StandardOutput + Environment.NewLine + StandardError;
}

internal sealed record RestorePoint(uint SequenceNumber, string Description, string CreationTime)
{
    public override string ToString()
    {
        ReadOnlySpan<char> stamp = CreationTime.AsSpan();
        string time = DateTime.TryParseExact(stamp[..Math.Min(14, stamp.Length)],
            "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed)
            ? parsed.ToString("g", CultureInfo.CurrentCulture) : T("nieznana data", "unknown date");
        string name = string.IsNullOrWhiteSpace(Description) ? T("punkt bez nazwy", "unnamed point") : Description;
        return $"{time} — {name} ({T("numer", "number")} {SequenceNumber})";
    }
}

internal static class SystemTools
{
    internal static bool IsAdmin
    {
        get
        {
            using WindowsIdentity identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }

    internal static void OpenUri(string uri)
    {
        using var process = Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
    }

    internal static void OpenDocument(string path)
    {
        using var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "notepad.exe"))
        {
            ArgumentList = { path },
            UseShellExecute = false,
            WorkingDirectory = Environment.SystemDirectory
        });
    }

    internal static Task<CommandResult> Dism(bool clean, IProgress<int> progress)
    {
        RequireAdmin();
        if (clean && HasPendingRestart())
            throw new InvalidOperationException(T("Windows zgłasza oczekujący restart. Uruchom komputer ponownie przed czyszczeniem DISM.",
                "Windows reports a pending restart. Restart your PC before running DISM cleanup."));

        return Execute("dism.exe", ["/English", "/Online", "/Cleanup-Image",
            clean ? "/StartComponentCleanup" : "/AnalyzeComponentStore", "/NoRestart"], progress);
    }

    internal static async Task<CommandResult> DeliveryCache()
    {
        RequireAdmin();
        var result = await PowerShell("""
            try {
                Import-Module (Join-Path $PSHOME 'Modules\DeliveryOptimization\DeliveryOptimization.psd1') -DisableNameChecking -ErrorAction Stop
            } catch {
                [Console]::Error.WriteLine($_.Exception.Message)
                exit 1
            }
            """ + Environment.NewLine + DeliveryCacheOperation);
        return FormatDeliveryCacheResult(result);
    }

    internal const string DeliveryCacheOperation = """
        function Read-CacheSize {
            try {
                (Get-DeliveryOptimizationPerfSnap -ErrorAction Stop 3>$null 6>$null).CacheSizeBytes
            } catch {
                $null
            }
        }
        try {
            $before = Read-CacheSize
            Delete-DeliveryOptimizationCache -Force -ErrorAction Stop -WarningVariable cleanupWarnings 3>$null 6>$null | Out-Null
            $after = Read-CacheSize
            [Console]::Write((ConvertTo-Json -InputObject @{ Before = $before; After = $after } -Compress))
            foreach ($warning in $cleanupWarnings) {
                [Console]::Error.WriteLine($warning.Message)
            }
        } catch {
            [Console]::Error.WriteLine($_.Exception.Message)
            exit 1
        }
        """;

    private sealed record DeliveryCacheSize(long? Before, long? After);

    internal static CommandResult FormatDeliveryCacheResult(CommandResult result)
    {
        if (!result.Success)
            return result;

        DeliveryCacheSize? size = null;
        try { size = JsonSerializer.Deserialize<DeliveryCacheSize>(result.StandardOutput); }
        catch (JsonException) { }

        string unknown = T("brak odczytu", "unavailable");
        string Format(long? bytes) => bytes is >= 0 ? CleanupReport.FormatSize(bytes.Value) : unknown;
        string before = Format(size?.Before), after = Format(size?.After);
        string summary = T($"Rozmiar cache Optymalizacji dostarczania przed operacją: {before}. Po operacji: {after}.",
            $"Delivery Optimization cache size before the operation: {before}. After: {after}.");
        return result with { StandardOutput = summary };
    }

    internal static async Task<RestorePoint[]> ListRestorePoints()
    {
        RequireAdmin();
        CommandResult response = await PowerShell("""
            try {
                $points = @(Get-CimInstance -Namespace root/default -ClassName SystemRestore |
                    Select-Object SequenceNumber, Description, CreationTime)
                [Console]::Write((ConvertTo-Json -InputObject $points -Compress))
            } catch {
                [Console]::Error.WriteLine($_.Exception.Message)
                exit 1
            }
            """);
        return ParseRestorePoints(response);
    }

    internal static RestorePoint[] ParseRestorePoints(CommandResult response)
    {
        if (!response.Success)
            throw new InvalidOperationException(T($"Windows nie zwrócił listy punktów przywracania. {response.Output}",
                $"Windows did not return the restore point list. {response.Output}"));
        try
        {
            // Windows PowerShell may emit progress or CLIXML on stderr alongside valid JSON on stdout.
            RestorePoint[] points = JsonSerializer.Deserialize<RestorePoint[]>(response.StandardOutput) ?? [];
            return points.OrderByDescending(point => point.CreationTime, StringComparer.Ordinal)
                .ThenByDescending(point => point.SequenceNumber).ToArray();
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(T("Windows zwrócił listę punktów w nieczytelnym formacie.",
                "Windows returned the restore point list in an unreadable format."), ex);
        }
    }

    internal static async Task<string> RemoveRestorePoints(RestorePoint[] selected)
    {
        RequireAdmin();
        RestorePoint[] current = await ListRestorePoints();
        return await Task.Run(() =>
        {
            IntPtr library = NativeLibrary.Load(Path.Combine(Environment.SystemDirectory, "srclient.dll"));
            try
            {
                var remove = Marshal.GetDelegateForFunctionPointer<RemoveRestorePoint>(
                    NativeLibrary.GetExport(library, "SRRemoveRestorePoint"));
                List<string> removed = [];
                List<string> warnings = [];
                foreach (RestorePoint point in selected)
                {
                    if (!current.Contains(point))
                    {
                        warnings.Add(T($"Pominięto {point} — lista punktów zmieniła się od wyboru.",
                            $"Skipped {point} — the list changed after selection."));
                        continue;
                    }
                    uint code = remove(point.SequenceNumber);
                    if (code == 0)
                        removed.Add(T($"Usunięto {point}.", $"Removed {point}."));
                    else
                    {
                        string error = CleanupPaths.FailureReason(new Win32Exception((int)code));
                        warnings.Add(T($"Pominięto {point} — błąd Windows {code}. {error}", $"Skipped {point} — Windows error {code}. {error}"));
                    }
                }
                string summary = T($"Usunięto {removed.Count:N0} z {selected.Length:N0} punktów przywracania.",
                    $"Removed {removed.Count:N0} of {selected.Length:N0} restore points.");
                string warning = CleanupReport.WarningSummary(warnings);
                return string.Join(Environment.NewLine, new[] { $"{summary} {warning}".TrimEnd(), "" }.Concat(warnings).Concat(removed));
            }
            finally
            {
                NativeLibrary.Free(library);
            }
        });
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint RemoveRestorePoint(uint sequence);

    internal static bool HasPendingRestart() =>
        HasRegistryKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending") ||
        HasRegistryKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired");

    private static bool HasRegistryKey(string path)
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(path);
        return key is not null;
    }

    internal static long SystemFreeSpace() =>
        new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!).AvailableFreeSpace;

    private static void RequireAdmin()
    {
        if (!IsAdmin)
            throw new InvalidOperationException(T("Ta operacja wymaga uruchomienia Sprzątaczki jako administrator.",
                "You need to run Sprzątaczka as administrator for this operation."));
    }

    internal static Task<CommandResult> PowerShell(string body)
    {
        string script = "[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)\n" +
            "$ErrorActionPreference = 'Stop'\n$ProgressPreference = 'SilentlyContinue'\n" + body;
        return Execute(@"WindowsPowerShell\v1.0\powershell.exe",
            ["-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand",
                Convert.ToBase64String(Encoding.Unicode.GetBytes(script))]);
    }

    private static async Task<CommandResult> Execute(string name, string[] arguments, IProgress<int>? progress = null)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, name))
        {
            WorkingDirectory = Environment.SystemDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (string argument in arguments)
            start.ArgumentList.Add(argument);
        using Process process = Process.Start(start) ?? throw new InvalidOperationException(
            T($"Windows nie uruchomił {name}.", $"Windows could not start {name}."));
        Task<string> stdout = progress is null ? process.StandardOutput.ReadToEndAsync() : ReadDismOutput(process.StandardOutput, progress);
        Task<string> stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        string normal = await stdout;
        string errors = await stderr;
        int code = process.ExitCode;
        if (code is 0 or 3010)
            progress?.Report(100);
        return new(code, normal.Trim(), errors.Trim());
    }

    private static readonly Regex DismPercent = new(@"^\[=+[= ]*(?<value>\d{1,3}(?:\.\d+)?)\s*%[= ]*\]$",
        RegexOptions.CultureInvariant);

    internal static async Task<string> ReadDismOutput(TextReader input, IProgress<int> progress)
    {
        StringBuilder text = new();
        int reported = -1;
        bool blank = false;
        while (await input.ReadLineAsync().ConfigureAwait(false) is string line)
        {
            Match match = DismPercent.Match(line.Trim());
            if (match.Success)
            {
                if (double.TryParse(match.Groups["value"].Value, NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out double value) && value is >= 0 and <= 100 && (int)value != reported)
                {
                    reported = (int)value;
                    progress.Report(reported);
                }
                continue;
            }
            if (string.IsNullOrWhiteSpace(line))
            {
                blank = text.Length > 0;
                continue;
            }
            if (blank)
                text.AppendLine();
            text.AppendLine(line.TrimEnd());
            blank = false;
        }
        return text.ToString();
    }
}
