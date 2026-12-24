# DESIGN.md — Repbase (Crafted Dark UI, dawniej SetFlow)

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

## 4. Wygląd kluczowych elementów Repbase
- **AppShell / Nawigacja:** tło `BgSurface`, cienka linia pod/nad paskiem (`BorderHairline`), jednolite cienkie ikony liniowe (wektorowe `Path` lub SVG/PNG) — aktywna zakładka wyróżniona `TextPrimary` i subtelnym tłem lub krótkim jasnym wskaźnikiem, bez jaskrawego zielonego neonu.
- **Karty i wiersze planów:** mała kolorowa kropka (`Ellipse 6x6`) przy nazwie planu/partii mięśniowej oraz przygaszony licznik po prawej (np. liczba ćwiczeń/serii w monospace).
- **Ekran Trening:** tabela serii bez ciężkich ramek — cienkie poziome separatory, równe kolumny w monospace (`SET | POPRZ. | KG | POWT | ✓`), timer przerw jako dyskretny panel `BgElevated` z ramką `1px` i przyciskami `-15 s`, `+30 s`, `Pomiń`.
- **Wykresy (`LineChartDrawable`):** brak obramowania tła, wyłącznie 3–4 bardzo dyskretne poziome linie `GridLine`, etykiety osi `TextMuted` w monospace, gładkie krzywe (krzywa Beziera, `StrokeSize = 2`) w stonowanych kolorach (`AccentAmber`, `AccentEmerald`, `AccentBlue`, `AccentViolet`) z bardzo delikatnym półprzezroczystym gradientem pod linią.

## 5. Elementy V2
- **Przełącznik segmentowy w `Progres`:** tło `BgSurface`, ramka `1px` `BorderHairline`, aktywna zakładka jako `BgElevated` z tekstem `TextPrimary` (zaokrąglenie `7 px`).
- **Odznaka RPE / RIR:** dyskretna kapsułka `BgElevated` z ramką `1px` i wartością w monospace; bez krzykliwych kolorów (stonowany bursztyn `AccentAmber` przy RPE ≥ 9 / RIR ≤ 1, reszta `TextSecondary`).
- **Ikona notatki:** cienka ikona liniowa — przygaszona `TextMuted`, gdy brak notatki; `TextPrimary` (lub mała kropka `4 px`), gdy notatka istnieje.
- **Mapa aktywności (`ActivityHeatmapDrawable`):** kwadraty z zaokrągleniem `3 px` i odstępem `3 px`; 4–5 stonowanych stopni: `#171719` (brak) → `#163329` → `#1E5641` → `#26805C` → `#34D399` (najwyższa objętość/liczba serii). Brak ramek dookoła siatki.

## 6. Zasady przejrzystości i podziału ekranu (V2.1)
- **Maksymalnie jedna główna rola na kartę:** każda karta ma krótki nagłówek sekcji (małe, czytelne litery, `TextSecondary` lub `TextMuted`), opcjonalny 1-linijkowy opis oraz odpowiedni oddech (padding `14–16`, odstęp między sekcjami `18–22`, między kartami `10–12`).
- **Zawsze widoczne etykiety pól i kolumn:** nie polegaj wyłącznie na znikającym `Placeholder`. Nad polami `Entry` umieszczaj krótki podpis (np. `Nazwa planu`, `Domyślna przerwa (sekundy)`), a nad listą serii jawne nazwy kolumn (`Seria`, `Ciężar (kg)`, `Powtórzenia`, `Zrobione`; linia `Ostatnio: ...` ponad wierszem lub pod numerem serii).
- **Ikony akcji wiersza i główne przyciski:** oczywiste akcje wiersza (usuń, edytuj, przesuń góra/dół, notatka, zamknij, dodaj w pasku) używają cienkich ikon wektorowych z `Resources/Styles/Icons.xaml` (w stylach `IconButton*` / `IconPath*`, z obowiązkowym `SemanticProperties.Description` i `ToolTipProperties.Text`), zamiast długich przycisków tekstowych. Główne akcje ekranu (np. „Nowy plan”, „Zapisz plan”, „Rozpocznij”, „Zakończ”) zostają z krótkim czytelnym tekstem (opcjonalnie z ikoną obok).
- **Stopniowe odsłanianie (*progressive disclosure*):** rzadsze opcje (notatka do serii, notatka techniczna ćwiczenia, notatka podsumowująca sesję, usuwanie, konfiguracja serii i przerwy) otwierają się w kompaktowym panelu/oknie albo po kliknięciu wiersza — nie rozpychają głównego widoku treningu.
- **Wyraźna hierarchia przycisków:** jeden główny przycisk CTA na ekran (`PrimaryActionBg` `#F2F2F3` / tekst `#0F0F10`). Akcje poboczne są wyraźnie lżejsze (`BgElevated` z ramką `1px` `BorderHairline`), a destrukcyjne dyskretnie oznaczone (`AccentCoral`).

## 7. Język i zakaz skrótów (dla początkujących)
- Wszystkie etykiety, nagłówki, przyciski i podpowiedzi piszemy w pełnym, prostym języku polskim zrozumiałym dla osoby, która pierwszy raz idzie na siłownię.
- Nie używamy angielskich ani technicznych skrótów w widocznym UI:
  - `SET` -> `Seria`
  - `POPRZ.` -> `Ostatnio` (np. `Ostatnio: 80 kg × 8`)
  - `KG` -> `Ciężar (kg)`
  - `POWT.` -> `Powtórzenia`
  - `OK` / samo `✓` -> `Zrobione`
  - `W` / `Rozgrz.` -> `Rozgrzewka` (podpowiedź: *„Nie wlicza się do rekordów ani łącznego ciężaru”*)
  - `PR` -> `Rekord życiowy` (podpowiedź: *„Twój najwyższy ciężar w tym ćwiczeniu”*)
  - `Max ciężar` -> `Największy ciężar`
  - `1RM` / `Szac. 1RM` -> `Maks na 1 powtórzenie` (podpowiedź: *„Szacunek, ile podniesiesz raz — liczony z Twoich serii”*)
  - `Objętość` / `Objętość robocza` -> `Łączny ciężar` (podpowiedź: *„Suma ciężar × powtórzenia (bez rozgrzewki)”*)
  - `RPE` (6–10) -> `Trudność serii` (podpowiedź: *„Skala 6–10 (10 = nie zrobisz już kolejnego powtórzenia)”*)
  - `RIR` (0–5) -> `Zapas powtórzeń` (podpowiedź: *„Ile powtórzeń dałbyś jeszcze radę zrobić”*)
  - `Seria dni` -> `Dni z rzędu` (podpowiedź: *„Kolejne dni, w których zrobiłeś trening”*)
  - `Seria tyg.` -> `Tygodnie z celem` (podpowiedź: *„Kolejne tygodnie, w których osiągnąłeś swój cel”*)
  - `1M` / `3M` / `6M` -> `Miesiąc` / `3 miesiące` / `6 miesięcy`
  - `vs ostatnio` -> `wobec ostatniego` / `więcej niż ostatnio` (np. `+2,5 kg więcej niż ostatnio`)
  - `Przerwa (s)` -> `Przerwa (sekundy)` (ew. `sek.` tam, gdzie bardzo brakuje miejsca)
  - `FBW` / `PPL` (w przykładach) -> `Całe ciało` / `Góra–Dół`
- Nie nazywamy ciągu treningów „serią” — w statystykach używamy wyłącznie `Dni z rzędu` oraz `Tygodnie z celem`, żeby nie mylić ich z seriami ćwiczenia.
- Przy wyborze trudności serii (6–10) dodajemy krótki opis słowny obok liczby (np. `7 — umiarkowanie`, `8 — ciężko`, `9 — bardzo ciężko`, `10 — na maksimum`).
- Na ekranie treningu nie ściskamy więcej niż 4 kolumn w jednym wierszu: informacja `Ostatnio: ...` idzie ponad wierszem lub pod numerem serii, a opcjonalna trudność/zapas i notatka pod spodem.
- W ustawieniu *Tryb wysiłku* nazwy opcji to: `Wyłączony`, `Trudność serii (skala 6–10)` oraz `Zapas powtórzeń (ile jeszcze w zapasie)`.



## 8. Identyfikacja wizualna — Repbase (v2.2.0)
- **Nazwa wyświetlana:** `Repbase` (małe `b`, spójnie z logotypem `repBase2.jpeg`).
- **Sygnet:** dwie równoległe, łamane kreski (`#F2F2F3`) oraz pojedyncza szmaragdowa kropka (`#34D399`) na matowym tle (`#0F0F10`), bez poświaty, cieni i gradientów.
- **Zasoby:** `Resources/AppIcon/appicon.svg`, `appiconfg.svg`, `Resources/Splash/splash.svg` oraz baner `docs/assets/repbase-banner.jpeg`.
