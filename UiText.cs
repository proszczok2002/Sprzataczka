using System.Runtime.CompilerServices;

namespace Sprzataczka;

internal static class UiText
{
    internal static bool English { get; set; }
    internal static string T(string polish, string english) => English ? english : polish;

    internal static string Get(string polish) => English && Labels.TryGetValue(polish, out string? english) ? english : polish;

    private sealed record Captions(string Text, string? Name, string? Description);
    private static readonly ConditionalWeakTable<Control, Captions> Original = new();

    internal static void Translate(Control control)
    {
        var source = Original.GetValue(control, item => new(item.Text, item.AccessibleName, item.AccessibleDescription));
        if (Labels.ContainsKey(source.Text) && control is not TextBoxBase and not ListControl and not UpDownBase)
            control.Text = Get(source.Text);
        if (source.Name is string name)
            control.AccessibleName = Get(name);
        if (source.Description is string description)
            control.AccessibleDescription = Get(description);
        foreach (Control child in control.Controls)
            Translate(child);
    }

    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal)
    {
        ["Zakładki Sprzątaczki"] = "Sprzątaczka steps",
        ["Zakres"] = "Scope",
        ["Podgląd i czyszczenie"] = "Preview and cleanup",
        ["&Dalej"] = "&Next",
        ["&Wstecz"] = "&Back",
        ["&Ustawienia…"] = "&Settings…",
        ["&Zamknij"] = "&Close",
        ["&Raport (Ctrl+R)"] = "&Report (Ctrl+R)",
        ["Raport Sprzątaczki"] = "Sprzątaczka report",
        ["Postęp operacji"] = "Operation progress",
        ["Zapisz rapor&t obok programu"] = "Save repor&t beside the program",
        ["Otwórz &folder raportów"] = "Open re&ports folder",
        ["Otwórz &logi diagnostyczne"] = "Open diagn&ostic logs",
        ["Minimalny wiek plików w dn&iach"] = "Minimum file age in &days",
        ["Minimalny wiek plików w dniach"] = "Minimum file age in days",
        ["0 obejmuje też bieżący cache."] = "0 includes current cache.",
        ["Usuń również stare puste podfoldery w wybranych lokalizacjach"] = "Also remove old empty subfolders in the selected locations",
        ["&Analizuj (F5)"] = "Anal&yze (F5)",
        ["Zaznacz w&szystko"] = "Select &all",
        ["&Odznacz wszystko"] = "C&lear all",
        ["Lista &plików i rozmiarów…"] = "List of &files and sizes…",
        ["Wy&czyść zaznaczone (F8)…"] = "Clean selected &items (F8)…",
        ["Anu&luj analizę"] = "Cance&l scan",
        ["Wybierz kategorie, zamknij wskazane aplikacje i naciśnij Dalej lub F5, żeby zobaczyć podgląd."] =
            "Choose categories, close the listed apps and press Next or F5 to preview.",
        ["Wybierz operację Windows."] = "Choose a Windows operation.",
        ["&Oczyszczanie plików systemowych…"] = "Clean s&ystem files…",
        ["Sprzątaczka sprawdzi kategorie Oczyszczania dysku Windows i pokaże rozmiary przed wyborem."] =
            "Sprzątaczka scans Windows Disk Cleanup categories and displays their sizes before selection.",
        ["Win&SxS — analizuj i wyczyść…"] = "WinS&xS — analyze and clean…",
        ["DISM pokaże liczbę pakietów, rozmiar magazynu i zalecenie. Czyszczenie potwierdzasz po analizie."] =
            "DISM shows the package count, store size and recommendation. You confirm cleanup after analysis.",
        ["Wyczyść ca&che Windows Update…"] = "Clear &Windows Update cache…",
        ["Usuwa nieprzypięty cache Optymalizacji dostarczania. Stare składniki aktualizacji obsługują DISM i Oczyszczanie dysku."] =
            "Removes the unpinned Delivery Optimization cache. Use DISM or Disk Cleanup for superseded update components.",
        ["Pun&kty przywracania…"] = "Restore po&ints…",
        ["Wyświetla punkty przywracania Windows i pozwala usunąć zaznaczone. Najnowszy jest pierwszy."] =
            "Lists Windows restore points. You can remove selected points. The newest appears first.",
        ["Punkty przywracania — Sprzątaczka"] = "Restore points — Sprzątaczka",
        ["Punkty przywracania"] = "Restore points",
        ["Najnowszy punkt jest pierwszy. Control i spacja zmieniają zaznaczenie. Użyj Ctrl+A lub Ctrl+Shift+A dla całej listy."] =
            "The newest point is first. Control and Space toggle selection. Use Ctrl+A or Ctrl+Shift+A for the entire list.",
        ["Wybierz punkty do usunięcia. Najnowszy jest pierwszy. Windows nie podaje rozmiaru każdego punktu."] =
            "Select restore points to remove. The newest is first. Windows does not report the size of each point.",
        ["Zaznacz s&tarsze"] = "Select ol&der points",
        ["&Usuń zaznaczone…"] = "&Remove selected…",
        ["Anuluj"] = "Cancel",
        ["Ustawienia — Sprzątaczka"] = "Settings — Sprzątaczka",
        ["&Język"] = "&Language",
        ["Język"] = "Language",
        ["&Motyw"] = "&Theme",
        ["Motyw"] = "Theme",
        ["Pokaż &opisy kategorii"] = "Show category &descriptions",
        ["Pokaż z&aawansowane kategorie"] = "Show &advanced categories",
        ["Aktualizacje"] = "Updates",
        ["Sprawdzaj automatycznie przy &uruchomieniu"] = "Check automaticall&y at startup",
        ["Jak &często sprawdzać aktualizacje?"] = "How o&ften should updates be checked?",
        ["Częstotliwość sprawdzania aktualizacji"] = "Update check frequency",
        ["Sprawdź aktualizacje &teraz"] = "Check for updates &now",
        ["Wsparcie i kontakt"] = "Support and contact",
        ["Wesprzyj przez &PayPal"] = "Support via &PayPal",
        ["Wesprzyj przez &Revolut"] = "Support via &Revolut",
        ["Projekt na &GitHubie"] = "Project on &GitHub",
        ["&Strona autora"] = "Author’s &website",
        ["Anu&luj pobieranie"] = "Cance&l download",
        ["Zapisz zachowuje też bieżące zaznaczenia z kroku Zakres."] = "Save also remembers your current category selections.",
        ["&Zapisz"] = "&Save",
        ["Tempy użytkownika .tmp i .temp (od 7 dni)"] = "User .tmp and .temp files (7 days or older)",
        ["Stare niedokończone pliki w tempach (od 30 dni)"] = "Unfinished files in temp folders (30 days or older)",
        ["Pamięć podręczna Chrome"] = "Chrome cache",
        ["Pamięć podręczna Edge"] = "Edge cache",
        ["Pamięć podręczna Firefoksa"] = "Firefox cache",
        ["Pamięć podręczna Brave"] = "Brave cache",
        ["Pamięć podręczna Thunderbirda"] = "Thunderbird cache",
        ["Pamięć podręczna Vivaldiego"] = "Vivaldi cache",
        ["Pamięć podręczna Opery i Opery GX"] = "Opera and Opera GX cache",
        ["Pamięć podręczna Chromium"] = "Chromium cache",
        ["Pamięć podręczna Discorda"] = "Discord cache",
        ["Pamięć podręczna interfejsu Steam"] = "Steam interface cache",
        ["Pamięć podręczna grafiki (od 7 dni)"] = "Graphics shader cache (7 days or older)",
        ["Pamięć podręczna pobrań npm, pip i NuGet HTTP"] = "npm, pip and NuGet HTTP download cache",
        ["Stare pliki w tempach użytkownika (od 14 dni)"] = "Old files in user temp folders (14 days or older)",
        ["Stare pliki w tempach Windows (od 14 dni)"] = "Old files in Windows temp folders (14 days or older)",
        ["Tempy aplikacji ze Sklepu (od 14 dni)"] = "Microsoft Store app temporary files (14 days or older)",
        ["Stare logi serwisowe i zrzuty aplikacji (od 30 dni)"] = "Archived servicing logs and application dumps (30 days or older)"
    };
}
