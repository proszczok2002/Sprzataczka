namespace Sprzataczka;

internal sealed record CleanupCategory(string Id, string Label, bool Default = false, string[]? Processes = null,
    bool Advanced = false);

internal sealed record CleanupTarget(string Path, bool Recursive = true, int MinimumDays = 0,
    Func<string, bool>? AcceptName = null, Func<string, bool>? ValidateFile = null, Func<string, bool>? IgnoreFolder = null);

internal sealed record CleanupLocations(string Local, string Roaming, string Windows, string ProgramData,
    string[]? AdditionalTempPaths = null)
{
    internal static CleanupLocations Current => new(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        [Environment.GetEnvironmentVariable("TEMP") ?? "", Environment.GetEnvironmentVariable("TMP") ?? ""]);
}

internal static class CleanupCatalog
{
    internal static readonly CleanupCategory[] Categories =
    [
        new("temp-user", "Tempy użytkownika .tmp i .temp (od 7 dni)", true),
        new("chrome", "Pamięć podręczna Chrome", true, ["chrome"]),
        new("edge", "Pamięć podręczna Edge", true, ["msedge"]),
        new("firefox", "Pamięć podręczna Firefoksa", true, ["firefox", "firefox-bin"]),
        new("brave", "Pamięć podręczna Brave", true, ["brave"]),
        new("thunderbird", "Pamięć podręczna Thunderbirda", true, ["thunderbird", "thunderbird-bin"]),
        new("vivaldi", "Pamięć podręczna Vivaldiego", false, ["vivaldi"]),
        new("opera", "Pamięć podręczna Opery i Opery GX", false, ["opera"]),
        new("chromium", "Pamięć podręczna Chromium", false, ["chrome", "chromium"]),
        new("discord", "Pamięć podręczna Discorda", false, ["Discord", "DiscordPTB", "DiscordCanary"]),
        new("steam", "Pamięć podręczna interfejsu Steam", false, ["steam", "steamwebhelper"]),
        new("graphics", "Pamięć podręczna grafiki (od 7 dni)"),
        new("developer", "Pamięć podręczna pobrań npm, pip i NuGet HTTP", Advanced: true),
        new("temp-user-full", "Stare pliki w tempach użytkownika (od 14 dni)", Advanced: true),
        new("temp-partial", "Stare niedokończone pliki w tempach (od 30 dni)", false,
            ["chrome", "msedge", "firefox", "firefox-bin", "brave", "opera", "vivaldi", "chromium", "thunderbird", "wget", "curl", "aria2c"], true),
        new("temp-windows", "Stare pliki w tempach Windows (od 14 dni)", false, ["setuphost", "setupprep", "dism", "dismhost", "TiWorker"], true),
        new("temp-packaged", "Tempy aplikacji ze Sklepu (od 14 dni)", Advanced: true),
        new("logs", "Stare logi serwisowe i zrzuty aplikacji (od 30 dni)", Advanced: true)
    ];

    private static readonly string[] ChromiumProfileCaches =
    [
        "Cache", "Code Cache", "GPUCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache",
        "GPUPersistentCache", @"Service Worker\ScriptCache"
    ];

    private static readonly string[] ChromiumSharedCaches =
        ["ShaderCache", "GrShaderCache", "GraphiteDawnCache", "DawnGraphiteCache", "DawnWebGPUCache"];

    private static readonly string[] MozillaCaches =
        ["cache2", "startupCache", "shader-cache", "jumpListCache", "thumbnails"];

    private static readonly HashSet<string> TempDataNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "History", "History-journal", "Visited Links", "Login Data", "Bookmarks", "Cookies", "Secure Preferences",
        "Preferences", "Local State", "prefs.js", "logins.json", "Inbox", "Sent", "Drafts", "Trash",
        "Outbox", "Unsent Messages", "Archive"
    };

    private static readonly HashSet<string> TempDataExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".db", ".db-wal", ".db-shm", ".sqlite", ".sqlite3", ".sqlite-wal", ".sqlite-shm", ".ldb",
        ".pst", ".ost", ".mbox", ".msf", ".eml", ".msg", ".evtx", ".etl",
        ".doc", ".docx", ".odt", ".xls", ".xlsx", ".ods", ".ppt", ".pptx", ".pdf", ".txt",
        ".zip", ".7z", ".rar", ".msi", ".msp"
    };

    private static readonly HashSet<string> TempDataFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "User Data", "Profiles", "Mail", "ImapMail", "LocalState", "RoamingState", "Local Storage",
        "IndexedDB", "Sessions", "Documents", "Downloads"
    };

    internal static IEnumerable<CleanupTarget> GetTargets(string id, CleanupLocations locations, Action<string> note)
    {
        string local = locations.Local;
        string roaming = locations.Roaming;
        string windows = locations.Windows;
        return id switch
        {
            "temp-user" => UserTemp(locations, note).Select(path => TempTarget(path, 7, IsTemp)),
            "temp-user-full" => UserTemp(locations, note).Select(path => TempTarget(path, 14)),
            "temp-partial" => UserTemp(locations, note).Select(path =>
                TempTarget(path, 30, IsPartial)),
            "temp-windows" => new[] { "Temp", "SystemTemp" }
                .Select(path => TempTarget(Path.Combine(windows, path), 14)),
            "temp-packaged" => ChildFolders(Path.Combine(local, "Packages"), note)
                .Select(path => TempTarget(Path.Combine(path, "TempState"), 14)),
            "chrome" => ChromeVariants(local, "Google", ["Chrome", "Chrome Beta", "Chrome Dev", "Chrome SxS", "Chrome for Testing"], note),
            "edge" => ChromeVariants(local, "Microsoft", ["Edge", "Edge Beta", "Edge Dev", "Edge SxS"], note),
            "brave" => ChromeVariants(local, "BraveSoftware", ["Brave-Browser", "Brave-Browser-Beta", "Brave-Browser-Nightly"], note),
            "vivaldi" => Chromium(Path.Combine(local, @"Vivaldi\User Data"), note),
            "chromium" => Chromium(Path.Combine(local, @"Chromium\User Data"), note),
            "opera" => from home in new[] { local, roaming }
                       from profile in new[] { "Opera Stable", "Opera GX Stable" }
                       from target in Chromium(Path.Combine(home, "Opera Software", profile), note, true)
                       select target,
            "firefox" => Mozilla(locations, @"Mozilla\Firefox", "Mozilla.Firefox_", note),
            "thunderbird" => Mozilla(locations, "Thunderbird", "MozillaThunderbird_", note),
            "discord" => from profile in new[] { "discord", "discordptb", "discordcanary" }
                         from cache in new[] { "Cache", "Code Cache", "GPUCache" }
                         select new CleanupTarget(Path.Combine(roaming, profile, cache)),
            "steam" => new[] { "Cache", "Code Cache", "GPUCache", "DawnCache" }
                .Select(cache => new CleanupTarget(Path.Combine(local, @"Steam\htmlcache", cache))),
            "graphics" => new[] { "D3DSCache", @"NVIDIA\DXCache", @"NVIDIA\GLCache", @"NVIDIA\VkCache",
                    @"AMD\DxCache", @"AMD\DxcCache", @"AMD\GLCache", @"AMD\VkCache", @"Intel\ShaderCache" }
                .Select(path => new CleanupTarget(Path.Combine(local, path), MinimumDays: 7)),
            "developer" => new[] { @"npm-cache\_cacache", @"pip\Cache", @"NuGet\v3-cache" }
                .Select(path => new CleanupTarget(Path.Combine(local, path), MinimumDays: 7)),
            "logs" =>
            [
                new(Path.Combine(windows, @"Logs\CBS"), false, 30, IsArchivedCbs,
                    file => !HasExtension(file, ".cab") || CabinetContents.IsCbsLogArchive(file)),
                new(Path.Combine(windows, @"Logs\DISM"), false, 30,
                    name => name.Equals("dism.log.bak", StringComparison.OrdinalIgnoreCase)),
                new(Path.Combine(local, "CrashDumps"), false, 30, name => HasExtension(name, ".dmp")),
                new(Path.Combine(local, @"Microsoft\Windows\WER\ReportArchive"), MinimumDays: 30),
                new(Path.Combine(locations.ProgramData, @"Microsoft\Windows\WER\ReportArchive"), MinimumDays: 30)
            ],
            _ => []
        };
    }

    private static CleanupTarget TempTarget(string path, int minimumDays, Func<string, bool>? acceptName = null) =>
        new(path, MinimumDays: minimumDays,
            AcceptName: name => !TempDataNames.Contains(name) && !TempDataExtensions.Contains(Path.GetExtension(name))
                && acceptName?.Invoke(name) != false,
            IgnoreFolder: TempDataFolders.Contains);

    private static HashSet<string> UserTemp(CleanupLocations locations, Action<string> note)
    {
        string localTemp = Path.Combine(locations.Local, "Temp");
        HashSet<string> roots = new(StringComparer.OrdinalIgnoreCase)
        {
            localTemp, Path.Combine(locations.Roaming, "Temp"), Path.GetFullPath(@"..\LocalLow\Temp", locations.Local)
        };
        foreach (string value in locations.AdditionalTempPaths ?? [])
        {
            if (string.IsNullOrWhiteSpace(value) || roots.Contains(value))
                continue;
            try
            {
                if (CleanupPaths.IsLocalAbsolute(value))
                {
                    string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
                    string name = Path.GetFileName(path);
                    if (roots.Contains(path) || roots.Any(root => CleanupPaths.IsBelow(path, root)))
                        continue;
                    if (name.Equals("Temp", StringComparison.OrdinalIgnoreCase) || name.Equals("Tmp", StringComparison.OrdinalIgnoreCase))
                    {
                        roots.Add(path);
                        continue;
                    }
                }
                note($"{value} — " + UiText.T("niestandardowy TEMP lub TMP nie wskazuje na katalog o nazwie Temp albo Tmp.",
                    "the custom TEMP or TMP path does not point to a folder named Temp or Tmp."));
            }
            catch (Exception ex) when (CleanupPaths.IsFileError(ex))
            {
                note($"{value} — {ex.Message}");
            }
        }
        return roots;
    }

    private static IEnumerable<CleanupTarget> ChromeVariants(string local, string publisher, string[] products,
        Action<string> note) => products.SelectMany(product => Chromium(Path.Combine(local, publisher, product, "User Data"), note));

    private static IEnumerable<CleanupTarget> Chromium(string root, Action<string> note, bool rootIsProfile = false)
    {
        foreach (string cache in ChromiumSharedCaches)
            yield return new(Path.Combine(root, cache));

        IEnumerable<string> profiles = rootIsProfile
            ? [root, .. ChildFolders(root, note).Where(IsChromiumProfile)]
            : ChildFolders(root, note).Where(IsChromiumProfile);

        foreach (string profile in profiles)
        foreach (string cache in ChromiumProfileCaches)
            yield return new(Path.Combine(profile, cache));
    }

    private static bool IsChromiumProfile(string path)
    {
        string name = System.IO.Path.GetFileName(path);
        return name.Equals("Default", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Guest Profile", StringComparison.OrdinalIgnoreCase)
            || name.Equals("System Profile", StringComparison.OrdinalIgnoreCase)
            || (name.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(name.AsSpan(8), out _))
            || File.Exists(Path.Combine(path, "Preferences"));
    }

    private static IEnumerable<CleanupTarget> Mozilla(CleanupLocations locations, string name, string packagePrefix,
        Action<string> note)
    {
        List<(string Local, string Roaming)> roots =
        [
            (Path.Combine(locations.Local, name), Path.Combine(locations.Roaming, name))
        ];
        foreach (string package in ChildFolders(Path.Combine(locations.Local, "Packages"), note)
                     .Where(path => Path.GetFileName(path).StartsWith(packagePrefix, StringComparison.OrdinalIgnoreCase)
                         || (name == "Thunderbird" && Path.GetFileName(path).StartsWith("Mozilla.Thunderbird_", StringComparison.OrdinalIgnoreCase))))
        {
            roots.Add((Path.Combine(package, @"LocalCache\Local", name), Path.Combine(package, @"LocalCache\Roaming", name)));
        }

        HashSet<string> profiles = new(StringComparer.OrdinalIgnoreCase);
        foreach ((string local, string roaming) in roots)
        {
            profiles.UnionWith(ChildFolders(Path.Combine(local, "Profiles"), note));
            profiles.UnionWith(ChildFolders(Path.Combine(roaming, "Profiles"), note));
            foreach (string profile in MozillaRegisteredProfiles(local, roaming, note))
                profiles.Add(profile);
        }
        foreach (string profile in profiles)
        foreach (string cache in MozillaCaches)
            yield return new(Path.Combine(profile, cache));

        if (name == "Thunderbird")
        {
            foreach (string profile in profiles)
                yield return new(Path.Combine(profile, "minidumps"), false, 30,
                    file => HasExtension(file, ".dmp") || HasExtension(file, ".extra"));
        }
    }

    private static List<string> MozillaRegisteredProfiles(string local, string roaming, Action<string> note)
    {
        string ini = Path.Combine(roaming, "profiles.ini");
        List<string> profiles = [];
        try
        {
            if (!File.Exists(ini) || !CleanupPaths.HasPlainAncestors(ini) || new FileInfo(ini).Length > 1024 * 1024)
                return profiles;
            bool isProfile = false;
            bool? relative = null;
            string? path = null;
            foreach (string line in File.ReadLines(ini).Append("[End]"))
            {
                string value = line.Trim();
                if (value.StartsWith('['))
                {
                    if (isProfile && relative.HasValue && !string.IsNullOrWhiteSpace(path))
                    {
                        if (relative.Value && !Path.IsPathRooted(path))
                        {
                            foreach (string root in new[] { local, roaming })
                            {
                                string candidate = Path.GetFullPath(path, root);
                                if (CleanupPaths.IsBelow(candidate, root))
                                    profiles.Add(candidate);
                            }
                        }
                        else if (!relative.Value && CleanupPaths.IsLocalAbsolute(path) &&
                                 File.Exists(Path.Combine(path, "prefs.js")))
                        {
                            profiles.Add(Path.GetFullPath(path));
                        }
                    }
                    isProfile = value.StartsWith("[Profile", StringComparison.OrdinalIgnoreCase);
                    relative = null;
                    path = null;
                }
                else if (value.StartsWith("IsRelative=", StringComparison.OrdinalIgnoreCase))
                    relative = value[11..].Trim() switch { "1" => true, "0" => false, _ => null };
                else if (value.StartsWith("Path=", StringComparison.OrdinalIgnoreCase))
                    path = value[5..].Trim();
            }
        }
        catch (Exception ex) when (CleanupPaths.IsFileError(ex))
        {
            note($"{ini} — {ex.Message}");
        }
        return profiles;
    }

    private static string[] ChildFolders(string root, Action<string> note)
    {
        try
        {
            if (!CleanupPaths.HasPlainAncestors(root))
                return [];
            return Directory.EnumerateDirectories(root, "*", SearchOption.TopDirectoryOnly)
                .Where(path => (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0).ToArray();
        }
        catch (Exception ex) when (ex is DirectoryNotFoundException or FileNotFoundException) { return []; }
        catch (Exception ex) when (CleanupPaths.IsFileError(ex))
        {
            note($"{root} — {ex.Message}");
            return [];
        }
    }

    private static bool IsTemp(string file) => HasExtension(file, ".tmp") || HasExtension(file, ".temp");

    private static bool IsPartial(string file) => HasExtension(file, ".part") || HasExtension(file, ".crdownload")
        || HasExtension(file, ".partial") || HasExtension(file, ".download");

    private static bool IsArchivedCbs(string file) => file.StartsWith("CbsPersist_", StringComparison.OrdinalIgnoreCase)
        && (HasExtension(file, ".cab") || HasExtension(file, ".log"));

    private static bool HasExtension(string file, string extension) =>
        string.Equals(Path.GetExtension(file), extension, StringComparison.OrdinalIgnoreCase);
}
