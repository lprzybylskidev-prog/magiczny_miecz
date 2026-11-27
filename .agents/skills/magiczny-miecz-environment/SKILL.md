---
name: magiczny-miecz-environment
description: Uruchamiaj i diagnozuj devcontainer Magicznego Miecza, Docker Compose, kompilację .NET i test startu Godota.
---

# Środowisko Magicznego Miecza

1. Wykonaj polecenia z [instrukcji środowiska](../../../docs/SRODOWISKO.md#pierwsze-uruchomienie) z katalogu głównego repozytorium. Budowę obrazu i polecenia Compose uruchamiaj na hoście.
2. Po zmianie obrazu porównaj wynik `godot --version` na hoście i w `dev`. Jeśli most nie odczytuje sesji edytora, porównaj też `id -u` na hoście i w kontenerze oraz sprawdź `network_mode` i `pid` w rozwiniętej konfiguracji Compose.
3. W działającym kontenerze uruchom `bash scripts/check-game.sh`. Sprawdzenie buduje tymczasową kopię gry z zablokowanymi wersjami pakietów, importuje projekt i oczekuje `BOOTSTRAP_READY`. Dzięki osobnej kopii edytor na hoście zachowuje własny cache.
4. Przy zmianach w konfiguracji MCP otwórz na hoście scenę startową i wykonaj `python3 scripts/check-mcp.py`. Wynik ma zawierać `backend=editor`.
5. Po zmianie listy rozszerzeń przebuduj kontener z VS Code i sprawdź w widoku Rozszerzenia, czy nowe pozycje są zainstalowane w devcontainerze. [Pierwsze uruchomienie](../../../docs/SRODOWISKO.md#pierwsze-uruchomienie)
6. Po dodaniu usługi narzędziowej dopisz ją do `runServices` i sprawdź start środowiska przez Dev Containers CLI. Z `dev` wykonaj rzeczywistą operację w nowej usłudze, aby zweryfikować jej gotowość, komunikację i uprawnienia do wyniku.
7. Po zmianie terminala sprawdź domyślny profil przez Dev Containers CLI (`read-configuration --workspace-folder "$PWD"`). W interaktywnym `docker compose exec dev zsh` sprawdź gałąź Gita, uzupełnianie przez `Tab`, przyjęcie podpowiedzi strzałką w prawo oraz wyszukiwanie polecenia przez `Ctrl+R`. Po odtworzeniu `dev` z zachowaniem wolumenu sprawdź, czy polecenie nadal jest w historii. [Terminal devcontainera](../../../docs/SRODOWISKO.md#terminal-devcontainera)
8. Zmiany w `CODEX_HOME` sprawdzaj w osobnym projekcie Compose. Użyj `docker compose exec -T dev codex --version` i sprawdź, czy `/home/app/.codex` jest zapisywalnym wolumenem użytkownika `app` w trybie `0700`. Wyślij `initialize` do `codex app-server` i sprawdź pole `codexHome`. Odtwórz testowy `dev` z zachowaniem wolumenu i potwierdź odczyt danych testowych. Używaj fikcyjnych danych logowania. [Dane Codexa](../../../docs/SRODOWISKO.md#dane-codexa-w-devcontainerze)

## Sprawdzenie lokalnej rozgrywki

Uruchom `dotnet run --project tests/LocalMatchChecks` i sprawdź `LOCAL_MATCH_CHECKS_OK`. Scenariusz używa syntetycznych danych i ustalonej kolejności rzutów. Obejmuje przekazanie tury, ukrywanie rąk, dopełnianie pól, efekty, decyzję o odrzuceniu karty oraz wynik. Następnie wykonaj `bash scripts/check-game.sh`, żeby sprawdzić integrację kodu z Godotem. [Format scenariusza](../../../docs/ROZGRYWKA.md#uruchomienie-scenariusza-technicznego)

Sprawdź także ścieżkę z okna gry. Otwórz „Wybierz scenariusz”, wskaż błędny plik i potwierdź, że można ponowić wybór. Wczytaj poprawny scenariusz, przejdź do wyniku i wybierz „Zagraj ponownie”. Sprawdzenie uruchomienia z wiersza poleceń używa tego samego pliku i argumentu `--local-match`.

## Bank mechanik

1. Uruchom `python3 -m tools mechanics --version 1 --output asset_sources/pliki_robocze/mechanics/review.json`. Sprawdź podsumowanie, odwołania i parametry oraz porównaj przykładowe przypisanie ze źródłem.
2. Do prób zapisu użyj `python3 -m tools browse --database KOPIA.sqlite3 --game-assets KOPIA_ZASOBOW`. Sprawdź dodanie akcji w zakresie rzutu, zmianę typu i oceny, parametrów i kolejności, odpięcie, odświeżenie oraz konflikt zapisu w drugim oknie.
3. Wykonaj dwa razy `python3 -m tools cards all --database KOPIA.sqlite3`. Przełącz wersje, zweryfikuj korekty i grafiki oraz usuń zwykłą wersję po sprawdzeniu ochrony oznaczenia „Główna”. Eksportuj wybraną wersję i porównaj JSON-y z bazą. Sprawdź grę poleceniem `bash scripts/check-game.sh`. [Obsługa wersji](../../../docs/NARZEDZIA.md#wersje-katalogu-i-eksport-do-godota)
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

Po zapisaniu przypisań użyj „Partia testowa” w edytorze albo wykonaj `python3 -m tools local-test --version 1`. Polecenie składa warianty partii z tej wersji SQLite. Sprawdź `dotnet run --project tests/LocalMatchChecks -- game/assets/scenarios/stage5_base.json` i komunikat `STAGE5_CATALOG_CHECKS_OK`. Otwórz trzy warianty z menu Godota. Przy zmianie reguły na kopii bazy sprawdź, czy po ponownym eksporcie ten sam rzut daje wynik zgodny z nowym przypisaniem. [Partia testowa](../../../docs/ROZGRYWKA.md#karty-testowe-podstawki)
