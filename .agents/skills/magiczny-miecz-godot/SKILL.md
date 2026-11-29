---
name: magiczny-miecz-godot
description: Pracuj ze scenami Magicznego Miecza, skryptami C# w Godot .NET, importem zasobów i połączeniem MCP z edytorem.
---

# Godot i C#

1. Przy pracy z otwartym edytorem wywołaj `godot_status`. Sprawdź nazwę projektu, `editor_connected` i niezapisane sceny. Zmiany otwartej sceny wykonuj przez most z obsługą cofania. Zapis potwierdź odczytem sceny z `backend=editor`.
2. Przed edycją C# sprawdź `game/MagicznyMiecz.csproj` i `global.json`. Klasa węzła jest `partial`, dziedziczy po typie Godota i ma nazwę zgodną z nazwą pliku. Dla nowych sygnałów stosuj delegaty `[Signal]` z końcówką `EventHandler` i emituj przez `SignalName`.
3. Po zmianach uruchom `bash scripts/check-game.sh` w devcontainerze. Sprawdź kompilację, import i wynik startu. Godot może zwrócić kod 0 mimo błędu skryptu, więc skrypt sprawdza też logi.
4. Otwarcie sceny i uruchomienie z edytora sprawdź na hoście zgodnie z [instrukcją](../../../docs/SRODOWISKO.md#godot-na-hoście-i-most-mcp). Przy imporcie zasobów stosuj [podział katalogów](../../../docs/ZASOBY.md#katalogi-i-nazwy).

[Opis C# w Godocie](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html) · [Skill Godot C#](https://github.com/gamedev-skills/awesome-gamedev-agent-skills/blob/c6ca6c41c839b68319ffc08430b99ab768debc32/skills/godot/godot-csharp/SKILL.md)
## Budowa ekranów i integracja silnika

Przed zmianą przejrzyj [sceny](../../../docs/OPRAWA.md#sceny-i-nawigacja), [katalog komponentów](../../../docs/OPRAWA.md#katalog-komponentów) i [wspólny Theme](../../../docs/OPRAWA.md#theme-i-responsywność). Do pracy z partią używaj [API silnika](../../../docs/ROZGRYWKA.md#api-dla-przyszłego-ekranu-partii), a dane i stan prezentacji prowadź w ich właściwych modelach. Otwórz zmienione sceny w edytorze. Przy użyciu MCP potwierdź otwarcie i odczyt drzewa z `backend=editor`. Po próbach funkcjonalnych obejrzyj menu, konfigurację, wybór, opcje i modal w małym oknie oraz reprezentatywnych proporcjach.

## Sprawdzenie ustawień wyświetlania

Po kompilacji i imporcie w osobnej kopii projektu uruchom `godot --path ŚCIEŻKA_PROJEKTU --script ŚCIEŻKA_TESTU` z [testem ustawień](../../../tests/DisplayChecks/display.gd). Użyj samodzielnego okna i odrębnego profilu danych użytkownika. Na Linuksie można wskazać pusty katalog przez `XDG_DATA_HOME`. Czysta konfiguracja, komunikat `DISPLAY_CHECKS_OK` i kod zakończenia 0 potwierdzają przebieg testu. Przy sterowniku zgłaszającym ograniczenie VSync użyj `--allow-vsync-driver-limit` w argumentach próby i odnotuj `VSYNC_DRIVER_LIMIT`. Przełącznik `-- --check-sizes` wymaga pulpitu mieszczącego okno 5120 × 1440. Ustaw `MM_DISPLAY_CAPTURE_DIR` na istniejący katalog, aby zapisać zrzuty. Po tej próbie uruchom ponownie z tym samym profilem i `-- --check-reload`. Natywny Wayland ma osobną próbę `-- --check-wayland`, a układ dwóch monitorów o różnych rozdzielczościach `-- --check-monitors`. [Tryby i wyniki](../../../docs/OPRAWA.md#ustawienia-wyświetlania)

Aby sprawdzić „Wyjdź z gry”, przygotuj w odrębnym profilu plik `user://settings.cfg` z sekcją `[display]` i wpisami `mode=0` oraz `window_size=Vector2i(960, 540)`. W samodzielnym oknie na pulpicie mieszczącym 1160 × 700 uruchom ten sam test z `-- --check-exit`. Oczekuj `MENU_EXIT_CHECK_OK`, kodu 0 i zapisu nowego rozmiaru.

Próba `-- --check-fullscreen-transition` sprawdza z ekranu opcji zmianę trybu, blokadę zapisu podczas przejścia, potwierdzenie, anulowanie i Alt+Enter. Na Linuksie uruchom ją osobno z `--display-driver x11` i `--display-driver wayland` przed separatorem argumentów. Użyj świeżego profilu dla każdego przebiegu. Na Windowsie uruchom Godot .NET w samodzielnym oknie i użyj nowego profilu testowego. Oczekuj `DISPLAY_CHECKS_OK`.

Przy sprawdzaniu osadzenia użyj `--wid ID_OKNA` przed separatorem i `-- --check-embedded`. Podaj ID okna należącego do osobnego procesu testowego na X11 i użyj świeżego profilu. Test sprawdza komunikat widoczny po otwarciu opcji, wyłączenie trybu, monitora i rozmiaru, zachowanie Alt+Enter oraz zapis limitu FPS. Pływające okno edytora również może być osadzone. Do testu ręcznego pełnego ekranu wyłącz w Godocie **Game → Embed Game on Next Play** i uruchom grę ponownie.

## Sprawdzenie menu i składu

W skompilowanej i zaimportowanej kopii gry uruchom `godot --headless --path KOPIA_GRY --script "$PWD/tests/MenuChecks/roster.gd"`. Oczekuj `ROSTER_MENU_OK`. Próba obejmuje wybór i losowanie postaci, nazwy, powrót i zwalnianie scen. Osobno skopiuj [testową paczkę sześciu postaci](../../../tests/MenuChecks/fixtures/six_player_catalog.json) pod `KOPIA_GRY/assets/match_catalog.json` w drugiej kopii. Uruchom tę samą próbę z `-- --six` w trybie headless i osobno w samodzielnym oknie z profilem okienkowym. Sprawdź kod wyjścia i log Godota pod kątem `ERROR:` oraz `SCRIPT ERROR:`. Sprawdź dodawanie i usuwanie miejsc, 24-znakową nazwę, zastępczy podgląd grafiki i dostępność przycisków przy 640 × 480. `MM_DISPLAY_CAPTURE_DIR` wskazuje istniejący katalog na zrzuty. [Sceny i komponenty](../../../docs/OPRAWA.md#interfejs-po-refaktoryzacji)

## Zmiana wykonania mechaniki

Przed dodaniem typu efektu zestaw go z kompozycją przypisań i udokumentuj brakującą operację według [kontraktu projektu](../../../AGENTS.md#kontrakt-zmiany-banku-mechanik). Sprawdź przekazanie celu przez stos przy wyborze, rzucie, reakcji i wznowieniu. Obie kompozycje testowe mają korzystać z tej samej binarki. Uruchom próbę edytor–silnik i regresje z [raportu banku](../../../docs/BANK_MECHANIK.md#odtworzenie-prób).

## Granice wewnętrzne silnika

Zacznij od [podziału odpowiedzialności](../../../docs/ROZGRYWKA.md#odpowiedzialności-komponentów-silnika). Intencje wchodzą przez `LocalMatch`. Zmiany pozycji, zasobów i ekwipunku wykonuje `MatchPlayers`, a ręce i karty na polach mają własnych właścicieli. Efekt przekazuje kontekst przez ramkę i opcję decyzji. Wydzielane komponenty otrzymują potrzebne dane, bez zależności od `LocalMatch`. Po zmianie uruchom próbę .NET z sekcją `MATCH_COMPONENT_CHECKS_OK`. Po zmianie przejść okna sprawdź `WindowModeTransition` przez opisane próby X11 i Waylanda.

## Sprawdzenie ruchu i tabel z edytora

Konfigurację wyników ruchu pobieraj z planszy i tras. Sprawdź dobór dostępnych celów, kierunek powrotny, przejście przez brzeg i ponowne badanie. Po próbie Chromium uruchom `dotnet run --project tests/LocalMatchChecks -- --routes PLIK_KRYPTY PACZKA_Z_CHROMIUM`. Oczekuj `BOARD_ROUTES_AND_DICE_CHECKS_OK`. Próba ładuje eksport przeglądarki oraz syntetyczne dane ruchu z pól Krypty. W grze weryfikuje także rozstrzygnięcie dwóch kości, zagnieżdżone czynności i jawnie dozwoloną lukę w tabeli. [Procedura](../../../docs/AUDYT_EDYTORA_PRZED_5B.md#odtworzenie-prób)

W widoku partii czytaj `LocalMatch.Decision` i przekazuj `ChooseOption(id)` z bieżącej decyzji. Nazwy historyczne odczytuje prezentacja według źródła i ID. Opisy nowych opcji twórz w prezentacji na podstawie rodzaju, celu, kosztu i skutków. [Kontrakt decyzji](../../../docs/ROZGRYWKA.md#api-dla-przyszłego-ekranu-partii)


## Semantyczne decyzje partii

Odczytuj `LocalMatch.Decision` i przekazuj `MatchDecisionOption.Id` do `ChooseOption`. Dla `Optional` wywołuj `SkipChoice`. Opisy generuje `DecisionText` z semantycznych danych oraz podpisów opublikowanych poza `setup`. Kontrola architektury wykrywa odwołania z silnika do prezentacji. W próbach sprawdź wznowienie po przyjęciu i odmowie, zwłaszcza gdy odmowa ma własną kontynuację. [API partii](../../../docs/ROZGRYWKA.md#api-dla-przyszłego-ekranu-partii)

## Wspólny rozwój edytora, gry i DEV

Przy zmianie przejrzyj [plan etapu 6](../../../docs/ETAP_6.md) i sprawdź konfigurację w edytorze, zwykłe wykonanie, prezentację, narzędzia DEV oraz wznowienie w trakcie zmienianej mechaniki. Porównaj zwykły przebieg i przebieg z takim samym wynikiem wybranym w DEV, gdy mechanika używa losowości. Utrzymuj stan mechaniki w silniku, a preferencje i przejściowy stan fokusu w warstwie prezentacji.

Do prób zapisu i DEV skompiluj oraz zaimportuj kopię gry ze zwykłą publikacją zawierającą UUID. Uruchom `godot --headless --path KOPIA_GRY --script "$PWD/tests/MenuChecks/match_saves.gd"` z czystym `XDG_DATA_HOME`. Powtórz z `-- --resume` i tym samym profilem. Oczekuj `MATCH_SAVE_UI_OK` i `MATCH_SAVE_RESTART_OK`. W samodzielnym oknie ustaw rozmiar i wskaż istniejący katalog przez `MM_DISPLAY_CAPTURE_DIR`. [Zakres prób](../../../docs/ETAP_6.md#próby-techniczne)
