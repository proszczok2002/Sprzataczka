using static Sprzataczka.UiText;

namespace Sprzataczka;

internal static class CleanupDescriptions
{
    internal static string For(string id) => id switch
    {
        "temp-user" => T("Pliki .tmp i .temp w katalogach tymczasowych konta, zwykle w AppData. Próg 7 dni.",
            ".tmp and .temp files in your account's temporary folders, usually in AppData. At least 7 days old."),
        "chrome" or "edge" or "brave" or "vivaldi" or "chromium" =>
            T("Pobrane kopie stron, cache kodu i grafiki w profilu przeglądarki w AppData. Historia, hasła, sesje i ciasteczka zostają.",
                "Cached pages, code and graphics in the browser's AppData profile. History, passwords, sessions and cookies stay."),
        "opera" => T("Cache stron, kodu i grafiki Opery i Opery GX w AppData. Historia, hasła, sesje i ciasteczka zostają.",
            "Opera and Opera GX page, code and graphics caches in AppData. History, passwords, sessions and cookies stay."),
        "firefox" => T("Cache stron, rozruchu, miniatur i shaderów w profilu Firefoksa. Historia, zakładki, sesje i hasła zostają.",
            "Page, startup, thumbnail and shader caches in the Firefox profile. History, bookmarks, sessions and passwords stay."),
        "thunderbird" => T("Cache Thunderbirda i jego zrzuty awarii od 30 dni. Wiadomości, foldery poczty i konta zostają.",
            "Thunderbird cache and crash dumps at least 30 days old. Messages, mail folders and accounts stay."),
        "discord" => T("Pobrane kopie zasobów, kod i grafika w AppData Discorda. Konto i ustawienia zostają.",
            "Cached resources, code and graphics in Discord's AppData folders. Account data and settings stay."),
        "steam" => T("Cache stron interfejsu Steam. Gry, mody, pobrania i zapisy zostają.",
            "Steam interface page caches. Games, mods, downloads and saved games stay."),
        "graphics" => T("Shadery od 7 dni w cache DirectX oraz sterowników NVIDIA, AMD i Intel. Gry mogą je przeliczyć przy kolejnym uruchomieniu.",
            "DirectX, NVIDIA, AMD and Intel shader caches at least 7 days old. Games may rebuild them on the next launch."),
        "developer" => T("Cache pobrań npm, pip i NuGet od 7 dni. Źródła i zainstalowane pakiety zostają. Następne pobranie może potrzebować internetu.",
            "npm, pip and NuGet download caches at least 7 days old. Source code and installed packages stay. Future downloads may need Internet access."),
        "temp-user-full" => T("Stare pliki od 14 dni w tempach konta. Rozpoznane profile, bazy i dokumenty zostają. Zamknij instalatory i zapisz pracę.",
            "Old files at least 14 days old inside your temp folders. Recognized profiles, databases and documents stay. Close installers and save work."),
        "temp-partial" => T("Pliki .part, .crdownload, .partial i .download od 30 dni w tempach konta. Folder Pobrane zostaje.",
            ".part, .crdownload, .partial and .download files at least 30 days old in temp folders. Downloads stays."),
        "temp-windows" => T("Pliki od 14 dni w Windows\\Temp i Windows\\SystemTemp. Program pomija tę kategorię, gdy wykryje trwającą instalację Windows.",
            "Files at least 14 days old in Windows\\Temp and Windows\\SystemTemp. Skipped when Windows setup is detected."),
        "temp-packaged" => T("Pliki od 14 dni wyłącznie w TempState aplikacji ze Sklepu. Dane aplikacji, konta i ustawienia zostają.",
            "Files at least 14 days old in Microsoft Store apps' TempState only. App data, accounts and settings stay."),
        "logs" => T("Rotacje CBS i DISM, stare raporty awarii i zrzuty od 30 dni. Bieżące i systemowe dzienniki zdarzeń zostają.",
            "Archived CBS and DISM logs, old crash reports and dumps at least 30 days old. Active logs and Windows event logs stay."),
        _ => ""
    };

    internal static string ForSystemFile(string key) => key switch
    {
        "Temporary Files" => T("Pliki tymczasowe kwalifikowane przez Oczyszczanie dysku Windows.", "Temporary files selected by Windows Disk Cleanup."),
        "D3D Shader Cache" => T("Odtwarzalna pamięć grafiki. System i gry mogą ponownie skompilować shadery.", "Rebuildable graphics cache. Windows and games may recompile shaders."),
        "Thumbnail Cache" => T("Miniatury w Eksploratorze. Windows odtworzy podglądy przy otwieraniu folderów.", "File Explorer thumbnails. Windows rebuilds previews when you open folders."),
        "Delivery Optimization Files" => T("Podręczne kopie danych aktualizacji i aplikacji pobranych z Microsoft.", "Cached copies of update and app downloads from Microsoft."),
        "Update Cleanup" => T("Zastąpione składniki wybrane przez mechanizm Windows Update. Historia aktualizacji zostaje.", "Superseded components selected by Windows servicing. Update history stays."),
        "Windows Defender" => T("Pomocnicze pliki Defendera. Historia ochrony i kwarantanna zostają.", "Defender support files. Protection history and quarantine stay."),
        "Windows Error Reporting Files" or "System error minidump files" or "System error memory dump files" =>
            T("Pliki diagnostyczne po awariach. Zostaw, jeśli korzystasz z nich przy wyjaśnianiu problemu.",
                "Crash diagnostics. Keep these files if you are investigating a problem."),
        _ => ""
    };
}
