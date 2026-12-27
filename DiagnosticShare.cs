using System.Text.RegularExpressions;
using static Sprzataczka.UiText;

namespace Sprzataczka;

internal static class DiagnosticShare
{
    private static readonly Regex Header = new(@"^Sprzątaczka (?<app>[0-9]{1,6}(?:\.[0-9]{1,6}){1,3}) \| (?<windows>[0-9]{1,6}(?:\.[0-9]{1,6}){1,3})$",
        RegexOptions.CultureInvariant);
    private static readonly Regex Progress = new(@": (?<value>[0-9]{1,3})%$", RegexOptions.CultureInvariant);
    private static readonly Regex ErrorCode = new(@"\b0x[0-9A-Fa-f]{8}\b", RegexOptions.CultureInvariant);
    private static readonly (string Polish, string English, string Label)[] Operations =
    [
        ("Trwa analiza plików", "Scanning files", "File scan"),
        ("Czyszczenie wybranych plików", "Cleaning selected files", "File cleanup"),
        ("Analiza plików systemowych", "Analyzing system files", "Disk Cleanup scan"),
        ("Czyszczenie plików systemowych", "Cleaning system files", "Disk Cleanup"),
        ("Analiza magazynu WinSxS", "Analyzing the WinSxS component store", "DISM analysis"),
        ("Czyszczenie magazynu WinSxS", "Cleaning the WinSxS component store", "DISM cleanup"),
        ("Czyszczenie cache aktualizacji", "Cleaning the update cache", "Delivery Optimization"),
        ("Odczyt punktów przywracania", "Reading restore points", "Restore points"),
        ("Pobieranie aktualizacji Sprzątaczki", "Downloading the Sprzątaczka update", "App update")
    ];

    internal static void Open(Form owner, string portableFolder, string theme)
    {
        string title = T("Wyślij logi na GitHub", "Send logs to GitHub");
        string diagnostics = Path.GetFullPath(Path.Combine(portableFolder, "diagnostyka"));
        try
        {
            string? latest = Directory.Exists(diagnostics)
                ? Directory.EnumerateFiles(diagnostics, "sprzataczka-*.log").Max(StringComparer.OrdinalIgnoreCase) : null;
            string? summary = null;
            if (latest is not null)
            {
                using var chooseLog = new OpenFileDialog
                {
                    Title = T("Wybierz log sprzątania", "Choose a cleanup log"),
                    Filter = T("Logi Sprzątaczki|sprzataczka-*.log", "Sprzątaczka logs|sprzataczka-*.log"),
                    InitialDirectory = diagnostics, FileName = Path.GetFileName(latest), CheckFileExists = true
                };
                if (chooseLog.ShowDialog(owner) != DialogResult.OK)
                    return;

                string path = Path.GetFullPath(chooseLog.FileName);
                if (!string.Equals(Path.GetDirectoryName(path), diagnostics, StringComparison.OrdinalIgnoreCase) ||
                    !Path.GetFileName(path).StartsWith("sprzataczka-", StringComparison.OrdinalIgnoreCase) ||
                    !Path.GetExtension(path).Equals(".log", StringComparison.OrdinalIgnoreCase) || !CleanupPaths.HasPlainAncestors(path))
                    throw new IOException(T("Wybierz log z folderu diagnostyka obok Sprzątaczki.",
                        "Choose a log from the diagnostic folder beside Sprzątaczka."));
                summary = MakeSummary(File.ReadLines(path));
            }

            string notice = summary is null
                ? T("Brak zapisanych logów. Możesz otworzyć pusty formularz i opisać problem na GitHubie.",
                    "There are no saved logs. You can open a blank form and describe the problem on GitHub.")
                : T("Sprawdź podsumowanie przed otwarciem formularza. Zgłoszenie będzie publiczne po zatwierdzeniu go na GitHubie.",
                    "Review the summary before opening the form. The issue will be public after you submit it on GitHub.");
            using var preview = new ThemedPrompt(title, notice, theme,
                T("&Otwórz zgłoszenie", "&Open issue"), summary, T("Podsumowanie diagnostyki", "Diagnostic summary"));
            if (preview.ShowDialog(owner) == DialogResult.Yes)
                SystemTools.OpenUri(IssueDraft(summary));
        }
        catch (Exception ex) when (CleanupPaths.IsFileError(ex))
        {
            using var error = new ThemedPrompt(title, ex.Message, theme);
            error.ShowDialog(owner);
        }
    }

    internal static string MakeSummary(IEnumerable<string> log)
    {
        string? app = null, windows = null, operation = null;
        int? progress = null;
        bool reportWritten = false, inUse = false, denied = false;
        HashSet<string> codes = new(StringComparer.OrdinalIgnoreCase);
        foreach (string line in log)
        {
            int separator = line.IndexOf("  ", StringComparison.Ordinal);
            if (separator < 0)
                continue;
            string message = line[(separator + 2)..];
            if (app is null && Header.Match(message) is { Success: true } version)
            {
                app = version.Groups["app"].Value;
                windows = version.Groups["windows"].Value;
            }
            if (operation is null)
                foreach (var item in Operations)
                    if (message.StartsWith(item.Polish, StringComparison.Ordinal) || message.StartsWith(item.English, StringComparison.Ordinal))
                    {
                        operation = T(item.Polish, item.Label);
                        break;
                    }
            if (Progress.Match(message) is { Success: true } percent && int.TryParse(percent.Groups["value"].Value, out int value) && value <= 100)
                progress = value;
            reportWritten |= message.StartsWith("Report: ", StringComparison.Ordinal);
            inUse |= message.Contains("Inny proces ma otwarty plik", StringComparison.Ordinal) ||
                message.Contains("Another process has the file open", StringComparison.Ordinal);
            denied |= message.Contains("Windows odmówił dostępu", StringComparison.Ordinal) ||
                message.Contains("Windows denied access", StringComparison.Ordinal);
            // Only recognize codes in the program's Windows command result, not in paths or arbitrary text.
            if (codes.Count < 4 && (message.StartsWith("Narzędzie Windows zwróciło błąd ", StringComparison.Ordinal) ||
                message.StartsWith("The Windows tool returned error ", StringComparison.Ordinal)) && ErrorCode.Match(message) is { Success: true } code)
                codes.Add(code.Value);
        }

        List<string> summary = [];
        if (app is not null) summary.Add($"Sprzątaczka {app} | Windows {windows}");
        if (operation is not null) summary.Add(T($"Operacja: {operation}", $"Operation: {operation}"));
        if (progress is int last) summary.Add(T($"Ostatni postęp: {last}%", $"Last progress: {last}%"));
        if (reportWritten) summary.Add(T("Raport zapisano lokalnie.", "A local report was written."));
        if (inUse) summary.Add(T("Część plików była zajęta.", "Some files were in use."));
        if (denied) summary.Add(T("Windows odmówił dostępu do części pozycji.", "Windows denied access to some items."));
        if (codes.Count > 0) summary.Add(T($"Kody błędów Windows: {string.Join(", ", codes)}",
            $"Windows error codes: {string.Join(", ", codes)}"));
        return summary.Count > 0 ? string.Join(Environment.NewLine, summary) : T(
            "Brak rozpoznanych danych diagnostycznych.", "The log did not contain recognized diagnostic fields.");
    }

    internal static string IssueDraft(string? summary)
    {
        string title = T("Problem ze Sprzątaczką", "Sprzątaczka issue");
        string body = T("## Opis problemu\n\nCo zrobiłeś i jaki był wynik?\n", "## Problem description\n\nWhat did you do, and what happened?\n");
        if (summary is not null)
            body += T("\n## Podsumowanie diagnostyki\n\n", "\n## Diagnostic summary\n\n") + $"```text\n{summary}\n```\n";
        return $"{UpdateService.Repository}/issues/new?title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}";
    }
}
