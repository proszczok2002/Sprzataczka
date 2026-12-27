using System.Diagnostics;
using System.IO.Compression;
using static Sprzataczka.UiText;

namespace Sprzataczka;

internal static class DiagnosticShare
{
    internal const string Recipient = "rosiejkarobert@gmail.com";

    internal static void Open(Form owner, string portableFolder, string theme)
    {
        string title = T("Wyślij logi", "Send logs");
        string diagnostics = Path.Combine(portableFolder, "diagnostyka");
        try
        {
            string? latest = Directory.Exists(diagnostics)
                ? Directory.EnumerateFiles(diagnostics, "sprzataczka-*.log").Max(StringComparer.OrdinalIgnoreCase) : null;
            if (latest is null)
            {
                Show(T("Brak logów diagnostycznych. Uruchom analizę lub czyszczenie, żeby utworzyć log.",
                    "There are no diagnostic logs. Run a scan or cleanup to create one."));
                return;
            }

            using var chooseLog = new OpenFileDialog
            {
                Title = T("Wybierz log sprzątania", "Choose a cleanup log"),
                Filter = T("Logi Sprzątaczki|sprzataczka-*.log", "Sprzątaczka logs|sprzataczka-*.log"),
                InitialDirectory = diagnostics, FileName = Path.GetFileName(latest), CheckFileExists = true
            };
            if (chooseLog.ShowDialog(owner) != DialogResult.OK)
                return;

            using var save = new SaveFileDialog
            {
                Title = T("Zapisz paczkę z logiem i raportem", "Save the log and report package"),
                Filter = T("Archiwum ZIP (*.zip)|*.zip", "ZIP archive (*.zip)|*.zip"),
                InitialDirectory = portableFolder, DefaultExt = "zip", AddExtension = true,
                FileName = $"Sprzataczka-diagnostyka-{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.zip"
            };
            if (save.ShowDialog(owner) != DialogResult.OK)
                return;

            CreateZip(portableFolder, chooseLog.FileName, save.FileName);
            string fileName = Path.GetFileName(save.FileName);
            using var openMail = new ThemedPrompt(title, T(
                $"Zapisano {fileName}. Log i raport mogą zawierać nazwy i ścieżki z Twojego konta. Sprawdź paczkę przed wysłaniem. Szkic będzie zaadresowany do {Recipient}. Dołącz ZIP w poczcie.",
                $"Saved {fileName}. The log and report may contain names and paths from your account. Review the package before sending. The draft will be addressed to {Recipient}. Attach the ZIP in your mail app."),
                theme, T("&Otwórz pocztę", "&Open mail"));
            if (openMail.ShowDialog(owner) != DialogResult.Yes)
                return;

            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            using var explorer = Process.Start(new ProcessStartInfo(Path.Combine(windows, "explorer.exe"))
            {
                Arguments = $"/select,\"{save.FileName}\"", UseShellExecute = false
            });
            try { SystemTools.OpenUri(MailDraft(fileName)); }
            catch (Exception ex) when (CleanupPaths.IsFileError(ex))
            {
                Show(T($"Paczka została zapisana. Nie udało się otworzyć poczty. Wyślij ZIP ręcznie do {Recipient}.",
                    $"The package was saved. Could not open your mail app. Send the ZIP to {Recipient} manually.")
                    + Environment.NewLine + ex.Message);
            }
        }
        catch (Exception ex) when (CleanupPaths.IsFileError(ex))
        {
            Show(ex.Message);
        }

        void Show(string message)
        {
            using var prompt = new ThemedPrompt(title, message, theme);
            prompt.ShowDialog(owner);
        }
    }

    internal static void CreateZip(string portableFolder, string log, string output)
    {
        string diagnostics = Path.GetFullPath(Path.Combine(portableFolder, "diagnostyka"));
        string logPath = Path.GetFullPath(log);
        string outputPath = Path.GetFullPath(output);
        if (!string.Equals(Path.GetDirectoryName(logPath), diagnostics, StringComparison.OrdinalIgnoreCase) ||
            !Path.GetFileName(logPath).StartsWith("sprzataczka-", StringComparison.OrdinalIgnoreCase) ||
            !Path.GetExtension(logPath).Equals(".log", StringComparison.OrdinalIgnoreCase) || !CleanupPaths.HasPlainAncestors(logPath))
            throw new IOException(T("Wybierz log z folderu diagnostyka obok Sprzątaczki.",
                "Choose a log from the diagnostic folder beside Sprzątaczka."));
        if (!Path.GetExtension(outputPath).Equals(".zip", StringComparison.OrdinalIgnoreCase))
            throw new IOException(T("Paczka musi mieć rozszerzenie .zip.", "The package must have a .zip extension."));

        const string reportMarker = "  Report: ";
        string? reportPath = null;
        foreach (string line in File.ReadLines(logPath))
        {
            int marker = line.IndexOf(reportMarker, StringComparison.Ordinal);
            if (marker < 0)
                continue;
            string name = line[(marker + reportMarker.Length)..];
            if (!name.StartsWith("raport-", StringComparison.OrdinalIgnoreCase) ||
                !name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                continue;
            string candidate = Path.Combine(portableFolder, "raporty", name);
            if (File.Exists(candidate) && CleanupPaths.HasPlainAncestors(candidate))
                reportPath = candidate;
        }

        string temporary = Path.Combine(Path.GetDirectoryName(outputPath)!, $"diagnostyka-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var zip = ZipFile.Open(temporary, ZipArchiveMode.Create))
            {
                zip.CreateEntryFromFile(logPath, Path.GetFileName(logPath));
                if (reportPath is not null)
                    zip.CreateEntryFromFile(reportPath, Path.GetFileName(reportPath));
            }
            File.Move(temporary, outputPath, true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (CleanupPaths.IsFileError(ex)) { }
        }
    }

    internal static string MailDraft(string fileName)
    {
        string subject = T("Sprzątaczka — logi diagnostyczne", "Sprzątaczka — diagnostic logs");
        string body = T($"Opis problemu:\r\n\r\nDołączam paczkę {fileName}.",
            $"Problem description:\r\n\r\nI'm attaching {fileName}.");
        return $"mailto:{Recipient}?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(body)}";
    }
}
