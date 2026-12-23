# Reguły pracy dla projektu (.NET MAUI GymTracker)

## Zakres i zakazy
- W pełni lokalna aplikacja offline (.NET MAUI + SQLite) na własny użytek.
- NIE używaj pluginów `firebase`, `google-cloud-developer`, `figma` ani `gdocs`.
- NIE dodawaj backendu, logowania, kluczy API, usług chmurowych ani zbędnych paczek NuGet (trzymaj się `CommunityToolkit.Mvvm`, `sqlite-net-pcl` i wbudowanego `GraphicsView` do wykresów).

## Hierarchia pluginów i skilli
- **`ponytail` (prostota):** pisz najprostszy działający kod zgodny z `SPEC.md`. Zero zbędnych warstw i refaktorów spoza bieżącego tasku.
- **`superpowers` (weryfikacja):** po każdym tasku uruchom `dotnet build` dla dostępnego targetu (oraz `dotnet test`, gdy istnieją testy). Przy błędzie znajdź przyczynę zamiast zgadywać poprawki.
- **Skill `noAI`:** stosuj jego zasady do polskich tekstów UI, etykiet i komunikatów (naturalna polszczyzna, krótkie etykiety czytelne na siłowni).
- **`swarm`:** równolegli workerzy nie mogą jednocześnie edytować `.csproj`, `MauiProgram.cs`, `AppShell.xaml` ani `Resources/`. Spięcie DI i tras wykonuje koordynator po zakończeniu swarmu.

## Zasady wykonania
- Realizuj wyłącznie wskazany numer tasku (np. `T04`) i nie zmieniaj niezwiązanych plików.
- Przy wartościach liczbowych z UI (`kg`) akceptuj zarówno przecinek, jak i kropkę (polski układ klawiatury).