# Dziennik prac

Dopisujemy wpis po istotnej zmianie lub zakończeniu części etapu. Wpis obejmuje datę, etap, wykonane zadania i wynik sprawdzenia. Jeśli praca pozostaje otwarta, zapisujemy następny krok lub konkretną blokadę.

## 26 listopada 2026 — planowanie i audyt zasobów

- Audyt objął 75 PDF-ów i 108 stron. Wyniki i wyjątki zapisano w [zasobach i danych gry](ZASOBY.md#materiały-wejściowe-i-wynik-audytu).
- Uporządkowano ustalenia w dokumentach tematycznych, rozpisano 13 etapów w [planie](PLAN.md) i dodano zasady ich utrzymania w [AGENTS.md](../AGENTS.md).
- Następny etap to przygotowanie devcontainera i sprawdzenie współpracy z edytorem Godota na hoście.

## 26 listopada 2026 — uporządkowanie materiałów źródłowych

- Przeniesiono 75 PDF-ów i 2 JPG do `asset_sources/skany/`, ujednolicono nazwy plików i katalogów oraz zaktualizowano przykład odwołania w katalogu JSON.
- Sumy SHA-256 wszystkich 77 plików są zgodne przed i po przeniesieniu. Utworzono katalog gotowych zasobów `game/assets/` oraz katalogi koncepcji i plików roboczych.
- Cięcie i OCR pozostają zadaniami etapu 2. [Plan prac](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — ustalenia przed budową środowiska

- Zapisano adres GitHuba, autora commitów, polski język dokumentacji i opisów commitów oraz angielski język kodu.
- W punktach dotyczących środowiska, OCR i ComfyUI zapisano obowiązek dostarczenia skilla razem z narzędziem. Następny krok obejmuje sprawdzenie GitHuba, Godota na hoście i istniejących skilli. [Instrukcje projektu](../AGENTS.md) · [Plan prac](PLAN.md)

## 26 listopada 2026 — uruchomienie środowiska pracy

- Skonfigurowano lokalny Git. Zdalne repozytorium `origin` jest publiczne i jeszcze puste. Poleceniem `git check-ignore` potwierdzono pomijanie skanów, plików roboczych i sesji Godota. Na dysku pozostało 77 plików skanów. [Repozytorium](SRODOWISKO.md#repozytorium)
- Dev Containers CLI uruchomiło kontener z Godotem 4.7.2 .NET, zgodnym z wersją na hoście. Kompilacja C# zakończyła się bez ostrzeżeń i błędów. Scena startowa wykonała kod C# w trybie headless i po uruchomieniu z edytora na hoście. [Pierwsze uruchomienie](SRODOWISKO.md#pierwsze-uruchomienie)
- Zrównano UID i GID użytkownika kontenera z kontem hosta po błędzie odczytu prywatnego pliku sesji MCP. Test odczytał scenę z `backend=editor`, a Codex wykrył 17 narzędzi MCP i oba skille projektu. Skille przeszły walidację. Diagnostyka jest w lokalnym `.cache/checks/`. Rozszerzenie Codexa w VS Code właściciel instaluje ręcznie. [Most MCP](SRODOWISKO.md#godot-na-hoście-i-most-mcp) · [Skille](SRODOWISKO.md#zasady-pracy-i-skille)
- Kolejny etap zaczyna się od wdrożenia pierwszego lokalnego modelu OCR razem z jego skillem. [Plan prac](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — rozszerzenia VS Code do Pythona

- Dodano Python, Pylance i Python Debugger do listy automatycznie instalowanych rozszerzeń. Dev Containers CLI odczytało wszystkie wpisy, a `bash scripts/check-game.sh` w kontenerze `dev` potwierdził kompilację, import i `BOOTSTRAP_READY`. Instalacja rozszerzeń w sesji VS Code nastąpi przy przebudowie kontenera. [Pierwsze uruchomienie](SRODOWISKO.md#pierwsze-uruchomienie)

## 26 listopada 2026 — plan narzędzi do obróbki i korekty zasobów

- Zapisano uzgodnienia o pakiecie Pythona, przeglądarce kart i pól oraz zapisie poprawek OCR do katalogu gry. Sprawdzono przypisanie prac i kryteriów weryfikacji do etapów 2–4. Pierwszy krok wdrożenia to kontener OCR. [Narzędzia](NARZEDZIA.md) · [Plan](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)
