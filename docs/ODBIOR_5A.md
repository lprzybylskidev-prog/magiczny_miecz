# Odbiór refaktoryzacji gry lokalnej 5A

Odbiór z 27 listopada 2026 r. obejmuje menu i silnik lokalny uruchamiany z jednej zatwierdzonej migawki. Punkt odniesienia w Git to `bf655b7`. Audyt katalogu rozpoczęto w wersji 1, rewizji 12. Do odbioru wykorzystano wersję 1, rewizję 15. Przycisk „Rozpocznij grę” w konfiguracji jest zablokowany zgodnie z zakresem do czasu podłączenia docelowego widoku. [Plan i kryteria](PLAN.md#5a-refaktoryzacja-architektury-gry-lokalnej) · [Uzgodnienia](DECYZJE.md#27-listopada-2026--refaktoryzacja-przed-dalszym-rozwojem-gry)

## Dane i silnik

- Źródłem danych jest wybrana wersja SQLite z archiwum zasobów. Edytor zapisuje rekordy i przypisania, a zwykły eksport filtruje zatwierdzenia i waliduje także akcje zagnieżdżone. Adaptacja po stronie publikacji wykorzystuje istniejący model efektów silnika. Wyeksportowane pliki katalogowe i migawka pełnią odrębne role, a porównanie świeżej paczki z repozytorium potwierdziło zgodność rekordów i sum grafik.
- `match_catalog.json` łączy wersję i rewizję z danymi wykonawczymi. Za konwersję kart, postaci, pól, tras, talii i zależności graficznych odpowiada standardowy eksport. Jednoplikowa podmiana migawki następuje po przygotowaniu zasobów. Wymuszony błąd zapisu przywrócił poprzednią paczkę wraz z grafiką i metadanymi. Wycofanie zatwierdzenia usuwa wpis z następnej publikacji. [Publikacja i diagnostyka](NARZEDZIA.md#publikacja-danych-partii-5a3)
- Z dawnego Bootstrap odzyskano ścisły odczyt danych oraz model składu. `NewGameDraft` nadaje stabilne ID miejscom, sprawdza nazwy Unicode, zajętość i losowanie. `LocalMatchCatalog` wykorzystuje tę samą migawkę dla konfiguracji i startu silnika. Produkcja korzysta ze zwykłego losowania pierwszego gracza, talii i kości. Dane demonstracyjne, ustawione rzuty i historyczne scenariusze są w testach.
- Kod silnika zachowuje fazy i walidację decyzji, widoczność rąk, rozliczenie spotkań, reakcji i wyniku oraz odrębny stan kolejnej partii. Konwersja i regresje przejęły z generatorów m.in. geometrię punktów pionków, kierunki i połączenia, MGR, dane startowe, klasyfikację talii, kopie oraz warunki i tabele rzutów. Warunki przypisań i ID z eksportu określają konkretne cele. [Konwersje](NARZEDZIA.md#konwersje-zabezpieczone-w-5a2) · [API i model](ROZGRYWKA.md#api-dla-przyszłego-ekranu-partii)
- Paczka zawiera 29 rekordów gry, 10 powiązanych rekordów graficznych, 14 pól i 14 tras dwukierunkowych. Zatwierdzona pula daje Awanturnika i Barbarzyńcę. Sześć dalszych postaci z poprzedniej demonstracji wymaga przeglądu i zatwierdzenia. Wyjścia z Uroczyska i Karczmy oraz przypisania Barbarzyńcy, Kija i Sznura i Czarodziejskiej Kości zależne od dalszych pól dają 16 wpisów diagnostyki. W bieżącej paczce wszystkie mają charakter informacyjny. Pełny finał, śmierć postaci i kolejne kręgi należą do rozbudowy. [Dostępność i reguły](ROZGRYWKA.md#inicjalizacja-z-katalogu-po-5a3)

## Interfejs i granice warstw

- Bootstrap uruchamia nawigację. Menu, konfiguracja, wybór postaci i opcje mają edytowalne sceny, a kafelek, podgląd, formularz wyświetlania i modal są instancjonowane ze wspólnych scen. Rama ogranicza szerokość formularzy. Jeden Theme dostarcza warianty i stany kontrolek. Audyt wykazał cztery lokalne nadpisania marginesów zakładki Opcji dla jej wewnętrznego układu.
- Nawigacja przechowuje fokus, zwalnia zamknięte widoki i zachowuje szkic po powrocie. Interfejs używa danych i zgłasza intencje. Konfiguracja i silnik są niezależne od Godota, co sprawdza projekt testowy .NET. Usługa wyświetlania stosuje i zapisuje ustawienia, a modal prezentuje potwierdzenie i blokuje akcje w tle.
- Audyt objął `game/scripts`, `game/scenes`, `game/ui`, produkcyjne polecenia `tools/` i zawartość obu PCK. Ścieżka uruchomienia korzysta z jednego pliku wykonawczego katalogu. Wycofano `--local-match`, listy demonstracyjne, generatory i stary ekran wraz z planszą, HUD-em i wynikiem. Sceny testowe i dane techniczne służą próbom poza paczką gry. [Sceny, Theme i komponenty](OPRAWA.md#interfejs-po-refaktoryzacji)
- Podczas odbioru szybkie zamknięcie Opcji ujawniło wyjątek w odroczonym przewijaniu. Formularz sprawdza teraz ważność kontrolki przed wykonaniem operacji. Próba sześciu graczy uruchamia funkcje również headless, a geometrię sprawdza w rzeczywistym oknie 640 × 480.

## Próby odbioru

| Zakres | Sprawdzenie i wynik |
| --- | --- |
| Narzędzia i bank | `python3 -m tools validate asset_sources/katalog/cards.json` przyjęło 797 wpisów. Walidator plansz sprawdził pięć plansz, 166 pól i 288 tras. `python3 -m tools mechanics --database … --version 1 --output … --runtime …` przyjęło 86 definicji. Kopia SQLite zwróciła `integrity_check = ok`. |
| Edytor i eksport | Chromium wykonało eksport przyciskiem i pokazało diagnostykę. Na kopii zmieniono nagrodę z 2 na 3 sztuki złota, odczytano zapis po odświeżeniu i opublikowano zatwierdzoną kartę. `PYTHONPATH=. python3 tests/check_catalog_export.py .cache/checks/5a5/publication` sprawdziło też walidację zagnieżdżeń, wycofanie wpisu oraz awarię zapisu. Wyniki `EDITOR_EXPORT_CHECKS_OK`, `EDITOR_SAVE_EXPORT_OK` i `CATALOG_EXPORT_CHECKS_OK`. |
| C# i reguły | `dotnet run --project tests/LocalMatchChecks` z migawkami `--catalog` oraz dwoma danymi historycznymi sprawdziło legalne i błędne ruchy, tury, decyzje, dobieranie, walkę i zachowanie Dolnego Kręgu. To samo wejście wykonało nową nagrodę z eksportu Chromium. Przeszły `MATCH_CATALOG_CHECKS_OK`, `LOWER_RING_CHECKS_OK`, `ROSTER_CHECKS_OK`, `STAGE5_CATALOG_CHECKS_OK`, `INVENTORY_LOSS_RULES_OK` i `LOCAL_MATCH_CHECKS_OK`. |
| Edytor Godota i start projektu | `bash scripts/check-game.sh` w devcontainerze skompilował i zaimportował projekt oraz zwrócił `BOOTSTRAP_READY`. `python3 scripts/check-mcp.py` potwierdziło `MCP_OK` i `backend=editor`. Przez MCP otwarto dziewięć scen na hoście i odczytano ich drzewa. |
| Interfejs na Linuksie | Zatwierdzona paczka i syntetyczna pula sześciu graczy przeszły próbę menu w headless i na X11. W oknie sprawdzono 13 rozmiarów, sześć skal, fokus, nazwę 24-znakową, brak grafiki, potwierdzanie, cofnięcie po 15 s i zapis przy wyjściu. Obejrzano zrzuty menu, składu, wyboru, opcji i modala. Dwa wirtualne monitory przeszły zmianę i odłączenie na Xorg. Weston przeszedł próbę natywnego Waylanda ze skalą 2. |
| Linux x86-64 | `dotnet build … -r linux-x64` i `godot --headless … --export-release Linux …` przeszły na roboczym presecie i szablonie 4.7.2 .NET. Wydanie uruchomione bez edytora w headless zwróciło `BOOTSTRAP_READY`. |
| Windows x86-64 | `dotnet build … -r win-x64` i `godot --headless … --export-release 'Windows Desktop' …` przeszły na roboczym presecie i szablonie 4.7.2 .NET. Dostępne są plik PE x86-64, biblioteki i paczka. Uruchomienie na Windowsie pozostaje otwarte. |
| Paczki obu wydań | `MATCH_PACK_CHECKS_OK` dla rewizji 15 oraz 63 odwołań do grafik planszy, kart, rewersów i pionków. Sprawdzono brak dawnych scenariuszy i testów w PCK. |

Logi, robocze presety i zrzuty są w `.cache/checks/5a5/`. Końcowe przebiegi po poprawce formularza są w `.cache/checks/5a5/final/`. LlvmPipe zgłosił `VSYNC_DRIVER_LIMIT`. Weston odnotował próbę inicjalizacji Zink zakończoną błędem sterownika, a próba Waylanda przeszła. Sprzętowe VSync, fizyczne monitory o różnych DPI i działanie okna na Windowsie pozostają w planie ustawień wyświetlania. [Próby platformowe](PLAN.md#ustawienia-wyświetlania)

## Przekazanie do etapu 5B

Uzupełniono zasady rozwoju silnika i UI w `AGENTS.md`, polecenia w lokalnych skillach oraz instrukcje zasobów i wydania. Kolejny etap podłącza start z tego samego katalogu i zatwierdzonego szkicu. Potrzebuje modelu prezentacji geometrii, kart i postaci, sposobu komunikowania dostępnych intencji oraz informacji o operacjach do prezentacji i animacji. Punktem wyjścia są synchroniczne metody silnika, dane faz i decyzji oraz wspólne komponenty. [API](ROZGRYWKA.md#api-dla-przyszłego-ekranu-partii) · [Katalog komponentów](OPRAWA.md#katalog-komponentów) · [Plan 5B](PLAN.md#5b-docelowy-ekran-rozgrywki-lokalnej)

## Inwentarz plików

Inwentarz obejmuje zmiany robocze 5A i powiązane zatwierdzenia katalogu względem `bf655b7`.

### Dodane

- `docs/ODBIOR_5A.md`
- `game/assets/cards/podstawka/zdarzenia/przedmiot_magiczny/relikwiarz.png`
- `game/assets/match_catalog.json`
- `game/scenes/character_picker.tscn`
- `game/scenes/main_menu.tscn`
- `game/scenes/new_game.tscn`
- `game/scenes/ui/card_preview.tscn`
- `game/scenes/ui/confirmation_modal.tscn`
- `game/scenes/ui/display_options.tscn`
- `game/scenes/ui/player_tile.tscn`
- `game/scripts/Gameplay/LocalMatchCatalog.cs`
- `game/scripts/Gameplay/LocalMatchCatalog.cs.uid`
- `game/scripts/Gameplay/MatchSetupJson.cs`
- `game/scripts/Gameplay/MatchSetupJson.cs.uid`
- `game/scripts/Gameplay/NewGameDraft.cs`
- `game/scripts/Gameplay/NewGameDraft.cs.uid`
- `game/scripts/UI/CardPreview.cs`
- `game/scripts/UI/CardPreview.cs.uid`
- `game/scripts/UI/CharacterPicker.cs`
- `game/scripts/UI/CharacterPicker.cs.uid`
- `game/scripts/UI/ConfirmationModal.cs`
- `game/scripts/UI/ConfirmationModal.cs.uid`
- `game/scripts/UI/MainMenu.cs`
- `game/scripts/UI/MainMenu.cs.uid`
- `game/scripts/UI/MenuNavigation.cs`
- `game/scripts/UI/MenuNavigation.cs.uid`
- `game/scripts/UI/NewGameScreen.cs`
- `game/scripts/UI/NewGameScreen.cs.uid`
- `game/scripts/UI/PlayerTile.cs`
- `game/scripts/UI/PlayerTile.cs.uid`
- `game/scripts/UI/ScreenFrame.cs`
- `game/scripts/UI/ScreenFrame.cs.uid`
- `game/ui/menu_theme.tres`
- `tests/LocalMatchChecks/CatalogChecks.cs`
- `tests/LocalMatchChecks/fixtures/dolny_krag.json`
- `tests/LocalMatchChecks/fixtures/stage5_base.json`
- `tests/MenuChecks/fixtures/six_player_catalog.json`
- `tests/MenuChecks/roster.gd`
- `tests/check_catalog_export.py`
- `tools/match_cards.py`
- `tools/match_catalog.py`
- `tools/match_characters.py`

### Zmienione

- `.agents/skills/magiczny-miecz-environment/SKILL.md`
- `.agents/skills/magiczny-miecz-godot/SKILL.md`
- `AGENTS.md`
- `asset_sources/katalog/boards.json`
- `asset_sources/katalog/cards.json`
- `asset_sources/katalog/mechanic_assignments.json`
- `docs/DECYZJE.md`
- `docs/DZIENNIK.md`
- `docs/NARZEDZIA.md`
- `docs/OPRAWA.md`
- `docs/PLAN.md`
- `docs/README.md`
- `docs/ROZGRYWKA.md`
- `docs/SRODOWISKO.md`
- `docs/ZASADY_ZRODLOWE.md`
- `docs/ZASOBY.md`
- `game/assets/boards.json`
- `game/assets/cards.json`
- `game/assets/mechanic_assignments.json`
- `game/project.godot`
- `game/scenes/bootstrap.tscn`
- `game/scenes/options.tscn`
- `game/scripts/Bootstrap.cs`
- `game/scripts/Display/DisplayConfirmation.cs`
- `game/scripts/Display/DisplaySettingsMenu.cs`
- `game/scripts/Display/DisplaySettingsService.cs`
- `game/scripts/Gameplay/LocalMatch.CharacterRules.cs`
- `game/scripts/Gameplay/LocalMatch.cs`
- `game/scripts/Gameplay/MatchRules.cs`
- `game/scripts/Gameplay/MatchSetup.cs`
- `game/scripts/UI/OptionsScreen.cs`
- `scripts/check-mcp.py`
- `tests/DisplayChecks/display.gd`
- `tests/LocalMatchChecks/LowerRingChecks.cs`
- `tests/LocalMatchChecks/Program.cs`
- `tests/LocalMatchChecks/RosterChecks.cs`
- `tests/LocalMatchChecks/Stage5Checks.cs`
- `tools/__main__.py`
- `tools/card_view/index.html`
- `tools/card_view/style.css`
- `tools/card_view/versions.js`
- `tools/catalog_versions.py`

### Usunięte

- `game/assets/scenarios/dolny_krag.json`
- `game/assets/scenarios/stage5_base.json`
- `game/scripts/Bootstrap.NewGame.cs`
- `game/scripts/Bootstrap.NewGame.cs.uid`
- `game/scripts/MatchBoard.cs`
- `game/scripts/MatchBoard.cs.uid`
- `tools/data/local_game_cards.json`
- `tools/data/local_test_cards.json`
- `tools/local_characters.py`
- `tools/local_game.py`
- `tools/local_test.py`
