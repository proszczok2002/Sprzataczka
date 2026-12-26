namespace Sprzataczka;

internal static class CleanupReport
{
    internal static string FormatSize(long bytes)
    {
        string[] units = ["B", "KiB", "MiB", "GiB", "TiB"];
        int unit = 0;
        double value = bytes;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return unit == 0 ? $"{bytes:N0} B" : $"{value:N2} {units[unit]}";
    }

    internal static string ItemSize(CleanupCandidate item) => item.Directory
        ? UiText.T("pusty folder", "empty folder")
        : FormatSize(item.Stamp.Size);

    internal static string ItemLine(CleanupCandidate item) => $"{ItemSize(item)} — {item.Path}";

    internal static string WarningSummary(IReadOnlyList<string> warnings, bool reportShortcut = true)
    {
        if (warnings.Count == 0)
            return "";
        string intro = UiText.T("Ostrzeżenia: ", "Warnings: ");
        string tip = reportShortcut
            ? UiText.T(" Szczegóły w raporcie (Ctrl+R).", " See the report for details (Ctrl+R).")
            : UiText.T(" Szczegóły w raporcie po powrocie do głównego okna.",
                " See the report after returning to the main window.");
        return intro + string.Join(" ", warnings.Take(2)) + tip;
    }

    internal static string CategoryLine(CleanupCategory category, IEnumerable<CleanupCandidate> items)
    {
        int files = 0, folders = 0;
        long bytes = 0;
        foreach (CleanupCandidate item in items)
        {
            if (item.Directory)
                folders++;
            else
            {
                files++;
                bytes += item.Stamp.Size;
            }
        }
        string name = UiText.Get(category.Label);
        string size = FormatSize(bytes);
        return UiText.T($"{name} — pliki: {files:N0}, foldery: {folders:N0}, rozmiar: {size}.",
            $"{name} — files: {files:N0}, folders: {folders:N0}, size: {size}.");
    }
}
