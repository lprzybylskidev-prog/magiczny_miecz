# Etap 5B. Ekran rozgrywki lokalnej

Odbiór przygotowań zamknięto w commicie `4c2cf12`. Punktem odniesienia są zatwierdzony katalog, wyniki prób edytora oraz granice wykonania opisane w audycie. Reguły tury, walki, reakcji, jawności i końca partii wynikają z opracowania instrukcji. [Odbiór przygotowań](AUDYT_EDYTORA_PRZED_5B.md#odbiór-końcowy-przed-5b) · [Zasady źródłowe](ZASADY_ZRODLOWE.md)

## Kolejność implementacji i sprawdzeń

| Zakres specyfikacji | Implementacja | Sprawdzenie |
| --- | --- | --- |
| 1–2, 4.2, 6, 18 | Rozszerzyć kompilatory plansz i kart oraz odczyt tej samej paczki o obrysy, metadane plansz, kręgi, kategorie i talie. Nazwy i grafiki pobierać z publikacji. Utrzymać zgodność starszych migawek silnika. | Zmiana na kopii w edytorze, zapis i odczyt, zwykła publikacja, próba błędnego obrysu i odczyt w Godocie. Druga paczka z co najmniej dwiema planszami. |
| 2, 11–14, 19, 27 | Udostępnić migawkę według perspektywy, legalne intencje z kontekstem i identyfikatorami bieżącej decyzji. Kontrolę przekazywać po zmianie adresata decyzji. Przekazywać rundę i etap z silnika. | Wymagane i opcjonalne decyzje, reakcja, próba nieaktualnego polecenia i ukrycia danych po przekazaniu. |
| 3–7, 9–11, 23 | Zbudować scenę kontenerową ze wspólnym Theme. Plansza, hit test i nakładki używają tego samego przekształcenia. Kamera posiada osobny stan każdej planszy. Kolory wybierane przy ustalaniu składu. Szczegóły i podgląd używają CardPreview. | Odczyt obrysów, kliknięcia i dwukliki w różnych powiększeniach, wspólne pole kilku postaci, ręczna i automatyczna kamera, przełączanie plansz, małe okno i długie nazwy. |
| 8–12, 18–21 | Przeglądanie publicznych i własnych kart, talii i stosów. Wspólne zaznaczenie, kontekst ekwipunku, cele oraz potwierdzenie według opcji silnika. Historia i powiadomienia korzystają z typowanych zdarzeń domenowych. | Interakcja z każdym panelem, test pustych sekcji i znikających elementów, próby prywatności podglądu i historii. |
| 13–14 | Planowanie należy do silnika. Zidentyfikować legalne momenty i cele istniejących akcji, wstawić ponowną walidację przed wykonaniem i udostępnić właścicielowi anulowanie oraz uzasadnienie odrzucenia. | Co najmniej dwie kategorie źródeł, zmiana legalności celu, kolejność reakcji, anulowanie przed pobraniem kosztu i izolacja kolejki. |
| 15–17, 20–22 | Prezentować walkę, dobór, ruch, kości i zmiany statystyk na podstawie zdarzeń ich właścicieli. Modal decyzji przywraca wyłącznie aktualnie dostępny kontekst. Przełącznik prędkości steruje warstwą prezentacji. | Porównać tę samą próbę przy wszystkich prędkościach, w tym natychmiastowej, sprawdzić obowiązkowe decyzje, dostęp do przeglądania i przywrócenie kontekstu. |
| 23–26, 28 | Wspólne ustawienia i skalowanie, zapis preferencji, zakładka Sterowanie oparta na InputMap. Menu partii z istniejącym potwierdzeniem i ekran wyniku z silnika. | Ponowny start z zapisanymi ustawieniami, konflikt i reset przypisania, zmiana rozmiaru i trybu, klawiatura, fokus pod zasłoną, powrót do menu i ekran wyniku w scenariuszu syntetycznym. |
| 29–32 | Regresje edytora i silnika, sceny otwarte w Godocie, próby funkcjonalne i zrzuty. Zapisać status każdego wymagania i uzasadnić każdą zmianę kontraktu. | Próby automatyczne, zwykły start, odczyt MCP i rzeczywiste okno w kilku konfiguracjach. Wymaganie pozostaje otwarte do sprawdzenia wszystkich jego kryteriów. |

Paczka produkcyjna obejmuje Dolny Krąg. Próby wielu plansz, zmian w edytorze i pełnego składu prowadzi się również na odrębnych danych próbnych. [Katalog po publikacji](NARZEDZIA.md#publikacja-danych-partii-5a3)

## Wynik odbioru

Stan etapu i pozycję dokumentacji właściciela określa [plan](PLAN.md#5b-docelowy-ekran-rozgrywki-lokalnej). Ekran uruchamia standardową lokalną partię z aktualnej publikacji. Poniższy zapis opisuje dotychczasowe próby robocze uruchomienia, wyboru pola z geometrii, ruchu, obsługi decyzji, przejmowania kontroli, prywatności i opuszczenia partii.

| Wymagania | Status i dowód |
| --- | --- |
| 1–2. Punkt startowy, architektura i obieg danych | Odbiór przygotowań potwierdzony. Skład i partia korzystają z tej samej publikacji. Ekran używa semantycznych intencji, zdarzeń i widoku perspektywy. Wyłączność tego obiegu sprawdzono na standardowym eksporcie i na kopii dwóch plansz. Pełna zgodność wszystkich używanych mechanik z instrukcjami dodatków pozostaje otwarta. |
| 3–4. Układ, plansza i pionki | Widok z trzema kolumnami działa w oknie. Próba kliknięcia obrysu przyjmuje punkt po transformacji planszy, pokazuje opis z publikacji i odrzuca niedozwolony ruch. Dwuklik legalnego pola wykonał ruch w paczce próbnej. W oknie 640 × 480 można niezależnie wybrać każdy z sześciu pionków na wspólnym polu oraz znacznik stosu. |
| 5–6. Kamera, wiele plansz i kręgi | Opublikowana kopia z drugą planszą sprawdziła liczniki osób, podążanie przy uruchomieniu i dostęp do kręgów na podstawie danych. Przeniesienie przełączyło planszę i zaktualizowało liczniki. Porównanie renderowanego obszaru potwierdziło powrót do dokładnego ręcznego kadru na obydwu planszach. |
| 7–11. Gracze, ekwipunek, szczegóły, podgląd i zaznaczenie | Godot potwierdził unikatowe kolory, opis pola, przewijanie jawnego stosu i ekwipunek z dwunastoma przedmiotami. Próba objęła zmianę rozmiaru w trakcie partii, zachowanie zaznaczenia przy przesunięciu karty w liście oraz powrót do zakładek po utracie zaznaczonej karty. W HUD działają symbole tekstowe z podpowiedziami. W katalogu zasobów gry nie znaleziono osobnych ikon czterech statystyk wskazanych w specyfikacji. |
| 12–14. Akcje, cele, reakcje i kolejka | Godot potwierdził wybór celu, przejście fokusu do potwierdzenia, dwie kolejne decyzje, przekazanie reakcji poza turą i powrót do aktywnego gracza. W oknie sprawdzono planowanie zaklęcia i zdolności postaci, anulowanie na żądanie i prywatność. Próby silnika objęły wykonanie zaklęcia na otwarciu tury, wymianę, automatyczną kontrę, utratę źródła, zmianę dostępności konkretnego celu oraz kolejność decyzji spotkania i powrót do grupy działań po próbie zwycięstwa. |
| 15–17. Okna, walka i dobieranie | Prezentacja korzysta ze zdarzeń domenowych i pozostawia decyzje silnika dostępne. Grupowy podgląd dobranych kart animuje przejście do pola albo postaci. Próby walki Mieczem i Magią sprawdziły oczekiwanie na decyzję, wynik i kości. Próba dwóch przeciwników potwierdziła jeden wynik dla grupy, trzy wizerunki, wspólną siłę wroga oraz zachowanie zaznaczonego pola po animacji. |
| 18–22. Talie, stan, historia, powiadomienia i animacje | Talia i rewers pochodzą z publikacji, a runda i faza z silnika. W oknie Godota sprawdzono dziennik powyżej stu zdarzeń, przejście z wpisu do pola, stos odrzucony, kolejkę komunikatów z pojedynczej akcji i komunikat oczekującej decyzji. Potwierdzono poprawnych adresatów w zagnieżdżonej grupie oraz prywatne powiadomienia obu uczestników po przekazaniu. Widok przełącza cztery prędkości i zachowuje historię po pominięciu animacji. |
| 23–26. Skalowanie, preferencje, sterowanie i menu | `settings.cfg` przechowuje preferencje. Próby potwierdziły odmowę konfliktu, nowy klawisz i przycisk myszy, reset, modal opuszczenia i przywrócenie fokusu menu. Dwa osobne uruchomienia GUI potwierdziły odczyt sześciu preferencji paneli, prędkości i wpisu InputMap. |
| 27–28. Przekazanie kontroli i wynik | Zasłona początku tury i reakcji blokuje widok i kieruje fokus na **Gotowy**. Prywatna ręka, zdarzenia i kolejka przeszły próbę dwóch perspektyw. Okno wyniku sprawdzono na scenariuszu syntetycznym. Próbę zwykłej partii do wyniku wpisano na koniec [etapu 8](PLAN.md#8-rozbudowa-zawartości-i-mechanik). |
| 29–32. Jakość, testy, dokumentacja i granice | Automatyczne próby i zrzuty obejmują działający ekran. Raport końcowy wymaga uzupełnienia po sprawdzeniu otwartych pozycji. |

### Odtworzenie prób

- `bash scripts/check-game.sh` sprawdza architekturę, kompilację, import i start. `python3 scripts/check-mcp.py` sprawdza scenę otwartą w edytorze. Osobno przez MCP otwarto i odczytano `scenes/local_match.tscn` z `backend=editor`.
- `dotnet run --project tests/LocalMatchChecks` zawiera `MATCH_PERSPECTIVE_CHECKS_OK`. Test eksportu i argumenty `--catalog`, `--lower-ring` oraz historyczna migawka etapu 5 pozostają częścią regresji.
- W edytorze na osobnej kopii uruchom `tests/check_match_board_publication.cjs` z URL i ścieżką publikowanego pliku. Próba Chromium sprawdza niedozwolony obszar, zapis przez formularz, powrót fokusu i zgodność obrysu, punktu pionka i opisu. Oczekuj `MATCH_BOARD_PUBLICATION_OK`.
- `PYTHONPATH=. python3 tests/prepare_match_boards.py NOWY_KATALOG` publikuje przez usługi edytora odrębną kopię. W drugiej kopii gry użyj jej zasobów i skryptu `tests/MenuChecks/match_boards.gd`. Oczekuj `MATCH_MULTIPLE_BOARDS_OK`.
- `tests/MenuChecks/local_match.gd` działa na zwykłej paczce. Do wyniku przygotuj osobną paczkę przez `tests/prepare_match_result.py` i uruchom próbę z `-- --finish`. Argument `--speed=N` wybiera indeks spośród czterech szybkości. `tests/MenuChecks/match_controls.gd` uruchom z odrębnym profilem.
- Zrzuty i logi znajdują się w `.cache/checks/stage5b/`. Zrzuty Godota w podkatalogu `screens/` obejmują planszę, sprawdzone tryby okna, walkę, zasłonę reakcji i wynik. [Testy Godota](../tests/MenuChecks/)

Próby X11 przeszły w 640×480 i 1200×760, przy 1500×880 ze skalą UI 200%, w trybie bez ramek i w pełnym ekranie. Osobny przebieg w 640×480 użył sześciu graczy. Scenariusz wyniku przeszedł przy czterech szybkościach. W środowisku X11 sterownik llvmpipe zgłasza ograniczenie zmiany VSync. Kompilacja zarządzana dla Windowsa przeszła. Uruchomienie wydania na Windowsie pozostaje niesprawdzone.

### Kontynuacja odbioru

| Próba | Wynik |
| --- | --- |
| Dwie plansze i dziennik | `MATCH_MULTIPLE_BOARDS_OK` i `MATCH_LONG_HISTORY_OK` w 1200 × 760. Sprawdzono przybliżenie, przeciąganie, przywrócenie obu kadrów po podążaniu i przejście klawiszem Enter. Po 38 kolejnych turach przejście do starszych wpisów zachowało istniejące wiersze i przesunęło fokus. |
| Pionki i stos | `MATCH_SHARED_FIELD_STACK_OK` w 640 × 480. Każdy z sześciu pionków przyjął osobne kliknięcie. Przewinięcie do dwunastej karty, potwierdzenie klawiszem Enter i zamknięcie stosu zachowały właściwy kontekst oraz fokus. Trzynasta karta trafiła na stos odrzucony i była widoczna w szczegółach talii. |
| Sekwencja decyzji, walka i reakcja | `MATCH_NESTED_TARGETS_OK`, `MATCH_COMBAT_UI_OK` i `MATCH_REACTION_UI_OK` w oknie. Kolejne wybory przyznały różne statystyki dwóm adresatom. Walka z dwiema kartami zachowała kontekst pola. |
| Odczyt preferencji | `MATCH_PREFERENCES_WRITTEN` i `MATCH_PREFERENCES_RELOADED` w odrębnych procesach ze wspólnym profilem, w headless i X11. Sprawdzono Graczy, Dziennik, Akcje, Zaplanowane, Talie i Szczegóły, a także prędkość i skrót kamery. |
| Regresje | `BOOTSTRAP_READY`, `MCP_OK` z odczytem obu scen w edytorze, `CATALOG_EXPORT_CHECKS_OK`, `MATCH_CATALOG_CHECKS_OK`, `LOWER_RING_CHECKS_OK`, `STAGE5_CATALOG_CHECKS_OK`, `LOCAL_MATCH_UI_OK` i kompilacja `win-x64`. |

Do powtórzenia prób w oknie ustaw w odrębnym profilu `display.mode=0` i odpowiedni `window_size`. Dla dwóch plansz użyj świeżej paczki opublikowanej przez `prepare_match_boards.py` i uruchom `match_boards.gd -- --long-history`. Dla stosu, reakcji, walki grupowej i decyzji użyj osobnych kopii gry przygotowanych przez `prepare_match_result.py` z argumentami odpowiednio `stack`, `reaction`, `group-battle` i `nested-targets`.

- `match_stack.gd` wymaga okna 640 × 480 ze skalą interfejsu 100%.
- Na kopii reakcji uruchom `match_controls.gd -- --write-prefs`, a następnie `match_controls.gd -- --read-prefs` z tym samym profilem.
- Na kopii walki grupowej uruchom `local_match.gd -- --battle --group-battle --speed=3`. Próba włącza prezentację przed potwierdzeniem walki.
- Na kopii kolejnych decyzji uruchom `local_match.gd -- --nested-targets --speed=3`.

Logi i zrzuty zapisano w `.cache/checks/stage5b-continuation/`. Główna wersja SQLite w rewizji 47 publikowała 14 pól, bez pola finałowego i efektu `winMatch`. Zamek Bestii był szkicem, `force_route` miał status „Błędna”, a wpis `win_game` w banku nie miał ścieżki kompilacji. Próbę zwykłej partii do wyniku właściciel przeniósł na koniec etapu 8. [Decyzja o przeniesieniu próby](DECYZJE.md#28-listopada-2026--przeniesienie-próby-zwykłej-partii-do-etapu-8) · [Macierz banku](MACIERZ_BANKU_PRZED_5B.md)

### Ekwipunek i powiadomienia

| Próba | Wynik |
| --- | --- |
| Ekwipunek, fokus i responsywność | `MATCH_INVENTORY_AND_NOTICES_OK` w X11 przy 640 × 480 i 1200 × 760. Strzałka wybrała kategorię, a Tab doprowadził do dwunastej karty. Sprawdzono przeniesienie otwartego ekwipunku przy zmianie rozmiaru w trakcie gry, zachowanie fokusu i szczegółów po utracie wcześniejszej karty oraz powrót do zakładek po utracie zaznaczonej karty. |
| Powiadomienia i prywatność | Okno pokazało dwie zmiany statystyk z jednego rozstrzygnięcia, zachowało komunikat decyzji po wygaśnięciu bieżących zdarzeń i ogłosiło utratę karty. Każdy gracz otrzymał komunikat o własnym początkowym doborze, a ręka przeciwnika pokazała rewers. `MATCH_NESTED_TARGETS_OK` potwierdził powiadomienia dla dwóch różnych adresatów i `MATCH_REACTION_UI_OK` potwierdził czyszczenie przed przekazaniem reakcji. |
| Planowanie | Właściciel zobaczył prywatne potwierdzenie anulowania zaklęcia na żądanie. Ponownie dodana akcja pozostała ukryta w turze drugiego gracza i wykonała się na początku następnej tury właściciela. |
| Regresje | `LOCAL_MATCH_UI_OK` na paczce produkcyjnej z sześcioma graczami i klawiaturowym potwierdzeniem ruchu. Przeszły też `MATCH_SHARED_FIELD_STACK_OK`, `CATALOG_EXPORT_CHECKS_OK`, `MATCH_CATALOG_CHECKS_OK`, `LOWER_RING_CHECKS_OK`, `MECHANIC_ARCHITECTURE_OK`, `BOOTSTRAP_READY` i kompilacja `win-x64`. MCP odczytał scenę startową i węzeł powiadomień z `backend=editor`. |

Do odtworzenia przygotuj osobną kopię gry za pomocą `tests/prepare_match_result.py` z argumentem `inventory`. Uruchom `tests/MenuChecks/match_inventory.gd` w profilu 640 × 480. Dla profilu 1200 × 760 dodaj `-- --wide`. Logi i zrzuty są w `.cache/checks/stage5b-inventory/`.

### Planowanie zdolności postaci

| Próba | Wynik |
| --- | --- |
| Zdolność spotkania | `MATCH_CHARACTER_PLAN_UI_OK` w headless oraz w X11 w 640 × 480 i 1200 × 760. Enter dodaje plan z własnej karty postaci, przewija do przycisku anulowania i ustawia na nim fokus. Ponowny Enter anuluje plan i zwraca fokus do akcji. Po ponownym dodaniu zdolność zapobiega stracie złota. Drugi gracz dostaje zwykłą decyzję i może odmówić. |
| Zwykła paczka | `MATCH_PUBLISHED_ABILITY_UI_OK`. Skład i partia odczytały zwykłą publikację, a wybór aktywnej postaci udostępnił jej zdolność wynikającą z opublikowanego przypisania. |
| Walidacja wykonania | `MATCH_PERSPECTIVE_CHECKS_OK`. Spotkanie spoza filtra pozostawia plan w kolejce. Odmowa wcześniejszej zdolności otwiera drogę do zaplanowanej próby zwycięstwa. Próba wygenerowanej walki wraca do dalszej akcji grupy. Cel zaklęcia chroniony nowym statusem powoduje prywatne anulowanie bez zużycia karty. |
| Wynik i regresje | `MATCH_RESULT_UI_OK` w X11 dla ×1, ×2, ×4 i trybu natychmiastowego. Przeszły `BOOTSTRAP_READY`, `MCP_OK` z `backend=editor`, `CATALOG_EXPORT_CHECKS_OK`, `MATCH_CATALOG_CHECKS_OK`, `LOWER_RING_CHECKS_OK`, `STAGE5_CATALOG_CHECKS_OK` i kompilacja `win-x64`. |

Przygotuj osobną kopię gry przez `tests/prepare_match_result.py` z argumentem `ability-plan`. Uruchom `tests/MenuChecks/match_ability_plan.gd` przy 640 × 480 i 1200 × 760. Ten sam skrypt z `-- --published` sprawdza dostępność planu w zwykłej paczce. Logi i zrzuty są w `.cache/checks/stage5b-ability/`.

### Przekazanie, sterowanie i prezentacja

| Próba | Wynik |
| --- | --- |
| Start, legalność i przekazanie | `LOCAL_MATCH_UI_OK` na zwykłej paczce z sześcioma graczami, przy skali 200%, w oknie bez ramek i pełnym ekranie. Test dodatkowo wysłał ponownie sygnał poprzedniego potwierdzenia i stwierdził jeden ruch w dzienniku. `MATCH_REACTION_UI_OK` potwierdził zmianę adresata, zasłonę i wznowienie tury. |
| Sterowanie i menu | `MATCH_CONTROLS_OK`, `MATCH_PREFERENCES_WRITTEN` i `MATCH_PREFERENCES_RELOADED` w osobnych procesach X11. Sprawdzono konflikt skrótów, zmianę klawisza i przycisku myszy, reset, zapis sześciu stanów paneli oraz prędkości. Menu partii blokowało planszę, a wyjście przywracało fokus w menu głównym. |
| Prędkości prezentacji | `MATCH_PLAYBACK_ORDER_OK` w X11 dla ×1, ×2, ×4 i trybu natychmiastowego. Każdy przebieg zachował kolejność ruchu, doboru i jednego rozstrzygnięcia starcia. Decyzja była dostępna w każdym trybie. Trzy prędkości animacji pokazały karty i kości. Przy 640 × 480 sprawdzono również, że nagłówek doboru mieści się w jednym wierszu. |

Do odtworzenia porównania przygotuj kopię przez `tests/prepare_match_result.py` z argumentem `group-battle` i uruchom `tests/MenuChecks/local_match.gd` z `-- --compare-playback --speed=N` dla indeksów od 0 do 3. Logi i zrzuty są w `.cache/checks/stage5b-ability/`.
