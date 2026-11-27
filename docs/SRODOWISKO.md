# Środowisko pracy i lokalne AI

## Pierwsze uruchomienie

Projekt znajduje się w `game/`. Na hoście i w kontenerze używamy Godota **4.7.2 .NET**. Projekt jest kompilowany na **.NET 10** i korzysta z renderera Compatibility. Obraz Linux x86-64 zawiera .NET SDK 10.0.404, Node.js 24.15.0 i most Godot MCP 0.1.2. Na hoście sprawdzono SDK 10.0.115. [Godot i C#](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/index.html)

1. Otwórz katalog główny projektu w VS Code i użyj **Dev Containers: Reopen in Container**. Uruchomi to `dev` z projektem w `/workspace` oraz usługi narzędziowe wpisane w `runServices`. Obecnie jest to `ocr`. Compose czeka na jego gotowość przed startem `dev`.
2. VS Code instaluje w kontenerze C#, C# Dev Kit, Godot Tools, Python, Pylance i Python Debugger zgodnie z [konfiguracją devcontainera](../.devcontainer/devcontainer.json). Aby zastosować zmiany obrazu, usług lub listy rozszerzeń w istniejącym środowisku, użyj **Dev Containers: Rebuild Container**. Rozszerzenie Codexa właściciel instaluje ręcznie w oknie kontenera.
3. W terminalu kontenera wykonaj `bash scripts/check-game.sh`. Oczekiwany wynik to poprawna kompilacja, import bez błędów i `BOOTSTRAP_READY`.

Ścieżka terminalowa z hosta działa przez `docker compose up -d --build dev`, a następnie `docker compose exec -T dev bash scripts/check-game.sh`. Domyślne UID i GID to 1000. Jeśli konto hosta ma inne wartości, ustaw `LOCAL_UID` i `LOCAL_GID` w lokalnym pliku `.env` przed budową.

## Kompilacja i platformy docelowe

Rozwijamy jeden projekt Godot .NET dla Linuksa i Windowsa. Kod platformowy pozostaje za wspólnym interfejsem. Wersje dystrybucyjne będą korzystać z osobnych ustawień eksportu i szablonów Godot .NET zgodnych z wersją edytora. Weryfikacja kompilacji .NET dla `linux-x64` i `win-x64` obejmuje kod zarządzany. Eksport i zachowanie aplikacji sprawdzamy na systemie docelowym. [Instrukcje projektu](../AGENTS.md#środowisko-i-lokalne-narzędzia) · [Eksport projektów Godota](https://docs.godotengine.org/en/stable/tutorials/export/exporting_projects.html)

Do prób wydania przygotuj osobną kopię projektu i presety Godota „Linux” i „Windows Desktop” dla x86-64. Dołącz `assets/match_catalog.json` przez filtr plików i grafiki przez eksport zasobów. Użyj szablonów .NET 4.7.2, a dodatek MCP zachowaj w środowisku edytora. Szczegółowe polecenia są w skillu środowiska. [Szablony Godota](https://godotengine.org/download/archive/4.7.2-stable/) · [Próby wydania](../.agents/skills/magiczny-miecz-environment/SKILL.md#sprawdzenie-wydania)

## Terminal devcontainera

Nowe terminale VS Code w devcontainerze otwierają Zsh. Znak zachęty pokazuje katalog i bieżącą gałąź Gita. `Tab` uzupełnia polecenia i ścieżki, strzałka w prawo przyjmuje podpowiedź z historii, a `Ctrl+R` otwiera wyszukiwanie historii przez `fzf`. Powłoka koloruje wpisywane polecenia. Profil `bash` jest dostępny z menu terminala.

Historia jest wspólna dla sesji Zsh w `dev` i zostaje po przebudowie dzięki wolumenowi Compose `zsh_history`. Z terminala hosta tę samą powłokę otwiera `docker compose exec dev zsh`. [Konfiguracja Zsh](../.devcontainer/zshrc)

## Godot na hoście i most MCP

Na hoście uruchom:

```bash
dotnet restore game/MagicznyMiecz.sln --locked-mode
dotnet build game/MagicznyMiecz.sln --no-restore
godot --editor --path game --scene res://scenes/bootstrap.tscn
```

Naciśnij F5 w edytorze. W oknie gry pojawi się tytuł „Magiczny Miecz”, a w logu `BOOTSTRAP_READY`. Przy otwartym edytorze wykonaj `python3 scripts/check-mcp.py` z katalogu głównego na hoście lub w kontenerze. Test sprawdza nazwę projektu i odczyt rzeczywistej sceny w edytorze.

[Konfiguracja MCP dla Codexa](../.codex/config.toml) korzysta ze standardowego wejścia i wyjścia. Otwórz w Codexie katalog główny projektu jako zaufany, aby wczytać konfigurację repozytorium. Dodatek Godota komunikuje się po `127.0.0.1` i używa tokenu zapisanego w `game/.godot/`. Na Linuksie kontener korzysta z sieci i przestrzeni PID hosta, ponieważ serwer MCP sprawdza proces edytora. UID użytkownika kontenera musi odpowiadać UID właściciela pliku sesji. [Źródło dodatku i serwera MCP](https://github.com/shin2344234/godot-mcp/tree/7116e47e084b4c1cf83e6d85e999f7f1ca657888)

## Dane Codexa w devcontainerze

Obraz `dev` zawiera CLI Codexa. CLI i rozszerzenie VS Code uruchomione wewnątrz `dev` używają `CODEX_HOME=/home/app/.codex`. Compose montuje tam zapisywalny wolumen `codex_home`, domyślnie `magiczny-miecz_codex_home`. Przy pierwszym montowaniu Docker inicjalizuje wolumen z obrazu. Katalog należy do `app` i ma tryb `0700`, a domyślna konfiguracja zapisuje logowanie w `auth.json` w tym samym katalogu. Wolumen zawiera również konfigurację użytkownika, rozmowy, sesje i lokalne bazy Codexa. [Przechowywanie logowania](https://learn.chatgpt.com/docs/auth#credential-storage)

Pierwsze logowanie w nowym wolumenie wykonaj w rozszerzeniu albo poleceniem `codex login`. Oba klienty użyją tego samego zapisu logowania. Przy zwykłej przebudowie Docker zachowuje zawartość wolumenu. `docker compose down -v` usuwa wolumeny projektu wraz z danymi Codexa. Katalog Codexa użytkownika hosta pozostaje osobny. Plik projektu `/workspace/.codex/config.toml` nadal konfiguruje most MCP po zaufaniu projektowi.

## Repozytorium

[Repozytorium Magicznego Miecza na GitHubie](https://github.com/lprzybylskidev-prog/magiczny_miecz) służy jako `origin`. Lokalna konfiguracja Gita dla projektu używa autora Łukasz Przybylski i adresu `lprzybylskidev@gmail.com`. Dokumentację i opisy commitów piszemy po polsku, a kod, identyfikatory i komentarze w kodzie po angielsku.

Skany źródłowe i pliki robocze pozostają w lokalnych katalogach wymienionych w [podziale zasobów](ZASOBY.md#katalogi-i-nazwy). Git pomija je przez [reguły projektu](../.gitignore).

## Usługi lokalne

| Usługa | Rola i moment uruchomienia |
| --- | --- |
| `dev` | Etap 1. Edycja kodu, praca Codexa, import i sprawdzanie projektu w trybie headless. |
| `ocr` | Etap 2. Lokalny odczyt kart, a następnie plansz i instrukcji. Wynik zawiera pochodzenie tekstu. |
| `comfyui` | Etap 10. Lokalna generacja grafik 2D z dostępem do GPU i osobnym wolumenem modeli. |

Wdrożone usługi narzędziowe startują razem z devcontainerem i są dostępne dla Codexa w jego terminalu. Każdą kolejną usługę dopisujemy do `runServices` w etapie jej wdrożenia. Wyniki trafiają do katalogu roboczego przed importem do gry. Workflow 2D dobierzemy po próbie w docelowej rozdzielczości na RTX 4070 Laptop z 8 GB VRAM.

## Lokalny OCR

Usługa `ocr` działa na CPU, bez sieci w czasie odczytu. Obraz zawiera Tesseract 5 i polski model LSTM `tessdata_best` przypięty do rewizji i sprawdzany przez SHA-256. Polecenie `python3 -m tools ocr` z `dev` przekazuje zlecenie przez lokalne gniazdo Unix. Usługa czyta skany i pliki robocze, a zapisuje w `asset_sources/pliki_robocze/` z UID i GID użytkownika hosta. Poppler i Pillow są dostępne w `dev` do przygotowania obrazów. [Dockerfile](../containers/ocr/Dockerfile) · [Wersja polskiego modelu](https://github.com/tesseract-ocr/tessdata_best/blob/9ddc24e750eec0994223a9edc3fcb434a2244f3b/pol.traineddata)

Sprawdzona próba na drugiej stronie instrukcji Jaskini, uruchamiana z `/workspace` w terminalu devcontainera.

```bash
source_pdf=asset_sources/skany/jaskinia/instrukcja.pdf
work_dir=asset_sources/pliki_robocze/ocr_autostart_check
mkdir -p "$work_dir"
pdftoppm -f 2 -l 2 -r 300 -png -singlefile "$source_pdf" "$work_dir/page_002"
python3 -m tools ocr "$work_dir/page_002.png" \
  --source "$source_pdf" --page 2 --output "$work_dir/page_002.json"
```

Dla gotowego kadru `--box X Y WIDTH HEIGHT` zapisuje jego położenie na obrazie strony. Współrzędne liczymy od lewego górnego rogu. Dla skanów JPG wskazujemy oryginał przez `--source`. Pole `--page` jest wymagane dla PDF-ów. Wynik JSON zawiera surową treść, ścieżki i sumy SHA-256 źródła oraz wejścia, numer strony lub pozycję kadru, jeśli zostały podane, a także wersję Tesseracta, język, sumę modelu, tryb silnika i tryb segmentacji. [Skill OCR](../.agents/skills/magiczny-miecz-ocr/SKILL.md)

## Zasady pracy i skille

Skille [środowiska](../.agents/skills/magiczny-miecz-environment/SKILL.md) i [Godota z C#](../.agents/skills/magiczny-miecz-godot/SKILL.md) są wersjonowane z projektem. Przenoszą procedury z lokalnych skilli `vorn-environment` i `vorn-godot` oraz wykorzystują wzorce C# ze skilla `godot-csharp`. Katalog curated OpenAI nie zawierał skilla do Godota ani C#. [Repozytorium Vorn](https://github.com/lprzybylskidev-prog/vorn) · [Skill Godot C#](https://github.com/gamedev-skills/awesome-gamedev-agent-skills/blob/c6ca6c41c839b68319ffc08430b99ab768debc32/skills/godot/godot-csharp/SKILL.md)

Wprowadzenie narzędzia, modelu lub workflow obejmuje dodanie albo aktualizację właściwego skilla w tej samej zmianie. Pierwszy model obsługuje [skill OCR](../.agents/skills/magiczny-miecz-ocr/SKILL.md). Ta sama zasada dotyczy ComfyUI w etapie 10. [Instrukcje projektu](../AGENTS.md)
