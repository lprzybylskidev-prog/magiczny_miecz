---
name: magiczny-miecz-environment
description: Uruchamiaj i diagnozuj devcontainer Magicznego Miecza, Docker Compose, kompilację .NET i test startu Godota.
---

# Środowisko Magicznego Miecza

1. Wykonaj polecenia z [instrukcji środowiska](../../../docs/SRODOWISKO.md#pierwsze-uruchomienie) z katalogu głównego repozytorium. Budowę obrazu i polecenia Compose uruchamiaj na hoście.
2. Po zmianie obrazu porównaj wynik `godot --version` na hoście i w `dev`. Jeśli most nie odczytuje sesji edytora, porównaj też `id -u` na hoście i w kontenerze oraz sprawdź `network_mode` i `pid` w rozwiniętej konfiguracji Compose.
3. W działającym kontenerze uruchom `bash scripts/check-game.sh`. Sprawdzenie buduje tymczasową kopię gry z zablokowanymi wersjami pakietów, importuje projekt i oczekuje `BOOTSTRAP_READY`. Dzięki osobnej kopii edytor na hoście zachowuje własny cache.
4. Przy zmianach scen i podczas odbioru otwórz na hoście scenę startową i wykonaj `python3 scripts/check-mcp.py`. Wynik ma zawierać `backend=editor`.
5. Po zmianie listy rozszerzeń przebuduj kontener z VS Code i sprawdź w widoku Rozszerzenia, czy nowe pozycje są zainstalowane w devcontainerze. [Pierwsze uruchomienie](../../../docs/SRODOWISKO.md#pierwsze-uruchomienie)
6. Po dodaniu usługi narzędziowej dopisz ją do `runServices` i sprawdź start środowiska przez Dev Containers CLI. Z `dev` wykonaj rzeczywistą operację w nowej usłudze, aby zweryfikować jej gotowość, komunikację i uprawnienia do wyniku.
7. Po zmianie terminala sprawdź domyślny profil przez Dev Containers CLI (`read-configuration --workspace-folder "$PWD"`). W interaktywnym `docker compose exec dev zsh` sprawdź gałąź Gita, uzupełnianie przez `Tab`, przyjęcie podpowiedzi strzałką w prawo oraz wyszukiwanie polecenia przez `Ctrl+R`. Po odtworzeniu `dev` z zachowaniem wolumenu sprawdź, czy polecenie nadal jest w historii. [Terminal devcontainera](../../../docs/SRODOWISKO.md#terminal-devcontainera)
8. Zmiany w `CODEX_HOME` sprawdzaj w osobnym projekcie Compose. Użyj `docker compose exec -T dev codex --version` i sprawdź, czy `/home/app/.codex` jest zapisywalnym wolumenem użytkownika `app` w trybie `0700`. Wyślij `initialize` do `codex app-server` i sprawdź pole `codexHome`. Odtwórz testowy `dev` z zachowaniem wolumenu i potwierdź odczyt danych testowych. Używaj fikcyjnych danych logowania. [Dane Codexa](../../../docs/SRODOWISKO.md#dane-codexa-w-devcontainerze)

## Sprawdzenie lokalnej rozgrywki

Uruchom `dotnet run --project tests/LocalMatchChecks` i sprawdź `LOCAL_MATCH_CHECKS_OK`. Scenariusz używa syntetycznych danych i ustalonej kolejności rzutów. Obejmuje przekazanie tury, ukrywanie rąk, dopełnianie pól, efekty, decyzję o odrzuceniu karty oraz wynik. Następnie wykonaj `bash scripts/check-game.sh`, żeby sprawdzić integrację kodu z Godotem. [Format scenariusza](../../../docs/ROZGRYWKA.md#uruchomienie-scenariusza-technicznego)

## Bank mechanik

1. Uruchom `python3 -m tools mechanics --version 1 --output asset_sources/pliki_robocze/mechanics/review.json`. Sprawdź podsumowanie, odwołania i parametry oraz porównaj przykładowe przypisanie ze źródłem.
2. Do prób zapisu użyj `python3 -m tools browse --database KOPIA.sqlite3 --game-assets KOPIA_ZASOBOW`. Sprawdź dodanie akcji w zakresie rzutu, zmianę typu i oceny, parametrów i kolejności, odpięcie, odświeżenie oraz konflikt zapisu w drugim oknie.
3. Wykonaj dwa razy `python3 -m tools cards all --database KOPIA.sqlite3`. Przełącz wersje, zweryfikuj korekty i grafiki oraz usuń zwykłą wersję po sprawdzeniu ochrony oznaczenia „Główna”. Eksportuj wybraną wersję i porównaj JSON-y z zatwierdzonymi rekordami w bazie. Na kopii zmień ocenę zagnieżdżonej akcji, sprawdź blokadę eksportu i zatwierdzania elementu, a po cofnięciu zatwierdzenia elementu sprawdź usunięcie jego grafiki z `catalog_export/`. Sprawdź grę poleceniem `bash scripts/check-game.sh`. [Obsługa wersji](../../../docs/NARZEDZIA.md#wersje-katalogu-i-eksport-do-godota)
4. Sprawdź złoto i odłożenie karty w podstawce, dodatkową premię Arondighta przeciw Wilkołakowi, wybór nagrody w Magicznych Wrotach i drugi rzut w Komnacie Jaskini. Na kopii zmień akcję w zagnieżdżonej tabeli i sprawdź po odświeżeniu również sąsiednie zakresy. Dodaj dwa warunki, przestaw akcję strzałką i odrzuć szkic. Porównaj przywrócone przypisanie z zapisanym i sprawdź podpowiedzi ikon myszą oraz klawiszem Tab.

## Sprawdzenie układu edytora na komputerze

1. Uruchom `browse` na kopiach katalogów i przypisań. W Chromium sprawdź okna 1440×900 i 2560×1440: pełną szerokość aplikacji, oddzielne przewijanie podglądu, danych i mechanik oraz widoczny dolny pasek zapisu mechanik.
2. Przeciągnij oba separatory, sprawdź również strzałki klawiatury, zapamiętanie szerokości po odświeżeniu i przywrócenie proporcji dwuklikiem. Proporcje kart i plansz są osobne.
3. Sprawdź zwykłą kartę, postać z pionkiem, arkusze źródłowe, planszę i rewersy. W edytorze obrysu i tras mapa ma być powiększona, a mechaniki schowane; po anulowaniu wracają trzy panele.
4. Sprawdź zwijanie pojedynczego przypisania i wszystkich poziomów, dodanie, zmianę typu, kolejności i odpięcie. Na kopii zapisz parametr zagnieżdżonej akcji i po odświeżeniu porównaj całe przypisanie, w tym sąsiednie wyniki. [Obsługa paneli](../../../docs/NARZEDZIA.md#układ-edytora-na-komputerze)

## Sprawdzenie reguł dla silnika

1. Wykonaj `python3 -m tools mechanics --output /tmp/mm-review.json --runtime /tmp/mm-runtime.json`. Porównaj liczby `exportable` z długościami map w eksporcie. Rekord z akcją „Błędna” wewnątrz wariantu powinien wystąpić tylko w raporcie. Eksport reguł pomija pola z brakami struktury i usuwa `review_status` z gotowych akcji.
2. Na kopii przypisań otwórz kartę `podstawka.zdarzenia_4.r01_c01`. Sprawdź możliwość odmowy, obie pary zasobów i niezależną akcję odłożenia karty. Zmień koszt jednego kierunku, zapisz i odśwież. Porównaj cały drugi wariant z kopią początkową.
3. Dodaj ruch na określoną liczbę tur. Zmień czas działania na okres posiadania karty i sprawdź w zapisanym JSON brak parametrów liczby oraz początku tur. Dodaj dwa warunki, wybierz dowolny z nich i po odświeżeniu sprawdź tryb łączenia, identyfikatory i liczby. Osobno sprawdź odrzucenie starego tekstowego warunku przez API.

## Partia testowa z katalogu

1. Po zmianie przypisań użyj przycisku „Eksportuj do Godota” w edytorze otwartym dla wybranej wersji. Sprawdź komunikat eksportu, listę „Diagnostyka partii” i wynik `game/assets/match_catalog.json`. Przy eksporcie PCK dołącz ten JSON do filtra plików.
2. W devcontainerze wykonaj `PYTHONPATH=. python3 tests/check_catalog_export.py .cache/checks/nowa_proba`, wskazując nowy katalog docelowy. Próba na kopii bazy sprawdza podmianę, cofnięcie zatwierdzenia, diagnostykę, grafikę i przywrócenie wyników po awarii. Oczekuj `CATALOG_EXPORT_CHECKS_OK`.
3. Uruchom `dotnet run --project tests/LocalMatchChecks -- --catalog .cache/checks/nowa_proba/initial.json .cache/checks/nowa_proba/edited.json .cache/checks/nowa_proba/retired.json .cache/checks/nowa_proba/unsupported.json`. Oczekuj `MATCH_CATALOG_CHECKS_OK` i `LOCAL_MATCH_CHECKS_OK`. Próba sprawdza tury, ruch, dobieranie, walkę i efekt zmiany katalogu. Potem wykonaj `bash scripts/check-game.sh`.
4. W skompilowanej i zaimportowanej kopii gry uruchom `godot --headless --path KOPIA_GRY --script "$PWD/tests/MenuChecks/roster.gd"`. Oczekuj `ROSTER_MENU_OK`. Próba sprawdza zatwierdzoną pulę Dolnego Kręgu oraz nawigację, podgląd, zajętą kartę, nazwy i losowanie. Wariant z sześcioma miejscami opisano w [skillu Godota](../magiczny-miecz-godot/SKILL.md#sprawdzenie-menu-i-składu). [Inicjalizacja gry](../../../docs/ROZGRYWKA.md#inicjalizacja-z-katalogu-po-5a3)

## Regresje historycznych konfiguracji

Dane prób przechowujemy w `tests/LocalMatchChecks/fixtures/`. Uruchom `dotnet run --project tests/LocalMatchChecks -- tests/LocalMatchChecks/fixtures/stage5_base.json` i sprawdź `STAGE5_CATALOG_CHECKS_OK`. Dla prób wszystkich pól i konfiguracji sześciu graczy użyj `dotnet run --project tests/LocalMatchChecks -- --lower-ring tests/LocalMatchChecks/fixtures/dolny_krag.json`. Oczekuj `LOWER_RING_CHECKS_OK` i `ROSTER_CHECKS_OK`.

## Sprawdzenie wydania

1. W osobnej kopii projektu użyj `dotnet build KOPIA_GRY/MagicznyMiecz.csproj -r linux-x64` i `dotnet build KOPIA_GRY/MagicznyMiecz.csproj -r win-x64`. Zapisz wyniki rozdzielnie.
2. Zainstaluj szablony eksportu Godot .NET w wersji zgodnej z edytorem. W kopii przygotuj presety „Linux” i „Windows Desktop” dla x86-64 z filtrem dołączającym `assets/match_catalog.json` oraz importowane zasoby. Z tego katalogu wyeksportuj oba wydania poleceniami `godot --headless --path KOPIA_GRY --export-release Linux ABSOLUTNA_ŚCIEŻKA/game.x86_64` i `godot --headless --path KOPIA_GRY --export-release 'Windows Desktop' ABSOLUTNA_ŚCIEŻKA/game.exe`. Katalogi docelowe muszą istnieć.
3. Sprawdź wynik eksportu, obecność pliku wykonywalnego, PCK i bibliotek wydania. Sprawdź migawkę i wskazane tekstury w PCK. Uruchom każde wydanie na systemie docelowym i oczekuj `BOOTSTRAP_READY`. Zapisz osobno kompilację, eksport, start oraz próby okna i urządzeń. [Platformy docelowe](../../../docs/SRODOWISKO.md#kompilacja-i-platformy-docelowe)

## Odbiór zmian banku

Z katalogu projektu uruchom `PYTHONPATH=. python3 tests/check_mechanic_architecture.py`. Skrypt tworzy tymczasową bazę, otwiera ją ponownie po migracji, zapisuje dwa warianty karty i pola przez API edytora oraz uruchamia próbę .NET na obu eksportach. Oczekuj `COMPOSITION_CHECKS_OK` i `MECHANIC_ARCHITECTURE_OK`. Kontrola literałów obejmuje kod produkcyjny. Uzasadnienie semantyki, regresje i próbę w przeglądarce wykonaj zgodnie z [procedurą](../../../docs/BANK_MECHANIK.md#odtworzenie-prób).

## Refaktoryzacja silnika i publikacji

1. Przed zmianą zapisz warianty eksportu przez `PYTHONPATH=. python3 tests/check_catalog_export.py KATALOG_PRZED`. Po zmianie użyj tej samej bazy wejściowej i nowego katalogu. Porównaj `initial.json`, `edited.json`, `retired.json` i `unsupported.json` poleceniem `cmp`.
2. Uruchom próbę .NET z tymi migawkami i regresje historyczne. Próba domyślna zawiera osobny test stosu i tras. Oczekuj `MATCH_COMPONENT_CHECKS_OK`.
3. Wykonaj kontrolę banku, `bash scripts/check-game.sh` i `python3 scripts/check-mcp.py`. Rozwój kompilacji oraz instalacji paczki opiera się na [granicach narzędzi](../../../docs/NARZEDZIA.md#podział-odpowiedzialności-w-edycji-i-publikacji).

## Próba trasy, grupy i walidacji kości w Chromium

Uruchom `PYTHONPATH=. python3 tests/check_catalog_export.py NOWY_KATALOG`. Próba tworzy `crypt_routes.json`. Osobno skopiuj bazę SQLite i jej zasoby, uruchom `browse` ze wskazaniem kopii oraz pustego katalogu eksportu. W środowisku z Playwright i Chromium wykonaj `node tests/check_board_routes.cjs http://127.0.0.1:PORT`. Skrypt zapisuje dane w tej kopii, sprawdza odmowy API, używa formularzy i publikuje paczkę. Oczekuj `EDITOR_BOARD_ROUTES_OK`. Uruchom następnie próbę .NET z plikiem tras Krypty i paczką przeglądarki. [Procedura](../../../docs/AUDYT_EDYTORA_PRZED_5B.md#odtworzenie-prób)

## Próba decyzji z edytora

Na osobnej kopii bazy i grafik uruchom `browse` z pustym katalogiem eksportu. Wykonaj `node tests/check_decisions.cjs http://127.0.0.1:PORT KATALOG_EKSPORTU/match_catalog.json` z Playwright i Chromium. Po `EDITOR_DECISIONS_OK` uruchom `dotnet run --project tests/LocalMatchChecks -- --decisions KATALOG_EKSPORTU/match_catalog.json`. Oczekuj `MATCH_DECISIONS_OK`. Przy zmianie migracji sprawdź również dwie wersje i ponowny odczyt przez `tests/check_mechanic_architecture.py`. [Procedura](../../../docs/AUDYT_EDYTORA_PRZED_5B.md#decyzje-i-podpisy)

## Próba grup przeciwników

Przygotuj kopię przez `PYTHONPATH=. python3 tests/prepare_opponent_groups.py NOWY_KATALOG`. Uruchom `browse` z kopią i osobnym katalogiem eksportu. Próba Chromium zapisuje grupy, sprawdza zależności i publikuje paczki przed i po wycofaniu karty. Wczytaj obie w `dotnet run --project tests/LocalMatchChecks -- --opponent-groups PACZKA_PIERWOTNA PACZKA_PO_WYCOFANIU`. Oczekuj `EDITOR_OPPONENT_GROUPS_OK` i `MATCH_OPPONENT_GROUPS_OK`. [Polecenia i zakres](../../../docs/AUDYT_EDYTORA_PRZED_5B.md#grupy-przeciwników)

## Próba warunków pola i planszy

Uruchom `browse` na świeżej kopii bazy i grafik. Wykonaj `tests/check_field_conditions.cjs` w Chromium i wczytaj obie paczki próbą `--field-conditions` w .NET. Oczekuj `EDITOR_FIELD_CONDITIONS_OK` i `MATCH_FIELD_CONDITIONS_OK`. [Polecenia i zakres](../../../docs/AUDYT_EDYTORA_PRZED_5B.md#warunki-pola-i-planszy)


## Rozdzielony zapis decyzji i kopia katalogu

Przy próbie migracji pracuj na kopii SQLite razem z katalogiem `.assets`. Schemat 9 przenosi podpisy do `choice_captions`. Porównaj dane wersji i wykonaj ponowny odczyt po otwarciu bazy. Przez Chromium wykonaj `tests/check_decisions.cjs` na kopii i sprawdź sekcję `choiceCaptions` poza `setup`. Próba `tests/check_opponent_groups.cjs` kopiuje katalog i porównuje grupy oraz ich powiązania przed niezależną edycją kopii. [Odtworzenie prób](../../../docs/AUDYT_EDYTORA_PRZED_5B.md#odtworzenie-prób)

## Etap 6

Łącz próby edytora, publikacji, silnika, prezentacji i DEV według [planu etapu 6](../../../docs/ETAP_6.md). Próby zapisu uruchamiaj w osobnym profilu danych użytkownika. Zachowaj ten sam profil do próby wznowienia po restarcie. Sprawdzaj migracje na kopii SQLite wraz z katalogiem zasobów. Odbiór manualny właściciela ma osobną pozycję w planie.

Próba `dotnet run --project tests/LocalMatchChecks` obejmuje `MATCH_SNAPSHOT_CHECKS_OK` oraz pomiar `MATCH_HISTORY_MEASURE`. W Chromium uruchom `node tests/check_catalog_identity.cjs http://127.0.0.1:PORT` na kopii katalogu i oczekuj `EDITOR_UUID_CHECKS_OK`. [Status etapu](../../../docs/ETAP_6.md#status-techniczny-i-pozostałe-kryteria)
