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
