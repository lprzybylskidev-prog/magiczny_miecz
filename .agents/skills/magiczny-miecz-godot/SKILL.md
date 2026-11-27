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


## Sprawdzenie ustawień wyświetlania

Po kompilacji i imporcie w osobnej kopii projektu uruchom `godot --path ŚCIEŻKA_PROJEKTU --script ŚCIEŻKA_TESTU` z [testem ustawień](../../../tests/DisplayChecks/display.gd). Użyj samodzielnego okna i odrębnego profilu danych użytkownika. Na Linuksie można wskazać pusty katalog przez `XDG_DATA_HOME`. Czysta konfiguracja, komunikat `DISPLAY_CHECKS_OK` i kod zakończenia 0 potwierdzają przebieg testu. Przełącznik `-- --check-sizes` wymaga pulpitu mieszczącego okno 5120 × 1440. Ustaw `MM_DISPLAY_CAPTURE_DIR` na istniejący katalog, aby zapisać zrzuty. Po tej próbie uruchom ponownie z tym samym profilem i `-- --check-reload`. Natywny Wayland ma osobną próbę `-- --check-wayland`, a układ dwóch monitorów o różnych rozdzielczościach `-- --check-monitors`. [Tryby i wyniki](../../../docs/OPRAWA.md#ustawienia-wyświetlania)

Aby sprawdzić „Wyjdź z gry”, przygotuj w odrębnym profilu plik `user://settings.cfg` z sekcją `[display]` i wpisami `mode=0` oraz `window_size=Vector2i(960, 540)`. W samodzielnym oknie na pulpicie mieszczącym 1160 × 700 uruchom ten sam test z `-- --check-exit`. Oczekuj `MENU_EXIT_CHECK_OK`, kodu 0 i zapisu nowego rozmiaru.
