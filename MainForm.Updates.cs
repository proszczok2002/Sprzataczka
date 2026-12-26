using System.Globalization;
using System.Runtime.InteropServices;
using static Sprzataczka.UiText;

namespace Sprzataczka;

internal sealed partial class MainForm
{
    private readonly UpdateService? updates;
    private Button cancelUpdate = null!;
    private CancellationTokenSource? updateDownload;
    private bool checkingForUpdates;
    private bool restartingForUpdate;
    private Version? lastOfferedUpdate;

    private string UpdateCheckPath => Path.Combine(portableFolder, "aktualizacje.txt");

    private DateTimeOffset? ReadUpdateCheck()
    {
        try
        {
            var file = new FileInfo(UpdateCheckPath);
            if (file.Exists && file.Length <= 128 &&
                DateTimeOffset.TryParseExact(File.ReadAllText(file.FullName), "O", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTimeOffset checkedAt))
                return checkedAt;
        }
        catch (Exception ex) when (CleanupPaths.IsFileError(ex)) { }
        return null;
    }

    private void SaveUpdateCheck()
    {
        string temporary = $"{UpdateCheckPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporary, DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
            File.Move(temporary, UpdateCheckPath, overwrite: true);
        }
        catch (Exception ex) when (CleanupPaths.IsFileError(ex)) { }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (CleanupPaths.IsFileError(ex)) { }
        }
    }

    private async Task CheckAtStartupAsync()
    {
        ReleaseUpdate? update = await CheckForUpdateAsync(this, automatic: true);
        if (update is null)
            return;
        while (!IsDisposed && !Disposing && (busy || !IsWindowEnabled(Handle)))
            await Task.Delay(350);
        if (!IsDisposed && !Disposing && preferences.AutomaticUpdates && lastOfferedUpdate != update.Version &&
            OfferUpdate(this, update))
            await InstallUpdateAsync(update);
    }

    private async Task<ReleaseUpdate?> CheckManuallyAsync(Form owner)
    {
        ReleaseUpdate? update = await CheckForUpdateAsync(owner, automatic: false);
        return !owner.IsDisposed && update is not null && OfferUpdate(owner, update) ? update : null;
    }

    private async Task<ReleaseUpdate?> CheckForUpdateAsync(Form owner, bool automatic)
    {
        if (updates is null || IsDisposed)
            return null;
        if (checkingForUpdates)
        {
            if (!automatic)
                ShowUpdateMessage(owner, T("Sprawdzanie aktualizacji już trwa.", "An update check is already in progress."));
            return null;
        }

        checkingForUpdates = true;
        try
        {
            ReleaseUpdate? update = await updates.CheckAsync();
            if (IsDisposed)
                return null;
            SaveUpdateCheck();
            if (!automatic && !owner.IsDisposed && update is null)
                ShowUpdateMessage(owner, T("Masz aktualną wersję Sprzątaczki.", "You have the latest version of Sprzątaczka."));
            return update;
        }
        catch (Exception ex) when (IsUpdateError(ex))
        {
            if (!automatic && !owner.IsDisposed)
                ShowUpdateMessage(owner, T("Nie udało się sprawdzić aktualizacji na GitHubie. Spróbuj ponownie później.",
                    "Could not check for updates on GitHub. Try again later.") + Environment.NewLine + ex.Message);
            return null;
        }
        finally { checkingForUpdates = false; }
    }

    private bool OfferUpdate(Form owner, ReleaseUpdate update)
    {
        lastOfferedUpdate = update.Version;
        string version = UpdateService.DisplayVersion(update.Version);
        string notes = update.NotesFor(preferences.Language);
        if (notes.Length == 0)
            notes = T("Wydawca nie dodał opisu zmian.", "The publisher did not include release notes.");
        using var dialog = new ThemedPrompt(T($"Dostępna Sprzątaczka {version}", $"Sprzątaczka {version} is available"),
            T("Pobrać i zainstalować aktualizację? Sprzątaczka uruchomi się ponownie.",
                "Download and install the update? Sprzątaczka will restart."),
            preferences.Theme, T("&Tak, aktualizuj", "&Yes, update"), notes);
        if (dialog.ShowDialog(owner) != DialogResult.Yes)
            return false;
        if (preferences.Categories.ToHashSet(StringComparer.Ordinal).SetEquals(categories.Where(pair => pair.Value.Checked).Select(pair => pair.Key))
            && preferences.MinimumDays == (int)days.Value && preferences.EmptyFolders == emptyFolders.Checked)
            return true;
        using var unsaved = new ThemedPrompt(T("Niezapisany zakres", "Unsaved scope"),
            T("Zakres czyszczenia został zmieniony. Zaktualizować program bez zapisywania tych zmian?",
                "The cleanup scope has changed. Update without saving those changes?"), preferences.Theme, T("&Tak", "&Yes"));
        return unsaved.ShowDialog(owner) == DialogResult.Yes;
    }

    private async Task InstallUpdateAsync(ReleaseUpdate update)
    {
        if (updates is null || busy)
            return;
        using OperationLease? lease = EnterOperation();
        if (lease is null)
            return;
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(8));
        updateDownload = cancellation;
        string title = T("Pobieranie aktualizacji Sprzątaczki", "Downloading the Sprzątaczka update");
        string? staged = null;
        StartWork(title, determinate: true);
        SetReport(title);
        cancelUpdate.Enabled = cancelUpdate.Visible = true;
        cancelUpdate.Focus();
        try
        {
            var progress = new Progress<int>(percent =>
            {
                if (updateDownload == cancellation && cancelUpdate.Enabled)
                    ShowProgress(new CleanupProgress(percent, 100, title));
            });
            staged = await updates.DownloadAsync(update, progress, cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            cancelUpdate.Enabled = false;
            string installing = T("Instalowanie aktualizacji. Sprzątaczka uruchomi się ponownie.",
                "Installing the update. Sprzątaczka will restart.");
            SetStatus(installing);
            SetReport(installing);
            UpdateInstaller.Start(updates.Executable, staged, update, UpdateFailureMessage());
            staged = null;
            restartingForUpdate = true;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            string message = T("Pobieranie aktualizacji anulowano albo przekroczono limit czasu.",
                "Update download was canceled or timed out.");
            SetStatus(message);
            SetReport(message);
        }
        catch (Exception ex) when (IsUpdateError(ex))
        {
            operationLog?.Write(ex.ToString());
            SetStatus(UpdateFailureMessage());
            SetReport(UpdateFailureMessage() + Environment.NewLine + ex.Message);
        }
        finally
        {
            if (staged is not null)
            {
                try { File.Delete(staged); }
                catch (Exception ex) when (CleanupPaths.IsFileError(ex)) { operationLog?.Write(ex.ToString()); }
            }
            updateDownload = null;
            cancelUpdate.Visible = false;
            FinishWork();
            CompleteDiagnostics(persist: true);
        }
        if (restartingForUpdate)
            Close();
        else
            report.Focus();
    }

    private static bool IsUpdateError(Exception ex) => IsOperationError(ex) ||
        ex is HttpRequestException or OperationCanceledException or FormatException;

    private void ShowUpdateMessage(Form owner, string message)
    {
        using var dialog = new ThemedPrompt(T("Aktualizacje Sprzątaczki", "Sprzątaczka updates"), message, preferences.Theme);
        dialog.ShowDialog(owner);
    }

    private static string UpdateFailureMessage() =>
        T("Nie udało się pobrać lub zainstalować aktualizacji Sprzątaczki. Możesz ponowić próbę w Ustawieniach.",
            "The Sprzątaczka update could not be downloaded or installed. You can retry in Settings.");

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr window);
}
