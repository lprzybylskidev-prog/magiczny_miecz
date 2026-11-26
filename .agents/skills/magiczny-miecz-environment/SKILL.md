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
