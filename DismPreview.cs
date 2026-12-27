namespace Sprzataczka;

internal sealed record DismPreview(int? Packages, bool? Recommended, string? Store, string? Backups)
{
    internal static DismPreview Parse(string output)
    {
        int? packages = null;
        bool? recommended = null;
        string? store = null, backups = null;
        foreach (string line in output.Split('\n'))
        {
            int separator = line.IndexOf(':');
            if (separator < 0)
                continue;
            string value = line[(separator + 1)..].Trim();
            switch (line[..separator].Trim())
            {
                case "Number of Reclaimable Packages" when int.TryParse(value, out int count) && count >= 0:
                    packages = count;
                    break;
                case "Component Store Cleanup Recommended":
                    recommended = value.ToUpperInvariant() switch { "YES" => true, "NO" => false, _ => null };
                    break;
                case "Actual Size of Component Store":
                    store = value;
                    break;
                case "Backups and Disabled Features":
                    backups = value;
                    break;
            }
        }
        return new(packages, recommended, store, backups);
    }

    internal bool OfferCleanup => Packages > 0 || Recommended == true;

    internal string Summary()
    {
        string unknown = UiText.T("brak danych", "not reported");
        string direction = Recommended switch
        {
            true => UiText.T("tak", "yes"),
            false => UiText.T("nie", "no"),
            _ => unknown
        };
        return string.Join(Environment.NewLine,
            UiText.T($"Pakiety możliwe do usunięcia: {Packages?.ToString() ?? unknown}.",
                $"Reclaimable packages: {Packages?.ToString() ?? unknown}."),
            UiText.T($"Zalecenie czyszczenia DISM: {direction}.", $"DISM recommends cleanup: {direction}."),
            UiText.T($"Rzeczywisty rozmiar WinSxS: {Store ?? unknown}.", $"Actual WinSxS size: {Store ?? unknown}."),
            UiText.T($"Kopie i wyłączone funkcje: {Backups ?? unknown}.", $"Backups and disabled features: {Backups ?? unknown}."),
            UiText.T("DISM podaje liczbę pakietów. Po czyszczeniu Sprzątaczka pokaże bilans wolnego miejsca na całym dysku.",
                "DISM reports a package count. After cleanup, Sprzątaczka will report the overall change in free space on the drive."));
    }
}
