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
