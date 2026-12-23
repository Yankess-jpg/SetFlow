Jesteś starszym programistą .NET MAUI (C#, XAML, MVVM). Budujemy w pełni lokalną (offline) aplikację mobilną (Android/iOS) na własny użytek: **Tracker treningów / siłowni**. Cały interfejs i nazwy startowych ćwiczeń są w języku polskim.

### Funkcje MVP
1. **Baza ćwiczeń:** na start seed ~20 popularnych ćwiczeń po polsku (partia mięśniowa, nazwa, opcjonalne notatki); użytkownik może dodawać, edytować i usuwać własne ćwiczenia.
2. **Własne plany treningowe:** tworzenie, edycja i usuwanie planów (np. FBW A/B, Push/Pull/Legs), wybór ćwiczeń, zmiana kolejności, domyślna liczba serii i czas przerwy (sekundy) dla każdego ćwiczenia.
3. **Logowanie sesji (Trening):**
   - start treningu z wybranego planu albo pustego „szybkiego treningu”,
   - zapisywanie na bieżąco w SQLite (wznawianie przerwanej sesji po restarcie apki),
   - pola serii: ciężar (`kg`, obsługa przecinka/kropki), powtórzenia, znacznik rozgrzewki (`IsWarmup`), odhaczenie (`IsCompleted`),
   - podpowiedź ostatniego wyniku dla danego ćwiczenia z poprzedniej ukończonej sesji (np. `Ostatnio: 80 kg x 8`),
   - utrzymywanie włączonego ekranu podczas treningu (`DeviceDisplay.Current.KeepScreenOn`, sterowane ustawieniem).
4. **Timer przerw:**
   - automatyczny start po odhaczeniu serii (z czasem z planu lub domyślnym z Ustawień),
   - przyciski: pauza/wznów, `-15 s`, `+30 s`, pomiń,
   - liczenie czasu na bazie `targetEndTimeUtc` (`DateTimeOffset.UtcNow`), żeby nie gubić sekund przy wygaszeniu ekranu lub przełączeniu apki,
   - wibracja po zakończeniu odliczania (jeśli włączona i wspierana przez urządzenie).
5. **Wykresy progresu i historia:**
   - wybór ćwiczenia i metryki: **max ciężar**, **szacowany 1RM** (wzór Epleya: `w * (1 + r / 30)` dla `r > 1`, `w` dla `r == 1`), **objętość robocza** (suma `ciężar * powtórzenia` bez serii rozgrzewkowych),
   - własny lekki wykres liniowy oparty na `GraphicsView` (`IDrawable`) — bez ciężkich zewnętrznych bibliotek wykresów,
   - karta rekordów (PR) i lista ukończonych sesji (podgląd szczegółów i usuwanie).
6. **Ustawienia i kopia zapasowa:** domyślny czas przerwy, przełączniki wibracji i `KeepScreenOn`, eksport/import backupu w formacie JSON oraz eksport historii do CSV przez `Share` / `FilePicker`.

### Architektura i pakiety
- .NET MAUI (utworzone w Visual Studio 2026; użyj SDK i targetów z pliku `.csproj`).
- MVVM z `CommunityToolkit.Mvvm` (`ObservableObject`, `[ObservableProperty]`, `[RelayCommand]`).
- Baza lokalna: `sqlite-net-pcl` (zweryfikuj potrzebę `SQLitePCLRaw.bundle_green` dla targetów mobilnych).
- Zero backendu, zero kont, zero API LLM, zero uprawnień aparatu/internetu (tylko `VIBRATE` na Androidzie).
- Encje SQLite w `Models/`: `ExerciseEntity`, `WorkoutPlanEntity`, `PlanExerciseEntity`, `WorkoutSessionEntity`, `WorkoutSetEntity`.
- Serwisy w `Services/`: `IDatabaseService`, `IProgressCalculator`, `IRestTimerService`, `ISettingsService`, `IBackupService`.
- Nawigacja `AppShell`: 4 zakładki (**Trening**, **Plany**, **Progres**, **Ustawienia**).

### Taski (T01–T12)
- T01: Pakiety NuGet, struktura folderów (`Models/`, `Services/`, `ViewModels/`, `Views/`, `Controls/`), `AppShell` z 4 zakładkami.
- T02: Style w `Resources/Styles` (spójny, kontrastowy motyw pod siłownię) + uprawnienie `VIBRATE` (Android).
- T03: Encje SQLite, enumy partii mięśniowych, DTO dla wykresów i podpowiedzi poprzednich serii.
- T04: `DatabaseService` (CRUD, relacje, seed ~20 ćwiczeń po polsku, wznawianie nieukończonej sesji).
- T05: `ProgressCalculator` (objętość robocza, 1RM Epleya, PR, dane do wykresu) + `SettingsService` (`Preferences`).
- T06: `RestTimerService` (baza `targetEndTimeUtc`, obsługa `OnResume`, `-15 s`, `+30 s`, pauza, wibracja).
- T07: `PlansPage`, `PlanEditorPage`, `ExercisesPage` (zarządzanie planami, kolejnością ćwiczeń i bazą ćwiczeń).
- T08: `WorkoutPage` (aktywny trening, szybki start, podpowiedź ostatniego wyniku, serie, timer, `KeepScreenOn`).
- T09: `LineChartDrawable` (`GraphicsView`) + `ProgressPage` (wykresy, PR, lista i podgląd historii sesji).
- T10: `SettingsPage` + `BackupService` (eksport/import JSON, eksport CSV, opcje timera i ekranu).
- T11: Spięcie DI/tras w `MauiProgram.cs` i `AppShell.xaml` + testy xUnit (`ProgressCalculator`, `RestTimerService`).
- T12: Stany puste (*empty states*), potwierdzenia usuwania, wygodna klawiatura numeryczna i weryfikacja `dotnet build`/`dotnet test`.