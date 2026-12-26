using System.Text.Json;

namespace Sprzataczka;

internal sealed record PortableSettings(string[] Categories, int MinimumDays, bool EmptyFolders = false,
    string Language = "pl", string Theme = "dark", bool ShowDescriptions = true, bool ShowAdvanced = true,
    bool AutomaticUpdates = true, int UpdateIntervalDays = 0)
{
    internal static PortableSettings Defaults => new(
        CleanupCatalog.Categories.Where(category => category.Default).Select(category => category.Id).ToArray(), 0,
        ShowAdvanced: false);

    internal static PortableSettings Load(string folder, out string? warning)
    {
        warning = null;
        try
        {
            string path = Path.Combine(folder, "ustawienia.json");
            if (!File.Exists(path))
                return Defaults;
            if (new FileInfo(path).Length > 256 * 1024)
                throw new IOException("Plik ustawień jest zbyt duży.");
            var settings = JsonSerializer.Deserialize<PortableSettings>(File.ReadAllText(path));
            if (settings?.Categories is null)
                throw new JsonException("Brakuje listy kategorii.");
            return settings with
            {
                MinimumDays = Math.Clamp(settings.MinimumDays, 0, 365),
                Language = settings.Language == "en" ? "en" : "pl",
                Theme = settings.Theme is "light" or "system" ? settings.Theme : "dark",
                UpdateIntervalDays = settings.UpdateIntervalDays is 0 or 1 or 7 or 30 ? settings.UpdateIntervalDays : 0
            };
        }
        catch (Exception ex) when (ex is JsonException || CleanupPaths.IsFileError(ex))
        {
            warning = $"Odczyt ustawień nie powiódł się. Załadowano ustawienia domyślne. {ex.Message}";
            return Defaults;
        }
    }

    internal bool ShouldCheckForUpdates(DateTimeOffset now, DateTimeOffset? last) => AutomaticUpdates &&
        (last is null || last > now || now - last >= TimeSpan.FromDays(UpdateIntervalDays));

    internal void Save(string folder)
    {
        string temporary = Path.Combine(folder, $"ustawienia-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, Path.Combine(folder, "ustawienia.json"), true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception ex) when (CleanupPaths.IsFileError(ex)) { }
        }
    }
}
