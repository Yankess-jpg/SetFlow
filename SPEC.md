Jesteś starszym programistą .NET MAUI (C#, XAML, MVVM). Budujemy w pełni lokalną (offline) aplikację mobilną (Android/iOS) na własny użytek: **Repbase** *(dawniej **SetFlow**)* — tracker treningów na siłownię. Cały interfejs jest w języku polskim.

### Funkcje MVP
1. **Baza ćwiczeń:** na start jednorazowy seed ~20 popularnych ćwiczeń po polsku (klucz partii mięśniowej, nazwa, opcjonalne notatki, `SeedKey`); użytkownik może dodawać, edytować i usuwać/archiwizować własne ćwiczenia.
2. **Własne plany treningowe:** tworzenie, edycja i usuwanie planów (np. FBW A/B, Push/Pull/Legs), wybór ćwiczeń, zmiana kolejności przyciskami góra/dół (`SortOrder`, bez drag-and-drop), domyślna liczba serii i czas przerwy (sekundy) dla każdego ćwiczenia. `ExercisesPage` otwierane jest z zakładki **Plany**.
3. **Logowanie sesji (Trening):**
   - start treningu z wybranego planu albo pustego „szybkiego treningu”,
   - maksymalnie **jedna** aktywna nieukończona sesja (`IsCompleted = false`); przy próbie startu nowej użytkownik wybiera: wznów aktywną albo porzuć ją i rozpocznij nową,
   - zapisywanie na bieżąco w SQLite (wznawianie przerwanej sesji po restarcie apki),
   - pola serii: ciężar (`kg`, typ `double`, obsługa przecinka i kropki przez jeden wspólny helper, zapis `InvariantCulture`), powtórzenia (`int`), znacznik rozgrzewki (`IsWarmup`), odhaczenie (`IsCompleted`),
   - dodanie ćwiczenia do sesji od razu wstawia 1 nieodhaczoną serię (brak szóstej tabeli),
   - ostrzeżenie/blokada przed zapisem pustej sesji (0 ukończonych serii) jako ukończonej,
   - podpowiedź ostatniego wyniku dla danego ćwiczenia z poprzedniej ukończonej sesji (np. `Ostatnio: 80 kg x 8`): **najcięższa** seria z `IsCompleted && !IsWarmup` (przy remisie: więcej powtórzeń),
   - utrzymywanie włączonego ekranu podczas treningu (`DeviceDisplay.Current.KeepScreenOn`, zmieniane na `MainThread`, sterowane ustawieniem); reset na `false` przy wyjściu z `WorkoutPage`, przełączeniu zakładki, zakończeniu/porzuceniu sesji, wyłączeniu opcji w `SettingsPage` i przejściu aplikacji w tło.
4. **Timer przerw:**
   - automatyczny start po odhaczeniu serii (z czasem z planu lub domyślnym z Ustawień; czas `0 s` nie uruchamia timera),
   - przyciski: pauza/wznów, `-15 s`, `+30 s`, pomiń,
   - maszyna stanów (`Idle`, `Running`, `Paused`, `Finished`) oparta na `targetEndTimeUtc` (przez wstrzykiwany `TimeProvider`) z persystencją stanu (`targetEndTimeUtc`, `isPaused`, `remainingSeconds`) w `Preferences`, aby przerwa przetrwała wygaszenie ekranu i ubicie procesu,
   - zasady brzegowe: `-15 s` przy `< 15 s` ustawia `0` i kończy timer (bez wibracji); `+30 s` w pauzie zwiększa `remainingSeconds`, a w `Finished` uruchamia nowe 30 s,
   - wibracja po zakończeniu odliczania (jeśli włączona i wspierana) przez lekki interfejs `IVibrationService`: działa **na pierwszym planie** (wspierana przez `KeepScreenOn`); na Android/iOS w tle lub przy zgaszonym ekranie OS zawiesza proces, więc po `Window.Resumed` (`App.xaml.cs`) timer przelicza czas i **nie** wibruje wstecznie, jeśli koniec minął więcej niż 5 s temu (świadomy kompromis MVP zgodny z zasadą „tylko `VIBRATE`”, bez `POST_NOTIFICATIONS` i Foreground Service).
5. **Wykresy progresu i historia:**
   - wybór ćwiczenia i metryki (wszystkie liczone **wyłącznie** z serii `IsCompleted && !IsWarmup`; pomijać `r <= 0` w 1RM; `w == 0` dozwolone dla ćwiczeń z masą ciała): **max ciężar**, **szacowany 1RM** (wzór Epleya: `w * (1.0 + r / 30.0)` dla `r > 1`, `w` dla `r == 1`), **objętość robocza** (suma `ciężar * powtórzenia`),
   - 1 punkt na ukończoną sesję na osi X (sortowane po `FinishedAtUtc`), bezpieczna obsługa 0 i 1 punktu bez dzielenia przez zero,
   - własny lekki wykres liniowy oparty na `GraphicsView` (`IDrawable`) — bez zoomu, tooltipów i ciężkich bibliotek wykresów (linia, etykiety min/max osi Y, skrajne daty),
   - karta rekordów (PR) i lista ukończonych sesji (podgląd szczegółów jako prosta strona `SessionDetailPage` lub modal + usuwanie z potwierdzeniem).
6. **Ustawienia i kopia zapasowa:**
   - domyślny czas przerwy, przełączniki wibracji i `KeepScreenOn`,
   - **eksport/import JSON:** koperta `{ schemaVersion, appVersion, exportedAtUtc, ... }` z danymi bazy; import działa jako **atomowe nadpisanie całej bazy w jednej transakcji SQLite** (brak kolizji ID i duplikatów bez potrzeby `Guid` i logiki scalania) po pełnej walidacji schematu/referencji i potwierdzeniu użytkownika; import jest zablokowany podczas aktywnej sesji; `FilePicker` na Androidzie używa fallbacku MIME `*/*` dla `.json`,
   - **eksport CSV (pod polski Excel):** UTF-8 z BOM, separator `;`, cytowanie RFC 4180, neutralizacja formuł (`'` przed prefiksem `=+-@`), 1 wiersz = 1 ukończona seria (`DataUtc`, `Plan`, `Cwiczenie`, `Partia`, `CiezarKg`, `Powtorzenia`, `Rozgrzewka`, `Notatki`),
   - udostępnianie i wybór pliku przez natywne `Share` / `FilePicker`.

### Kontrakt danych SQLite i relacje
- `sqlite-net-pcl` nie wymusza `FOREIGN KEY` ani kaskad, dlatego reguły integralności realizuje `DatabaseService` w transakcjach:
  - **Usuwanie ćwiczenia (`ExerciseEntity`):** soft-delete (`IsArchived = true`), jeśli ćwiczenie występuje w dowolnym `PlanExerciseEntity` lub `WorkoutSetEntity` (ukryte w wyborze nowych ćwiczeń, nadal widoczne w historii i na wykresach); fizyczne usunięcie tylko gdy nieużywane.
  - **Usuwanie planu (`WorkoutPlanEntity`):** usuwa powiązane `PlanExerciseEntity`, ustawia `PlanId = null` w `WorkoutSessionEntity` (historia zachowuje `PlanNameSnapshot`).
  - **Usuwanie sesji (`WorkoutSessionEntity`):** usuwa sesję wraz z powiązanymi `WorkoutSetEntity` w jednej transakcji.
- **Znaczniki czasu i kolejność:** `StartedAtUtc` i `FinishedAtUtc` zapisywane w UTC (`DateTimeOffset`); `SortOrder` na `PlanExerciseEntity` oraz `ExerciseOrder`/`SetOrder` na `WorkoutSetEntity`.
- **Enum partii mięśniowych:** stabilne angielskie klucze bez diakrytyków w kodzie/bazie (np. `Chest`, `Back`, `Legs`), polskie etykiety wyłącznie w warstwie prezentacji.
- **Metadane schematu i seed:** tabela metadanych w SQLite (`SchemaVersion`, `SeedCompleted`) — nie w `Preferences`, żeby była spójna z backupem JSON; `SeedKey` na ćwiczeniach startowych; inicjalizacja chroniona przez `SemaphoreSlim`; plik bazy w `FileSystem.AppDataDirectory`.

### Architektura i pakiety
- .NET MAUI (.NET 10, utworzone w Visual Studio 2026; targety użytkowe: Android/iOS; `maccatalyst`/`windows` w `.csproj` opcjonalnie do lokalnego dev buildu, poza zakresem akceptacji mobilnej).
- Przed pierwszym użyciem na telefonie zmienić placeholder `ApplicationId` (`com.companyname.setflow`) — późniejsza zmiana odcina aplikację od lokalnej bazy SQLite.
- `MauiXamlInflator=SourceGen` jest włączony w `.csproj` — stosować skompilowane bindowania `x:DataType`.
- **Wydzielenie `SetFlow.Core` (`net10.0`, bez MAUI):** modele/DTO (czyste klasy bez zależności MAUI), `ProgressCalculator`, `RestTimerService` (z `TimeProvider` i `IVibrationService`), helper parsowania `kg`. Dzięki temu `SetFlow.Tests` (xUnit, `net10.0`) testuje logikę bez referencjonowania `<OutputType>Exe</OutputType>` z `SetFlow.csproj`.
- MVVM z `CommunityToolkit.Mvvm` (`ObservableObject`, `[ObservableProperty]`, `[RelayCommand]`). Nie dodawać `CommunityToolkit.Maui` bez osobnej decyzji.
- Baza lokalna: `sqlite-net-pcl` (zweryfikować potrzebę `SQLitePCLRaw.bundle_green`, build `Release`/AOT i 16 KB page size dla Androida 15+).
- Zero backendu, zero kont, zero API LLM, zero uprawnień aparatu/internetu (usunąć z szablonu `AndroidManifest.xml` uprawnienia `INTERNET` i `ACCESS_NETWORK_STATE`, dodać `VIBRATE` oraz ustawić `android:allowBackup="false"`).
- Encje w `Models/`: `ExerciseEntity`, `WorkoutPlanEntity`, `PlanExerciseEntity`, `WorkoutSessionEntity`, `WorkoutSetEntity`, `AppMetadataEntity`.
- Serwisy (minimalna liczba interfejsów zgodna z `AGENTS.md`): interfejsy tylko tam, gdzie separują platformę/IO lub testy (`IDatabaseService`, `ISettingsService`, `IRestTimerService`, `IVibrationService`); `ProgressCalculator` i `BackupService` jako zwykłe klasy (chyba że pojawi się realna potrzeba mockowania).
- Nawigacja `AppShell`: 4 zakładki (**Trening**, **Plany**, **Progres**, **Ustawienia**); rejestracja tras podstron w `AppShell.xaml.cs` (`Routing.RegisterRoute`).

### Rozważone alternatywy
- **Wibracja w tle przez powiadomienia lokalne / Foreground Service:** odrzucono w MVP, aby utrzymać politykę „tylko `VIBRATE`” bez `POST_NOTIFICATIONS` i dodatkowego kodu platformowego; zamiast tego `KeepScreenOn` + przeliczenie po `Window.Resumed`.
- **Merge/upsert po `Guid` przy imporcie JSON:** odrzucono w MVP na rzecz atomowego nadpisania całej bazy w jednej transakcji (prostsze, zero kolizji ID i duplikatów dla aplikacji jednoosobowej).
- **EF Core SQLite / zewnętrzna biblioteka wykresów:** odrzucono ze względu na narzut i rozmiar; wystarczą `sqlite-net-pcl` i `GraphicsView` (`IDrawable`).
- **Drag-and-drop kolejności ćwiczeń:** odrzucono na rzecz przycisków góra/dół (stabilniejsze na Android/iOS).

### Ryzyka i ograniczenia
- Na iOS i Android (Doze) timer nie zawibruje przy zgaszonym ekranie w kieszeni — użytkownik musi polegać na `KeepScreenOn` lub odczytać stan po powrocie do aplikacji.
- Plik backupu JSON nie jest szyfrowany (świadomy wybór offline na własny użytek).
- Na części polskich klawiatur Android/iOS `Keyboard.Numeric` może ukrywać przecinek lub kropkę — wymagany test ręczny w T12.
- Zmiana `ApplicationId` po zapisaniu prawdziwych treningów odetnie dostęp do istniejącego pliku bazy.

### Taski (T01–T12)
Pełne kryteria odbioru i kolejność wykonania znajdują się w `TASKA.md`.
- T01: Pakiety NuGet, projekt `SetFlow.Core` (`net10.0`), struktura folderów, `AppShell` z 4 zakładkami i placeholderami.
- T02: Style w `Resources/Styles` (wysokokontrastowy motyw pod siłownię, kolory ikony/splasha), `ApplicationId`, `AndroidManifest.xml` (usunąć `INTERNET`/`ACCESS_NETWORK_STATE`, dodać `VIBRATE`, `allowBackup="false"`).
- T03: Encje SQLite (`+ AppMetadataEntity`, `IsArchived`, `PlanNameSnapshot`, `SortOrder`, `SeedKey`, UTC), stabilny enum partii mięśniowych, DTO i helper parsowania `kg`.
- T04: `DatabaseService` (CRUD, ręczna integralność referencyjna w transakcjach, `SemaphoreSlim`, `SchemaVersion` + `SeedCompleted`, seed ~20 ćwiczeń, maks. 1 nieukończona sesja).
- T05: `ProgressCalculator` (objętość, 1RM Epleya `30.0`, PR, podpowiedź `Ostatnio:`, dane wykresu) + `SettingsService` (`Preferences`).
- T06: `RestTimerService` (`TimeProvider`, `IVibrationService`, persystencja stanu, maszyna stanów, `-15 s`, `+30 s`, pauza) + podpięcie `Window.Resumed` w `App.xaml.cs`.
- T07: `PlansPage`, `PlanEditorPage` (kolejność góra/dół), `ExercisesPage` (soft-delete + potwierdzenia `DisplayAlertAsync`).
- T08: `WorkoutPage` (aktywny trening, szybki start, obsługa istniejącej aktywnej sesji, podpowiedź `Ostatnio:`, serie, timer, `KeepScreenOn` z resetem).
- T09: `LineChartDrawable` (`GraphicsView`, obsługa 0/1 punktu) + `ProgressPage` (wykresy, PR, lista i `SessionDetailPage`/modal, usuwanie z potwierdzeniem `DisplayAlertAsync`).
- T10: `SettingsPage` + `BackupService` (atomowy import/eksport JSON z `schemaVersion`, eksport CSV pod polski Excel, fallback MIME `*/*`).
- T11: Finalna weryfikacja DI/tras (`MauiProgram.cs`, `AppShell.xaml.cs`, `App.xaml.cs`) + testy xUnit `SetFlow.Tests` (`ProgressCalculator`, `RestTimerService`, parser `kg`, round-trip backupu JSON).
- T12: *Empty states*, weryfikacja `Keyboard.Numeric` (przecinek/kropka) na Android/iOS, spójność stylów, smoke build `Release` dla `sqlite-net-pcl` i testy E2E.

## Rozszerzenie V2 (offline SQLite, dopieszczenie DESIGN.md)

### Założenia
- Aplikacja pozostaje w pełni lokalna (SQLite + JSON/CSV backup), bez kont, chmury i API.
- Wszystkie istniejące i nowe ekrany mają ściśle przestrzegać `DESIGN.md` (matowy grafit `#0F0F10` / `#171719` / `#212124`, ramki `1px` `#2A2A2E`, brak ciężkich cieni, monospace dla liczb/timerów, brak emoji w nawigacji).
- Nawigacja główna zachowuje 4 zakładki (`Trening`, `Plany`, `Progres`, `Ustawienia`); w `Progres` dochodzi przełącznik segmentowy: **Ćwiczenia** | **Aktywność** | **Pomiary**.

### Nowe wymagania funkcjonalne
1. **RPE / RIR i notatki:**
   - przełącznik w Ustawieniach: *Tryb wysiłku* (`Wyłączony` / `RPE 6–10 co 0,5` / `RIR 0–5`),
   - opcjonalna wartość wysiłku oraz krótka notatka przy każdej serii roboczej,
   - notatka techniczna przy ćwiczeniu (widoczna także przy kolejnych treningach) i notatka podsumowująca całą sesję,
   - podpowiedź z poprzedniego treningu pokazuje również ostatnie RPE/RIR i skrót notatki ćwiczenia.
2. **Pomiary ciała:**
   - nowa tabela `BodyMeasurementEntity` (`Id`, `MeasuredAtUtc`, `WeightKg`, `WaistCm`, `ChestCm`, `BicepCm`, `ThighCm`, `HipsCm`, `Note` — wszystkie pomiary opcjonalne, wystarczy uzupełnić co najmniej jedno pole),
   - wybór metryki, zakresu czasu (`1M` / `3M` / `6M` / `Rok` / `Wszystko`), karta KPI (ostatni wynik + delta vs poprzedni wpis), wykres oparty na istniejącym `LineChartDrawable`, pełny CRUD z akceptacją przecinka i kropki.
3. **Kalendarz, serie i mapa aktywności:**
   - agregacja ukończonych sesji w lokalnej strefie czasowej,
   - mapa aktywności (`GraphicsView` — `ActivityHeatmapDrawable`, ostatnie ~12–16 tygodni w stonowanej skali grafit → szmaragd z `DESIGN.md`) oraz prosty widok miesiąca,
   - dotknięcie dnia pokazuje podsumowanie odbytych sesji z przejściem do szczegółów,
   - statystyki: bieżąca/najdłuższa seria dni aktywnych, bieżąca seria tygodniowa (cel np. 3 treningi/tydzień konfigurowany w Ustawieniach), liczba treningów w miesiącu.
4. **Dźwięk i powiadomienia timera w tle:**
   - interfejs `ILocalNotificationService` (`RequestPermissionAsync`, `ScheduleRestFinishedAsync`, `CancelRestFinishedAsync`),
   - przy starcie/wznowieniu lub zmianie czasu przerwy (`-15 s` / `+30 s`) timer planuje lokalne powiadomienie z dźwiękiem na `targetEndTimeUtc`; przy `Pomiń`, `Pauza` lub powrocie do aktywnego ekranu po czasie powiadomienie jest anulowane/czyszczone,
   - osobne przełączniki w `SettingsPage`: dźwięk końca przerwy, wibracja, powiadomienie w tle (i przycisk sprawdzenia/nadania zgody).
5. **Kopia zapasowa V2 i migracje:**
   - bezpieczna migracja SQLite z MVP bez usuwania dotychczasowych treningów,
   - eksport JSON z polem `schemaVersion: 2` (wszystkie nowe tabele i pola),
   - wstecznie kompatybilny import starszego JSON (`v1`),
   - eksport pomiarów ciała do CSV obok historii treningów.

   ## Korekta V2.1 (przejrzysty układ, własna baza ćwiczeń i język bez skrótów)
- **Brak narzuconej bazy ćwiczeń:** usuwamy automatyczny seed ~20 ćwiczeń przy pierwszym uruchomieniu. Użytkownik buduje własną globalną bazę podczas tworzenia planów (oraz w szybkim treningu): wpisanie nazwy niedostępnej jeszcze w bazie tworzy nowy rekord `ExerciseEntity` (deduplikacja `Trim` + case-insensitive) i zapisuje go globalnie.
- **Migracja istniejących danych:** nie usuwamy automatycznie ćwiczeń już powiązanych z istniejącymi planami lub historią sesji. W `Ustawieniach` / `ExercisesPage` można opcjonalnie usunąć nieużywane pozycje.
- **Przebudowa czytelności UI:** każdy ekran ma wyraźny podział na podpisane sekcje, jawne etykiety pól i kolumn, mniej informacji naraz na pierwszym planie oraz jeden oczywisty następny krok (szczególnie przy pustym pierwszym uruchomieniu).
- **Język zrozumiały dla początkujących:** w widocznym UI rezygnujemy z żargonu i skrótów siłowych na rzecz pełnych polskich nazw oraz krótkich podpowiedzi zgodnie z sekcją 7 w `DESIGN.md` (m.in. `Rekord życiowy`, `Maks na 1 powtórzenie`, `Łączny ciężar`, `Trudność serii`, `Zapas powtórzeń`, `Dni z rzędu`, `Tygodnie z celem`).

## Aktualizacja architektury (U1–U4) i rebrand v2.2.0 (Repbase)

### Stan UI po krokach U1–U4 (wydanie `v2.1.0`)
- **Wspólne ikony wektorowe (`Resources/Styles/Icons.xaml`):** cienkie ikony liniowe zapisane jako `x:String` (bez współdzielenia instancji `PathGeometry`), używane ze stylami `IconButton*` / `IconPath*` oraz obowiązkowymi opisami `SemanticProperties.Description` i `ToolTipProperties.Text`. Zasób `MonoFont` (`OnPlatform<string>`) jest przypisywany wyłącznie przez `SetDynamicResource`, bez bezpośredniego rzutowania na `string`.
- **Zakładka `Progres` jako czysty hub (`ProgressPage`):** pokazuje 4 karty kategorii z podsumowaniem na żywo i nawigacją Shell do osobnych podstron:
  - `ExerciseProgressPage` (`exerciseprogress`) — wykres siły i rekord życiowy dla wybranego ćwiczenia,
  - `BodyMetricsPage` (`bodymetrics`) — waga i obwody ciała, wykres, formularz dodawania/edycji w nakładce i lista wpisów,
  - `ActivityCalendarPage` (`activitycalendar`) — dni z rzędu, tygodnie z celem, mapa aktywności i kalendarz miesiąca,
  - `WorkoutHistoryPage` (`workouthistory`) — lista ukończonych sesji z przejściem do szczegółów (`SessionDetailPage`) i usuwaniem z potwierdzeniem.
- **Plany, ćwiczenia i współdzielony wybór ćwiczenia:**
  - `PlansPage` pokazuje karty planów z podsumowaniem liczby ćwiczeń i serii, datą ostatniego wykonania i przyciskiem `Rozpocznij`, stan pusty z krótkim wyjaśnieniem oraz kartę nawigacyjną do `ExercisesPage`.
  - `ExercisesPage` ma wyszukiwarkę, filtry partii ciała z licznikami i przełącznik układu (`Według partii` / `Alfabetycznie (A–Z)`). Dodawanie i edycja odbywają się na osobnej stronie `ExerciseEditorPage` (`exerciseeditor`) z wyborem partii ciała chipami.
  - `ExercisePickerPage` / `ExercisePickerService` to jeden współdzielony modal używany w `PlanEditorPage` i `WorkoutPage`: wyszukiwanie, filtry partii ciała, szybka karta tworzenia przy braku dokładnego dopasowania oraz stały przycisk `+ Wpisz własne ćwiczenie` zapisujący nowe ćwiczenie globalnie przez `GetOrCreateExerciseAsync`.
  - `PlanEditorPage` dzieli się na sekcję planu oraz czytelne karty ćwiczeń ze stepperami liczby serii i chipami przerwy (`60 / 90 / 120 / 180` sekund).
- **Ekran `Trening` (`WorkoutPage`):**
  - Stan startu rozdziela kartę `Wznów trening` (widoczną, gdy istnieje wcześniejsza nieukończona sesja), przycisk `Szybki trening` oraz listę zapisanych planów.
  - Aktywny trening ma stały kompaktowy górny pasek (nazwa, zegar czasu trwania w monospace, postęp serii, łączny ciężar, przycisk `Zakończ`), pasek `Przerwa` (widoczny wyłącznie podczas odliczania lub pauzy), karty ćwiczeń z maksymalnie 4 kolumnami (`Seria`, `Ciężar (kg)`, `Powtórzenia`, `Zrobione`), rozwijane szczegóły serii (`Rozgrzewka`, `Trudność serii` / `Zapas powtórzeń` z opisem słownym, notatka serii, kosz) oraz modale notatki technicznej ćwiczenia i podsumowania sesji.

### Docelowa identyfikacja Repbase (`v2.2.0`, realizacja w `T33`–`T37`)
- **Nazwa i pisownia:** `Repbase` (małe `b`); wersja `SetFlow v2.1.0` pozostaje w GitHub Releases jako archiwum.
- **Identyfikatory docelowe:** `ApplicationId` = `pl.repbase.tracker`, plik bazy = `repbase.db3`, rozwiązanie/projekty/namespace'y = `Repbase`, `Repbase.Core`, `Repbase.Tests` (przenoszone w `T34`).
- **Kopie zapasowe i migracja danych:** nowe eksporty JSON/CSV używają prefiksu `repbase-` i metadanych `Repbase`. Import JSON pozostaje w pełni zgodny ze starszymi plikami `setflow-*.json` (`schemaVersion` `1` i `2`), co pozwala przenieść wszystkie dane z `SetFlow v2.1.0` do `Repbase v2.2.0` (obie aplikacje mają różne `ApplicationId`, więc mają oddzielne lokalne bazy SQLite).
