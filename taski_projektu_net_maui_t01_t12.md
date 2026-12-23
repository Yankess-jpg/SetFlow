# Taski — Tracker treningów / siłowni (.NET MAUI)

Lista zadań do realizacji kolejno w aplikacji **Antigravity** (w oparciu o `SPEC.md` i `AGENTS.md`).
Odhaczaj `[x]` po pomyślnym `dotnet build` (oraz `dotnet test` od fazy F4).

---

## Faza 0: Fundament i style

- [ ] **T01 — Szkielet projektu, pakiety i nawigacja** *(tryb: pojedynczo)*
  - Utwórz projekt .NET MAUI (w Visual Studio 2026) i wypchnij czysty stan na GitHuba.
  - Dodaj pakiety NuGet: `CommunityToolkit.Mvvm` oraz `sqlite-net-pcl` (sprawdź przy pierwszym buildzie, czy wymagany jest też `SQLitePCLRaw.bundle_green`).
  - Utwórz foldery: `Models/`, `Services/`, `ViewModels/`, `Views/`, `Controls/`.
  - Skonfiguruj `AppShell.xaml` z 4 dolnymi zakładkami: **Trening**, **Plany**, **Progres**, **Ustawienia** (proste strony-placeholdery).
  - **Done gdy:** aplikacja kompiluje się bez błędów i działa nawigacja między 4 zakładkami.

- [ ] **T02 — Motyw pod siłownię i uprawnienia** *(tryb: pojedynczo)*
  - Zdefiniuj spójną paletę kolorów w `Resources/Styles` (czytelny ciemny lub wysokokontrastowy motyw, duże przyciski pod używanie na siłowni).
  - Dodaj uprawnienie `VIBRATE` w `AndroidManifest.xml` (bez uprawnień aparatu i internetu).
  - **Done gdy:** projekt buduje się bez błędów i wszystkie widoki korzystają ze wspólnych zasobów stylów.

---

## Faza 1: Modele, baza SQLite i logika domenowa

- [ ] **T03 — Modele, encje SQLite i DTO** *(tryb: pojedynczo)*
  - Utwórz w `Models/` encje: `ExerciseEntity`, `WorkoutPlanEntity`, `PlanExerciseEntity`, `WorkoutSessionEntity`, `WorkoutSetEntity`.
  - Dodaj enum partii mięśniowych (po polsku) oraz proste DTO pod wykresy progresu i podpowiedź poprzednich serii.
  - **Done gdy:** klasy pokrywają relacje między planem, ćwiczeniem, sesją i serią bez ostrzeżeń kompilacji.

- [ ] **T04 — `DatabaseService` (SQLite + seed ćwiczeń)** *(tryb: pojedynczo)*
  - Zaimplementuj `IDatabaseService` / `DatabaseService` na `sqlite-net-pcl`.
  - Dodaj inicjalizację tabel oraz jednorazowy seed ~20 popularnych ćwiczeń po polsku.
  - Zaimplementuj CRUD dla ćwiczeń, planów, `PlanExercise`, sesji i serii oraz metodę pobierania nieukończonej sesji (`IsCompleted = false`).
  - **Done gdy:** dane i seed zachowują się poprawnie po restarcie aplikacji.

- [ ] **T05 — `ProgressCalculator` i `SettingsService`** *(tryb: pojedynczo)*
  - Zaimplementuj czystą logikę w `ProgressCalculator`: objętość robocza (suma `ciężar * powtórzenia` bez rozgrzewki), szacowany 1RM (wzór Epleya), rekordy życiowe (PR) oraz podpowiedź z poprzedniej ukończonej sesji.
  - Zaimplementuj `ISettingsService` / `SettingsService` na `Preferences` (domyślny czas przerwy, wibracje, `KeepScreenOn`).
  - **Done gdy:** wyliczenia są całkowicie odseparowane od UI i gotowe pod testy jednostkowe.

---

## Faza 2: Timer przerw

- [ ] **T06 — `RestTimerService`** *(tryb: pojedynczo)*
  - Zaimplementuj `IRestTimerService` / `RestTimerService` oparty na `targetEndTimeUtc` (`DateTimeOffset.UtcNow`), żeby nie gubić czasu po wygaszeniu ekranu lub przełączeniu aplikacji.
  - Obsłuż operacje: start, pauza/wznów, `-15 s`, `+30 s`, pomiń/reset oraz odświeżenie po wznowieniu (`OnResume`).
  - Dodaj wibrację na koniec odliczania (`Vibration.Default`, z bezpiecznym fallbackiem gdy urządzenie jej nie wspiera).
  - **Done gdy:** timer poprawnie przelicza pozostały czas po zminimalizowaniu i przywróceniu aplikacji.

---

## Faza 3: Główne ekrany (można puścić równolegle w Swarm A / B)

> **Ważne dla `/swarm`:** równolegli workerzy nie mogą jednocześnie edytować `.csproj`, `MauiProgram.cs`, `AppShell.xaml` ani `Resources/`. Spięcie DI i tras robimy po zakończeniu w `T11`.

- [ ] **T07 — Plany i baza ćwiczeń** *(Swarm A: `@plans` lub pojedynczo)*
  - Zbuduj `PlansPage`, `PlanEditorPage` i `ExercisesPage` (+ odpowiadające ViewModele).
  - Dodaj tworzenie, edycję i usuwanie planów, wybór ćwiczeń, zmianę kolejności oraz ustawienie domyślnych serii i czasu przerwy.
  - Umożliw dodawanie, edycję i usuwanie własnych ćwiczeń w `ExercisesPage`.
  - **Done gdy:** da się stworzyć np. plan „FBW A” z własnymi ćwiczeniami i zapisać go w SQLite.

- [ ] **T08 — Aktywny trening (`WorkoutPage`)** *(Swarm A: `@workout` lub pojedynczo)*
  - Start treningu z wybranego planu albo pustego „szybkiego treningu”.
  - Zapis każdej zmiany na bieżąco w SQLite + wznawianie przerwanej sesji po restarcie apki.
  - Pola serii: ciężar (`kg`, akceptuje przecinek i kropkę), powtórzenia, znacznik rozgrzewki (`IsWarmup`), odhaczenie (`IsCompleted`).
  - Podpowiedź ostatniego wyniku (np. `Ostatnio: 80 kg x 8`), pasek aktywnego timera po odhaczeniu serii oraz `DeviceDisplay.Current.KeepScreenOn` (sterowane ustawieniem).
  - **Done gdy:** pełny trening można zalogować, przerwać, wznowić i zakończyć.

- [ ] **T09 — Wykresy progresu i historia (`ProgressPage`)** *(Swarm B: `@progress` lub pojedynczo)*
  - Zbuduj lekki wykres liniowy w `Controls/LineChartDrawable.cs` na wbudowanym `GraphicsView` (`IDrawable`) — bez zewnętrznych bibliotek wykresów.
  - Dodaj na `ProgressPage` wybór ćwiczenia, przełącznik metryki (**max ciężar**, **szacowany 1RM**, **objętość robocza**) oraz kartę rekordów (PR).
  - Dodaj listę ukończonych sesji (podgląd szczegółów i usuwanie).
  - **Done gdy:** po zapisaniu co najmniej 2 sesji widać czytelny wykres progresu, PR i historię.

- [ ] **T10 — Ustawienia i kopia zapasowa (`SettingsPage`)** *(Swarm B: `@settings` lub pojedynczo)*
  - Zbuduj `SettingsPage` (domyślny czas przerwy, przełączniki wibracji i `KeepScreenOn`).
  - Dodaj `BackupService` do eksportu/importu danych w formacie JSON oraz eksportu historii do CSV przez natywne `Share` / `FilePicker`.
  - **Done gdy:** backup JSON eksportuje się i odtwarza poprawnie bez tworzenia duplikatów.

---

## Faza 4: Integracja, testy i szlify

- [ ] **T11 — Spięcie DI/tras + testy jednostkowe** *(koordynator / pojedynczo)*
  - Zarejestruj wszystkie serwisy, ViewModele i strony w `MauiProgram.cs` oraz trasy w `AppShell.xaml`.
  - Utwórz projekt testów jednostkowych xUnit dla `ProgressCalculator` (objętość bez rozgrzewki, 1RM Epleya, PR) i `RestTimerService` (przeliczanie `targetEndTimeUtc`).
  - **Done gdy:** `dotnet build` i `dotnet test` przechodzą bez błędów.

- [ ] **T12 — Stany puste i poprawki UX** *(pojedynczo)*
  - Dodaj czytelne *empty states* (brak planów, brak ukończonych sesji, brak danych na wykresie).
  - Dodaj potwierdzenia przed usuwaniem planu, ćwiczenia lub zakończonej sesji.
  - Sprawdź wygodę klawiatury numerycznej (`Numeric`) i obsługę przecinka/kropki w polu `kg`.
  - **Done gdy:** cała aplikacja przechodzi płynnie od pierwszego uruchomienia do zapisanego treningu i wykresu.

---

## Jak odpalać taski w Antigravity (ściągawka)

```text
Przeczytaj AGENTS.md, SPEC.md i Tasks.md. W trybie ponytail zrealizuj wyłącznie
task T01. Nie używaj Firebase ani GCP. Po zakończeniu uruchom dotnet build,
oznacz T01 jako [x] w Tasks.md i wypisz zmienione pliki.
```