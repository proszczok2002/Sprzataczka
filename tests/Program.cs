using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Sprzataczka;
using ThemePalette = Sprzataczka.Appearance;

internal static class Checks
{
    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args is ["--portable-exe", string executable])
            return LaunchPortable(executable);
        if (args is ["--windows-scan"])
            return ScanWindows();
        // The Windows cabinet builder depends on the system code page when it opens fixture paths.
        string folder = Path.Combine(Path.GetTempPath(), "Sprzataczka-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            if (args.Contains("--keyboard") || args.Contains("--keyboard-en"))
                Keyboard(folder, args.Contains("--keyboard-en"));
            else if (args is ["--navigation"] or ["--navigation-en"])
                VerifyNavigation(folder, args[0] == "--navigation-en");
            else if (args.Contains("--matrix"))
                VerifyUiMatrix(folder);
            else if (args is ["--update-public", string released])
                UpdateChecks.CheckPublic(folder, released).GetAwaiter().GetResult();
            else
            {
                Engine(folder);
                VerifyRestoreTransport();
                VerifySystemCleanupReporting();
                UpdateChecks.Run(folder).GetAwaiter().GetResult();
                VerifyDiagnosticIssue();
                VerifyApplicationBranding(folder);
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally
        {
            string chromeCache = Path.Combine(Locations(folder).Local, @"Google\Chrome\User Data\Default\Cache");
            foreach (string name in new[] { "junction", "switch" })
            {
                string path = Path.Combine(chromeCache, name);
                if (Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    Directory.Delete(path, false);
            }
            Directory.Delete(folder, recursive: true);
        }
    }

    private static void VerifyRestoreTransport()
    {
        CommandResult response = SystemTools.PowerShell("""
            [Console]::Write('[{"SequenceNumber":3,"Description":"Pierwszy","CreationTime":"20261225080000.000000+060"},{"SequenceNumber":4,"Description":"Drugi","CreationTime":"20261226100000.000000+060"}]')
            [Console]::Error.WriteLine('#< CLIXML')
            """).GetAwaiter().GetResult();
        Assert(response.Code == 0 && response.StandardOutput.StartsWith('[')
            && response.StandardError.Contains("#< CLIXML"), "Windows PowerShell keeps JSON and diagnostics in separate streams");
        try
        {
            _ = System.Text.Json.JsonSerializer.Deserialize<RestorePoint[]>(response.Output);
            throw new InvalidOperationException("Merged output should reproduce the original failure.");
        }
        catch (System.Text.Json.JsonException error)
        {
            Assert(error.Message.Contains('#'), "the legacy merged output fails at the CLIXML marker");
        }
        RestorePoint[] points = SystemTools.ParseRestorePoints(response);
        Assert(points.Select(point => point.SequenceNumber).SequenceEqual([4U, 3U]) && points[1].Description == "Pierwszy",
            "restore point JSON sorting and text survive PowerShell transport");
        Assert(SystemTools.ParseRestorePoints(new(0, "[]", "#< CLIXML")).Length == 0, "empty valid point list");
        Console.WriteLine("PASS — Windows PowerShell, JSON punktów i osobny strumień CLIXML");
    }

    private static int ScanWindows()
    {
        DiskPlan plan = DiskCleanupTools.Scan(new Counter<CleanupProgress>(), userScope: true).GetAwaiter().GetResult();
        foreach (DiskItem item in plan.Items)
            Console.WriteLine($"{item.Category.Name}: {item.Bytes}");
        foreach (string note in plan.Notes)
            Console.WriteLine(note);
        Assert(plan.Items.Count > 0 && plan.Notes.Count == 0, "native Windows handlers scanned on the host without cleanup");
        return 0;
    }

    private static void VerifySystemCleanupReporting()
    {
        var callback = new DiskCleanupTools.CleanupCallback();
        Assert(callback.Freed is null, "a missing purge notification has no measured size");
        callback.PurgeProgress(81920, 0, 0, null);
        Assert(callback.Freed == 81920, "a valid purge notification retains its byte count");
        callback.PurgeProgress(ulong.MaxValue, 0, 0, null);
        Assert(callback.Freed is null, "the observed all-files sentinel invalidates the final byte count");
        callback.PurgeProgress(0, 0, 0, null);
        Assert(callback.Freed == 0, "zero bytes is a valid measured result");

        const string mocks = """
            $script:reads = 0
            function Get-DeliveryOptimizationPerfSnap {
                [CmdletBinding()] param()
                $script:reads++
                if ($script:reads -eq 1) { [pscustomobject]@{ CacheSizeBytes = 81920 } }
                else {
                    Write-Warning 'No active Delivery Optimization download or upload jobs'
                    [pscustomobject]@{ CacheSizeBytes = 0 }
                }
            }
            function Delete-DeliveryOptimizationCache {
                [CmdletBinding()] param([switch]$Force)
                if (!$Force) { throw 'missing Force' }
                Write-Host 'Deleting...'
                Write-Host 'Successfully deleted Delivery Optimization cache'
            }
            """;
        CommandResult response = SystemTools.PowerShell(mocks + "\n" + SystemTools.DeliveryCacheOperation).GetAwaiter().GetResult();
        Assert(response.Code == 0 && response.StandardError.Length == 0 && response.StandardOutput.StartsWith('{'),
            "the PowerShell cache result is JSON without duplicate Write-Host or CLIXML");
        string report = SystemTools.FormatDeliveryCacheResult(response).Output;
        Assert(report.Contains(CleanupReport.FormatSize(81920)) && report.Contains("0 B"), "report shows both cache sizes");
        CommandResult warned = SystemTools.PowerShell(mocks + "\n" + """
            function Delete-DeliveryOptimizationCache {
                [CmdletBinding()] param([switch]$Force)
                Write-Warning 'Some entries remain'
            }
            """ + "\n" + SystemTools.DeliveryCacheOperation).GetAwaiter().GetResult();
        Assert(warned.Success && warned.StandardError == "Some entries remain", "actionable Windows warnings are kept as text");
        CommandResult unknown = SystemTools.PowerShell(mocks + "\n" +
            "function Get-DeliveryOptimizationPerfSnap { throw 'snapshot unavailable' }\n" + SystemTools.DeliveryCacheOperation).GetAwaiter().GetResult();
        Assert(unknown.Success && unknown.StandardError.Length == 0 &&
            SystemTools.FormatDeliveryCacheResult(unknown).Output.Contains("brak odczytu"), "unavailable estimates do not prevent cleanup");
        CommandResult failure = SystemTools.PowerShell(mocks + "\n" +
            "function Delete-DeliveryOptimizationCache { throw 'native cleanup failed' }\n" + SystemTools.DeliveryCacheOperation).GetAwaiter().GetResult();
        Assert(failure is { Code: 1, StandardOutput: "", StandardError: "native cleanup failed" } &&
            SystemTools.FormatDeliveryCacheResult(failure) == failure, "the native failure remains readable and retains its exit code");
        Console.WriteLine("PASS — wynik Oczyszczania dysku i czysty raport rozmiarów cache aktualizacji");
    }

    private static void VerifyDiagnosticIssue()
    {
        string[] lines =
        [
            "2026-12-27 11:00:00.001 +01:00  Sprzątaczka 1.0.2.0 | 10.0.26300.0",
            "2026-12-27 11:00:00.001 +01:00  Czyszczenie wybranych plików — trwa operacja.",
            "2026-12-27 11:00:00.001 +01:00  Sprzątanie: 96%",
            @"2026-12-27 11:00:00.001 +01:00  C:\Users\Osobisty\cache.txt — Inny proces ma otwarty plik.",
            "2026-12-27 11:00:00.001 +01:00  Narzędzie Windows zwróciło błąd 87 (0x00000057).",
            "2026-12-27 11:00:00.001 +01:00  Report: raport-osobisty.txt",
            "2026-12-27 11:00:00.001 +01:00  Contact: test@example.com"
        ];
        string summary = DiagnosticShare.MakeSummary(lines);
        string url = DiagnosticShare.IssueDraft(summary);
        Assert(summary.Contains("1.0.2.0") && summary.Contains("96%") && summary.Contains("0x00000057") &&
            summary.Contains("raport", StringComparison.OrdinalIgnoreCase), "typed troubleshooting data remains available");
        string decoded = Uri.UnescapeDataString(url);
        Assert(url.StartsWith(UpdateService.Repository + "/issues/new?title=", StringComparison.Ordinal) &&
            url.Contains("96%25") && !decoded.Contains("Osobisty") && !decoded.Contains("example.com") &&
            !decoded.Contains("raport-osobisty.txt"), "the public draft contains no source path, report name or email");
        Assert(!DiagnosticShare.IssueDraft(null).Contains("Podsumowanie"), "a draft is available even without a saved log");
        using var settings = new SettingsDialog(PortableSettings.Defaults, portableFolder: "test");
        Assert(FindSendButton(settings), "the GitHub button is available in settings");
        Console.WriteLine("PASS — podgląd zgłoszenia i URL GitHuba zawierają wyłącznie rozpoznaną diagnostykę");

        static bool FindSendButton(Control parent) => parent.Controls.Cast<Control>().Any(control =>
            (control is Button && control.Text == "W&yślij logi na GitHub…") || FindSendButton(control));
    }

    private sealed class Counter<T> : IProgress<T>
    {
        internal List<T> Values { get; } = [];
        public void Report(T value) => Values.Add(value);
    }

    private static void VerifyApplicationBranding(string folder)
    {
        using var form = new MainForm(new CleanupEngine(Locations(folder), folder, _ => false), folder);
        using Icon expected = ThemePalette.LoadApplicationIcon();
        Icon actual = form.Icon ?? throw new InvalidOperationException("The form has no icon.");
        using Bitmap actualImage = actual.ToBitmap();
        using Bitmap expectedImage = expected.ToBitmap();
        Assert(form.ShowIcon && actualImage.Size == new Size(64, 64) &&
            actualImage.GetPixel(32, 32) == expectedImage.GetPixel(32, 32), "the form uses the embedded application icon");
        VerifyFileName(FileVersionInfo.GetVersionInfo(typeof(MainForm).Assembly.Location));
        Console.WriteLine("PASS — ikona okna i nazwa pliku Sprzątaczka");
    }

    private static void VerifyFileName(FileVersionInfo metadata)
    {
        Assert(metadata.ProductName == UpdateService.ProductName && metadata.FileDescription == "Sprzątaczka" &&
            metadata.CompanyName == "Proszczok", "Windows file details and updater product name");
    }

    private static int LaunchPortable(string executable)
    {
        VerifyFileName(FileVersionInfo.GetVersionInfo(executable));
        Assert(ExtractIconExW(Path.GetFullPath(executable), -1, 0, 0, 0) == 1, "the portable EXE contains an icon group");
        Console.WriteLine("PASS — metadane i rodzina ikon w przenośnym EXE");
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(executable)!
        };
        Process? launched;
        try { launched = Process.Start(start); }
        catch (Win32Exception ex) when (!SystemTools.IsAdmin && ex.NativeErrorCode == 740)
        {
            Console.WriteLine("PASS - Windows requires elevation (740) for the packaged EXE before startup.");
            return 0;
        }
        using Process process = launched ?? throw new InvalidOperationException("The packaged EXE did not open.");
        try
        {
            Assert(SystemTools.IsAdmin, "a standard token must not start the packaged EXE");
            if (!process.WaitForInputIdle(25000) ||
                !SpinWait.SpinUntil(() =>
                {
                    process.Refresh();
                    return process.HasExited || process.MainWindowHandle != 0;
                }, 10000) || process.HasExited)
                throw new InvalidOperationException("The portable application did not open a window.");
            Assert(process.MainWindowTitle.StartsWith("Sprzątaczka 1.0", StringComparison.Ordinal), process.MainWindowTitle);
            Assert(process.CloseMainWindow() && process.WaitForExit(8000), "the portable application closed normally");
            Assert(process.ExitCode == 0, $"portable exit code: {process.ExitCode}");
            Console.WriteLine("PASS - the portable EXE opened and closed normally under an administrator token.");
            return 0;
        }
        finally
        {
            if (!process.HasExited)
                process.Kill();
        }
    }

    [DllImport("shell32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconExW(string file, int iconIndex, nint largeIcons, nint smallIcons, uint iconCount);

    private static CleanupLocations Locations(string folder) =>
        new(Path.Combine(folder, "local"), Path.Combine(folder, "roaming"),
            Path.Combine(folder, "Windows"), Path.Combine(folder, "program-data"));

    private static void Engine(string folder)
    {
        CleanupLocations locations = Locations(folder);
        string local = locations.Local;
        string chrome = Path.Combine(local, @"Google\Chrome\User Data\Default");
        string mail = Path.Combine(locations.Roaming, @"Thunderbird\Profiles\aktywny.default");
        string firefox = Path.Combine(local, @"Mozilla\Firefox\Profiles\test.default");
        string opera = Path.Combine(local, @"Opera Software\Opera GX Stable");
        string self = Path.Combine(chrome, "Cache", "Sprzątaczka");
        string protectedOutside = MakeFile(folder, @"zewnętrzny\cache.bin");
        string chromeCache = MakeFile(chrome, @"Cache\a.bin");
        string locked = MakeFile(chrome, @"Cache\locked.bin");
        string changed = MakeFile(chrome, @"Cache\changed.bin");
        string newAfterScan = Path.Combine(chrome, @"Cache\new.bin");
        string mailCache = MakeFile(mail, @"cache2\entries\x");
        string firefoxCache = MakeFile(firefox, @"startupCache\file");
        string operaCache = MakeFile(opera, @"Code Cache\file");
        string oldTemp = MakeFile(local, @"Temp\old.tmp", 9);
        string archivedCbs = MakeCbsArchive(locations.Windows, folder);
        string[] protectedFiles =
        [
            protectedOutside, MakeFile(self, "ustawienia.json"), MakeFile(chrome, "History"),
            MakeFile(chrome, "Bookmarks"), MakeFile(chrome, @"Network\Cookies"),
            MakeFile(chrome, @"Sessions\sessions"), MakeFile(chrome, @"Service Worker\CacheStorage\offline"),
            MakeFile(mail, @"ImapMail\imap.test\Inbox"), MakeFile(mail, "prefs.js"),
            MakeFile(locations.Roaming, @"Mozilla\Firefox\Profiles\test.default\places.sqlite"),
            MakeFile(local, @"Temp\young.tmp"), MakeFile(local, @"Temp\setup.exe", 45),
            MakeFile(local, @"Temp\project\source.cs", 45),
            MakeFile(locations.Windows, @"Logs\CBS\CBS.log", 45),
            MakeFile(locations.Windows, @"Logs\CBS\CbsPersist_forged.cab", 45),
            MakeFile(locations.Windows, @"SoftwareDistribution\DataStore\DataStore.edb", 45),
            MakeFile(locations.ProgramData, @"Microsoft\Windows Defender\Scans\History\Service\record", 45)
        ];
        string hardLink = Path.Combine(chrome, @"Cache\hardlink.bin");
        Assert(CreateHardLinkW(hardLink, protectedOutside, 0), "CreateHardLinkW");
        string junction = Path.Combine(chrome, @"Cache\junction");
        MakeJunction(junction, Path.GetDirectoryName(protectedOutside)!);
        const string switchedPath = @"Cache\switch\cache.bin";
        string switched = MakeFile(chrome, switchedPath);
        string movedPath = Path.Combine(folder, "moved");

        var running = new HashSet<string>();
        var engine = new CleanupEngine(locations, self, running.Contains);
        var selected = new HashSet<string> { "chrome", "firefox", "opera", "thunderbird", "temp-user", "logs" };
        var plan = engine.Scan(selected, 0, CancellationToken.None);
        string[] expected = [chromeCache, locked, changed, mailCache, firefoxCache, operaCache, oldTemp, archivedCbs, switched];
        Assert(plan.Candidates.Select(candidate => candidate.Path).ToHashSet().SetEquals(expected), string.Join(
            Environment.NewLine, plan.Candidates.Select(file => file.Path).Concat(plan.Notes)));
        Assert(plan.NoteCount >= 2, "junction and hard link are reported");
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var lockedScan = engine.Scan(new HashSet<string> { "chrome" }, 0, CancellationToken.None);
            Assert(lockedScan.Candidates.All(item => item.Path != locked) &&
                lockedScan.Notes.Any(note => note.StartsWith(locked, StringComparison.Ordinal) &&
                    note.Contains("Inny proces ma otwarty plik")), "already locked files are excluded from the estimate");
            Assert(File.Exists(locked), "a scan must not delete files");
        }
        Console.WriteLine("PASS — katalogi przeglądarek i poczty, próg wieku, wyłączenia, dowiązania i pliki chronione");

        running.Add("thunderbird");
        ScanResult blockedMail = engine.Scan(new HashSet<string> { "thunderbird" }, 0, CancellationToken.None);
        Assert(blockedMail.Candidates.Count == 0 &&
            blockedMail.Warnings.Any(warning => warning.Contains("thunderbird.exe")), "running scan explains what to close");
        File.AppendAllText(changed, "new content");
        File.WriteAllText(newAfterScan, "created after scanning");
        Directory.Move(Path.GetDirectoryName(switched)!, movedPath);
        MakeJunction(Path.GetDirectoryName(switched)!, Path.GetDirectoryName(protectedOutside)!);
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var result = engine.Clean(plan);
            Assert(result.Count == 5 && result.NoteCount == 4, $"count={result.Count}\n{string.Join("\n", result.Notes)}");
            Assert(result.Notes.Any(note => note.StartsWith(locked, StringComparison.Ordinal) && note.Contains("Inny proces ma otwarty plik"))
                && result.Notes.Any(note => note.StartsWith(mailCache, StringComparison.Ordinal) && note.Contains("thunderbird.exe"))
                && result.Notes.Any(note => note.StartsWith(changed, StringComparison.Ordinal) && note.Contains("zmieniła się od skanowania")),
                "skipped file paths have readable reasons for a lock, a running app and a changed file");
            string[] preserved = [.. protectedFiles, hardLink, locked, changed, newAfterScan, mailCache, Path.Combine(movedPath, "cache.bin")];
            Assert(preserved.All(File.Exists), "a protected file was removed");
            Assert(new[] { chromeCache, firefoxCache, operaCache, oldTemp, archivedCbs }.All(path => !File.Exists(path)),
                "an approved file was not removed");
        }
        Assert(engine.Clean(plan).Count == 1, "retry only removes the now-unlocked previously scanned file");
        Console.WriteLine("PASS — blokada, zmiana pliku lub katalogu po analizie, uruchomiony Thunderbird i ponowienie");

        string empty = Path.Combine(local, @"Temp\old-empty");
        string toEmpty = Path.Combine(local, @"Temp\old-cache");
        Directory.CreateDirectory(empty);
        string oldLog = MakeFile(toEmpty, "old.log", 32);
        string youngLog = MakeFile(local, @"Temp\new-cache\young.log");
        string[] contextData = [MakeFile(local, @"Temp\abandoned\History", 45),
            MakeFile(local, @"Temp\abandoned\message.eml", 45),
            MakeFile(local, @"Temp\abandoned\places.sqlite", 45),
            MakeFile(local, @"Temp\Profiles\working.tmp", 45),
            MakeFile(local, @"Temp\old-user\draft.docx", 45)];
        foreach (string dir in new[] { empty, toEmpty })
        {
            Directory.SetCreationTimeUtc(dir, DateTime.UtcNow.AddDays(-33));
            Directory.SetLastWriteTimeUtc(dir, DateTime.UtcNow.AddDays(-32));
        }
        var broad = engine.Scan(new HashSet<string> { "temp-user-full" }, 0, CancellationToken.None, includeEmpty: true);
        Assert(broad.Candidates.Any(item => item.Path == toEmpty && item.Directory), "folder estimated to be empty after scan file removal");
        Assert(broad.Candidates.Any(item => item.Path == empty && item.Directory), "empty directory in scope");
        MakeFile(empty, "arrived-after-scan");
        var broadResult = engine.Clean(broad);
        Assert(broadResult.DirectoryCount == 1 && Directory.Exists(empty) && !Directory.Exists(toEmpty) &&
            !File.Exists(oldLog) && File.Exists(youngLog) && contextData.All(File.Exists) &&
            Directory.Exists(Path.Combine(local, "Temp")),
            $"empty folder result: {broadResult.DirectoryCount}\n{string.Join("\n", broadResult.Notes)}");
        Console.WriteLine("PASS — pełne tempy, puste foldery, zachowany katalog główny i folder z nowym plikiem");

        string partial = MakeFile(local, @"Temp\loader\file.crdownload", 40);
        string unfinishedElsewhere = MakeFile(local, @"Downloads\file.part", 40);
        string activePartial = MakeFile(local, @"Temp\loader\active.part");
        var partialCategories = new HashSet<string> { "temp-partial" };
        running.Clear();
        var partialPlan = engine.Scan(partialCategories, 0, CancellationToken.None);
        Assert(partialPlan.Candidates.Select(item => item.Path).SequenceEqual([partial]), "only aged partial in temp");
        running.Add("chrome");
        Assert(engine.Clean(partialPlan).Count == 0, "partial download is retained while browser is running");
        running.Remove("chrome");
        Assert(engine.Clean(partialPlan).Count == 1 && File.Exists(unfinishedElsewhere) && File.Exists(activePartial),
            "partial cleanup leaves Downloads and recent temp files");
        using (OperationLease? lease = OperationLease.TryEnter())
        {
            Assert(lease is not null, "global cleanup mutex");
            bool denied = Task.Run(() =>
            {
                using OperationLease? competing = OperationLease.TryEnter();
                return competing is null;
            }).GetAwaiter().GetResult();
            Assert(denied, "concurrent cleanup worker must not be admitted");
        }
        using (OperationLease? next = OperationLease.TryEnter())
            Assert(next is not null, "released operation lock");

        var dismProgress = new Counter<int>();
        string sample = "Version: 10.0.26100.10068\r\n\r\n\r\n[=== 20.0%   ]\r[=== 20.2%   ]\r[=======100.0%]\r\n" +
            "Actual Size of Component Store : 9.11 GB\r\n" +
            "Backups and Disabled Features : 1.15 GB\r\n" +
            "Number of Reclaimable Packages : 3\r\n" +
            "Component Store Cleanup Recommended : Yes";
        string dismOutput = SystemTools.ReadDismOutput(new StringReader(sample), dismProgress).GetAwaiter().GetResult();
        DismPreview preview = DismPreview.Parse(dismOutput);
        Assert(dismProgress.Values.SequenceEqual([20, 100]) && preview.Packages == 3 && preview.Store == "9.11 GB" &&
            preview.Backups == "1.15 GB" && preview.OfferCleanup, "DISM output and real progress");
        Assert(!dismOutput.Contains("[===") && !dismOutput.Contains(string.Concat(Enumerable.Repeat(Environment.NewLine, 3))) &&
            dismOutput.Contains("Version: 10.0.26100.10068"), "repeated DISM progress lines do not clutter the report");
        Assert(!DismPreview.Parse("Number of Reclaimable Packages : 0\nComponent Store Cleanup Recommended : No").OfferCleanup,
            "DISM zero-package cleanup offer");
        Assert(!DismPreview.Parse("Unexpected output 95%").OfferCleanup, "unknown DISM output");
        Console.WriteLine("PASS — śmieci po pobraniach, blokada równoległej pracy, podgląd i postęp DISM");

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        try { engine.Scan(selected, 0, cts.Token); throw new InvalidOperationException("expected cancellation"); }
        catch (OperationCanceledException) { }
        var config = PortableSettings.Load(folder, out string? warning);
        Assert(warning is null && config.Categories.Contains("thunderbird") && config.ShowDescriptions && !config.ShowAdvanced, "default settings");
        File.WriteAllText(Path.Combine(folder, "ustawienia.json"), """{"Categories":["temp-user-full"],"MinimumDays":0}""");
        Assert(PortableSettings.Load(folder, out warning).ShowAdvanced && warning is null, "legacy settings keep their advanced category");
        new PortableSettings(["firefox"], 47).Save(folder);
        config = PortableSettings.Load(folder, out warning);
        Assert(warning is null && config.Categories.SequenceEqual(["firefox"]) && config.MinimumDays == 47, "settings round-trip");
        File.WriteAllText(Path.Combine(folder, "ustawienia.json"), "{bad");
        Assert(PortableSettings.Load(folder, out warning).MinimumDays == 0 && warning is not null, "invalid config fallback");
        Console.WriteLine("PASS — anulowanie i przenośny zapis ustawień z obsługą uszkodzonej konfiguracji");
    }

    private static void Keyboard(string folder, bool english)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        CleanupLocations locations = Locations(folder);
        string temp = MakeFile(locations.Local, @"Temp\old.tmp", 12);
        string keptTemp = MakeFile(locations.Local, @"Temp\zz.tmp", 12);
        string fullTemp = MakeFile(locations.Local, @"Temp\old.log", 38);
        string mail = MakeFile(locations.Roaming, @"Thunderbird\Profiles\test.default\Mail\Inbox");
        string browserCache = MakeFile(locations.Local, @"Google\Chrome\User Data\Default\Cache\test.bin");
        var defaults = PortableSettings.Defaults;
        (defaults with { Language = english ? "en" : "pl", Categories = [.. defaults.Categories, "temp-user-full"] }).Save(folder);
        using var paused = new ManualResetEventSlim();
        using var resume = new ManualResetEventSlim();
        bool pauseScan = false;
        bool chromeRunning = true;
        var engine = new CleanupEngine(locations, folder + "\\test-install", name =>
        {
            if (pauseScan)
            {
                paused.Set();
                resume.Wait(TimeSpan.FromSeconds(8));
            }
            return chromeRunning && name == "chrome";
        });
        using var form = new MainForm(engine, folder);
        Exception? failure = null;
        form.Shown += async (_, _) =>
        {
            try
            {
                var controls = Descendants(form).ToArray();
                var first = controls.OfType<CheckBox>().First();
                var advancedFile = controls.OfType<CheckBox>().Single(box => box.Text.Contains(english ? "user temp folders" : "tempach użytkownika"));
                var report = controls.OfType<TextBox>().Single(box => box.Multiline && box.ReadOnly);
                var tabs = controls.OfType<WizardTabs>().Single();
                var clean = controls.OfType<Button>().Single(button => button.Text.Contains("(F8)"));
                var fileList = controls.OfType<Button>().Single(button => button.Text.Contains(english ? "files and sizes" : "plików i rozmiarów"));
                Button[] scopeButtons = Descendants(tabs.TabPages[0]).OfType<Button>().ToArray();
                var selectAll = scopeButtons.Single(button => button.Text == UiText.Get("Zaznacz w&szystko"));
                var clearAll = scopeButtons.Single(button => button.Text == UiText.Get("&Odznacz wszystko"));
                string? screenDir = Environment.GetEnvironmentVariable("SPRZATACZKA_CAPTURES");
                Activate(form.Handle);
                await Task.Delay(1300);
                Assert(GetForegroundWindow() == form.Handle, "fixture foreground window");
                Assert(Screen.FromControl(form).WorkingArea.Contains(form.Bounds), "wizard fits the screen work area");
                Assert(first.Focused && first.AccessibilityObject.Role == AccessibleRole.CheckButton, "initial checkbox focus and role");
                Assert(form.Text == $"Sprzątaczka {UpdateService.DisplayVersion(typeof(UpdateService).Assembly.GetName().Version!)}" &&
                    tabs.TabCount == 3, "versioned title and no history tab");
                Assert(!advancedFile.Visible && advancedFile.Checked && first.AccessibleDescription?.Length > 20,
                    "fresh scope hides and excludes saved advanced choices, with category descriptions");
                Assert(selectAll.PointToScreen(Point.Empty).Y < first.PointToScreen(Point.Empty).Y,
                    "scope selection controls appear above the categories");
                if (!SystemInformation.HighContrast)
                    Assert(form.BackColor.ToArgb() == ThemePalette.Surface.ToArgb() && report.BackColor.ToArgb() == ThemePalette.Field.ToArgb(),
                        "default black theme colors");
                Capture(form, screenDir, "01-wizard");
                await Key(" ");
                Assert(!first.Checked, "Space deselects");
                await Key(" ");
                Assert(first.Checked, "Space selects");
                await Key("{TAB}");
                Assert(controls.OfType<CheckBox>().Skip(1).First().Focused, "Tab goes to the next category");
                await Key("^+a");
                Assert(!first.Checked && advancedFile.Checked, "bulk clear leaves the hidden category untouched");
                await Key("+{TAB}+{TAB}");
                Assert(clearAll.Focused, "Shift+Tab reaches the selection toolbar above the categories");
                await Key(english ? "%a" : "%s");
                Assert(controls.OfType<CheckBox>().SkipLast(1).Where(box => box.Visible).All(box => box.Checked),
                    "bulk selection includes the visible categories");
                await Key("{F5}");
                await WaitFor(() => fileList.Focused && clean.Enabled, "Scan and file list button focus");
                Assert(report.Text.Contains(english ? "Files: 2." : "Pliki: 2."), report.Text);
                Assert(fileList.AccessibleDescription?.Contains("chrome.exe") == true && report.Text.Contains("chrome.exe"),
                    "the result announces why the open browser was skipped and how to retry");
                VerifyMnemonics(form, "populated preview");
                Capture(form, screenDir, "08-scan-warning");
                Size originalSize = form.Size;
                form.Size = form.MinimumSize;
                await Task.Delay(150);
                var warningLabel = Descendants(tabs.TabPages[1]).OfType<Label>().Single(label => label.Text.Contains("chrome.exe"));
                var close = controls.OfType<Button>().Single(button => button.Text == UiText.Get("&Zamknij"));
                Rectangle client = form.RectangleToScreen(form.ClientRectangle);
                Rectangle reviewArea = tabs.TabPages[1].RectangleToScreen(tabs.TabPages[1].ClientRectangle);
                Assert(client.Contains(warningLabel.RectangleToScreen(warningLabel.ClientRectangle))
                    && client.Contains(close.RectangleToScreen(close.ClientRectangle))
                    && reviewArea.Contains(clean.RectangleToScreen(clean.ClientRectangle)),
                    "the warning, cleanup and Close controls remain within the compact window");
                Capture(form, screenDir, "08b-compact-warning");
                form.Size = originalSize;
                await Key("^+a");
                Assert(fileList.Enabled && !clean.Enabled, "review bulk clear leaves the list available and disables cleanup");
                await Key("^a");
                Assert(clean.Enabled, "review bulk select restores cleanup");
                long length = new FileInfo(temp).Length;
                Assert(report.Text.Contains($"{length} B — {temp}", StringComparison.Ordinal), "report shows the size near its file path");
                bool sawPreview = false;
                using var inspect = new System.Windows.Forms.Timer { Interval = 550 };
                inspect.Tick += (_, _) =>
                {
                    if (Application.OpenForms.OfType<CleanupPreviewDialog>().SingleOrDefault() is not CleanupPreviewDialog detail)
                        return;
                    inspect.Stop();
                    var list = Descendants(detail).OfType<CheckedListBox>().Single();
                    sawPreview = list.Focused && list.CheckedItems.Count == 2 && Equals(list.SelectedItem, $"{length} B — old.tmp")
                        && Descendants(detail).OfType<TextBox>().Single().Text.Contains(temp, StringComparison.Ordinal);
                    Capture(detail, screenDir, "06-files-and-sizes");
                    SendKeys.SendWait("^+a{ESC}");
                };
                inspect.Start();
                fileList.PerformClick();
                Assert(sawPreview && clean.Enabled, "file list reads size and path and cancel discards selection changes");
                bool selectedOne = false;
                using var changeFiles = new System.Windows.Forms.Timer { Interval = 750 };
                changeFiles.Tick += (_, _) =>
                {
                    if (Application.OpenForms.OfType<CleanupPreviewDialog>().SingleOrDefault() is not CleanupPreviewDialog detail)
                        return;
                    changeFiles.Stop();
                    var list = Descendants(detail).OfType<CheckedListBox>().Single();
                    SendKeys.SendWait("^+a ");
                    selectedOne = list.CheckedIndices.Cast<int>().SequenceEqual([0]);
                    SendKeys.SendWait(english ? "%e" : "%z");
                };
                changeFiles.Start();
                await Key("{ENTER}");
                Assert(selectedOne && clean.Enabled, "Space marks one file and Apply commits it");
                await Task.Delay(1800);
                bool sawTarget = false;
                var decline = new System.Windows.Forms.Timer { Interval = 550 };
                decline.Tick += (_, _) =>
                {
                    if (Application.OpenForms.OfType<ThemedPrompt>().SingleOrDefault() is not ThemedPrompt prompt)
                        return;
                    decline.Stop();
                    sawTarget = prompt.AccessibleDescription?.Contains(Path.GetDirectoryName(temp)!, StringComparison.Ordinal) == true
                        && prompt.AccessibleDescription.Contains($"{length} B", StringComparison.Ordinal);
                    Capture(prompt, screenDir, "02-confirmation");
                    SendKeys.SendWait("{ENTER}");
                };
                decline.Start();
                await Key("{F8}");
                Assert(sawTarget && File.Exists(temp), "confirmation specifies a real folder and size, Enter on No preserves the file");
                decline.Dispose();
                var accept = new System.Windows.Forms.Timer { Interval = 1100 };
                accept.Tick += (_, _) =>
                {
                    if (!Application.OpenForms.OfType<ThemedPrompt>().Any())
                        return;
                    accept.Stop();
                    SendKeys.SendWait("{LEFT}{ENTER}");
                };
                accept.Start();
                await Key("{F8}");
                await WaitFor(() => report.Focused && report.Text.Contains(english ? "Removed 1 of 1" : "Usunięto 1 z 1"), "confirmed cleanup");
                Assert(!File.Exists(temp) && File.Exists(keptTemp) && File.Exists(mail) && File.Exists(fullTemp) && File.Exists(browserCache),
                    "cleanup keeps the unchecked file, mail and hidden advanced temp file");
                Assert(Directory.GetFiles(Path.Combine(folder, "raporty"), "raport-*.txt").Length == 2,
                    "the preview and cleanup reports were saved");
                string[] logs = Directory.GetFiles(Path.Combine(folder, "diagnostyka"), "*.log");
                Assert(logs.Length == 2 && logs.All(log => File.ReadAllText(log).Contains("Report:")),
                    "two automatic diagnostics files reference the corresponding reports");
                accept.Dispose();
                await Task.Delay(1500);

                await Key(english ? "%b" : "%w");
                await Key("^+a");
                CheckBox chrome = controls.OfType<CheckBox>().Single(box => box.Text == UiText.Get("Pamięć podręczna Chrome"));
                chrome.Checked = true;
                chromeRunning = false;
                await Key("{F5}");
                await WaitFor(() => fileList.Focused && clean.Enabled, "a closed browser can be scanned");
                Assert(report.Text.Contains(browserCache, StringComparison.Ordinal), "closed Chrome cache appears in the plan");
                chromeRunning = true;
                using var acceptWhenOpen = new System.Windows.Forms.Timer { Interval = 750 };
                acceptWhenOpen.Tick += (_, _) =>
                {
                    if (!Application.OpenForms.OfType<ThemedPrompt>().Any())
                        return;
                    acceptWhenOpen.Stop();
                    SendKeys.SendWait("{LEFT}{ENTER}");
                };
                acceptWhenOpen.Start();
                await Key("{F8}");
                await WaitFor(() => report.Focused && report.Text.Contains(english ? "Removed 0 of 1" : "Usunięto 0 z 1"),
                    "browser that reopened after scan is skipped");
                Assert(File.Exists(browserCache) && report.Text.Contains(browserCache, StringComparison.Ordinal)
                    && report.Text.Contains("chrome.exe"), "cleanup reports the path, open process and preserved cache");
                Capture(form, screenDir, "09-cleanup-warning");
                chromeRunning = false;
                await Key(english ? "%b" : "%w");
                Assert(first.Focused && tabs.SelectedIndex == 0, "Back returns to categories");
                await Key("^{TAB}");
                Assert(tabs.SelectedIndex == 1, "Ctrl+Tab goes to Preview");
                await Key("^{TAB}");
                Assert(tabs.SelectedIndex == 2, "Ctrl+Tab goes to Windows");
                await Key("{F6}");
                await Key("{F6}");
                Assert(controls.OfType<Button>().Single(button =>
                    button.Text.Replace("&", "").Contains(english ? "system files" : "plików systemowych")).Focused,
                    "F6 returns to system file cleanup");
                Assert(!controls.OfType<Button>().Any(button => button.Text.Contains("browsing history", StringComparison.OrdinalIgnoreCase)
                    || button.Text.Contains("czyszczenie historii", StringComparison.OrdinalIgnoreCase)), "no browser history cleanup control");

                await VerifySystemDialogs(form, defaults.Theme, screenDir);
                await VerifyPreviewPages(form, defaults.Theme);
                tabs.SelectedIndex = 0;
                first.Focus();
                await Key("^+a{F5}");
                Assert(report.Text.Contains(english ? "at least one category" : "co najmniej jedną kategorię"),
                    "empty scope gives instructions and starts no work");
                first.Focus();
                await Key("^a");
                pauseScan = true;
                await Key("{F5}");
                try
                {
                    await WaitFor(() => paused.IsSet, "background scan reached its pause");
                    Assert(!selectAll.Enabled && !tabs.TabPages[2].Enabled &&
                        controls.OfType<ProgressBar>().Single().Visible && !clean.Enabled,
                        "another cleanup and scope changes are blocked during a scan");
                    await Key("{F7}^{TAB}{F8}{ESC}");
                    Assert(tabs.SelectedIndex == 0, "tab navigation and cleanup stay blocked during a cancellable scan");
                }
                finally { pauseScan = false; resume.Set(); }
                await WaitFor(() => selectAll.Enabled, "canceled scan returned to scope");
                Assert(report.Text.Contains(english ? "scan was canceled" : "Analizę anulowano"),
                    "canceling reports the outcome and restores controls");
                var age = controls.OfType<NumericUpDown>().Single();
                age.Value = 365;
                await Key("{F5}");
                await WaitFor(() => tabs.SelectedIndex == 1, "empty scan goes to review");
                Assert(!clean.Enabled && !fileList.Enabled && report.Focused &&
                    report.Text.Contains(english ? "Files: 0." : "Pliki: 0."),
                    "empty scan reports zero and offers no cleanup");
                await Key("{F8}{F6}");
                Assert(tabs.HeaderFocused && tabs.SelectedIndex == 1, "empty review explains F8 and F6 returns to the tabs");

                using var changeSettings = new System.Windows.Forms.Timer { Interval = 650 };
                bool settingsMnemonics = false;
                bool settingsUpdateControls = false;
                changeSettings.Tick += (_, _) =>
                {
                    if (Application.OpenForms.OfType<SettingsDialog>().SingleOrDefault() is not SettingsDialog settings)
                        return;
                    changeSettings.Stop();
                    char[] keys = ActiveMnemonics(settings);
                    settingsMnemonics = keys.Distinct().Count() == keys.Length;
                    Capture(settings, screenDir, "03-settings");
                    ComboBox[] choices = Descendants(settings).OfType<ComboBox>().ToArray();
                    choices[0].SelectedIndex = english ? 0 : 1;
                    choices[1].SelectedIndex = english ? 1 : 2;
                    CheckBox[] options = Descendants(settings).OfType<CheckBox>().ToArray();
                    options[0].Checked = false;
                    options[1].Checked = true;
                    choices[2].SelectedIndex = 2;
                    options[2].Checked = false;
                    Button[] settingsButtons = Descendants(settings).OfType<Button>().ToArray();
                    settingsUpdateControls = !choices[2].Enabled &&
                        SupportButtons(settings).Length == 4 &&
                        settingsButtons.All(FitsParentControls);
                    SendKeys.SendWait("{ENTER}");
                };
                changeSettings.Start();
                await Key(english ? "%s" : "%u");
                Assert(settingsMnemonics, "settings options and buttons use distinct mnemonics");
                Assert(settingsUpdateControls, "settings group exposes the interval and four support destinations");
                var saved = PortableSettings.Load(folder, out string? warning);
                Assert(warning is null && saved.Language == (english ? "pl" : "en")
                    && saved.Theme == (english ? "light" : "dark") && saved.ShowAdvanced && !saved.ShowDescriptions
                    && !saved.AutomaticUpdates && saved.UpdateIntervalDays == 7,
                    "settings saved from the dialog");
                Assert(tabs.TabPages[0].Text == (english ? "Zakres" : "Scope"),
                    "language changed in the open wizard");
                if (!SystemInformation.HighContrast)
                    Assert((form.BackColor.GetBrightness() < 0.4f) != english, "theme changed in the open wizard");
                tabs.SelectedIndex = 0;
                Assert(advancedFile.Visible && string.IsNullOrEmpty(first.AccessibleDescription),
                    "advanced visibility and optional descriptions apply in the open wizard");
                Console.WriteLine("PASS — fokus, role, wybór plików, ostrzeżenia przed i po czyszczeniu, puste wyniki, anulowanie, blokady, logi i ustawienia");
            }
            catch (Exception ex) { failure = ex; }
            finally
            {
                resume.Set();
                if (!form.IsDisposed)
                    form.Close();
            }
        };
        Application.Run(form);
        if (failure is not null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static void VerifyNavigation(string folder, bool english)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var defaults = PortableSettings.Defaults with { Language = english ? "en" : "pl", ShowAdvanced = true };
        defaults.Save(folder);
        var engine = new CleanupEngine(Locations(folder), Path.Combine(folder, "test-install"), _ => false);
        using var form = new MainForm(engine, folder);
        var tabs = Descendants(form).OfType<WizardTabs>().Single();
        Exception? failure = null;
        form.Shown += async (_, _) =>
        {
            try
            {
                string? screens = Environment.GetEnvironmentVariable("SPRZATACZKA_CAPTURES");
                Activate(form.Handle);
                await Task.Delay(500);
                form.Size = form.MinimumSize;
                await Task.Delay(150);
                Assert(GetForegroundWindow() == form.Handle && tabs.SelectedHeader.Focus(), "focus reaches the tab strip");
                VerifyTabHeaders(tabs, "compact window");
                await Task.Delay(350);
                Capture(form, screens, "01-compact-scope");
                await Key("{RIGHT}");
                Assert(tabs.SelectedIndex == 1, "Right selects Preview");
                await Key("{RIGHT}");
                Assert(tabs.SelectedIndex == 2, "Right selects Windows");
                Capture(form, screens, "02-compact-windows");
                await Key("{LEFT}");
                Assert(tabs.SelectedIndex == 1, "Left goes back to Preview");
                await Key("{LEFT}");
                Assert(tabs.SelectedIndex == 0, "Left goes back to Scope");
                var categories = Descendants(tabs.TabPages[0]).OfType<CheckBox>().Where(box => box.Text !=
                    UiText.Get("Uwzględnij stare puste podfoldery")).ToArray();
                CheckBox lastCategory = categories[^1];
                Assert(lastCategory.Focus() && FitsParentControls(lastCategory),
                    "the last category scrolls into view at compact size");
                using var larger = new Font(tabs.Font.FontFamily, 14f);
                Font original = tabs.Font;
                tabs.Font = larger;
                VerifyTabHeaders(tabs, "larger tab font");
                Capture(form, screens, "03-larger-tab-labels");
                tabs.Font = original;

                using var settings = new SettingsDialog(defaults, _ => Task.FromResult<ReleaseUpdate?>(null));
                settings.Show(form);
                Activate(settings.Handle);
                await Task.Delay(400);
                Button[] links = SupportButtons(settings);
                Assert(links.Length == 4 && links.All(FitsParentControls), "all four support buttons fit");
                foreach (Button link in links)
                {
                    Assert(link.AccessibilityObject.Role == AccessibleRole.PushButton && link.Focus(), "support button is focusable");
                    await Task.Delay(380);
                }
                Capture(settings, screens, "04-support");
                Console.WriteLine("PASS — compact tab labels, larger font, arrow navigation and support buttons without spoken URLs");
            }
            catch (Exception ex) { failure = ex; }
            finally { form.Close(); }
        };
        Application.Run(form);
        if (failure is not null)
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static Button[] SupportButtons(Control settings)
    {
        Button[] links = Descendants(settings).OfType<Button>().Where(button => button.Tag is string).ToArray();
        var destinations = links.Select(button => (string)button.Tag!).ToHashSet(StringComparer.Ordinal);
        Assert(destinations.SetEquals([UpdateService.Repository, "https://proszczok.pl/",
            "https://paypal.me/proszczok", "https://revolut.me/r_rosiejka"])
            && links.All(button => string.IsNullOrEmpty(button.AccessibilityObject.Description)), "support destinations do not become accessibility descriptions");
        return links;
    }

    private static void VerifyTabHeaders(WizardTabs tabs, string variant)
    {
        for (int i = 0; i < tabs.TabCount; i++)
        {
            Control header = tabs.HeaderAt(i);
            Size text = TextRenderer.MeasureText(tabs.TabPages[i].Text, header.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            Assert(FitsParentControls(header) && header.ClientSize.Width >= text.Width + 8 &&
                header.ClientSize.Height >= text.Height + 4, variant + " full tab caption " + tabs.TabPages[i].Text);
            Assert(header.AccessibilityObject.Role == AccessibleRole.PageTab && header.AccessibilityObject.Name == tabs.TabPages[i].Text,
                variant + " individual tab role " + tabs.TabPages[i].Text);
        }
    }

    private static void VerifyUiMatrix(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var defaults = PortableSettings.Defaults;
        var engine = new CleanupEngine(Locations(folder), Path.Combine(folder, "test-install"), _ => false);
        int variants = 0;
        foreach (string language in new[] { "pl", "en" })
        foreach (string theme in new[] { "dark", "light", "system" })
        foreach (bool advanced in new[] { false, true })
        foreach (bool descriptions in new[] { false, true })
        {
            var settings = defaults with
            {
                Language = language, Theme = theme, ShowAdvanced = advanced, ShowDescriptions = descriptions,
                Categories = [.. defaults.Categories, "temp-user-full"]
            };
            settings.Save(folder);
            string variant = $"{language}/{theme}/advanced={advanced}/descriptions={descriptions}";
            Console.WriteLine(variant);
            using var form = new MainForm(engine, folder);
            form.Show();
            Application.DoEvents();
            form.Size = form.MinimumSize;
            Application.DoEvents();
            var tabs = Descendants(form).OfType<WizardTabs>().Single();
            VerifyTabHeaders(tabs, variant);
            var scope = tabs.TabPages[0];
            var boxes = Descendants(scope).OfType<CheckBox>().ToArray();
            var bulk = Descendants(scope).OfType<Button>().Where(button => button.Text == UiText.Get("Zaznacz w&szystko")
                || button.Text == UiText.Get("&Odznacz wszystko")).ToArray();
            var all = bulk[0];
            var clear = bulk[1];
            var full = boxes.Single(box => box.Text == UiText.Get("Stare pliki w tempach użytkownika (od 14 dni)"));
            var emptyFolders = boxes[^1];
            Assert(ThemePalette.IsDark(theme) == (form.BackColor.ToArgb() == ThemePalette.Surface.ToArgb()), variant + " palette");
            Assert(all.AccessibilityObject.Role == AccessibleRole.PushButton && all.AccessibilityObject.Name?.Length > 8, variant + " bulk button role");
            Assert(full.Visible == advanced && (boxes[0].AccessibleDescription?.Length > 0) == descriptions,
                variant + " preferences applied");
            Assert(all.Bottom <= all.Parent!.ClientSize.Height &&
                all.PointToScreen(Point.Empty).Y < boxes[0].PointToScreen(Point.Empty).Y, variant + " selection toolbar position");
            clear.PerformClick();
            Assert(full.Checked != advanced && !boxes.Take(boxes.Length - 1).Any(box => box.Visible && box.Checked),
                variant + " clears only visible categories");
            all.PerformClick();
            Assert(boxes.Take(boxes.Length - 1).Where(box => box.Visible).All(box => box.Checked) && !emptyFolders.Checked,
                variant + " selects only visible categories and preserves separate folder option");
            foreach (Panel page in tabs.TabPages)
            {
                tabs.SelectedTab = page;
                VerifyMnemonics(form, variant + " " + page.Text);
            }
            Assert(Descendants(tabs.TabPages[2]).OfType<Button>().Count() == 4, variant + " independent system actions");
            Assert(Descendants(tabs.TabPages[1]).OfType<Button>().All(button => !button.Enabled), variant + " no stale cleanup plan");
            using var settingsDialog = new SettingsDialog(settings, _ => Task.FromResult<ReleaseUpdate?>(null));
            settingsDialog.Show(form);
            Application.DoEvents();
            Button[] settingsButtons = Descendants(settingsDialog).OfType<Button>().ToArray();
            Assert(SupportButtons(settingsDialog).Length == 4
                && settingsButtons.All(FitsParentControls), variant + " visible settings, update and support buttons");
            VerifyMnemonics(settingsDialog, variant + " Settings");
            variants++;
        }
        Console.WriteLine($"PASS — {variants} warianty PL/EN, motywów, opisów oraz kategorii zaawansowanych");

    }

    private static void VerifyMnemonics(Form form, string variant)
    {
        char[] keys = ActiveMnemonics(form);
        Assert(keys.Distinct().Count() == keys.Length, variant + $" unique active shortcuts: {new string(keys)}");
    }

    private static bool FitsParentControls(Control control)
    {
        Rectangle bounds = control.RectangleToScreen(control.ClientRectangle);
        for (Control? parent = control.Parent; parent is not null; parent = parent.Parent)
            if (!parent.RectangleToScreen(parent.ClientRectangle).Contains(bounds))
                return false;
        return true;
    }

    private static char[] ActiveMnemonics(Form form)
    {
        return Descendants(form).Where(control => control.Visible && control.Enabled && control is ButtonBase or Label { UseMnemonic: true })
            .Select(control => ControlMnemonic(control.Text)).Where(key => key != '\0').ToArray();

        static char ControlMnemonic(string label)
        {
            for (int i = 0; i + 1 < label.Length; i++)
                if (label[i] == '&' && label[++i] != '&')
                    return char.ToUpperInvariant(label[i]);
            return '\0';
        }
    }

    private static async Task VerifyPreviewPages(Form owner, string theme)
    {
        CleanupCategory category = CleanupCatalog.Categories[0];
        CleanupCandidate[] candidates = Enumerable.Range(1, 201)
            .Select(index => new CleanupCandidate(category, $@"C:\fixture\{index}.tmp", default)).ToArray();
        using var dialog = new CleanupPreviewDialog(candidates, new(StringComparer.OrdinalIgnoreCase), theme);
        dialog.Show(owner);
        Activate(dialog.Handle);
        try
        {
            await Task.Delay(350);
            CheckedListBox list = Descendants(dialog).OfType<CheckedListBox>().Single();
            Assert(list.Focused && list.CheckedItems.Count == 200, "first file page starts fully selected");
            await Key("^+a");
            Assert(list.CheckedItems.Count == 0 && dialog.ExcludedPaths.Count == candidates.Length, "clear also applies off the current page");
            var next = Descendants(dialog).OfType<Button>().Single(button => button.Text == UiText.T("&Następna strona", "&Next page"));
            next.PerformClick();
            Assert(list.CheckedItems.Count == 0 && list.Items.Count == 1, "last page preserves selection");
            await Key(" ");
            Assert(list.CheckedItems.Count == 1 && dialog.ExcludedPaths.Count == 200, "off-page selection is independent");
            await Key("^a");
            var previous = Descendants(dialog).OfType<Button>().Single(button => button.Text == UiText.T("&Poprzednia strona", "&Previous page"));
            previous.PerformClick();
            Assert(list.CheckedItems.Count == 200 && dialog.ExcludedPaths.Count == 0, "select all restores both pages");
        }
        finally { dialog.Close(); }
        Console.WriteLine("PASS — zaznaczanie działa przez granicę stron (201 pozycji)");
    }

    private static async Task VerifySystemDialogs(Form owner, string theme, string? screenDir)
    {
        DiskCategory temporary = new("Temporary Files", Guid.Empty, "Przykładowe pliki tymczasowe", "Example temporary files");
        DiskCategory empty = new("Empty", Guid.Empty, "Pusta", "Empty");
        DiskCategory unknown = new("Unknown", Guid.Empty, "Bez wyceny", "No estimate");
        DiskPlan plan = new([new DiskItem(temporary, 4096), new DiskItem(empty, 0), new DiskItem(unknown, null)], []);
        using var disk = new DiskCleanupDialog(plan, theme, bytes => $"{bytes} B");
        var checkBox = Descendants(disk).OfType<CheckBox>().First();
        disk.Show(owner);
        Activate(disk.Handle);
        try
        {
            await Task.Delay(750);
            Assert(checkBox.Focused && !checkBox.Checked && disk.Selected.Length == 0 && checkBox.AccessibleDescription?.Length > 20,
                "system cleanup starts with no categories selected and describes Windows' file category");
            Capture(disk, screenDir, "04-system-cleanup");
            await Key(" ");
            Assert(checkBox.Checked && disk.Selected is [{ Bytes: 4096 }], "keyboard selection in the system cleanup dialog");
            await Key("^+a");
            Assert(disk.Selected.Length == 0, "system cleanup clears the selection");
            await Key("+{TAB}");
            var clear = Descendants(disk).OfType<Button>().Single(button => button.Text == UiText.Get("&Odznacz wszystko"));
            Assert(clear.Focused && clear.PointToScreen(Point.Empty).Y < checkBox.PointToScreen(Point.Empty).Y,
                "system cleanup has a reachable selection toolbar above the list");
            await Key("^a");
            Assert(disk.Selected is [{ Bytes: 4096 }, { Bytes: null }], "system cleanup selects nonzero and unknown categories");
        }
        finally { disk.Close(); }

        using var restore = new RestoreDialog([new(2, "Test new", "20261226090000.000000+060"),
            new(1, "Test old", "20261225090000.000000+060")], theme);
        restore.Show(owner);
        Activate(restore.Handle);
        try
        {
            await Task.Delay(650);
            Assert(restore.Selection.Length == 0, "restore points start with nothing selected");
            Button[] actions = Descendants(restore).OfType<Button>().ToArray();
            await Key("^a");
            Assert(restore.Selection.Select(point => point.SequenceNumber).SequenceEqual([2U, 1U]), "restore select all");
            Capture(restore, screenDir, "07-restore-selection");
            actions.Single(button => button.Text == UiText.Get("Zaznacz s&tarsze")).PerformClick();
            Assert(restore.Selection is [{ SequenceNumber: 1 }], "restore select older");
            await Key("^+a");
            Assert(restore.Selection.Length == 0, "restore clear selection");
        }
        finally { restore.Close(); }

        var preview = new DismPreview(3, true, "9.11 GB", "1.15 GB");
        using var dism = new ThemedPrompt("WinSxS", preview.Summary(), theme, UiText.T("&Wyczyść WinSxS", "&Clean WinSxS"));
        using var decline = new System.Windows.Forms.Timer { Interval = 850 };
        decline.Tick += (_, _) =>
        {
            decline.Stop();
            Capture(dism, screenDir, "05-dism-preview");
            SendKeys.SendWait("{ENTER}");
        };
        decline.Start();
        Assert(dism.ShowDialog(owner) == DialogResult.No, "DISM confirmation defaults to No");
        Console.WriteLine("PASS — wybór kategorii systemowych i potwierdzenie podglądu DISM na danych testowych");
    }

    private static void Capture(Form window, string? folder, string name)
    {
        if (folder is null)
            return;
        System.Drawing.Rectangle visible = System.Drawing.Rectangle.Intersect(window.Bounds, Screen.FromControl(window).Bounds);
        if (visible.Width <= 0 || visible.Height <= 0)
            return;
        Directory.CreateDirectory(folder);
        using System.Drawing.Bitmap bitmap = new(visible.Width, visible.Height);
        using (System.Drawing.Graphics graphics = System.Drawing.Graphics.FromImage(bitmap))
            graphics.CopyFromScreen(visible.Location, System.Drawing.Point.Empty, bitmap.Size);
        bitmap.Save(Path.Combine(folder, name + ".png"));
    }

    private static IEnumerable<Control> Descendants(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (Control descendant in Descendants(child))
                yield return descendant;
        }
    }

    private static async Task Key(string keys)
    {
        SendKeys.SendWait(keys);
        await Task.Delay(550);
    }

    private static void Activate(nint window)
    {
        uint current = GetCurrentThreadId();
        uint foreground = GetWindowThreadProcessId(GetForegroundWindow(), 0);
        bool attached = foreground != 0 && current != foreground && AttachThreadInput(current, foreground, true);
        try
        {
            BringWindowToTop(window);
            SetActiveWindow(window);
            SetForegroundWindow(window);
        }
        finally
        {
            if (attached)
                AttachThreadInput(current, foreground, false);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, nint process);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint first, uint second, bool attach);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(nint window);

    [DllImport("user32.dll")]
    private static extern nint SetActiveWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    private static async Task WaitFor(Func<bool> condition, string message)
    {
        for (int attempt = 0; attempt < 60 && !condition(); attempt++)
            await Task.Delay(75);
        Assert(condition(), message);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static string MakeFile(string basePath, string path, int age = 0)
    {
        string full = Path.Combine(basePath, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, full);
        File.SetCreationTimeUtc(full, DateTime.UtcNow.AddDays(-age).AddSeconds(-1));
        File.SetLastWriteTimeUtc(full, DateTime.UtcNow.AddDays(-age).AddSeconds(-1));
        return full;
    }

    private static void MakeJunction(string path, string target)
    {
        using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/d /c mklink /J \"{path}\" \"{target}\"")
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        })!;
        process.WaitForExit();
        Assert(process.ExitCode == 0, process.StandardError.ReadToEnd());
    }

    private static string MakeCbsArchive(string windows, string work)
    {
        string log = MakeFile(work, "CbsPersist_123.log");
        string cabinet = Path.Combine(windows, @"Logs\CBS\CbsPersist_123.cab");
        Directory.CreateDirectory(Path.GetDirectoryName(cabinet)!);
        var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "makecab.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        start.ArgumentList.Add(log);
        start.ArgumentList.Add(cabinet);
        using var process = System.Diagnostics.Process.Start(start)!;
        process.WaitForExit();
        Assert(process.ExitCode == 0 && File.Exists(cabinet),
            $"makecab exited with {process.ExitCode}. {process.StandardError.ReadToEnd()} {process.StandardOutput.ReadToEnd()}");
        File.SetCreationTimeUtc(cabinet, DateTime.UtcNow.AddDays(-35));
        File.SetLastWriteTimeUtc(cabinet, DateTime.UtcNow.AddDays(-35));
        return cabinet;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateHardLinkW(string file, string existingFile, nint security);
}
