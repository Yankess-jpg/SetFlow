# Tasks — SetFlow (.NET MAUI)

Lokalna aplikacja mobilna offline (Android/iOS) do śledzenia treningów siłowych: własne plany, logowanie serii i ciężarów, timer przerw oraz wykresy progresu.

- **Stack:** `.NET MAUI` (.NET 10, VS 2026), `SetFlow.Core` (`net10.0`), `CommunityToolkit.Mvvm`, `sqlite-net-pcl`, `GraphicsView` (`IDrawable`), `xUnit` (`SetFlow.Tests`)
- **Zakazy:** bez backendu, bez kont, bez API LLM, bez `firebase` / `google-cloud-developer` / `figma` / `gdocs`, bez `CommunityToolkit.Maui` (bez osobnej decyzji), bez uprawnień sieciowych i bez `android:allowBackup="true"`
- **Pliki współdzielone w `swarm`:** `.csproj`, `MauiProgram.cs`, `App.xaml.cs`, `AppShell.xaml`, `AppShell.xaml.cs`, `Resources/`, `Models/`, wspólne `Services/` (poza `BackupService` w T10) oraz `TASKA.md` (edytuje wyłącznie koordynator / pojedynczy task)

---

## Faza 0: Fundament projektu

### - [x] T01 — Szkielet projektu, `SetFlow.Core`, pakiety i nawigacja
- **Tryb:** pojedynczo
- **Zakres:**
  - projekt `SetFlow/SetFlow.csproj` i repo GitHub już istnieją — sprawdź targety i wersję SDK,
  - utwórz lekką bibliotekę klas `SetFlow.Core` (`net10.0`, bez MAUI), dodaj referencję z `SetFlow.csproj` i wpisz ją do `SetFlow.slnx`,
  - dodaj paczki NuGet: `CommunityToolkit.Mvvm` oraz `sqlite-net-pcl` (zweryfikuj, czy dla Android/iOS potrzebny jest też `SQLitePCLRaw.bundle_green`),
  - utwórz foldery: `Models/`, `Services/`, `ViewModels/`, `Views/`, `Controls/` (w `SetFlow.Core` lub `SetFlow` zgodnie z podziałem logika vs UI),
  - skonfiguruj `AppShell.xaml` z 4 zakładkami po polsku: **Trening**, **Plany**, **Progres**, **Ustawienia** (proste strony-placeholdery w `Views/` ze stałymi nazwami klas i stałymi tras),
  - stosuj naturalne, krótkie polskie etykiety i komunikaty (opcjonalnie ze wsparciem skilla `unslop`; patrz `AGENTS.md`).
- **Done gdy:** projekt buduje się bez błędów (`dotnet build -f <target>` dla dostępnego targetu) i widać 4 puste zakładki.

### - [x] T02 — Style, `ApplicationId` i uprawnienia platformowe
- **Tryb:** pojedynczo
- **Zakres:**
  - skonfiguruj spójny, kontrastowy motyw pod siłownię w `Resources/Styles` (kolory, karty, przyciski, pola liczbowe) oraz zastąp domyślny fiolet `#512BD4` na ikonie/splashu (`SetFlow.csproj`),
  - ustaw docelowy `ApplicationId` (zamiast szablonowego `com.companyname.setflow`), żeby późniejsza zmiana nie odcięła apki od lokalnej bazy SQLite,
  - w `Platforms/Android/AndroidManifest.xml` **usuń** `INTERNET` i `ACCESS_NETWORK_STATE`, ustaw `android:allowBackup="false"` i dodaj uprawnienie `VIBRATE`.
- **Done gdy:** projekt buduje się bez błędów, ma spójne zasoby stylów, a manifest nie zawiera uprawnień sieciowych ani backupu chmurowego.

---

## Faza 1: Modele, baza SQLite i logika obliczeń

### - [x] T03 — Encje SQLite, enumy, DTO i parser `kg`
- **Tryb:** pojedynczo
- **Zakres:**
  - utwórz w `Models/` (`SetFlow.Core`) encje:
    - `ExerciseEntity` (`IsArchived`, `SeedKey`),
    - `WorkoutPlanEntity`,
    - `PlanExerciseEntity` (`SortOrder`),
    - `WorkoutSessionEntity` (`StartedAtUtc`, `FinishedAtUtc`, `PlanNameSnapshot`, opcjonalne `PlanId`),
    - `WorkoutSetEntity` (`ExerciseOrder`, `SetOrder`, `WeightKg` jako `double`, `Reps`, `IsWarmup`, `IsCompleted`),
    - `AppMetadataEntity` (`SchemaVersion`, `SeedCompleted`),
  - dodaj enum partii mięśniowych ze stabilnymi angielskimi kluczami bez diakrytyków (np. `Chest`, `Back`, `Legs`; polskie etykiety wyłącznie w warstwie prezentacji),
  - utwórz proste DTO pod punkty wykresów, rekordy (PR) i podpowiedzi `Ostatnio:`,
  - dodaj jeden wspólny helper parsowania `kg` (przecinek i kropka, walidacja pustych/ujemnych/błędnych wartości).
- **Done gdy:** modele pokrywają wszystkie relacje ze `SPEC.md` i `SetFlow.Core` kompiluje się na czystym `net10.0` bez ostrzeżeń.

### - [x] T04 — `DatabaseService` (SQLite + integralność + seed ćwiczeń)
- **Tryb:** pojedynczo
- **Zakres:**
  - zaimplementuj `IDatabaseService` / `DatabaseService` (`SQLiteAsyncConnection`, plik w `FileSystem.AppDataDirectory`, inicjalizacja chroniona przez `SemaphoreSlim`, transakcje),
  - dodaj CRUD dla ćwiczeń, planów, `PlanExerciseEntity`, sesji i serii z ręczną integralnością referencyjną w transakcjach (`sqlite-net-pcl` nie wymusza FK):
    - usuwanie `ExerciseEntity`: soft-delete (`IsArchived = true`), gdy użyte w historii/planie; fizyczne tylko gdy nieużywane,
    - usuwanie `WorkoutPlanEntity`: usuwa `PlanExerciseEntity`, ustawia `PlanId = null` w sesjach (zachowuje `PlanNameSnapshot`),
    - usuwanie `WorkoutSessionEntity`: usuwa sesję wraz z `WorkoutSetEntity` w jednej transakcji,
  - obsłuż wznawianie nieukończonej sesji (`IsCompleted = false`) i wymuś zasadę maks. 1 aktywnej sesji,
  - zapisuj `SchemaVersion` i przy pierwszym uruchomieniu zasil bazę (~20 popularnych ćwiczeń po polsku z deterministycznym `SeedKey`) sterowane flagą `SeedCompleted` w `AppMetadataEntity` (nie w `Preferences` i nie przez `COUNT(*) == 0`),
  - stosuj naturalne polskie nazwy startowych ćwiczeń i komunikaty.
- **Done gdy:** dane, seed startowych ćwiczeń i reguły usuwania zachowują się poprawnie po restarcie aplikacji.

### - [x] T05 — `ProgressCalculator` i `SettingsService`
- **Tryb:** pojedynczo
- **Zakres:**
  - zaimplementuj `ProgressCalculator` w `SetFlow.Core` jako czystą, zwykłą klasę (bez zależności od UI/`IDatabaseService` i bez zbędnego interfejsu):
    - wszystkie metryki filtrują `IsCompleted && !IsWarmup`,
    - objętość robocza (suma `ciężar * powtórzenia`),
    - szacowany 1RM ze wzoru Epleya: `w * (1.0 + r / 30.0)` dla `r > 1`, `w` dla `r == 1` (pomijać `r <= 0`; `w == 0` dozwolone),
    - max ciężar, rekordy życiowe (PR) i dane do wykresów (1 punkt na ukończoną sesję, sortowane po `FinishedAtUtc`),
    - podpowiedź `Ostatnio:` z poprzedniej ukończonej sesji (**najcięższa** seria z `IsCompleted && !IsWarmup`, przy remisie więcej powtórzeń),
  - zaimplementuj `ISettingsService` / `SettingsService` na bazie `Preferences` (domyślny czas przerwy, wibracje, `KeepScreenOn`).
- **Done gdy:** logika obliczeniowa jest całkowicie odseparowana od MAUI/UI i gotowa pod testy jednostkowe.

---

## Faza 2: Timer przerw

### - [x] T06 — `RestTimerService`
- **Tryb:** pojedynczo
- **Zakres:**
  - zaimplementuj `IRestTimerService` / `RestTimerService` w `SetFlow.Core` z wstrzykiwanym `TimeProvider` i `IVibrationService` (bez bezpośrednich wywołań `DateTimeOffset.UtcNow` i `Vibration.Default`),
  - maszyna stanów (`Idle`, `Running`, `Paused`, `Finished`) oparta na `targetEndTimeUtc` z persystencją stanu (`targetEndTimeUtc`, `isPaused`, `remainingSeconds`) w `Preferences`, aby przerwa przetrwała wygaszenie ekranu i ubicie procesu,
  - akcje i przypadki brzegowe: start (czas `0 s` nie uruchamia timera), pauza/wznów, `-15 s` (clamp do `0` i koniec bez wibracji), `+30 s` (w pauzie zwiększa `remainingSeconds`, w `Finished` startuje 30 s), pomiń/reset,
  - dodaj implementację `IVibrationService` w `SetFlow` opartą na `Vibration.Default` (fallback gdy niewspierana) — wibracja na pierwszym planie zgodnie z `SPEC.md` (bez `POST_NOTIFICATIONS` / Foreground Service),
  - podepnij `Window.Resumed` w `App.xaml.cs` do wywołania `OnResumed()` (przeliczenie czasu; bez spóźnionej wibracji, jeśli koniec minął > 5 s temu).
- **Done gdy:** timer zachowuje poprawny czas po zminimalizowaniu, wygaszeniu ekranu i restarcie aplikacji.

---

## Faza 3: Ekrany aplikacji

> **Ważne:** zalecana realizacja sekwencyjna ze spięciem DI na bieżąco. W trybie `/swarm` workerzy nie dotykają plików współdzielonych (lista na górze pliku), a testy przepływu E2E przenoszone są do T11.

### - [x] T07 — Zarządzanie planami i bazą ćwiczeń (`PlansPage`, `PlanEditorPage`, `ExercisesPage`)
- **Tryb:** sekwencyjnie lub `Swarm A` (`@plans`)
- **Zakres:**
  - tworzenie, edycja i usuwanie własnych planów (np. FBW A/B, Push/Pull/Legs) z potwierdzeniem `DisplayAlertAsync`,
  - wybór ćwiczeń, zmiana kolejności przyciskami góra/dół (`SortOrder`, bez drag-and-drop), domyślna liczba serii i czas przerwy (sekundy) w planie,
  - `ExercisesPage` otwierane z zakładki **Plany**: dodawanie, edycja i usuwanie/archiwizacja własnych ćwiczeń z potwierdzeniem `DisplayAlertAsync`,
  - stosuj `x:DataType` (`SourceGen`) oraz krótkie, naturalne polskie etykiety i komunikaty.
- **Done gdy:** użytkownik może utworzyć własny plan z nowymi ćwiczeniami, ustawić kolejność i zapisać go w SQLite.

### - [x] T08 — Aktywny trening (`WorkoutPage`)
- **Tryb:** sekwencyjnie lub `Swarm A` (`@workout`)
- **Zakres:**
  - start treningu z wybranego planu albo pustego „szybkiego treningu” (z wyborem: wznów lub porzuć, gdy istnieje aktywna sesja),
  - dodawanie ćwiczenia w trakcie sesji (od razu wstawia 1 nieodhaczoną serię) oraz dodawanie/usuwanie serii,
  - podpowiedź ostatniego wyniku dla danego ćwiczenia (np. `Ostatnio: 80 kg x 8`),
  - logowanie serii: ciężar w `kg` (wspólny helper z przecinkiem i kropką), powtórzenia, znacznik rozgrzewki (`IsWarmup`), odhaczenie serii (`IsCompleted`),
  - automatyczne uruchamianie `RestTimerService` po odhaczeniu serii + panel timera (`-15 s`, `+30 s`, pauza, pomiń),
  - zapis na żywo do SQLite, wznawianie przerwanej sesji oraz ostrzeżenie/blokada przed ukończeniem pustej sesji,
  - sterowanie `DeviceDisplay.Current.KeepScreenOn` na `MainThread` (z resetem na `false` przy wyjściu z `WorkoutPage`, przełączeniu zakładki, końcu/porzuceniu sesji, wyłączeniu opcji w `SettingsPage` i przejściu w tło),
  - stosuj `x:DataType` (`SourceGen`) oraz krótkie, naturalne polskie etykiety i komunikaty.
- **Done gdy:** pełny trening zapisuje się na żywo w SQLite i poprawnie wznawia po ponownym otwarciu apki.

### - [x] T09 — Wykresy progresu i historia (`LineChartDrawable`, `ProgressPage`)
- **Tryb:** sekwencyjnie lub `Swarm B` (`@progress`)
- **Zakres:**
  - utwórz lekki wykres liniowy w `Controls/LineChartDrawable.cs` oparty na `GraphicsView` (`IDrawable`) — linia, etykiety min/max osi Y, skrajne daty, bezpieczna obsługa 0 i 1 punktu (bez zoomu, tooltipów i zewnętrznych bibliotek),
  - na `ProgressPage` dodaj wybór ćwiczenia, przełącznik metryki (**max ciężar** / **szacowany 1RM** / **objętość robocza**) oraz kartę rekordów (PR),
  - dodaj sekcję **Historia sesji** z podglądem szczegółów (`SessionDetailPage` lub modal) i usuwaniem zakończonych treningów z potwierdzeniem `DisplayAlertAsync`,
  - stosuj `x:DataType` (`SourceGen`) oraz krótkie, naturalne polskie etykiety i komunikaty.
- **Done gdy:** po zapisaniu co najmniej 2 ukończonych sesji poprawnie rysuje się wykres progresu i wyświetla historia.

### - [x] T10 — Ustawienia i kopia zapasowa (`SettingsPage`, `BackupService`)
- **Tryb:** sekwencyjnie lub `Swarm B` (`@settings`)
- **Zakres:**
  - ekran `SettingsPage`: domyślny czas przerwy, przełączniki wibracji i `KeepScreenOn` (`x:DataType`),
  - `BackupService` (zwykła klasa, przez natywne `Share` / `FilePicker`):
    - **eksport/import JSON:** koperta `{ schemaVersion, appVersion, exportedAtUtc, ... }`; import jako **atomowe nadpisanie całej bazy w jednej transakcji SQLite** po walidacji schematu/referencji i potwierdzeniu (zablokowany podczas aktywnej sesji); `FilePicker` z fallbackiem MIME `*/*` na Androidzie,
    - **eksport CSV (pod polski Excel):** UTF-8 z BOM, separator `;`, cytowanie RFC 4180, neutralizacja formuł (`'` przed `=+-@`), 1 wiersz = 1 ukończona seria (`DataUtc`, `Plan`, `Cwiczenie`, `Partia`, `CiezarKg`, `Powtorzenia`, `Rozgrzewka`, `Notatki`),
  - stosuj krótkie, naturalne polskie etykiety i komunikaty.
- **Done gdy:** kopia JSON eksportuje się i odtwarza bez tworzenia duplikatów i kolizji ID, CSV poprawnie otwiera polskie znaki i kolumny, a ustawienia zapisują się trwale.

---

## Faza 4: Spięcie, testy i szlify

### - [x] T11 — Rejestracja DI, trasy i testy jednostkowe (`SetFlow.Tests`)
- **Tryb:** koordynator / pojedynczo
- **Zakres:**
  - zweryfikuj/podepnij wszystkie serwisy, ViewModele i strony w `MauiProgram.cs`, trasy podstron w `AppShell.xaml.cs` (`Routing.RegisterRoute`) oraz `Window.Resumed` w `App.xaml.cs`,
  - utwórz projekt testów jednostkowych `xUnit` `SetFlow.Tests` (`net10.0`, referencja do `SetFlow.Core`) pokrywający:
    - `ProgressCalculator`: `r == 0`, `r == 1`, `r > 1`, `w == 0`, sama rozgrzewka, nieodhaczone serie, pusta historia, `Ostatnio:`, 1 punkt wykresu,
    - `RestTimerService` (z fałszywym `TimeProvider` i stubem `IVibrationService`): start/`0 s`, pauza/wznów, `-15 s` poniżej 0, `+30 s` w pauzie i po końcu, `OnResumed()` przed i > 5 s po czasie,
    - helper parsowania `kg` (`,`, `.`, puste, ujemne, błędny format),
    - serializacja/deserializacja koperty JSON (walidacja `schemaVersion`, round-trip).
- **Done gdy:** `dotnet build -f <target>` i `dotnet test` przechodzą bez błędów.

### - [x] T12 — Stany puste, UX i smoke build `Release`
- **Tryb:** pojedynczo
- **Zakres:**
  - dodaj czytelne stany puste (*empty states*) na ekranach `PlansPage`, `ExercisesPage`, `ProgressPage` i `WorkoutPage`,
  - zweryfikuj spójność stylów na wszystkich widokach oraz wygodę `Keyboard.Numeric` i wpisywania przecinka/kropki na polskiej klawiaturze Android/iOS,
  - stosuj krótkie, naturalne polskie etykiety i komunikaty,
  - wykonaj finalną weryfikację `dotnet build -f <target>`, `dotnet test` oraz smoke build `Release` dla targetu mobilnego (zgodność `sqlite-net-pcl`/`SQLitePCLRaw` z AOT/trimming i 16 KB page size Android 15+).
- **Done gdy:** aplikacja działa stabilnie od czystego pierwszego uruchomienia do zapisanego treningu, wykresu i backupu, a wszystkie testy przechodzą.

---

---

## V2: Dopieszczenie DESIGN.md i nowe funkcje

### Faza 5: Spójność wizualna i migracja danych

#### - [x] T13 — Dopieszczenie całego UI według `DESIGN.md`
- **Tryb:** pojedynczo
- **Zakres:**
  - przejrzyj wszystkie istniejące widoki (`AppShell`, `WorkoutPage`, `PlansPage`, `PlanEditorPage`, `ExercisesPage`, `ProgressPage`, `SettingsPage`, `LineChartDrawable`) i doprowadź je do pełnej zgodności z `DESIGN.md` (odcienie grafitu `#0F0F10`/`#171719`/`#212124`, ramki `1px` `#2A2A2E`, brak cieni, monospace dla liczb i timera, cienkie ikony liniowe bez emoji),
  - zweryfikuj spójność odstępów w proporcjach mobilnych (np. okno ~`420 × 860 px`) i kontrast na ciemnym ekranie,
  - jeśli w `Resources/Fonts/` dodano czcionki TTF (np. Inter / JetBrains Mono), zarejestruj je w `MauiProgram.cs`; w przeciwnym razie zostaw czyste aliasy systemowe sans/monospace,
  - zastosuj zasady naturalnej polszczyzny z `AGENTS.md` (opcjonalnie skill `unslop`).
- **Done gdy:** wszystkie ekrany z MVP wyglądają spójnie z `DESIGN.md`, a `dotnet build` przechodzi bez błędów.

#### - [x] T14 — Migracja SQLite V2 i rozszerzone modele
- **Tryb:** pojedynczo
- **Zakres:**
  - rozszerz `WorkoutSetEntity` o opcjonalne `EffortValue` (`double?`), `EffortMode` (`EffortMode?`, żeby zmiana trybu w Ustawieniach nie psuła historii) i `Note` (`string?`),
  - w `WorkoutSessionEntity` i `ExerciseEntity` **wykorzystaj istniejące pole `Notes`** (nie twórz duplikatu `Note`),
  - dodaj nową encję `BodyMeasurementEntity` (`Id`, `MeasuredAtUtc`, `WeightKg`, `WaistCm`, `ChestCm`, `BicepCm`, `ThighCm`, `HipsCm`, `Note`),
  - dodaj enum `EffortMode` (`Off`, `Rpe`, `Rir`) i DTO dla statystyk pomiarów oraz dni aktywności,
  - wprowadź bezpieczną migrację schematu w `DatabaseService` (kopia `.bak` wykonywana przed DDL, zachowanie istniejących danych z MVP, aktualizacja `ExportBackupAsync`/`ReplaceAllDataAsync`/`BackupSerializer` w tym samym kroku co podbicie `SchemaVersion = 2`) oraz CRUD dla `BodyMeasurementEntity`.
- **Done gdy:** aplikacja uruchamia się na istniejącej bazie z MVP bez utraty danych i obsługuje zapis nowych pól oraz pomiarów ciała.

---

### Faza 6: RPE / RIR i notatki

#### - [x] T15 — Ustawienia trybu RPE / RIR i logika pomocnicza
- **Tryb:** pojedynczo
- **Zakres:**
  - rozszerz `ISettingsService` / `SettingsService` o `EffortMode` (`Off` / `Rpe` / `Rir`) oraz `WeeklyWorkoutGoal` (domyślnie `3`),
  - dodaj wybór trybu RPE/RIR i celu tygodniowego w `SettingsPage`,
  - dodaj mały helper do walidacji/formatowania wartości (`RPE 6.0–10.0` co `0.5`, `RIR 0–5`) bez zależności od UI,
  - zastosuj zasady naturalnej polszczyzny z `AGENTS.md` (opcjonalnie skill `unslop`).
- **Done gdy:** ustawienia przeżywają restart aplikacji i poprawnie formatują etykiety RPE/RIR.

#### - [x] T16 — RPE / RIR oraz notatki na `WorkoutPage`, `ExercisesPage` i w historii
- **Tryb:** pojedynczo (po `T15`)
- **Zakres:**
  - na `WorkoutPage` (gdy tryb ≠ `Off`) dodaj kompaktowy wybór RPE/RIR przy serii oraz małą ikonę notatki dla pojedynczej serii i dla całego ćwiczenia (modal/inline bez rozpychania wiersza),
  - dodaj pole notatki sesji przy kończeniu lub podglądzie treningu,
  - rozszerz podpowiedź z poprzedniego treningu o ostatnie RPE/RIR i podgląd notatki ćwiczenia,
  - pokaż RPE/RIR i notatki w podglądzie sesji w historii na `ProgressPage`,
  - zachowaj estetykę z `DESIGN.md` (dyskretne odznaki i ikony liniowe),
  - zastosuj zasady naturalnej polszczyzny z `AGENTS.md` (opcjonalnie skill `unslop`).
- **Done gdy:** notatki i RPE/RIR zapisują się w SQLite, wracają po wznowieniu sesji i widać je przy kolejnym treningu oraz w historii.

---

### Faza 7: Pomiary ciała i wykresy

#### - [x] T17 — Kalkulator pomiarów ciała (`BodyMetricsCalculator`)
- **Tryb:** `Swarm V2-A` (`@bodycalc`) lub pojedynczo
- **Zakres:**
  - utwórz czystą klasę `BodyMetricsCalculator` (oddzieloną od UI) liczącą serię punktów dla wybranej metryki i zakresu (`1M` / `3M` / `6M` / `Rok` / `Wszystko`),
  - wyliczaj ostatnią wartość, deltę vs poprzedni pomiar oraz deltę w wybranym okresie,
  - dodaj obsługę pustych wartości (np. pomiar samej wagi bez obwodów nie psuje wykresu obwodów).
- **Done gdy:** kalkulator nie zależy od UI i jest gotowy pod testy jednostkowe.

#### - [x] T18 — Widok pomiarów ciała (sekcja `Pomiary` w `Progres`)
- **Tryb:** pojedynczo (sekwencyjnie przed `T20` — oba dotykają `ProgressPage.*`)
- **Zakres:**
  - dodaj przełącznik segmentowy w `ProgressPage` (`Ćwiczenia` | `Aktywność` | `Pomiary`) — zachowaj 4 główne zakładki w `AppShell`,
  - zbuduj widok `Pomiary`: wybór metryki (waga, pas, klatka, biceps, udo, biodra), przełącznik zakresu (`1M`/`3M`/`6M`/`Rok`/`Wszystko`), karta KPI z ostatnim pomiarem i deltą, wykres na istniejącym `LineChartDrawable`, lista wpisów z edycją i usuwaniem (z potwierdzeniem),
  - szybki formularz dodawania wpisu z akceptacją przecinka i kropki,
  - trzymaj styl `DESIGN.md` i zastosuj zasady naturalnej polszczyzny z `AGENTS.md` (opcjonalnie skill `unslop`).
- **Done gdy:** można dodać, edytować i usunąć pomiary oraz zobaczyć płynny wykres dla każdej metryki.

---

### Faza 8: Kalendarz treningów, serie i mapa aktywności

#### - [x] T19 — Kalkulator aktywności i serii (`ActivityCalendarCalculator`)
- **Tryb:** `Swarm V2-A` (`@activitycalc`) lub pojedynczo
- **Zakres:**
  - utwórz czystą klasę `ActivityCalendarCalculator` (oddzieloną od UI) grupującą ukończone sesje po lokalnej dacie,
  - wyznaczaj poziom intensywności dnia (`0–4`) na podstawie liczby serii roboczych (bez rozgrzewkowych),
  - licz: bieżącą i najdłuższą serię aktywnych dni, bieżącą serię tygodniową względem `WeeklyWorkoutGoal` (tygodnie liczone poniedziałek–niedziela) oraz liczbę treningów w bieżącym miesiącu,
  - przygotuj strukturę danych dla siatki ostatnich `12–16` tygodni oraz siatki wybranego miesiąca.
- **Done gdy:** kalkulator poprawnie obsługuje strefę czasową użytkownika, puste dni i granicę roku/miesiąca.

#### - [x] T20 — `ActivityHeatmapDrawable` + sekcja `Aktywność` w `Progres`
- **Tryb:** pojedynczo (po `T18` i `T19` — konflikt z `T18` na `ProgressPage.*`)
- **Zakres:**
  - utwórz `Controls/ActivityHeatmapDrawable.cs` (`GraphicsView` / `IDrawable`) rysujący mapę aktywności zgodnie z `DESIGN.md` (stonowana skala `#171719` → `#34D399`, bez ramek siatki),
  - w sekcji `Aktywność` dodaj karty KPI (seria dni, seria tygodniowa vs cel, treningi w miesiącu), mapę aktywności oraz widok miesiąca z przełączaniem `< / >`,
  - obsłuż kliknięcie/wybór dnia z wyświetleniem krótkiego podsumowania treningów z tego dnia i przejściem do szczegółów sesji,
  - zastosuj zasady naturalnej polszczyzny z `AGENTS.md` (opcjonalnie skill `unslop`).
- **Done gdy:** po ukończeniu treningów w różnych dniach mapa i kalendarz poprawnie kolorują dni i pokazują szczegóły sesji.

---

### Faza 9: Dźwięk i powiadomienia timera w tle

#### - [x] T21 — `ILocalNotificationService` (Android + iOS + bezpieczny stub dla Windows)
- **Tryb:** pojedynczo
- **Zakres:**
  - zdefiniuj `ILocalNotificationService` (`RequestPermissionAsync`, `ScheduleRestFinishedAsync(DateTimeOffset triggerAtUtc, string title, string body, bool playSound, bool vibrate)`, `CancelRestFinishedAsync`),
  - zaimplementuj natywną obsługę na **Androidzie** (uprawnienie `POST_NOTIFICATIONS` w manifeście i zapytanie runtime dla Android 13+, 4 stałe kanały powiadomień dla kombinacji dźwięk/wibracja z uwagi na niemutowalność `NotificationChannel` na Android 8+, `BroadcastReceiver` z `Exported = false`, `PendingIntentFlags.Immutable`, jawny fallback dla `AlarmManager` na Android 12–15+, planowanie i anulowanie po stałym ID),
  - zaimplementuj natywną obsługę na **iOS** (`UNUserNotificationCenter` — zgoda, `WillPresentNotification`, walidacja interwału `> 0`, planowanie z dźwiękiem i anulowanie),
  - dodaj prosty no-op w gałęzi `#else` (dla Windows i `net10.0-maccatalyst`), żeby projekt dalej budował się bez błędów na desktopie.
- **Done gdy:** projekt kompiluje się na target Android (oraz Windows, jeśli używasz go do podglądu), a kod Android/iOS obsługuje zaplanowanie i anulowanie powiadomienia.

#### - [x] T22 — Integracja dźwięku i powiadomień z `RestTimerService` + Ustawienia
- **Tryb:** pojedynczo (po `T21`)
- **Zakres:**
  - podepnij `ILocalNotificationService` do `RestTimerService` z serializowaną kolejką / tokenem generacji (ochrona przed wyścigiem sync → async przy szybkim `-15 s`, `+30 s`, `Pomiń`): planowanie na `targetEndTimeUtc` przy starcie/wznowieniu/zmianie czasu w stanie `Running`, anulowanie i czyszczenie przy `Pomiń` / `Pauza` / `Finish()` / zakończeniu sesji / `OnResumed()` oraz przeplanowanie po zmianie przełączników w `SettingsPage`,
  - dodaj w `SettingsService` i `SettingsPage` przełączniki: **Dźwięk po przerwie** i **Powiadomienie w tle** (oraz obsługę braku zgody na powiadomienia z czytelnym komunikatem),
  - zastosuj zasady naturalnej polszczyzny z `AGENTS.md` (opcjonalnie skill `unslop`).
- **Done gdy:** po odhaczeniu serii i zablokowaniu ekranu na telefonie Android/iOS przychodzi powiadomienie z dźwiękiem po zakończeniu przerwy, a `Pomiń` anuluje je poprawnie.

---

### Faza 10: Kopia zapasowa V2, testy i audyt końcowy

#### - [x] T23 — `BackupService` V2 (JSON `v2` + kompatybilność z `v1` + CSV pomiarów)
- **Tryb:** pojedynczo
- **Zakres:**
  - podnieś format eksportu JSON do `schemaVersion: 2` (uwzględniając `EffortValue`, notatki ćwiczeń/serii/sesji oraz tabelę `BodyMeasurementEntity`),
  - zachowaj bezpieczny import starszych kopii z MVP (`schemaVersion` brak lub `1`) bez błędów i duplikatów — przy braku `schemaVersion` wymagaj obecności co najmniej jednej znanej sekcji danych MVP (odrzucaj `{}` oraz wersje `<= 0` i `> 2`),
  - dodaj przycisk **Eksportuj pomiary (CSV)** obok eksportu treningów w `SettingsPage`,
  - zastosuj zasady naturalnej polszczyzny z `AGENTS.md` (opcjonalnie skill `unslop`).
- **Done gdy:** zarówno kopia `v1`, jak i `v2` importują się poprawnie bez duplikatów i bez utraty danych.

#### - [x] T24 — Testy jednostkowe (`xUnit`), stany puste i finalny przegląd
- **Tryb:** pojedynczo
- **Zakres:**
  - dodaj testy jednostkowe `xUnit` dla: `BodyMetricsCalculator`, `ActivityCalendarCalculator` (serie dni, serie tygodniowe, przejście miesiąca/roku, puste dni), helpera RPE/RIR oraz importu JSON `v1` → `v2`,
  - sprawdź stany puste (*empty states*) nowych sekcji (`Pomiary`, `Aktywność`, brak notatki),
  - zweryfikuj spójność `DESIGN.md` i zasad `AGENTS.md`, uruchom `dotnet build` (target Android/Windows) oraz `dotnet test`.
- **Done gdy:** wszystkie testy i buildy przechodzą, a nowe ekrany działają czysto przy pustej bazie.

---

## V2.1: Porządek w UI, czytelne oznaczenia, bez skrótów i własna baza ćwiczeń

### - [x] T25 — Standardy sekcji, etykiet i stylów (`DESIGN.md` + `Resources/Styles`)
- **Tryb:** pojedynczo
- **Zakres:**
  - dodaj w `Resources/Styles` reużywalne style dla: nagłówków sekcji, podpisanych pól formularza (etykieta zawsze nad polem `Entry`), kart z większym oddechem (`padding 14–16`, odstępy między sekcjami `18–22`), jednego stylu CTA głównego oraz przycisków drugorzędnych/destrukcyjnych,
  - usuń wzorce „gołych” ikon bez podpisu tam, gdzie nie jest oczywiste ich znaczenie,
  - stosuj pełne nazwy bez skrótów zgodnie z sekcją 7 w `DESIGN.md`,
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów.
- **Done gdy:** wspólne style są gotowe do użycia na wszystkich ekranach, a `dotnet build` przechodzi bez błędów.

### - [x] T26 — Usunięcie narzuconej bazy ćwiczeń i globalny zapis z edytora
- **Tryb:** pojedynczo
- **Zakres:**
  - usuń automatyczne seedowanie domyślnych ćwiczeń przy pierwszym uruchomieniu w `DatabaseService` (bez kasowania danych u osób, które mają już zapisane treningi lub plany w SQLite),
  - dodaj metodę `GetOrCreateExerciseAsync(string name, MuscleGroup group)` z normalizacją (`Trim`, bez rozróżniania wielkości liter), żeby nie tworzyły się duplikaty,
  - zaktualizuj `PlanEditorPage` (oraz dodawanie ćwiczenia w szybkim treningu na `WorkoutPage`): jedno czytelne pole z podpowiedziami z własnej bazy; nowa nazwa automatycznie zapisuje się globalnie i trafia do planu,
  - w `ExercisesPage` (nagłówek „Twoje ćwiczenia”) zostaw zarządzanie własną bazą (edycja nazwy/partii/notatki, usuwanie nieużywanych pozycji, opcjonalne „Usuń nieużywane”),
  - zweryfikuj, czy `BackupService` (`v1`/`v2`) działa poprawnie także przy całkowicie pustej bazie na starcie,
  - stosuj pełne nazwy bez skrótów zgodnie z sekcją 7 w `DESIGN.md`,
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów.
- **Done gdy:** świeża instalacja ma pustą bazę ćwiczeń, dodanie nowego ćwiczenia w edytorze planu zapisuje je globalnie i podpowiada je w kolejnym planie, a stare dane z migracji są nienaruszone.

### - [x] T27 — Porządki i oznaczenia na ekranie `Trening` (`WorkoutPage`)
- **Tryb:** pojedynczo (po `T25`, `T26`)
- **Zakres:**
  - rozdziel dwa czytelne stany widoku: **Start treningu** (karta „Wznów trening” jeśli sesja trwa, prosta lista planów, wyraźny przycisk „Szybki trening”) oraz **Aktywny trening**,
  - w aktywnym treningu ustaw przejrzystą kartę na każde ćwiczenie: nagłówek (nazwa + partia + przycisk opcji/notatki), linia `Ostatnio: ...` ponad wierszem lub pod numerem serii oraz maksymalnie 4 kolumny (`Seria`, `Ciężar (kg)`, `Powtórzenia`, `Zrobione`),
  - przenieś rzadsze elementy (`Trudność serii` / `Zapas powtórzeń` ze słownym opisem skali, notatka serii, notatka ćwiczenia, dodanie/zmiana kolejności/usuwanie) pod wiersz lub do lekkiego panelu/okna zamiast ściskać je w głównym wierszu,
  - timer przerw pokazuj jako osobny, wyraźnie podpisany pasek (`Przerwa` + czas + `-15 sek.`, `+30 sek.`, `Pomiń`) tylko wtedy, gdy odlicza albo jest zapauzowany,
  - notatkę sesji i podsumowanie przenieś do prostego kroku kończenia treningu (po kliknięciu `Zakończ`),
  - stosuj pełne nazwy bez skrótów zgodnie z sekcją 7 w `DESIGN.md`,
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów.
- **Done gdy:** na ekranie treningu od razu widać, co jest aktualnym krokiem, każda kolumna i przycisk są opisane pełnymi polskimi nazwami, a notatki nie zaśmiecają listy serii.

### - [x] T28 — Porządki na ekranach `Plany`, `PlanEditorPage` i `ExercisesPage`
- **Tryb:** pojedynczo (po `T25`, `T26`)
- **Zakres:**
  - `PlansPage`: wyraźny podział na dwie sekcje — **Twoje plany** (czyste karty z nazwą, liczbą ćwiczeń/serii i prostą akcją) oraz **Twoje ćwiczenia** (osobny wiersz/sekcja z licznikiem zapisanych ćwiczeń),
  - `PlanEditorPage`: podział na 3 wyraźnie zatytułowane sekcje: **1. Plan** (podpisane pole `Nazwa planu`, przykłady `Całe ciało` / `Góra–Dół`), **2. Ćwiczenia w planie** (czytelna lista z podpisanymi polami `Serie` i `Przerwa (sekundy)` oraz wygodnym usuwaniem/kolejnością), **3. Dodaj ćwiczenie** (pole z podpowiedziami + wybór partii + przycisk `Dodaj`),
  - jeden główny przycisk `Zapisz plan` w stałym, łatwo dostępnym miejscu,
  - stosuj pełne nazwy bez skrótów zgodnie z sekcją 7 w `DESIGN.md`,
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów.
- **Done gdy:** użytkownik bez instrukcji przechodzi od pustego stanu do zapisanego planu z własnymi ćwiczeniami.

### - [x] T29 — Porządki w `Progres` i `Ustawienia`
- **Tryb:** pojedynczo (po `T25`)
- **Zakres:**
  - `ProgressPage`: wyraźny przełącznik `Ćwiczenia` | `Aktywność` | `Pomiary` z odstępem pod spodem; każda podsekcja podzielona na osobne, podpisane karty (wykres osobno, kluczowe liczby osobno, historia sesji w osobnej sekcji z tytułem „Historia treningów”), pełne nazwy metryk i zakresów (`Największy ciężar`, `Maks na 1 powtórzenie`, `Łączny ciężar`, `Rekord życiowy`, `Dni z rzędu`, `Tygodnie z celem`, `Miesiąc` / `3 miesiące` / `6 miesięcy`) z krótką 1-linijkową podpowiedzią przy mniej oczywistych wynikach,
  - `SettingsPage`: podział na wyraźne grupy z nagłówkami: **Trening i timer**, **Powiadomienia**, **Kopia zapasowa**, **Baza ćwiczeń** (w tym opcjonalne „Usuń nieużywane ćwiczenia”), pełne opcje *Tryb wysiłku* (`Wyłączony`, `Trudność serii (skala 6–10)`, `Zapas powtórzeń (ile jeszcze w zapasie)`) oraz krótka 1-linijkowa podpowiedź przy każdym przełączniku,
  - stosuj pełne nazwy bez skrótów zgodnie z sekcją 7 w `DESIGN.md`,
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów.
- **Done gdy:** żaden z widoków `Progres` i `Ustawienia` nie przypomina ściśniętej ściany kontrolek, a etykiety jasno opisują każdą sekcję bez żargonu i skrótów.

### - [x] T30 — Testy, stany puste i weryfikacja builda
- **Tryb:** pojedynczo
- **Zakres:**
  - dopisz/zaktualizuj testy `xUnit` dla: braku seedu na starcie, `GetOrCreateExerciseAsync` (case-insensitive, `Trim`, bez duplikatów) oraz kompatybilności backupu JSON bez domyślnych ćwiczeń,
  - przejdź scenariusz całkowicie pustego pierwszego uruchomienia (`0` ćwiczeń, `0` planów, `0` sesji, `0` pomiarów) i sprawdź, czy każdy pusty ekran pokazuje jasną, krótką wskazówkę i jeden przycisk działania,
  - uruchom `dotnet build` (Android/Windows) oraz `dotnet test`.
- **Done gdy:** buildy i testy przechodzą, a cała aplikacja jest czytelna od pierwszego uruchomienia.

### - [x] T31 — Opcjonalny przegląd resztek skrótów w całym projekcie
- **Tryb:** pojedynczo (jeśli robiłeś `T25`–`T29` wcześniej albo chcesz końcowego sprawdzenia)
- **Zakres:**
  - przeszukaj `Views/`, `ViewModels/`, `Controls/` oraz helpery formatujące teksty (w tym wykresy i powiadomienia) i usuń ewentualne pozostałości skrótów: `PR`, `1RM`, `Szac.`, `RPE`, `RIR`, `SET`, `POPRZ.`, `POWT.`, `OK`, `vs`, `Objętość robocza`, `Seria dni`, `Seria tyg.`, `FBW`/`PPL`, `1M`/`3M`/`6M`,
  - sprawdź, czy pełne słowa nie ucinają się i nie zawijają brzydko na szerokości mobilnej (`~360–420 px`),
  - zastosuj zasady ze skilla `noAI` do poprawionych tekstów i uruchom `dotnet build`.
- **Done gdy:** w widocznym interfejsie, na wykresach i w powiadomieniach nie zostały nieczytelne skróty, a układ mieści się czysto na ekranie telefonu.


---

## Uzupełnienie historii v2.1.0 (SetFlow — archiwum)
- [x] **U1** — `Resources/Styles/Icons.xaml`, style `IconButton*` / `IconPath*`, naprawa rzutowania `OnPlatform<string>` dla `MonoFont`, filtry i sortowanie na `ExercisesPage`, `DESIGN.md` sekcja 6.
- [x] **U2** — Rozbicie `ProgressPage` na czysty hub + 4 podstrony (`ExerciseProgressPage`, `BodyMetricsPage`, `ActivityCalendarPage`, `WorkoutHistoryPage`).
- [x] **U3** — Przebudowa `PlansPage`, `ExercisesPage`, `ExerciseEditorPage`, `PlanEditorPage` oraz współdzielonego `ExercisePickerPage` z przyciskiem `+ Wpisz własne ćwiczenie`.
- [x] **U4** — Przebudowa `WorkoutPage` (stany startu i aktywnego treningu, modale, rozwijane szczegóły serii, integracja z `ExercisePickerPage`).

---

## v2.2.0: Pełne przejście na Repbase, logo i stabilizacja

### - [x] T32 — Dokumentacja `Repbase v2.2.0`
- **Zakres:** dopisanie `U1`–`U4` i sekcji `v2.2.0` w `TASKA.md`, aktualizacja `SPEC.md` (hub `Progres` + 4 podstrony, `ExercisePickerPage`, pełna nazwa/identyfikatory `Repbase`), `DESIGN.md` sekcja 8, `AGENTS.md` oraz `README.md` (z banerem `docs/assets/repbase-banner.jpeg` i instrukcją migracji danych z `SetFlow v2.1.0` przez JSON).
- **Done gdy:** dokumentacja odzwierciedla stan kodu oraz przejście na `Repbase v2.2.0`.

### - [x] T33 — Logo SVG, splash screen i widoczny rebrand UI na `Repbase`
- **Zakres:** konfiguracja `appicon.svg`, `appiconfg.svg`, `splash.svg` (tło `#0F0F10`, opcjonalnie baner/znak w `SettingsPage`), zmiana `<ApplicationTitle>` na `Repbase`, podbicie wersji do `2.2.0` (`ApplicationVersion: 4`), podmiana wszystkich widocznych napisów `SetFlow` w UI, alertach, tytułach okien, powiadomieniach timera i nazwach kanału Androida oraz prefiks `repbase-` dla nowych eksportów JSON/CSV (z pełną kompatybilnością importu `setflow-*.json`, `v1`/`v2`).
- **Done gdy:** cała warstwa widoczna dla użytkownika używa spójnego brandingu `Repbase` i nowych logo SVG.

### - [x] T34 — Pełny rename techniczny (`SetFlow` → `Repbase`)
- **Zakres:** zmiana `ApplicationId` na `pl.repbase.tracker`, pliku bazy SQLite na `repbase.db3`, kluczy Preferences/kanałów powiadomień zawierających `setflow`, przeniesienie `git mv` plików/folderów (`SetFlow.sln`, `SetFlow/`, `SetFlow.Core/`, `SetFlow.Tests/` → `Repbase.*`), zamiana wszystkich `namespace`, `using`, `x:Class`, `clr-namespace:`, wpisów w `AndroidManifest.xml`, `Info.plist`, `Package.appxmanifest`, `ProjectReference`, wyczyszczenie `bin/` i `obj/` oraz sprawdzenie wyszukiwaniem pozostałości `setflow` (zostają wyłącznie obsługa importu kopii z `SetFlow v2.1.0` oraz archiwalne wzmianki w `TASKA.md`/changelogu).
- **Done gdy:** `dotnet build -f net10.0-android`, `dotnet build -f net10.0-windows10.0.19041.0` i `dotnet test Repbase.Tests/Repbase.Tests.csproj` przechodzą bez błędów.

### - [x] T35 — Spójność `SettingsPage` i `SessionDetailPage` z `Icons.xaml`
- **Zakres:** przegląd `SettingsPage` i `SessionDetailPage` pod kątem `Icons.xaml`, `IconButton*`, `SemanticProperties.Description`, `ToolTipProperties.Text`, braku skrótów z sekcji 7 `DESIGN.md`, braku bezpośrednich rzutowań `OnPlatform<string>` oraz dodanie w `SettingsPage` dyskretnej stopki (`Repbase 2.2.0 · Lokalna baza offline` + krótka informacja o imporcie kopii z `SetFlow`).
- **Done gdy:** wszystkie ekrany trzymają jednolity styl `DESIGN.md` + `Icons.xaml`.

### - [x] T36 — Usunięcie ostrzeżeń `MVVMTK0045` (`partial` property pod WinRT/AOT)
- **Zakres:** migracja pól `[ObservableProperty]` w ViewModelach na składnię `partial` property bez zmiany logiki ani nazw bindowań XAML.
- **Done gdy:** buildy Windows i Android kończą się bez ostrzeżeń `MVVMTK0045` i bez błędów.

### - [ ] T37 — Testy migracji z `SetFlow`, Release APK (AOT) i notatka `v2.2.0`
- **Zakres:** testy `xUnit` dla backupu pustej bazy, importu starszych kopii `SetFlow` (`v1`/`v2`, nazwy `setflow-*` oraz `repbase-*`) i deduplikacji `GetOrCreateExerciseAsync`; pełne przebiegi `dotnet test`, Debug Android, Debug Windows oraz Release APK (`dotnet publish -f net10.0-android -c Release -p:AndroidPackageFormat=apk` AOT); przygotowanie opisu GitHub Release `v2.2.0` z krótką instrukcją przeniesienia danych z `SetFlow v2.1.0`.
- **Done gdy:** wszystkie testy i buildy (w tym Release APK AOT) przechodzą, a opis wydania jest gotowy.

## Instrukcja pracy w Antigravity

Szablon promptu dla pojedynczego tasku:

> Przeczytaj `AGENTS.md`, `SPEC.md` i `TASKA.md`. W trybie `ponytail` (najprostszy działający kod) zrealizuj wyłącznie task **TXX**. Nie używaj Firebase ani GCP i nie zmieniaj niezwiązanych plików. Po zakończeniu uruchom `dotnet build -f <target>` (oraz `dotnet test`, gdy są testy) i wypisz zmienione pliki.

Po zakończeniu każdego tasku oznacz go jako `[x]` w `TASKA.md` i zrób krótki commit.



