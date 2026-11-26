# Środowisko pracy i lokalne AI

## Pierwsze uruchomienie

Projekt znajduje się w `game/`. Na hoście i w kontenerze używamy Godota **4.7.2 .NET**. Projekt jest kompilowany na **.NET 10** i korzysta z renderera Compatibility. Obraz Linux x86-64 zawiera .NET SDK 10.0.404, Node.js 24.15.0 i most Godot MCP 0.1.2. Na hoście sprawdzono SDK 10.0.115. [Godot i C#](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/index.html)

1. Otwórz katalog główny projektu w VS Code i użyj **Dev Containers: Reopen in Container**. Uruchomi to usługę `dev` z projektem w `/workspace`.
2. VS Code instaluje w kontenerze C#, C# Dev Kit, Godot Tools, Python, Pylance i Python Debugger zgodnie z [konfiguracją devcontainera](../.devcontainer/devcontainer.json). Aby zastosować zmianę listy rozszerzeń w istniejącym środowisku, użyj **Dev Containers: Rebuild Container**. Rozszerzenie Codexa właściciel instaluje ręcznie w oknie kontenera.
3. W terminalu kontenera wykonaj `bash scripts/check-game.sh`. Oczekiwany wynik to poprawna kompilacja, import bez błędów i `BOOTSTRAP_READY`.

Ścieżka terminalowa z hosta działa przez `docker compose up -d --build dev`, a następnie `docker compose exec -T dev bash scripts/check-game.sh`. Domyślne UID i GID to 1000. Jeśli konto hosta ma inne wartości, ustaw `LOCAL_UID` i `LOCAL_GID` w lokalnym pliku `.env` przed budową.

## Godot na hoście i most MCP

Na hoście uruchom:

```bash
dotnet restore game/MagicznyMiecz.sln --locked-mode
dotnet build game/MagicznyMiecz.sln --no-restore
godot --editor --path game --scene res://scenes/bootstrap.tscn
```

Naciśnij F5 w edytorze. W oknie gry pojawi się tytuł „Magiczny Miecz”, a w logu `BOOTSTRAP_READY`. Przy otwartym edytorze wykonaj `python3 scripts/check-mcp.py` z katalogu głównego na hoście lub w kontenerze. Test sprawdza nazwę projektu i odczyt rzeczywistej sceny w edytorze.

[Konfiguracja MCP dla Codexa](../.codex/config.toml) korzysta ze standardowego wejścia i wyjścia. Otwórz w Codexie katalog główny projektu jako zaufany, aby wczytać konfigurację repozytorium. Dodatek Godota komunikuje się po `127.0.0.1` i używa tokenu zapisanego w `game/.godot/`. Na Linuksie kontener korzysta z sieci i przestrzeni PID hosta, ponieważ serwer MCP sprawdza proces edytora. UID użytkownika kontenera musi odpowiadać UID właściciela pliku sesji. [Źródło dodatku i serwera MCP](https://github.com/shin2344234/godot-mcp/tree/7116e47e084b4c1cf83e6d85e999f7f1ca657888)

## Repozytorium

[Repozytorium Magicznego Miecza na GitHubie](https://github.com/lprzybylskidev-prog/magiczny_miecz) służy jako `origin`. Lokalna konfiguracja Gita dla projektu używa autora Łukasz Przybylski i adresu `lprzybylskidev@gmail.com`. Dokumentację i opisy commitów piszemy po polsku, a kod, identyfikatory i komentarze w kodzie po angielsku.

Skany źródłowe i pliki robocze pozostają w lokalnych katalogach wymienionych w [podziale zasobów](ZASOBY.md#katalogi-i-nazwy). Git pomija je przez [reguły projektu](../.gitignore).

## Usługi lokalne

| Usługa | Rola i moment uruchomienia |
| --- | --- |
| `dev` | Etap 1. Edycja kodu, praca Codexa, import i sprawdzanie projektu w trybie headless. |
| `ocr` | Etap 2. Lokalny odczyt kart, a następnie plansz i instrukcji. Wynik zawiera pochodzenie tekstu. |
| `comfyui` | Etap 10. Lokalna generacja grafik 2D z dostępem do GPU i osobnym wolumenem modeli. |

Usługi AI uruchamiamy na żądanie. Wyniki trafiają do katalogu roboczego przed importem do gry. Workflow 2D dobierzemy po próbie w docelowej rozdzielczości na RTX 4070 Laptop z 8 GB VRAM.

## Zasady pracy i skille

Skille [środowiska](../.agents/skills/magiczny-miecz-environment/SKILL.md) i [Godota z C#](../.agents/skills/magiczny-miecz-godot/SKILL.md) są wersjonowane z projektem. Przenoszą procedury z lokalnych skilli `vorn-environment` i `vorn-godot` oraz wykorzystują wzorce C# ze skilla `godot-csharp`. Katalog curated OpenAI nie zawierał skilla do Godota ani C#. [Repozytorium Vorn](https://github.com/lprzybylskidev-prog/vorn) · [Skill Godot C#](https://github.com/gamedev-skills/awesome-gamedev-agent-skills/blob/c6ca6c41c839b68319ffc08430b99ab768debc32/skills/godot/godot-csharp/SKILL.md)

Wprowadzenie narzędzia, modelu lub workflow obejmuje dodanie albo aktualizację właściwego skilla w tej samej zmianie. Pierwszy model OCR dostanie skill przy wdrożeniu w etapie 2. Ta sama zasada dotyczy ComfyUI w etapie 10. [Instrukcje projektu](../AGENTS.md)
