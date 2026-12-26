using System.Diagnostics;

namespace Sprzataczka;

internal sealed record CleanupCandidate(CleanupCategory Category, string Path, FileStamp Stamp, bool Directory = false);
internal sealed record ScanResult(IReadOnlyList<CleanupCandidate> Candidates, IReadOnlyList<string> Roots,
    IReadOnlyList<string> Notes, int NoteCount, IReadOnlyList<string> Warnings);
internal sealed record CleanupProgress(int Done, int Total, string Activity);
internal sealed record CleanupResult(IReadOnlyList<CleanupCandidate> Removed, long Bytes, int DirectoryCount,
    IReadOnlyList<string> Notes, int NoteCount, IReadOnlyList<string> Warnings)
{
    internal int Count => Removed.Count;
}

internal sealed class CleanupNotes
{
    private readonly List<string> messages = [];
    private readonly Dictionary<string, int> warnings = new(StringComparer.Ordinal);
    internal IReadOnlyList<string> Messages => messages;
    internal int Count => messages.Count;
    internal string[] Warnings => warnings.Select(pair => pair.Value == 1 ? pair.Key :
        UiText.T($"{pair.Key} Liczba zdarzeń: {pair.Value:N0}.", $"{pair.Key} Occurrences: {pair.Value:N0}.")).ToArray();

    internal void Add(string message)
    {
        messages.Add(message);
        CountWarning(UiText.T("Część lokalizacji pominięto podczas analizy.", "Some locations were skipped during scanning."));
    }

    internal void Warn(string reason, string context, string? detail = null)
    {
        CountWarning(reason);
        messages.Add($"{context} — {reason}" + (detail is null || detail == reason ? "" : $" {detail}"));
    }

    internal void Failure(string path, Exception error) => Warn(CleanupPaths.FailureReason(error), path, error.Message);

    private void CountWarning(string reason) => warnings[reason] = warnings.GetValueOrDefault(reason) + 1;
}

internal sealed class CleanupEngine(CleanupLocations locations, string installation, Func<string, bool> isRunning)
{
    internal static CleanupEngine ForCurrentUser() =>
        new(CleanupLocations.Current, AppContext.BaseDirectory, IsRunning);

    internal ScanResult Scan(IReadOnlySet<string> selection, int age, CancellationToken token,
        IProgress<CleanupProgress>? progress = null, bool includeEmpty = false)
    {
        CleanupNotes notes = new();
        List<CleanupCandidate> files = [];
        List<string> roots = [];
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> protectedRoots = new(StringComparer.OrdinalIgnoreCase);
        List<(string Path, CleanupCategory Category, long Cutoff)> scannedDirectories = [];
        DateTime now = DateTime.UtcNow;

        var selected = CleanupCatalog.Categories.Where(category => selection.Contains(category.Id)).ToArray();
        for (int i = 0; i < selected.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            CleanupCategory category = selected[i];
            progress?.Report(new(i, selected.Length, UiText.Get(category.Label)));
            if (RunningProcess(category) is string process)
            {
                string reason = OpenApplicationWarning(category, process);
                notes.Warn(reason, UiText.T("Pominięta kategoria", "Skipped category"));
                continue;
            }

            foreach (CleanupTarget target in CleanupCatalog.GetTargets(category.Id, locations, notes.Add))
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    if (!CleanupPaths.HasPlainAncestors(target.Path))
                    {
                        notes.Warn(UiText.T("Pominięto dowiązanie lub lokalizację poza dyskiem lokalnym.",
                            "A link or a location outside a local drive was skipped."), target.Path);
                        continue;
                    }
                    string root = Path.GetFullPath(target.Path);
                    if (IsInstallation(root))
                        continue;
                    roots.Add($"{UiText.Get(category.Label)} — {root}");
                    protectedRoots.Add(root);
                    long cutoff = now.AddDays(-Math.Max(age, target.MinimumDays)).ToFileTimeUtc();
                    ScanTarget(root, target, category, cutoff, files, seen, notes, token,
                        includeEmpty ? scannedDirectories : null);
                }
                catch (Exception ex) when (ex is DirectoryNotFoundException or FileNotFoundException) { }
                catch (Exception ex) when (CleanupPaths.IsFileError(ex))
                {
                    notes.Failure(target.Path, ex);
                }
            }
        }
        if (includeEmpty)
            PlanEmptyDirectories(files, scannedDirectories, protectedRoots, now.AddDays(-7).ToFileTimeUtc(), notes, token);

        progress?.Report(new(selected.Length, selected.Length, UiText.T("Przygotowanie podglądu", "Preparing preview")));

        return new(files, roots.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), notes.Messages, notes.Count, notes.Warnings);
    }

    private void ScanTarget(string root, CleanupTarget target, CleanupCategory category, long cutoff,
        List<CleanupCandidate> files, HashSet<string> seen, CleanupNotes notes, CancellationToken token,
        List<(string Path, CleanupCategory Category, long Cutoff)>? scannedDirectories)
    {
        Stack<string> folders = new();
        folders.Push(root);
        while (folders.TryPop(out string? folder))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(folder))
                {
                    token.ThrowIfCancellationRequested();
                    if (IsInstallation(entry))
                        continue;
                    try
                    {
                        FileAttributes attributes = File.GetAttributes(entry);
                        if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0)
                        {
                            notes.Warn(UiText.T("Pominięto dowiązanie lub plik offline.", "A link or an offline file was skipped."), entry);
                            continue;
                        }
                        if ((attributes & FileAttributes.Directory) != 0)
                        {
                            if (target.Recursive && CleanupPaths.IsBelow(entry, root)
                                && target.IgnoreFolder?.Invoke(Path.GetFileName(entry)) != true)
                            {
                                folders.Push(entry);
                                scannedDirectories?.Add((entry, category, cutoff));
                            }
                            continue;
                        }
                        if (target.AcceptName?.Invoke(Path.GetFileName(entry)) == false
                            || File.GetLastWriteTimeUtc(entry).ToFileTimeUtc() > cutoff || !seen.Add(entry))
                            continue;
                        if (!CleanupPaths.CanRemove(attributes))
                        {
                            notes.Warn(UiText.T("Plik ma atrybut chroniony, na przykład tylko do odczytu.",
                                "The file has a protected attribute, such as read-only."), entry);
                            continue;
                        }

                        FileStamp stamp = CheckedFile.Snapshot(entry);
                        if (Math.Max(stamp.LastWrite, stamp.Created) > cutoff)
                            continue;
                        if (target.ValidateFile?.Invoke(entry) == false)
                        {
                            notes.Warn(UiText.T("Nie udało się potwierdzić zawartości archiwum CBS.",
                                "The CBS archive contents could not be verified."), entry);
                            continue;
                        }
                        files.Add(new(category, entry, stamp));
                    }
                    catch (Exception ex) when (CleanupPaths.IsFileError(ex))
                    {
                        notes.Failure(entry, ex);
                    }
                }
            }
            catch (Exception ex) when (CleanupPaths.IsFileError(ex))
            {
                notes.Failure(folder, ex);
            }
        }
    }

    private static void PlanEmptyDirectories(List<CleanupCandidate> files,
        List<(string Path, CleanupCategory Category, long Cutoff)> directories,
        HashSet<string> roots, long minimumCutoff, CleanupNotes notes, CancellationToken token)
    {
        HashSet<string> planned = files.Select(file => file.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var directory in directories.OrderByDescending(item => item.Path.Length))
        {
            token.ThrowIfCancellationRequested();
            if (planned.Contains(directory.Path) || roots.Contains(directory.Path))
                continue;
            try
            {
                if (!CleanupPaths.HasPlainAncestors(directory.Path) ||
                    !Directory.EnumerateFileSystemEntries(directory.Path).All(planned.Contains))
                    continue;
                FileStamp stamp = CheckedFile.Snapshot(directory.Path, true);
                if (Math.Max(stamp.Created, stamp.LastWrite) > Math.Min(minimumCutoff, directory.Cutoff))
                    continue;
                files.Add(new(directory.Category, directory.Path, stamp, true));
                planned.Add(directory.Path);
            }
            catch (Exception ex) when (CleanupPaths.IsFileError(ex))
            {
                notes.Failure(directory.Path, ex);
            }
        }
    }

    internal CleanupResult Clean(ScanResult plan, IProgress<CleanupProgress>? progress = null)
    {
        CleanupNotes notes = new();
        List<CleanupCandidate> removed = [];
        int directories = 0;
        int attempted = 0;
        long bytes = 0;
        var notify = Stopwatch.StartNew();
        var filesThenDirectories = plan.Candidates.GroupAdjacentForRemoval();
        foreach (var category in filesThenDirectories)
        {
            string label = UiText.Get(category.Category.Label);
            progress?.Report(new(attempted, plan.Candidates.Count, label));
            if (RunningProcess(category.Category) is string process)
            {
                ReportRemaining(0, process);
                attempted += category.Items.Count;
                continue;
            }
            var processCheck = Stopwatch.StartNew();
            int previous = attempted;
            for (int index = 0; index < category.Items.Count; index++)
            {
                CleanupCandidate file = category.Items[index];
                if (category.Category.Processes is not null && processCheck.ElapsedMilliseconds >= 250)
                {
                    if (RunningProcess(category.Category) is string reopened)
                    {
                        ReportRemaining(index, reopened);
                        break;
                    }
                    processCheck.Restart();
                }
                try
                {
                    CheckedFile.Delete(file.Path, file.Stamp, file.Directory);
                    if (file.Directory)
                        directories++;
                    else
                        bytes += file.Stamp.Size;
                    removed.Add(file);
                }
                catch (Exception ex) when (CleanupPaths.IsFileError(ex))
                {
                    notes.Failure(file.Path, ex);
                }
                attempted++;
                if (notify.ElapsedMilliseconds >= 125)
                {
                    progress?.Report(new(attempted, plan.Candidates.Count, label));
                    notify.Restart();
                }
            }
            attempted = previous + category.Items.Count;

            void ReportRemaining(int index, string processName)
            {
                string reason = OpenApplicationWarning(category.Category, processName);
                for (; index < category.Items.Count; index++)
                    notes.Warn(reason, category.Items[index].Path);
            }
        }
        progress?.Report(new(attempted, plan.Candidates.Count, UiText.T("Przygotowanie raportu", "Preparing report")));
        return new(removed, bytes, directories, notes.Messages, notes.Count, notes.Warnings);
    }

    private bool IsInstallation(string path) =>
        path.Equals(Path.TrimEndingDirectorySeparator(installation), StringComparison.OrdinalIgnoreCase) ||
        CleanupPaths.IsBelow(path, installation);

    private string? RunningProcess(CleanupCategory category) => category.Processes?.FirstOrDefault(isRunning);

    private static string OpenApplicationWarning(CleanupCategory category, string process) =>
        UiText.T($"{UiText.Get(category.Label)}. Działa proces {process}.exe. Zamknij aplikację, także w tle, i ponów analizę.",
            $"{UiText.Get(category.Label)}. {process}.exe is running. Close the app, including in the background, and scan again.");

    private static bool IsRunning(string name)
    {
        Process[] processes = Process.GetProcessesByName(name);
        foreach (Process process in processes)
            process.Dispose();
        return processes.Length > 0;
    }
}

internal static class RemovalOrder
{
    internal static IEnumerable<(CleanupCategory Category, List<CleanupCandidate> Items)> GroupAdjacentForRemoval(
        this IReadOnlyList<CleanupCandidate> candidates)
    {
        foreach (var group in candidates.Where(item => !item.Directory).GroupBy(item => item.Category))
            yield return (group.Key, group.ToList());

        // The scan appends folders in child-to-parent order, including across category boundaries.
        List<CleanupCandidate> batch = [];
        foreach (var item in candidates.Where(item => item.Directory))
        {
            if (batch.Count > 0 && batch[0].Category != item.Category)
            {
                yield return (batch[0].Category, batch);
                batch = [];
            }
            batch.Add(item);
        }
        if (batch.Count > 0)
            yield return (batch[0].Category, batch);
    }
}
