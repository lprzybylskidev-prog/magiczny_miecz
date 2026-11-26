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

## 26 listopada 2026 — uruchomienie lokalnego OCR

- Zbudowano usługę Compose `ocr` z Tesseractem 5.3.4, polskim modelem `tessdata_best`, Popplerem 24.02.0, Pythonem 3.12.3 i Pillow 10.2.0. Walidator potwierdził poprawność struktury nowego skilla. [Uruchamianie i wersja modelu](SRODOWISKO.md#lokalny-ocr)
- Pierwsza strona instrukcji Jaskini dała 24 znaki i nie spełniła progu testu dla dłuższego tekstu. Na drugiej stronie uzyskano 5884 znaki, a na wycinku 121. W obu wynikach potwierdzono obecność polskich znaków oraz zgodność numeru strony, sum plików, modelu i ustawień. Dla wycinka zweryfikowano współrzędne. Próba bez numeru strony PDF zwróciła błąd bez zapisu pliku. Wyniki są w `asset_sources/pliki_robocze/ocr_check/`.
- Pillow odczytało PNG z Popplera i zwróciło wycinek o zadanym rozmiarze. W `dev` nadal przechodzi kompilacja, import i start gry z `BOOTSTRAP_READY`. Kolejny krok to reguły cięcia i próba od arkusza kart do wpisu katalogu, wraz z oceną jakości OCR-u. [Plan](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — wspólny start devcontainera i OCR

- Dev Containers CLI w osobnym projekcie testowym uruchomił `ocr` i rozpoczął `dev` po pomyślnym sprawdzeniu gotowości usługi. W terminalu `dev` wykonano render PDF-u, sprawdzono kadrowanie w Pillow i zlecono `python3 -m tools ocr`. Zweryfikowano treść, metadane i właściciela JSON-u oraz odrzucenie ścieżki wyjściowej poza katalogiem roboczym.
- Po restarcie `ocr` ponowne wywołanie z `dev` zwróciło identyczny JSON. Test startu gry zwrócił `BOOTSTRAP_READY`. Istniejąca sesja VS Code zastosuje konfigurację przy przebudowie. [Uruchamianie środowiska](SRODOWISKO.md#pierwsze-uruchomienie)

## 26 listopada 2026 — terminal devcontainera

- Ustawiono domyślny profil Zsh z podpowiedziami, kolorowaniem składni, gałęzią Gita w znaku zachęty i trwałą historią. Dev Containers CLI odczytało profil i zbudowało obraz. W interaktywnym terminalu sprawdzono `Tab`, przyjęcie podpowiedzi strzałką w prawo i odtworzenie polecenia przez `Ctrl+R` po wymianie kontenera.
- `bash scripts/check-game.sh` potwierdził kompilację bez ostrzeżeń i błędów oraz `BOOTSTRAP_READY`. Zmiana pojawi się w oknie VS Code po przebudowie devcontainera. [Terminal devcontainera](SRODOWISKO.md#terminal-devcontainera)

## 26 listopada 2026 — trwałe dane Codexa w devcontainerze

- Potwierdzono w logu, że rozszerzenie przekazywało do `app-servera` ścieżkę `/home/app/.codex`. Dotychczasowy kontener nie miał tego katalogu ani montowania pod tą ścieżką. Dodano CLI i wolumen obejmujący całe `CODEX_HOME`. [Dane Codexa](SRODOWISKO.md#dane-codexa-w-devcontainerze)
- Dev Containers CLI odczytało konfigurację, a Compose zbudował i uruchomił osobny projekt testowy. Zweryfikowano właściciela i tryb `0700`, odczyt i zapis, uruchomienie CLI i `app-servera` z binarki rozszerzenia oraz wspólny odczyt testowego logowania. Po odtworzeniu `dev` sprawdzono trwałość testowej rozmowy, konfiguracji, zapisu logowania i bazy SQLite. Sprawdzenie prawdziwego logowania w panelu pozostaje do wykonania po przebudowie roboczego devcontainera.
- `bash scripts/check-game.sh` w kontenerze testowym potwierdził kompilację bez ostrzeżeń i błędów, import i `BOOTSTRAP_READY`.

## 26 listopada 2026 — próba OCR w roboczym devcontainerze

- Usługa `ocr` odpowiedziała przez gniazdo Unix. Tesseract z kontenera OCR i przypięty polski model `tessdata_best` odczytały przygotowany wcześniej obraz drugiej strony instrukcji Jaskini. Tekst sprawdzono na standardowym wyjściu, bez tworzenia pliku. [Lokalny OCR](SRODOWISKO.md#lokalny-ocr)
- `bash scripts/check-game.sh` potwierdził kompilację, import i `BOOTSTRAP_READY`. Następny krok obejmuje reguły cięcia i próbę od arkusza kart do wpisu katalogu. [Plan](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)
