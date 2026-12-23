# Tasks — SetFlow (.NET MAUI)

Lokalna aplikacja mobilna offline (Android/iOS) do śledzenia treningów siłowych: własne plany, logowanie serii i ciężarów, timer przerw oraz wykresy progresu.

- **Stack:** `.NET MAUI` (VS 2026), `CommunityToolkit.Mvvm`, `sqlite-net-pcl`, `GraphicsView` (`IDrawable`), `xUnit`
- **Zakazy:** bez backendu, bez kont, bez API LLM, bez `firebase` / `google-cloud-developer` / `figma` / `gdocs`
- **Pliki współdzielone w `swarm`:** `.csproj`, `MauiProgram.cs`, `AppShell.xaml`, `Resources/` (edytuje wyłącznie koordynator / pojedynczy task)

---

## Faza 0: Fundament projektu

### - [ ] T01 — Szkielet projektu, pakiety i nawigacja
- **Tryb:** pojedynczo
- **Zakres:**
  - sprawdź targety i wersję SDK w pliku `.csproj` projektu `SetFlow`,
  - dodaj paczki NuGet: `CommunityToolkit.Mvvm` oraz `sqlite-net-pcl` (zweryfikuj, czy dla Android/iOS potrzebny jest też `SQLitePCLRaw.bundle_green`),
  - utwórz foldery: `Models/`, `Services/`, `ViewModels/`, `Views/`, `Controls/`,
  - skonfiguruj `AppShell.xaml` z 4 zakładkami po polsku: **Trening**, **Plany**, **Progres**, **Ustawienia** (proste strony-placeholdery w `Views/`),
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów.
- **Done gdy:** projekt buduje się bez błędów (`dotnet build` dla targetu Android) i widać 4 puste zakładki.

### - [ ] T02 — Style i uprawnienia platformowe
- **Tryb:** pojedynczo
- **Zakres:**
  - skonfiguruj spójny, kontrastowy motyw pod siłownię w `Resources/Styles` (kolory, karty, przyciski, pola liczbowe),
  - dodaj uprawnienie `VIBRATE` w `AndroidManifest.xml` (bez uprawnień internetu i aparatu).
- **Done gdy:** projekt buduje się bez błędów i ma spójne zasoby stylów.

---

## Faza 1: Modele, baza SQLite i logika obliczeń

### - [ ] T03 — Encje SQLite, enumy i DTO
- **Tryb:** pojedynczo
- **Zakres:**
  - utwórz encje w `Models/`: `ExerciseEntity`, `WorkoutPlanEntity`, `PlanExerciseEntity`, `WorkoutSessionEntity`, `WorkoutSetEntity`,
  - dodaj enumy partii mięśniowych,
  - utwórz proste DTO pod punkty wykresów, rekordy (PR) i podpowiedzi poprzednich serii.
- **Done gdy:** modele pokrywają wszystkie relacje ze `SPEC.md` i projekt kompiluje się bez ostrzeżeń/błędów.

### - [ ] T04 — `DatabaseService` (SQLite + seed ćwiczeń)
- **Tryb:** pojedynczo
- **Zakres:**
  - zaimplementuj `IDatabaseService` / `DatabaseService` (`SQLiteAsyncConnection`, transakcje),
  - dodaj CRUD dla ćwiczeń, planów, powiązań `PlanExercise`, sesji i serii,
  - obsłuż wznawianie nieukończonej sesji (`IsCompleted = false`),
  - przy pierwszym uruchomieniu zasil bazę (~20 popularnych ćwiczeń po polsku),
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów (nazwy startowych ćwiczeń i ewentualne komunikaty).
- **Done gdy:** dane oraz seed startowych ćwiczeń zapisują się i odczytują poprawnie po restarcie aplikacji.

### - [ ] T05 — `ProgressCalculator` i `SettingsService`
- **Tryb:** pojedynczo
- **Zakres:**
  - zaimplementuj `IProgressCalculator` / `ProgressCalculator` jako czystą logikę odseparowaną od UI:
    - objętość robocza (suma `ciężar * powtórzenia` z pominięciem serii `IsWarmup`),
    - szacowany 1RM ze wzoru Epleya: `w * (1 + r / 30)` dla `r > 1` oraz `w` dla `r == 1`,
    - rekordy życiowe (PR) i dane do wykresów,
    - pobieranie ostatnich wyników z poprzedniej ukończonej sesji,
  - zaimplementuj `ISettingsService` / `SettingsService` na bazie `Preferences` (domyślny czas przerwy, wibracje, `KeepScreenOn`).
- **Done gdy:** logika obliczeniowa i ustawienia nie zależą od warstw UI i są gotowe pod testy jednostkowe.

---

## Faza 2: Timer przerw

### - [ ] T06 — `RestTimerService`
- **Tryb:** pojedynczo
- **Zakres:**
  - zaimplementuj `IRestTimerService` / `RestTimerService` liczący pozostały czas na bazie `targetEndTimeUtc` (`DateTimeOffset.UtcNow`),
  - dodaj obsługę powrotu do aplikacji (`OnResume`), żeby licznik nie gubił sekund po wygaszeniu ekranu,
  - dodaj akcje: start, pauza/wznów, `-15 s`, `+30 s`, pomiń/reset,
  - na koniec odliczania uruchom wibrację (`Vibration.Default`) z bezpiecznym fallbackiem dla urządzeń bez wsparcia i przełącznikiem z Ustawień.
- **Done gdy:** timer zachowuje poprawny czas po zminimalizowaniu lub wygaszeniu ekranu.

---

## Faza 3: Ekrany aplikacji

### - [ ] T07 — Zarządzanie planami i bazą ćwiczeń (`PlansPage`, `PlanEditorPage`, `ExercisesPage`)
- **Tryb:** `Swarm A` (`@plans`) lub pojedynczo
- **Zakres:**
  - tworzenie, edycja i usuwanie własnych planów (np. FBW A/B, Push/Pull/Legs),
  - wybór ćwiczeń, zmiana kolejności, domyślna liczba serii i czas przerwy (sekundy) w planie,
  - lista ćwiczeń z możliwością dodawania, edycji i usuwania własnych pozycji,
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów.
- **Done gdy:** użytkownik może utworzyć własny plan z nowymi ćwiczeniami i ustawioną kolejnością.

### - [ ] T08 — Aktywny trening (`WorkoutPage`)
- **Tryb:** `Swarm A` (`@workout`) lub pojedynczo
- **Zakres:**
  - start treningu z wybranego planu albo pustego „szybkiego treningu”,
  - podpowiedź ostatniego wyniku dla danego ćwiczenia (np. `Ostatnio: 80 kg x 8`),
  - logowanie serii: ciężar w `kg` (akceptuje przecinek i kropkę), powtórzenia, znacznik rozgrzewki (`IsWarmup`), odhaczenie serii (`IsCompleted`),
  - automatyczne uruchamianie `RestTimerService` po odhaczeniu serii + panel timera (`-15 s`, `+30 s`, pauza, pomiń),
  - zapis na żywo do SQLite i wznawianie przerwanej sesji,
  - sterowanie `DeviceDisplay.Current.KeepScreenOn` zgodnie z ustawieniem,
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów.
- **Done gdy:** pełny trening zapisuje się na żywo w SQLite i poprawnie wznawia po ponownym otwarciu apki.

### - [ ] T09 — Wykresy progresu i historia (`LineChartDrawable`, `ProgressPage`)
- **Tryb:** `Swarm B` (`@progress`) lub pojedynczo
- **Zakres:**
  - utwórz lekki wykres liniowy w `Controls/LineChartDrawable.cs` oparty na `GraphicsView` (`IDrawable`) — siatka, etykiety osi, punkty danych (bez ciężkich zewnętrznych bibliotek wykresów),
  - na `ProgressPage` dodaj wybór ćwiczenia, przełącznik metryki (**max ciężar** / **szacowany 1RM** / **objętość robocza**) oraz kartę rekordów (PR),
  - dodaj sekcję **Historia sesji** z podglądem szczegółów i usuwaniem zakończonych treningów,
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów.
- **Done gdy:** po zapisaniu co najmniej 2 ukończonych sesji poprawnie rysuje się wykres progresu i wyświetla historia.

### - [ ] T10 — Ustawienia i kopia zapasowa (`SettingsPage`, `BackupService`)
- **Tryb:** `Swarm B` (`@settings`) lub pojedynczo
- **Zakres:**
  - ekran `SettingsPage`: domyślny czas przerwy, przełączniki wibracji i `KeepScreenOn`,
  - `IBackupService` / `BackupService`: eksport i import kopii zapasowej w formacie JSON oraz eksport historii do CSV przez natywne `Share` / `FilePicker`,
  - bezpieczna obsługa duplikatów/kolizji ID podczas importu JSON,
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów.
- **Done gdy:** kopia JSON eksportuje się i odtwarza bez tworzenia duplikatów, a ustawienia zapisują się trwale.

---

## Faza 4: Spięcie, testy i szlify

### - [ ] T11 — Rejestracja DI, trasy i testy jednostkowe (`xUnit`)
- **Tryb:** koordynator / pojedynczo
- **Zakres:**
  - podepnij wszystkie serwisy i ViewModele w `MauiProgram.cs` oraz trasy nawigacji w `AppShell.xaml`,
  - utwórz projekt testów jednostkowych `xUnit` pokrywający `ProgressCalculator` (1RM Epleya, objętość bez rozgrzewki, PR) oraz `RestTimerService` (przeliczanie pozostałego czasu z `targetEndTimeUtc`).
- **Done gdy:** `dotnet build` i `dotnet test` przechodzą bez błędów.

### - [ ] T12 — Stany puste, potwierdzenia i poprawki UX
- **Tryb:** pojedynczo
- **Zakres:**
  - dodaj czytelne stany puste (*empty states*) na ekranach `PlansPage`, `ExercisesPage`, `ProgressPage` i `WorkoutPage`,
  - dodaj okna potwierdzenia przed usuwaniem planu, ćwiczenia i sesji,
  - dopracuj klawiaturę numeryczną (`Numeric`) i parsowanie liczb z przecinkiem/kropką na ekranie treningu,
  - zastosuj zasady ze skilla `noAI` do polskich etykiet i komunikatów,
  - wykonaj finalną weryfikację `dotnet build` i `dotnet test`.
- **Done gdy:** aplikacja działa stabilnie od czystego pierwszego uruchomienia i wszystkie testy przechodzą.

---

## Instrukcja pracy w Antigravity

Szablon promptu dla pojedynczego tasku:

> Przeczytaj `AGENTS.md`, `SPEC.md` i `Tasks.md`. W trybie `ponytail` (najprostszy działający kod) zrealizuj wyłącznie task **TXX**. Nie używaj Firebase ani GCP i nie zmieniaj niezwiązanych plików. Po zakończeniu uruchom `dotnet build` (oraz `dotnet test`, gdy są testy) i wypisz zmienione pliki.

Po zakończeniu każdego tasku oznacz go jako `[x]` w tym pliku i zrób krótki commit.
