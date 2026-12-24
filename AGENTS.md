# Reguły pracy dla projektu (Repbase — .NET MAUI, dawniej SetFlow)

## Zakres i zakazy
- W pełni lokalna aplikacja offline (.NET MAUI + SQLite) na własny użytek.
- NIE używaj pluginów `firebase`, `google-cloud-developer`, `figma` ani `gdocs`.
- NIE dodawaj backendu, logowania, kluczy API, usług chmurowych ani zbędnych paczek NuGet (trzymaj się `CommunityToolkit.Mvvm`, `sqlite-net-pcl` i wbudowanego `GraphicsView` do wykresów; nie dodawaj `CommunityToolkit.Maui` bez osobnej decyzji).
- NIE używaj uprawnień sieciowych ani `android:allowBackup="true"` w `AndroidManifest.xml` (w MVP tylko `VIBRATE`; w V2 T21–T22 dopuszczone jest jawnie `POST_NOTIFICATIONS` dla powiadomień timera w tle).

## Hierarchia pluginów i skilli
- **`ponytail` (prostota):** pisz najprostszy działający kod zgodny z `SPEC.md`. Zero zbędnych warstw i refaktorów spoza bieżącego tasku (interfejsy tylko tam, gdzie realnie separują platformę/IO lub testy).
- **`superpowers` (weryfikacja):** po każdym tasku uruchom `dotnet build -f <target>` dla dostępnego targetu (np. `-f net10.0-android` lub `-f net10.0-windows10.0.19041.0`) oraz `dotnet test`, gdy istnieje projekt testowy (`SetFlow.Tests`, od T34 `Repbase.Tests`). Przy błędzie znajdź przyczynę zamiast zgadywać poprawki.
- **Polskie teksty UI:** naturalna polszczyzna, krótkie etykiety czytelne na siłowni, bez angielskich kalek i lania wody (opcjonalnie wspieraj się skillem `unslop` przy szlifowaniu UI).
- **`swarm`:** jeśli używasz równoległych workerów, NIE mogą jednocześnie edytować `.csproj`, `MauiProgram.cs`, `App.xaml.cs`, `AppShell.xaml`, `AppShell.xaml.cs`, `Resources/`, `Models/`, wspólnych `Services/` (poza `BackupService` w T10) ani `TASKA.md`. Spięcie DI, tras i odhaczanie tasków wykonuje koordynator po zakończeniu swarmu.

## Zasady wykonania
- Realizuj wyłącznie wskazany numer tasku (np. `T04`) z `TASKA.md` i nie zmieniaj niezwiązanych plików.
- Przy wartościach liczbowych z UI (`kg`) używaj jednego wspólnego helpera parsowania akceptującego zarówno przecinek, jak i kropkę (polski układ klawiatury); do bazy/JSON/CSV zapisuj z `CultureInfo.InvariantCulture`.
- Przy plikach XAML stosuj `x:DataType` (w projekcie włączony jest `MauiXamlInflator=SourceGen`).
- Na .NET 10 MAUI używaj `DisplayAlertAsync` zamiast przestarzałego `DisplayAlert`.
- Wszystkie kolejne widoki (`T07`–`T10`) oraz `LineChartDrawable` mają ściśle przestrzegać `DESIGN.md` (matowy grafit `#0F0F10`/`#171719`/`#212124`, ramki 1px `#2A2A2E`, bez cieni, ciasne zaokrąglenia 6–10 px, neutralny CTA, monospace dla liczb i brak emoji).


## Rebrand i architektura (v2.2.0 — Repbase)
- Począwszy od `v2.2.0` projekt i aplikacja noszą nazwę `Repbase` (małe `b`), pakiet `pl.repbase.tracker`, rozwiązanie/projekty/namespace'y `Repbase.*`, a baza danych to `repbase.db3`. Wersja `v2.1.0` (`SetFlow`) zostaje w historii GitHub Releases jako archiwum.
- Nowe eksporty kopii zapasowych mają prefiks `repbase-` i metadane `Repbase`, ale import JSON musi pozostać wstecznie zgodny ze starszymi plikami `setflow-*.json` (`v1` i `v2`).
## Design, język i baza ćwiczeń (V2.1)
- Wszystkie widoki, `LineChartDrawable` oraz `ActivityHeatmapDrawable` mają ściśle przestrzegać `DESIGN.md` — w tym sekcji 6 (czytelne sekcje i etykiety) oraz sekcji 7 (pełne polskie nazwy bez skrótów siłowych).
- Nie przywracaj automatycznego seedowania startowej bazy ćwiczeń — użytkownik buduje własną bazę przez `GetOrCreateExerciseAsync`.
