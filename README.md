![Repbase](docs/assets/repbase-banner.jpeg)

# Repbase

Lokalna aplikacja mobilna offline (.NET MAUI + SQLite) do zapisywania treningów siłowych, planów, ciężarów i pomiarów ciała. Wszystkie dane zostają w pamięci telefonu — bez kont, logowania, reklam i usług chmurowych.

*(Wcześniejsze wydania projektu powstawały pod nazwą **SetFlow**. Od wersji `v2.2.0` aplikacja nosi nazwę **Repbase**, a wydanie `SetFlow v2.1.0` zostaje w historii GitHub Releases jako archiwum.)*

## Główne funkcje

- **Trening na żywo:** szybki trening od zera albo start z gotowego planu, zapis na bieżąco w SQLite, wznawianie przerwanej sesji, stały zegar czasu trwania, podpowiedź ostatniego wyniku oraz rozwijane szczegóły serii (`Rozgrzewka`, `Trudność serii` lub `Zapas powtórzeń`, notatka do serii).
- **Timer przerw:** automatyczne odliczanie po ukończeniu serii, przyciski `-15 sek.` i `+30 sek.`, pauza/wznów, pominięcie, wibracja, dźwięk oraz lokalne powiadomienia w tle.
- **Plany i własna baza ćwiczeń:** brak narzuconej listy startowej — własne ćwiczenia tworzysz od razu podczas budowania planu albo w trakcie treningu (zapisują się globalnie bez duplikatów). Dostępne są też filtry po partiach ciała i sortowanie (`Według partii` lub `Alfabetycznie (A–Z)`).
- **Progres:** przejrzysty hub z 4 osobnymi podstronami — **Siła i ćwiczenia**, **Metryki ciała**, **Aktywność i kalendarz** (mapa aktywności, dni z rzędu, tygodnie z celem) oraz **Historia treningów**.
- **Kopia zapasowa offline:** eksport i import pełnej bazy w formacie JSON (atomowe nadpisanie w jednej transakcji SQLite) oraz eksport historii treningów i pomiarów ciała do CSV pod polski Excel.

## Przeniesienie danych z SetFlow v2.1.0 do Repbase v2.2.0

`Repbase v2.2.0` używa nowego identyfikatora aplikacji (`pl.repbase.tracker`) i nowego pliku bazy (`repbase.db3`), dlatego system traktuje go jako osobną aplikację obok `SetFlow` (`pl.setflow.tracker`). Dzięki temu przeniesienie danych jest bezpieczne — nic nie nadpisuje się automatycznie.

1. W **SetFlow v2.1.0** otwórz zakładkę **Ustawienia** → sekcja **Kopia zapasowa** → wyeksportuj kopię **JSON** (plik `setflow-*.json`) i zapisz ją na telefonie.
2. Zainstaluj **Repbase v2.2.0** z GitHub Releases.
3. W **Repbase** otwórz **Ustawienia** → **Kopia zapasowa** → wybierz **Importuj JSON** i wskaż zapisany plik `setflow-*.json` (import obsługuje zarówno starsze kopie `v1`, jak i `v2`).
4. Sprawdź w zakładkach **Plany** oraz **Progres**, czy wszystkie plany, ćwiczenia, treningi i pomiary ciała są na miejscu. Dopiero wtedy możesz odinstalować **SetFlow**.

> Import JSON jest celowo zablokowany podczas aktywnego treningu — najpierw zakończ albo porzuć bieżącą sesję.

## Uruchomienie i testy (dla deweloperów)

Wymagany zestaw: **.NET 10 SDK** oraz obciążenia MAUI (`android`, opcjonalnie `maui-windows` / `ios`).

Do czasu zakończenia technicznej zmiany nazw (`T34` w `TASKA.md`) projekty i foldery w kodzie noszą jeszcze nazwę `SetFlow.*`:

```powershell
# Testy jednostkowe logiki
dotnet test SetFlow.Tests/SetFlow.Tests.csproj

# Build Android (Debug)
dotnet build SetFlow/SetFlow.csproj -f net10.0-android

# Build Release APK (Android, AOT)
dotnet publish SetFlow/SetFlow.csproj -f net10.0-android -c Release -p:AndroidPackageFormat=apk
```

Po realizacji `T34` nazwy projektów zostaną zmienione na `Repbase`, `Repbase.Core` oraz `Repbase.Tests`.

## Dokumentacja projektu

- [`SPEC.md`](SPEC.md) — wymagania funkcjonalne, model danych SQLite i architektura.
- [`DESIGN.md`](DESIGN.md) — paleta kolorów, typografia, zasady czytelności, pełne polskie nazwy bez skrótów i identyfikacja wizualna **Repbase**.
- [`AGENTS.md`](AGENTS.md) — reguły techniczne (offline, `SourceGen`, `ponytail`, zakazy).
- [`TASKA.md`](TASKA.md) — historia zadań `T01`–`T31`, `U1`–`U4` oraz plan `v2.2.0` (`T32`–`T37`).
