# DESIGN.md — SetFlow (Crafted Dark UI)

Estetyka: matowy, warstwowy grafit (inspiracja: Ember / Linear dark dashboard).
Zero czystej czerni `#000000`, zero neonowych poświat, zero emoji w nawigacji i etykietach, zero ciężkich cieni (`Shadow`).

## 1. Paleta kolorów (Resources/Styles/Colors.xaml)
- `BgCanvas`: `#0F0F10` — główne tło aplikacji
- `BgSurface`: `#171719` — tło kart, sekcji i paska nawigacji
- `BgElevated`: `#212124` — aktywny element menu (pill), pola `Entry`, tło przycisków drugorzędnych
- `BorderHairline`: `#2A2A2E` — ramka `1px` kart, pól i separatorów
- `GridLine`: `#222225` — poziome linie siatki wykresu

### Tekst
- `TextPrimary`: `#F2F2F3` — nagłówki, główne liczby KPI, wartości serii
- `TextSecondary`: `#9A9AA2` — opisy, etykiety, nieaktywne zakładki
- `TextMuted`: `#76767F` — podpowiedzi pomocnicze, osie wykresów, liczniki w tle

### Akcenty (stosować oszczędnie — głównie kropki 6–8 px, delty, serie wykresu)
- `PrimaryActionBg`: `#F2F2F3` / `PrimaryActionText`: `#0F0F10` (główny przycisk CTA — czysty, niekrzyczący)
- `AccentEmerald`: `#34D399` — pozytywna delta (`+2,5 kg ↑`), PR, ukończona seria
- `AccentAmber`: `#F59E0B` — partia/plan (np. Klatka / Push) oraz seria wykresu
- `AccentViolet`: `#A78BFA` — partia/plan (np. Plecy / Pull)
- `AccentBlue`: `#60A5FA` — partia/plan (np. Nogi)
- `AccentCoral`: `#FB7185` — barki/core, akcja usuwania, alert końca przerwy

## 2. Typografia
- Tekst UI: czysta czcionka sans-serif (`Inter` / `Geist`, a jeśli brak plików TTF — domyślny font systemowy bez pogrubień ozdobnych).
- Liczby KPI, timery, ciężary, powtórzenia, daty osi i liczniki: `JetBrains Mono` / `Geist Mono` (lub systemowy monospace z równymi szerokościami cyfr).
- Rozmiary:
  - Tytuł ekranu: `22–24`, SemiBold (`TextPrimary`)
  - Główna liczba KPI (np. `12 450 kg`, `01:30`, `102,5 kg`): `28–32`, SemiBold, monospace
  - Mała etykieta nad KPI (np. `SZAC. 1RM`): `11–12`, `TextSecondary`
  - Etykieta delty (np. `+5% vs ostatni trening`): `11–12`, `AccentEmerald` lub `TextMuted`

## 3. Kształty i odstępy
- Zaokrąglenia: karty `Border` -> `RoundRectangle 10`; przyciski, `Entry`, aktywne pille -> `RoundRectangle 7`; chipy -> `RoundRectangle 6`.
- Obramowanie: `StrokeThickness="1"`, `Stroke="{StaticResource BorderHairline}"` (zamiast `Shadow`).
- Karty KPI w 2-kolumnowym układzie (`Grid`), padding wewnętrzny `14–16`, odstęp między kartami `10–12`, margines ekranu `16`.

## 4. Wygląd kluczowych elementów SetFlow
- **AppShell / Nawigacja:** tło `BgSurface`, cienka linia pod/nad paskiem (`BorderHairline`), jednolite cienkie ikony liniowe (wektorowe `Path` lub SVG/PNG) — aktywna zakładka wyróżniona `TextPrimary` i subtelnym tłem lub krótkim jasnym wskaźnikiem, bez jaskrawego zielonego neonu.
- **Karty i wiersze planów:** mała kolorowa kropka (`Ellipse 6x6`) przy nazwie planu/partii mięśniowej oraz przygaszony licznik po prawej (np. liczba ćwiczeń/serii w monospace).
- **Ekran Trening:** tabela serii bez ciężkich ramek — cienkie poziome separatory, równe kolumny w monospace (`SET | POPRZ. | KG | POWT | ✓`), timer przerw jako dyskretny panel `BgElevated` z ramką `1px` i przyciskami `-15 s`, `+30 s`, `Pomiń`.
- **Wykresy (`LineChartDrawable`):** brak obramowania tła, wyłącznie 3–4 bardzo dyskretne poziome linie `GridLine`, etykiety osi `TextMuted` w monospace, gładkie krzywe (krzywa Beziera, `StrokeSize = 2`) w stonowanych kolorach (`AccentAmber`, `AccentEmerald`, `AccentBlue`, `AccentViolet`) z bardzo delikatnym półprzezroczystym gradientem pod linią.

## 5. Elementy V2
- **Przełącznik segmentowy w `Progres`:** tło `BgSurface`, ramka `1px` `BorderHairline`, aktywna zakładka jako `BgElevated` z tekstem `TextPrimary` (zaokrąglenie `7 px`).
- **Odznaka RPE / RIR:** dyskretna kapsułka `BgElevated` z ramką `1px` i wartością w monospace; bez krzykliwych kolorów (stonowany bursztyn `AccentAmber` przy RPE ≥ 9 / RIR ≤ 1, reszta `TextSecondary`).
- **Ikona notatki:** cienka ikona liniowa — przygaszona `TextMuted`, gdy brak notatki; `TextPrimary` (lub mała kropka `4 px`), gdy notatka istnieje.
- **Mapa aktywności (`ActivityHeatmapDrawable`):** kwadraty z zaokrągleniem `3 px` i odstępem `3 px`; 4–5 stonowanych stopni: `#171719` (brak) → `#163329` → `#1E5641` → `#26805C` → `#34D399` (najwyższa objętość/liczba serii). Brak ramek dookoła siatki.
