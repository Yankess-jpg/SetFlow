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

## Instrukcja pracy w Antigravity

Szablon promptu dla pojedynczego tasku:

> Przeczytaj `AGENTS.md`, `SPEC.md` i `TASKA.md`. W trybie `ponytail` (najprostszy działający kod) zrealizuj wyłącznie task **TXX**. Nie używaj Firebase ani GCP i nie zmieniaj niezwiązanych plików. Po zakończeniu uruchom `dotnet build -f <target>` (oraz `dotnet test`, gdy są testy) i wypisz zmienione pliki.

Po zakończeniu każdego tasku oznacz go jako `[x]` w `TASKA.md` i zrób krótki commit.
