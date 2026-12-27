# Sprzątaczka 1.01

Sprzątaczka to przenośny kreator porządków dla Windows 10 i 11 x64. Wybierasz zakres, sprawdzasz podgląd i decydujesz, czy usunąć rozpoznane pozycje. Narzędzia konserwacji Windows uruchamiasz na osobnym etapie.

## Pierwsze uruchomienie

1. Rozpakuj paczkę do własnego katalogu z prawem zapisu i otwórz **Sprzątaczka.exe**. Windows poprosi o uprawnienia administratora przy starcie, jeżeli proces uruchamiający jeszcze ich nie ma. Po zatwierdzeniu używasz jednego okna Sprzątaczki.
2. Na stronie **Zakres** przejdź klawiszem Tab po kategoriach. Spacja zmienia stan pola wyboru. Nad listą są **Zaznacz wszystko**, **Odznacz wszystko** i licznik widocznych kategorii. W razie potrzeby zamknij wskazane aplikacje, także ich procesy działające w tle. Przed szerszym czyszczeniem tempów zamknij instalatory i zapisz otwarte dokumenty.
3. Wybierz **Dalej** albo naciśnij **F5**. Analiza podaje liczbę plików i folderów, rozmiar, lokalizacje i pominięcia. **Escape** anuluje skanowanie.
4. W **Podglądzie** widać liczbę pozycji i rozmiar plików, które aktualnie wybierasz do usunięcia. Początkowo zaznaczone są wszystkie wyniki skanu. W **Liście plików i rozmiarów** możesz zmieniać zaznaczenia spacją i zapisać je przyciskiem **Zastosuj wybór**. **Anuluj** przywraca wybór sprzed otwarcia listy. Przyciski zbiorcze obejmują wszystkie strony listy. Tab z listy prowadzi do pola z pełną ścieżką, kategorią i rozmiarem w bajtach.
5. **Wyczyść zaznaczone** lub **F8** otwiera potwierdzenie z kategoriami, przykładowymi folderami, liczbą pozycji i sumą rozmiarów plików. Pełne ścieżki są w oknie **Lista plików i rozmiarów**. Enter po otwarciu domyślnie wybiera **Nie**. Raport z analizy zawiera sumy całego skanu. Raport po czyszczeniu podaje wynik dla pozycji wybranych do usunięcia.
6. Po wykonaniu Sprzątaczka podaje wynik i stan restartu. Raport trafia do katalogu `raporty` obok programu. W oknie są pierwsze pozycje długich list, plik tekstowy zawiera także ich dalszy ciąg. Każdy automatyczny raport można powiązać z logiem przez nazwę zapisaną w katalogu `diagnostyka`.

Domyślny motyw jest czarny. W **Ustawieniach** możesz wybrać motyw, język, widoczność opisów i widoczność kategorii zaawansowanych. **Zapisz** zapamiętuje również zaznaczenia z kroku **Zakres** i wiek plików. Plik `ustawienia.json` zawiera preferencje. Przeniesienie katalogu przenosi również zapisane raporty.

## Aktualizacje i wsparcie

W **Ustawieniach → Aktualizacje** włączysz lub wyłączysz automatyczne sprawdzanie. Dostępne są cztery interwały: każde uruchomienie, dzień, tydzień i 30 dni. Domyślne ustawienie to sprawdzanie przy każdym uruchomieniu. Przycisk **Sprawdź aktualizacje teraz** działa niezależnie od harmonogramu. Data ostatniego udanego sprawdzenia trafia do `aktualizacje.txt` obok EXE.

Oferta zawiera opis zmian w języku programu. Pobieranie zaczyna się po potwierdzeniu. Escape i przycisk **Anuluj pobieranie** przerywają je przed podmianą. Aktualizator czyta najnowsze stabilne wydanie z GitHuba, pobiera EXE i porównuje jego rozmiar, SHA-256 oraz wersję. Po podmianie zachowuje poprzedni plik do czasu, aż nowy EXE zgłosi start okna. Jeśli start się nie powiedzie, aktualizator próbuje przywrócić poprzedni EXE. Ustawienia i raporty pozostają w tym samym folderze. [Opis metadanych wydań GitHuba](https://docs.github.com/en/rest/releases/releases#get-the-latest-release)

W **Ustawieniach → Wsparcie i kontakt** są przyciski PayPal, Revolut, projekt na GitHubie i strona autora. [Zgłoszenia błędów](https://github.com/proszczok2002/Sprzataczka/issues) · [Strona autora](https://proszczok.pl/)

### Od czego zacząć

Zacznij od podstawowego zakresu. Po przejściu Tabem na kategorię Sprzątaczka opisze, co w niej znajdzie. Wybierz na przykład **Pamięć podręczna Firefoksa** i zwykłe pliki `.tmp` oraz `.temp`. Pamięć podręczna to odtwarzalne kopie, które przyspieszają kolejne uruchomienia. Historia przeglądania, dane logowania i dokumenty są innymi rodzajami danych. Po czyszczeniu przeglądarka może przy pierwszym wejściu ponownie pobrać część strony. [Firefox — cache](https://support.mozilla.org/en-US/kb/how-clear-firefox-cache) · [Chrome — rodzaje danych przeglądarki](https://support.google.com/chrome/answer/2392709)

Gdy chcesz zajrzeć głębiej, włącz **Pokaż zaawansowane kategorie** w ustawieniach. Otrzymasz dodatkowe wybory, takie jak stare logi, szersze czyszczenie tempów oraz pliki po przerwanych pobraniach. Wyłączenie tej opcji wyklucza je z następnej analizy, nawet gdy były wcześniej zaznaczone. **Zaznacz wszystko** i **Odznacz wszystko** działają tylko na aktualnie widoczne kategorie. Zaznaczenie ustawia zakres. Analizę i czyszczenie uruchamiasz osobno.

### Gdy coś zostanie pominięte

Jeśli przeglądarka, Thunderbird albo inna rozpoznawana aplikacja działa, Sprzątaczka podaje kategorię i nazwę procesu. Zamknij aplikację razem z jej procesem w tle i ponów analizę. W trakcie czyszczenia Sprzątaczka ponownie sprawdza, czy program się uruchomił. Programy zamykasz samodzielnie.

Przy braku dostępu, blokadzie, zmianie pliku po analizie albo niepustym folderze Sprzątaczka podaje powód. Podgląd pokazuje skrót ostrzeżeń także w opisie przycisku dla NVDA. Raport wymienia ścieżki i powody pominięć oraz rzeczywistą liczbę usuniętych pozycji. **Ctrl+R** przenosi fokus do raportu. Przy długiej liście zapisywany plik raportu zawiera dalsze pozycje.

## Klawiatura i NVDA

| Klawisz | Działanie |
|---|---|
| Tab, Shift+Tab | Następna i poprzednia kontrolka. |
| Spacja | Zmiana zaznaczenia pola wyboru. |
| Ctrl+A, Ctrl+Shift+A | Zaznacz wszystko i odznacz wszystko w bieżącym wyborze. Gdy fokus jest na raporcie lub polu szczegółów, Ctrl+A zaznacza tekst. |
| Ctrl+Tab, Ctrl+Shift+Tab | Przejście między stronami kreatora. |
| Strzałka w lewo i w prawo | Zmiana strony po przejściu fokusem na zakładki. |
| F5 | Analiza bieżącego zakresu na stronie Zakres lub Podgląd. |
| Escape | Anulowanie skanowania albo zamknięcie okna dialogowego. |
| F6 | Przełączenie między raportem a główną kontrolką bieżącej strony. |
| F7 | Powtórzenie stanu postępu podczas operacji. |
| F8 | Potwierdzenie czyszczenia w Podglądzie po zakończonej analizie. |
| Ctrl+R | Fokus na raporcie. Nawiguj po tekście strzałkami. |
| F1 | Instrukcja obok EXE w Notatniku. |

Podczas analizy postęp jest liczony po kategoriach, podczas usuwania po zaznaczonych pozycjach. Postęp z DISM zależy od komunikatów narzędzia. Po analizie fokus przechodzi do przycisku listy plików i NVDA może odczytać liczbę pozycji oraz rozmiar. Przy pustym wyniku, anulowaniu i po czyszczeniu fokus przechodzi na raport. Motyw systemowy bierze ustawienie aplikacji z Windows, a tryb wysokiego kontrastu Windows ma pierwszeństwo.

W zakładce **Windows** wybierasz jedną operację. W oknach **Oczyszczanie plików systemowych** i **Punkty przywracania** przyciski zaznaczania są nad listą. Systemowe kategorie z wyceną 0 B są nieaktywne. Kategoria z nieznanym rozmiarem może być wybrana i jest ujęta osobno w liczniku.

## Baza reguł czyszczenia

Ogólny minimalny wiek z kreatora może zaostrzyć progi w tabelach. Przy wartości `0` obowiązują podane progi kategorii. Wiek pliku jest liczony z późniejszej z dat utworzenia i ostatniej modyfikacji.

### Pliki tymczasowe

| Kategoria | Gdzie i co można usunąć | Próg przy wartości 0 |
|---|---|---|
| Tempy użytkownika `.tmp` i `.temp` | Pliki tych typów w podkatalogach `AppData\Local\Temp`, `AppData\Roaming\Temp` i `AppData\LocalLow\Temp`. Uwzględnia też `TEMP` i `TMP`, gdy wskazują na rozpoznany podkatalog albo na lokalny katalog o nazwie `Temp` lub `Tmp`. | 7 dni |
| Stare pliki w tempach użytkownika | Te same katalogi i podkatalogi. Program omija rozpoznane katalogi profili i sesji oraz charakterystyczne pliki historii, bazy, pocztę, dokumenty, archiwa i część plików instalacyjnych. Przed użyciem zakończ instalacje i zapisz pracę, także pliki robocze zapisane w Temp. | 14 dni |
| Niedokończone pliki w tempach | `.part`, `.crdownload`, `.partial` i `.download` w tempach użytkownika. Program pomija tę kategorię, gdy wykryje działającą przeglądarkę lub rozpoznany program do pobierania. Katalog Pobrane jest poza zakresem. | 30 dni |
| Stare pliki w tempach Windows | Podfoldery `%SystemRoot%\Temp` i `%SystemRoot%\SystemTemp`. Obowiązują wykluczenia danych użytkownika. Program pomija tę kategorię, gdy działa wykryty instalator składników Windows. | 14 dni |
| Tempy aplikacji ze Sklepu | Ściśle `AppData\Local\Packages\<pakiet>\TempState`. Dane `LocalState`, `RoamingState`, `Settings` i pozostałe katalogi pakietu są poza zakresem. | 14 dni |
| Stare puste podfoldery | Podfoldery wewnątrz wskazanych wcześniej lokalizacji. Podgląd uwzględnia też katalog, który będzie pusty po usunięciu zaplanowanych plików. Podfolder zawierający choćby plik ukryty, nowe dane lub dowiązanie pozostanie na miejscu. Główne katalogi kategorii są chronione. | Co najmniej 7 dni |

Przykładowo opróżnienie `C:\Windows\Temp\przyklad` kwalifikuje pusty podfolder, a `C:\Windows\Temp` pozostaje. Gdy w środku od analizy pojawi się nowy plik, Windows odrzuci usunięcie katalogu. Sprzątaczka nie szuka katalogów o nazwie `niepotrzebne` we wszystkich projektach. Dokumentacja Microsoft opisuje pliki tymczasowe jako osobną kategorię, a dane trwałe aplikacji ze Sklepu jako inną przestrzeń. [Oczyszczanie w Windows](https://support.microsoft.com/en-us/windows/experience/storage-filemanagement/free-up-drive-space-in-windows) · [Pamięć danych aplikacji](https://learn.microsoft.com/en-us/uwp/api/windows.storage.applicationdata)

### Przeglądarki i poczta

| Aplikacja | Cache objęty czyszczeniem |
|---|---|
| Chrome, Edge, Brave, Chromium, Vivaldi | `Cache`, `Code Cache`, `GPUCache`, znane cache Dawn/Graphite i GPU, `Service Worker\ScriptCache`. W standardowych lokalizacjach uwzględniono również współdzielone shadery i znane kanały testowe Chrome, Edge i Brave. |
| Opera i Opera GX | Te same rodzaje odtwarzalnego cache w standardowych katalogach Opery w Local i Roaming. |
| Firefox | `cache2`, `startupCache`, `shader-cache`, `jumpListCache`, `thumbnails`. Standardowe profile, wykryte ścieżki z `profiles.ini` i rozpoznane katalogi aplikacji ze Sklepu. |
| Thunderbird | Analogiczne cache Mozilli i stare zrzuty w katalogu `minidumps`. Wiadomości w IMAP, POP i folderach lokalnych, indeksy `.msf`, `prefs.js`, dane kont oraz załączniki przechowywane jako wiadomości pozostają w profilach. |
| Discord | `Cache`, `Code Cache`, `GPUCache` w standardowych wydaniach stabilnym, PTB i Canary. |
| Steam | `Cache`, `Code Cache`, `GPUCache` i `DawnCache` pod `Steam\htmlcache` w Local AppData. Biblioteki gier, pobrania, mody i zapisy pozostają poza zakresem. |

Czyszczenie przeglądarek obejmuje wyłącznie wymienione dane podręczne. Historia, zakładki, sesje, ciasteczka, hasła, dodatki, pamięć offline witryn i pobrane pliki zostają na dysku. Kreator nie ma opcji do usuwania historii przeglądania.

### Shadery, narzędzia i diagnostyka

| Kategoria | Rozpoznawane pozycje | Próg przy wartości 0 |
|---|---|---|
| Shadery i grafika | `D3DSCache`, `NVIDIA\DXCache`, `GLCache` i `VkCache` oraz wybrane katalogi `AMD` i `Intel\ShaderCache` w Local AppData. Windows i sterowniki mogą je odtworzyć. Po usunięciu gra może przez chwilę ponownie kompilować shadery. | 7 dni |
| Cache pakietów | `npm-cache\_cacache`, `pip\Cache`, `NuGet\v3-cache`. Są to cache pobrań i żądań HTTP. Narzędzie może ponownie pobrać dane, więc porządki mogą zmniejszyć wygodę pracy offline. Katalogi źródeł, `node_modules`, środowiska wirtualne, modele AI i globalne zainstalowane pakiety są poza zakresem. | 7 dni |
| CBS, DISM | Starsze rotacje `CbsPersist_*.log` i `dism.log.bak`. Przed kwalifikacją `CbsPersist_*.cab` Sprzątaczka sprawdza jego spis plików i dopuszcza wyłącznie archiwum z jednym pasującym logiem CBS. | 30 dni |
| Windows Error Reporting, zrzuty | Archiwum WER w Local AppData i ProgramData oraz `.dmp` w `AppData\Local\CrashDumps`. Jeśli potrzebujesz tych danych do diagnozy starszego problemu, zostaw kategorię odznaczoną. | 30 dni |

Bieżące `CBS.log`, `dism.log`, ślady ETL Windows Update, dzienniki zdarzeń Windows, Defendera i bezpieczeństwa pozostają poza katalogiem usuwania. Diagnostykę Thunderbirda starszą niż 30 dni obejmuje kategoria Thunderbirda. [Microsoft SetupAPI — odczyt spisu CAB](https://learn.microsoft.com/en-us/windows/win32/api/setupapi/nf-setupapi-setupiteratecabinetw) · [CCleaner — kategorie danych systemowych](https://support.ccleaner.com/s/article/windows-operating-system-cleaning-rules?language=en_US)

### Windows, aktualizacje i odzyskiwanie

| Opcja | Działanie i widoczny wynik |
|---|---|
| Oczyszczanie plików systemowych | Po uzyskaniu uprawnień systemowe procedury Oczyszczania dysku szacują dostępne miejsce w rozpoznanych kategoriach. Dialog Sprzątaczki pokazuje m.in. pliki tymczasowe, miniatury, shadery DirectX, Optymalizację dostarczania, pozostałości Windows Update i diagnostykę awarii, jeśli zgłosi je Windows. Po potwierdzeniu raport podaje aktualny szacunek i wynik zgłoszony przez procedurę. Jeśli Windows ukończył operację bez wiarygodnego licznika, raport podaje brak pomiaru. |
| WinSxS — analizuj i wyczyść | Jeden przycisk. Najpierw DISM `/AnalyzeComponentStore` pokazuje rozmiar, liczbę pakietów możliwych do usunięcia i zalecenie. Jeśli wynik daje podstawę do czyszczenia, dialog pozwala uruchomić `/StartComponentCleanup`. Wymagany restart wstrzymuje czyszczenie. DISM podaje pakiety, a zmianę wolnego miejsca można pokazać po operacji. |
| Wyczyść cache Windows Update | Osobny skrót do systemowego `Delete-DeliveryOptimizationCache` dla danych nieprzypiętych. Raport pokazuje rozmiary cache przed i po operacji, jeśli poda je `Get-DeliveryOptimizationPerfSnap`. Pozostałości obsługi aktualizacji obejmują systemowy moduł Oczyszczania dysku i standardowy DISM. |
| Pliki pomocnicze Microsoft Defender | Opcja w dialogu Oczyszczania plików systemowych. Pojawia się tylko dla rozpoznanego mechanizmu Windows i sprawdzonego zakresu `LocalCopy` i `Support`. Rekordy wykryć, kwarantanna i baza silnika nie są objęte tym czyszczeniem. |
| Punkty przywracania | Wczytuje listę Windows. Dostępne są **Zaznacz wszystko**, **Zaznacz starsze** i **Odznacz wszystko**. Druga opcja zachowuje najnowszy punkt. Usunięcie potwierdza się osobno. Program weryfikuje tożsamość punktów i korzysta z `SRRemoveRestorePoint` dla każdego numeru. Usuniętych punktów nie da się użyć do przywracania. |

Po akceptacji UAC przy starcie możesz uruchomić analizę dowolnej kategorii w tym samym oknie. Sam start programu nie uruchamia czyszczenia. Wynik, wybór i potwierdzenie są w dialogach Sprzątaczki. Raport zawiera wynik dla wybranych kategorii, zmianę wolnego miejsca i wykryty stan restartu. Sprzątaczka zostawia decyzję o restarcie użytkownikowi. Przy zatwierdzeniu UAC danymi innego konta administratora kategorie profilu użytkownika dotyczą tego konta. Kosz, osobiste pobrania, historia aktualizacji i poprzednia instalacja są poza zakresem wbudowanego dialogu. [UAC i manifest](https://learn.microsoft.com/en-us/windows/win32/sbscs/application-manifests) · [Interfejs Oczyszczania dysku](https://learn.microsoft.com/en-us/windows/win32/api/emptyvc/nn-emptyvc-iemptyvolumecache) · [DISM](https://learn.microsoft.com/en-us/windows-hardware/manufacture/desktop/clean-up-the-winsxs-folder) · [Delivery Optimization](https://learn.microsoft.com/en-us/windows/deployment/do/waas-delivery-optimization-monitor) · [API punktów przywracania](https://learn.microsoft.com/en-us/windows/win32/api/srrestoreptapi/nf-srrestoreptapi-srremoverestorepoint) · [Historia ochrony](https://support.microsoft.com/en-us/windows/security/windows-security/protection-history-in-the-windows-security-app)

Sprzątaczka dopuszcza jedną analizę albo jedno czyszczenie naraz, także gdy jest otwarta w kilku oknach. Usuwanie wymaga osobnego potwierdzenia. Pasek w Oczyszczaniu dysku zlicza sprawdzone kategorie. DISM zaczyna od paska nieokreślonego i pokazuje procenty wtedy, gdy podaje je narzędzie.

## Jak czytać raport

- **Podgląd** pokazuje logiczny rozmiar zakwalifikowanych plików i nazwę każdej pozycji. Pusty folder nie zwiększa sumy bajtów.
- **Po czyszczeniu** widać liczbę usuniętych plików i folderów, sumę rozmiarów plików oraz informacje o pozycjach pominiętych. Fizyczna zmiana miejsca może być inna z powodu kompresji, rozmiaru klastra, cache systemu i innych procesów.
- **Po operacji Windows** raport pokazuje wynik narzędzia i wykryty stan restartu. Bilans dysku obejmuje także pracę innych procesów. Raport DISM zachowuje wynik analizy, komunikaty i błędy. Procenty DISM widać na pasku i w logu diagnostycznym. Kod `3010` oznacza potrzebę restartu. Narzędzia Windows raportują stan i błędy również we własnym języku.
- Raporty mogą zawierać nazwy i ścieżki z profilu Windows. Pliki zapisują się lokalnie. Gdy katalog programu jest tylko do odczytu, wynik pozostaje w oknie i program zgłasza błąd zapisu.

## Logi diagnostyczne

**Otwórz logi diagnostyczne** prowadzi do katalogu `diagnostyka` obok EXE. Każda analiza i operacja czyszczenia tworzy osobny plik `sprzataczka-….log`. W środku są godziny, etapy, postęp, wynik oraz szczegóły zgłoszonego błędu. Plik powstaje już na początku operacji, więc po przerwaniu analizy widać ostatni osiągnięty etap. Log i powiązany raport można przekazać razem. Błędy i raporty mogą zawierać ścieżki z konta Windows.

W **Ustawieniach → Wsparcie i kontakt → Wyślij logi na GitHub** wybierz log i sprawdź podsumowanie przed otwarciem formularza. Zawiera ono wersje programu i Windows, rozpoznaną operację, ostatni postęp, typowe pominięcia i rozpoznane kody błędów. Pełne ścieżki, nazwy plików, adresy i oryginalny raport zostają lokalnie. Otwórz formularz, dopisz opis i zatwierdź publiczne zgłoszenie na GitHubie. Przy braku logów można otworzyć pusty formularz.

Silnik plikowy pracuje na planie sporządzonym po wybraniu kategorii. Analiza sprawdza, czy plik można otworzyć z dostępem wymaganym do usunięcia. Wykryte w tym momencie pliki zajęte są w pominięciach i nie wchodzą do szacunku. Przy usuwaniu silnik ponawia kontrolę, sprawdza tożsamość pliku, rozmiar i daty oraz wykrywa przekierowania w ścieżce. Pliki tylko do odczytu, dowiązania twarde oraz punkty ponownej analizy są pomijane. Silnik nie modyfikuje uprawnień, właściciela ani konfiguracji systemu. Potwierdzone usuwanie w silniku plikowym jest trwałe, poza Koszem.

## Czego użyto z materiałów wejściowych

- **Pates2004 / NVDA Cleaner.** Punktem odniesienia są indywidualne kategorie, rozpoznawanie cache profili, podgląd, potwierdzenie i raport. Sprzątaczka ma własne reguły i własny silnik. [Repozytorium i opis NVDA Cleaner](https://github.com/Pates2004/nvda-cleaner)
- **SROM-otnik / Win JG.** Zakres porównano ze skryptem konserwacji obejmującym pliki tymczasowe, cache, miniatury, diagnostykę i DISM. Sprzątaczka używa ścisłych reguł dla cache i tempów, systemowych kategorii Oczyszczania dysku dla pozostałości aktualizacji i standardowego DISM dla składników. [Oczyszczanie WinSxS według Microsoftu](https://learn.microsoft.com/en-us/windows-hardware/manufacture/desktop/clean-up-the-winsxs-folder)
- **BleachBit i CCleaner.** Od BleachBit przyjęto przepływ **zakres → podgląd → usunięcie**, a od CCleanera pomysł na oddzielne kategorie systemu i aplikacji. Baza Sprzątaczki jest zamkniętą listą reguł w kodzie ze ścisłymi katalogami, progami i wyjątkami. [BleachBit — podgląd i czyszczenie](https://docs.bleachbit.org/doc/command-line-interface/) · [CCleaner — reguły Windows](https://support.ccleaner.com/s/article/windows-operating-system-cleaning-rules?language=en_US)
- **Dostarczone skrypty.** Skrypt `cleanmgr` wskazał funkcje systemowego Oczyszczania dysku. Kreator używa jego mechanizmów bez zapisywania globalnego profilu `/sageset`. Przy DISM stosuje standardowy `/StartComponentCleanup` bez `/ResetBase`. `ClearDefenderHistory.cmd` usuwa także kwarantannę i wewnętrzną bazę silnika przez zadanie SYSTEM. Odpowiednikiem konserwacji w Sprzątaczce jest systemowa kategoria pomocniczych plików Defendera. Windows Security otwiera widok historii ochrony.

## Budowa i diagnostyka projektu

Użyj SDK .NET 10 i PowerShella. Paczka jest samodzielna dla Windows x64.

```powershell
dotnet build .\Sprzataczka.csproj -c Release
dotnet run --project .\tests\Sprzataczka.Checks.csproj -c Release
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\tools\New-Release.ps1
```

Skrypt zapisuje EXE, ZIP z instrukcją i licencjami oraz `SHA256SUMS.txt` w katalogu `artifacts`. Host .NET może rozpakować biblioteki uruchomieniowe do własnego cache systemowego. Ustawienia i raporty Sprzątaczki powstają obok EXE.

Przy wydaniu zmień wersję w projekcie, przygotuj opis z sekcjami `## Polski` i `## English`, a następnie uruchom na GitHubie **Build portable Windows release** dla wybranej rewizji. Po sprawdzeniu artefaktów utwórz robocze wydanie z tagiem `vMAJOR.MINOR.PATCH`, załącz wszystkie pliki buildu i opublikuj je jako stabilne. Plik `Sprzataczka.exe` jest zasobem, którego szuka aktualizator. Polecenie `gh attestation verify Sprzataczka.exe -R proszczok2002/Sprzataczka` sprawdza pochodzenie EXE. [Atestacje GitHub Actions](https://docs.github.com/en/actions/how-tos/secure-your-work/use-artifact-attestations/use-artifact-attestations)

## English quick start

1. Extract the portable package to a writable folder and run **Sprzątaczka.exe**. Approve the Windows administrator prompt at startup if shown. System operations then run in the same window.
2. Open **Ustawienia** (Settings), select **English**, choose your theme, and optionally show advanced categories or toggle category descriptions. Save to remember your checks.
3. Select categories on **Scope**. Close the apps listed by the scan. Use **Next** or **F5** for the preview.
4. In **Preview**, review the number and size of selected items. Open **List of files and sizes** to toggle individual items with Space, then choose **Apply selection**. Bulk actions affect every page. Press **F8** to confirm cleanup of the selected items. Enter on the default confirmation selects **No**.
5. Use **Windows** to scan and select system cleanup categories, review and confirm DISM, or manage restore points. The footer opens operation reports in `raporty` and diagnostic logs in `diagnostyka`.

If a browser, mail client or another recognized app is running, Sprzątaczka identifies the process and skips its cache. Close the app and its background process, then scan again. The confirmation shows categories, example folders and the selected file size. The report lists paths and reasons for skipped items.

**Settings → Updates** offers manual checks and automatic checks at launch, daily, weekly or every 30 days. The updater displays release notes and verifies the download before replacing the executable. Settings and logs stay in the application folder. If the new executable fails the startup check, the updater attempts to restore the previous version. **Support and contact** in Settings includes the author website, GitHub project, PayPal and Revolut.

**Ctrl+A** selects all and **Ctrl+Shift+A** clears the current selection on Scope, Preview, the file list, System file cleanup or Restore points. In a text field, Ctrl+A selects text. **F6** switches between the report and the current step. **F7** repeats progress during a task. **Ctrl+R** moves to the report. **F1** opens this document. Windows tools and browsers use their own UI language.
