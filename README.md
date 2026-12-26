# Sprzątaczka

[Polski](#polski) · [English](#english) · [Najnowsze wydanie / Latest release](https://github.com/proszczok2002/Sprzataczka/releases/latest) · [EXE](https://github.com/proszczok2002/Sprzataczka/releases/latest/download/Sprzataczka.exe)

## Polski

Sprzątaczka to przenośny program do porządków w Windows 10 i 11 x64. Wybierasz kategorie, widzisz pliki i rozmiary, a następnie potwierdzasz usunięcie zaznaczonych pozycji. Program obsługuje klawiaturę, NVDA i interfejs polski oraz angielski.

### Pobieranie i obsługa

1. Pobierz [najnowszą paczkę portable](https://github.com/proszczok2002/Sprzataczka/releases/latest), rozpakuj ją do własnego folderu i uruchom **Sprzątaczka.exe**. Windows może poprosić o zgodę na uruchomienie jako administrator.
2. Na stronie **Zakres** zaznacz kategorie. **F5** uruchamia analizę, a **Escape** ją anuluje.
3. Na stronie **Podgląd i czyszczenie** otwórz **Listę plików i rozmiarów**. Zmień wybór spacją i zastosuj go. **F8** otwiera potwierdzenie z rozmiarem i przykładowymi ścieżkami.
4. W zakładce **Windows** są osobne działania dla Oczyszczania dysku, DISM, cache aktualizacji i punktów przywracania.

Sprzątaczka czyści wybrane pliki tymczasowe, cache przeglądarek i Thunderbirda, shadery i część pozostałości systemowych. Historia przeglądania, ciasteczka, profile i wiadomości pozostają na miejscu. Gdy przeglądarka albo klient poczty działa, program podaje nazwę procesu i pomija jego cache. Raport po czyszczeniu wymienia ścieżki i powody pominięć.

**Ctrl+A** zaznacza pozycje w bieżącym wyborze, **Ctrl+Shift+A** go czyści, **Ctrl+R** przenosi fokus do raportu, a **F7** powtarza stan postępu. W ustawieniach można zmienić motyw, język, widoczność opisów i zakres zaawansowany. Pełna lista reguł i skrótów jest w [dokumentacji](DOKUMENTACJA.md).

### Aktualizacje

W **Ustawieniach → Aktualizacje** działa ręczne sprawdzanie i harmonogram na start, z interwałem takim jak w XMLatorze. Domyślnie program sprawdza aktualizacje przy każdym uruchomieniu. Oferta pokazuje numer wersji i opis zmian. Pobieranie można anulować. Po pobraniu program sprawdza SHA-256, rozmiar i wersję pliku. Podmiana zachowuje konfigurację. Jeśli nowy EXE nie zgłosi prawidłowego startu, program próbuje przywrócić poprzedni plik.

Ustawienia, znacznik ostatniego sprawdzenia, raporty i logi są w folderze programu. Aktualizator pobiera publiczne wydania z GitHuba. Raporty czyszczenia pozostają lokalne.

### Wsparcie i kontakt

Przyciski wsparcia są także w **Ustawieniach**. Błędy można zgłaszać w [GitHub Issues](https://github.com/proszczok2002/Sprzataczka/issues). Jeśli dołączasz logi, sprawdź, czy ścieżki nie zawierają danych, których nie chcesz publikować.

[Strona autora](https://proszczok.pl/) · [PayPal](https://paypal.me/proszczok) · [Revolut](https://revolut.me/r_rosiejka)

## English

Sprzątaczka is an accessible, portable cleanup tool for Windows 10 and 11 x64. Select cleanup categories, review file paths and sizes, and confirm the items you want to delete. It supports the keyboard, NVDA, Polish and English.

### Download and use

1. Download the [latest portable package](https://github.com/proszczok2002/Sprzataczka/releases/latest), extract it to a writable folder and run **Sprzątaczka.exe**. Approve the Windows administrator prompt if shown.
2. Choose categories on **Scope** and press **F5** to scan. Use **Escape** to cancel a scan.
3. In **Preview and cleanup**, use **List of files and sizes** to review paths and change your selection. Press **F8** to confirm cleanup.
4. The **Windows** tab has separate actions for Disk Cleanup, DISM, update cache and restore points.

The browser and mail rules cover disposable cache. Browsing history, cookies, profiles and messages are preserved. If an app is running, Sprzątaczka skips its cache and reports the process. The cleanup report lists paths and reasons for skipped items.

Use **Ctrl+A** to select all, **Ctrl+Shift+A** to clear the current selection, **Ctrl+R** to read the report and **F7** to repeat progress. See the [full manual](DOKUMENTACJA.md#english-quick-start).

### Updates and support

In **Settings → Updates**, check now or choose how often to check at startup. The default is every launch. The update prompt includes release notes. The updater verifies SHA-256, size and version before replacing the executable. Settings and logs remain alongside the application. If the new executable fails to report a successful start, the updater attempts to restore the previous one.

[Project issues](https://github.com/proszczok2002/Sprzataczka/issues) · [Author website](https://proszczok.pl/) · [PayPal](https://paypal.me/proszczok) · [Revolut](https://revolut.me/r_rosiejka)

## Kod i licencje / Source and licenses

```powershell
dotnet build .\Sprzataczka.csproj -c Release
dotnet run --project .\tests\Sprzataczka.Checks.csproj -c Release
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\tools\New-Release.ps1
```

Wymagany jest Windows i SDK .NET 10. Wydanie zawiera samodzielny EXE x64, ZIP portable i sumy SHA-256. Instrukcja publikacji jest w [dokumentacji budowy](DOKUMENTACJA.md#budowa-i-diagnostyka-projektu).

Building requires Windows and the .NET 10 SDK. Releases include a self-contained x64 executable, a portable ZIP and SHA-256 checksums. Code is licensed under [MIT](LICENSE). The bundled .NET licenses and attribution are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
