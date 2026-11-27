# Audyt i odbiór banku mechanik

Przed etapem 5B sprawdzono definicje banku, wszystkie drzewa przypisań kart i pól, opublikowaną wersję SQLite, edytor, kompilatory kart, pól i postaci oraz wykonanie w lokalnej partii. Wersja 1, rewizja 39 publikuje 39 rekordów kart i 14 pól. Bank ma 80 definicji. Liczba obejmuje również mechaniki opisane na potrzeby dalszych etapów gry.

## Historia i przyczyna

| Rewizja Git | Znaczenie dla reguł |
| --- | --- |
| `f567cfc` | Pierwsze 71 definicji, oceny, zagnieżdżenia i wersje SQLite. Już wtedy istniały dwa typy wyboru, osobna utrata złota i pięć kolumn zależnych od symboli konkretnej minigry. |
| `f89c5b9` | Pierwsza grywalna partia i 15 dodatkowych definicji. Powstały m.in. procedury dla urwiska, parowu, pułapki i daniny. Zmienny próg i możliwość podmiany pola pozwalały zaliczyć próbę mimo ustalonej w kodzie konsekwencji. |
| `bf655b7` | Rozszerzenia m.in. rzutu, wyboru, przerzutu i przeniesienia pokonanego. Reguły postaci i Dolnego Kręgu dostały tłumaczenia do osobnych struktur. W kilku miejscach tłumaczenie rozpoznawało cały układ przypisań. |
| `ce2b310` | Standardowa publikacja, diagnostyka i testy na kopii katalogu. Wycofanie generatorów zachowało niektóre ich ograniczenia, m.in. rozpoznawanie tabeli ochrony i składanie karty stanu w jeden efekt. |

Ówczesne instrukcje zabraniały uzależniać regułę od ID, lecz testy pozwalały zmienić ID, zachowując całą procedurę. Brakowało próby zmiany konsekwencji, grupy celów i kolejności z edytora. Próba działania oryginalnej karty sprawdzała wynik, lecz nie rozstrzygała, gdzie zapisano regułę.

## Zmiany operacji

| Dotychczasowy zapis | Obecna reprezentacja i uzasadnienie |
| --- | --- |
| `roll_cliff` | Tabela dla postaci oraz grupa po przyjaciołach z osobną tabelą i utratą bieżącej karty. Każdy przedział ma edytowalną konsekwencję. |
| `roll_ravine` | Zwykłe przedziały kości, w odpowiednich przedziałach zwykłe starcia ze statystyką, przeciwnikiem i siłą z przypisania. |
| `bridge_trap` | Tabela po korekcie parametrem, przeniesienia po przedziałach i grupa po ekwipunku po dotarciu. Warunek zmiany obszaru sprawdza rzeczywiste położenie. Utrata wskazanej karty wywołuje reakcje z zachowaniem pola źródłowego. |
| `SwampEffect` | Stary typ wykonawczy powtarzał operację utraty karty. Aktualne przypisania korzystają ze wspólnej utraty z filtrem i reakcją. |
| `PetrifyEffect` | Osobno czas, znacznik, blokowane czynności, zapobieganie efektom, pominięcie tury, odłożenie kart i rozmienienie złota. Dane wskazują kartę reprezentującą jednostkę złota. Silnik rozlicza czas dla każdego aktywnego znacznika. |
| `collect_tax` | Grupa uczestników filtrowana naturą lub kręgiem. Warunki sprawdzają złoto każdej postaci. Kolejność dwóch strat zachowuje pojedyncze rozliczenie kosztu. |
| `change_alignment_from`, `lose_gold`, `choose_reward` | Warunek natury i ustawienie natury, utrata wskazanego parametru oraz zwykły wybór akcji. |
| Ochrona po walce | Reguła przechowuje czynności, opcjonalność, filtr i rzeczywistą tabelę. Anulowanie dotyczy oczekującej straty. Usunięto odtwarzanie tabeli K6 z listy trafień. |
| Wyposażenie i postacie | Warianty premii do walki zachowują etykiety, statystykę i listę premii zależnych od przeciwnika. Premie posiadania wskazują parametr. Wymiana karty na punkty ma wspólne wykonanie dla pola, postaci i wyposażenia. Wykluczający łup przy ponowieniu ataku pochodzi z danych. |
| Zapas karty | Utworzenie zapasu wskazuje parametr i ilość. Pobranie rozlicza rzeczywisty przyrost, z opcjonalnym ograniczeniem do wartości początkowej. Pozostałe czynności spotkania mogą wystąpić obok pobrania. |
| Minigry i obszary | Przewagi karty zapisuje lista symboli, a stawka wskazuje identyfikator gry. Parametry plansz, obszarów i kręgów pobierają opcje z katalogu. |

Jedyną nową definicją banku jest `run_actions`. Wybór jednej gałęzi ani pojedynczy rzut nie pozwalały wykonać uporządkowanych czynności raz dla każdego egzemplarza ekwipunku lub każdej pasującej postaci. Ten sam element wyraża próbę utraty poszczególnych kart i rozliczenie kosztu u wielu uczestników. Grupa jednorazowa pozwala też raz sprawdzić warunek lub jednokrotnie zapytać o zgodę na całą sekwencję. Cel przechodzi przez zagnieżdżenie i wybór. Rozszerzenie przeniesienia o grupy po dotarciu wiąże warunek zmiany obszaru z konkretnym wykonanym ruchem.

## Migracja i publikacja

Migrator rozpoznaje historyczne identyfikatory operacji w danych dowolnej wersji. Rekurencyjnie zastępuje przypisania, przepisuje progi, cele, parametry, warunki i opcjonalność. Czynności powstałe z rozpisania przypisania dziedziczą jego ocenę. Przy migracji dawnego znacznika zapisuje kartę złota wybieraną wcześniej przez kompilator, a w razie braku kandydata zapisuje wartość do opracowania. Zmiany istniejących wersji odbywają się pod blokadą zapisu SQLite i inkrementują rewizje zmienionych rekordów. Ponowne otwarcie bazy nie powtarza migracji.

Porównano źródłowy katalog po migracji z migracją danych sprzed zmiany oraz z aktywną bazą. Wszystkie trzy drzewa przypisań są zgodne. Eksport z nowo odtworzonej bazy dał te same dane partii i sumy grafik po uwzględnieniu osobnego numeru rewizji i ścieżek zasobów. Edytor publikuje pochodną paczkę w formacie 2. Historyczne scenariusze w testach przepisano na nowe operacje z zachowaniem asercji przebiegu gry. Dotychczasową paczkę formatu 1 należy ponownie wyeksportować z jej bazy SQLite.

## Odtworzenie prób

- `PYTHONPATH=. python3 tests/check_mechanic_architecture.py` sprawdza produkcyjne literały ID, usunięte operacje oraz zgodność inwentarza definicji z bankiem. Na kopiach wersji bada zachowanie rewizji, ocen, rekordów i archiwów. Przez API edytora zapisuje nową kartę i pole, odczytuje je ponownie, zmienia parametry, warunek, kolejność i podmiot. Przekazuje oba zwykłe eksporty do .NET. W pierwszym wariancie nagrodę dostaje aktywna postać. W drugim obie postacie najpierw dostają złoto, dzięki czemu obie spełniają zmieniony warunek nagrody.
- `PYTHONPATH=. python3 tests/check_catalog_export.py NOWY_KATALOG` sprawdza publikację, wycofanie wpisu, diagnostykę, ocenę zagnieżdżonej akcji oraz cofnięcie podmiany plików po awarii. Następnie wykonaj `dotnet run --project tests/LocalMatchChecks -- --catalog NOWY_KATALOG/{initial,edited,retired,unsupported}.json` w Bash lub Zsh.
- `dotnet run --project tests/LocalMatchChecks -- tests/LocalMatchChecks/fixtures/stage5_base.json` oraz `dotnet run --project tests/LocalMatchChecks -- --lower-ring tests/LocalMatchChecks/fixtures/dolny_krag.json` sprawdzają m.in. ochronę, zapas, daninę, status, dodatkowy atak, wymianę, dotarcie i pełne tury. Próba syntetyczna sprawdza też utratę po zmianie obszaru, ochronę wybranej karty na polu wyjścia oraz pominięcie konsekwencji przy pozostaniu w tym samym obszarze.
- W Chromium na osobnej bazie rozwinięto przypisania Daniny, zmieniono grupę celów jednej gałęzi, zapisano, odświeżono formularz i opublikowano przyciskiem „Eksportuj do Godota”. Otrzymano `EDITOR_GROUP_EXPORT_OK`.
- `bash scripts/check-game.sh` obejmuje teraz próbę architektury, kompilację w tymczasowej kopii, import i start. Odczyt sceny startowej z edytora sprawdza `python3 scripts/check-mcp.py`.

W końcowym przebiegu uzyskano `MECHANIC_ARCHITECTURE_OK`, `COMPOSITION_CHECKS_OK`, `CATALOG_EXPORT_CHECKS_OK`, `MATCH_CATALOG_CHECKS_OK`, `STAGE5_CATALOG_CHECKS_OK`, `LOWER_RING_CHECKS_OK`, `ROSTER_CHECKS_OK` i `LOCAL_MATCH_CHECKS_OK`. Kompilacja gry zakończyła się bez ostrzeżeń i błędów. Godot zwrócił `BOOTSTRAP_READY`, odczyt otwartej sceny `MCP_OK`. Eksport wersji 1 zawiera 20 komunikatów informacyjnych i zero blokujących. Wśród komunikatów są cele spoza opublikowanej puli i opisani w danych przeciwnicy walczący ze wskazaną siłą bez dobierania karty z talii.

## Granice odbioru

Definicje dla przyszłych etapów mogą być zapisane w edytorze, zanim silnik uzyska odpowiedni moment wykonania. Dotyczy to m.in. minigier, misji, zastępowania postaci i pełnych zasad dodatków. Wykonanie grupy dla innej postaci obejmuje zmiany punktów i natury, warunki, tabele i wybory. Inne działania wymagają obsługi właściwego podmiotu. Specjalne okna reakcji, takie jak obrona zaklęcia lub wybór wyniku walki, przyjmują ograniczony repertuar rozstrzygnięć. Rozbudowa tych okien wymaga prób z rzeczywistą zasadą i dwiema kompozycjami. Raport strukturalny `tools mechanics` opisuje kompletność danych. Publikowalność i wykonanie sprawdza zwykły eksport oraz silnik.

Test statyczny wykrywa znane regresje oraz dosłowne odwołania do rekordów. Ocenę nowego algorytmu i identyfikatorów składanych dynamicznie zapewniają przegląd i próby semantyczne. Dla każdego nowego elementu banku wymagane są uzasadnienie i aktualizacja inwentarza. [Kontrakt projektu](../AGENTS.md#kontrakt-zmiany-banku-mechanik)

## Inwentarz definicji

Poniższe liczby podają wystąpienia w katalogu źródłowym, także wewnątrz gałęzi. Kolumna publikacji liczy przypisania w rzeczywiście wyeksportowanych rekordach. Wartość zerowa oznacza brak pokrycia przez aktualną paczkę.

| Operacja | Pochodzenie | Źródło | Publikacja |
| --- | --- | ---: | ---: |
| `accept_quest` | f567cfc | 4 | 0 |
| `apply_status_card` | f89c5b9 | 2 | 2 |
| `avoid_combat` | f567cfc | 23 | 0 |
| `bonus_stat` | f567cfc | 85 | 7 |
| `cancel_card_loss` | f89c5b9 | 4 | 4 |
| `card_pool` | f567cfc | 10 | 1 |
| `carry_capacity` | f567cfc | 7 | 0 |
| `change_roll` | f567cfc | 34 | 7 |
| `choose_action` | f567cfc | 46 | 8 |
| `choose_combat_stat` | f567cfc | 6 | 0 |
| `choose_direction` | f567cfc | 9 | 0 |
| `choose_roll` | f567cfc | 7 | 1 |
| `combat` | f567cfc | 191 | 11 |
| `consume_card_pool` | f89c5b9 | 1 | 1 |
| `copy_stat` | f567cfc | 14 | 0 |
| `counter_spell` | f89c5b9 | 1 | 1 |
| `crossing` | f567cfc | 34 | 1 |
| `discard_cards` | f567cfc | 81 | 2 |
| `discard_source` | f567cfc | 132 | 4 |
| `displace_defeated` | f89c5b9 | 1 | 1 |
| `draw_cards` | f567cfc | 18 | 1 |
| `draw_select` | f567cfc | 11 | 1 |
| `drop_cards` | f567cfc | 17 | 2 |
| `duel_card` | f567cfc | 10 | 0 |
| `eliminate` | f567cfc | 10 | 0 |
| `end_movement` | f567cfc | 7 | 1 |
| `enemy_health` | f567cfc | 4 | 0 |
| `exchange_card` | f567cfc | 14 | 0 |
| `extra_move` | f567cfc | 12 | 2 |
| `extra_turn` | f567cfc | 1 | 0 |
| `fill_card_slots` | f567cfc | 73 | 7 |
| `fixed_movement` | f567cfc | 10 | 0 |
| `force_route` | f567cfc | 10 | 0 |
| `gain_stat` | f567cfc | 140 | 10 |
| `grant_resource` | f567cfc | 145 | 15 |
| `heal` | f567cfc | 11 | 1 |
| `ignore_encounter` | f567cfc | 42 | 7 |
| `inspect_deck` | f567cfc | 2 | 0 |
| `lose_item_or_companion` | f89c5b9 | 16 | 0 |
| `lose_stat` | f567cfc | 182 | 22 |
| `modify_stat` | f567cfc | 3 | 0 |
| `move` | f567cfc | 6 | 0 |
| `move_card` | f567cfc | 38 | 4 |
| `no_effect` | f567cfc | 36 | 4 |
| `pay_cost` | f567cfc | 51 | 0 |
| `place_card` | f567cfc | 30 | 0 |
| `prevent_effect` | f567cfc | 73 | 7 |
| `ranged_attack` | f567cfc | 7 | 0 |
| `recruit_companion` | f89c5b9 | 1 | 1 |
| `redirect_spell` | f567cfc | 4 | 0 |
| `relocate` | f567cfc | 153 | 2 |
| `repeat_attack` | f89c5b9 | 1 | 1 |
| `repeat_combat` | f567cfc | 6 | 0 |
| `replace_character` | f567cfc | 20 | 0 |
| `reroll` | f567cfc | 4 | 1 |
| `restore_initial_health` | f567cfc | 8 | 2 |
| `restrict_action` | f567cfc | 48 | 4 |
| `roll_dice` | f567cfc | 267 | 18 |
| `run_actions` | nowa | 24 | 8 |
| `scale_stat` | f567cfc | 4 | 0 |
| `select_card` | f567cfc | 47 | 6 |
| `set_alignment` | f567cfc | 13 | 2 |
| `set_roll` | f567cfc | 5 | 0 |
| `set_status` | f567cfc | 26 | 1 |
| `shift_form` | f567cfc | 16 | 0 |
| `shop` | f567cfc | 36 | 3 |
| `show_alignment` | f89c5b9 | 1 | 1 |
| `shuffle_deck` | f567cfc | 3 | 0 |
| `skip_turns` | f567cfc | 54 | 7 |
| `spell_reserve` | f567cfc | 8 | 1 |
| `steal_spell` | f89c5b9 | 1 | 1 |
| `substitute_combatant` | f567cfc | 5 | 0 |
| `swap_cards` | f567cfc | 2 | 0 |
| `trade` | f567cfc | 26 | 4 |
| `transfer` | f567cfc | 33 | 1 |
| `unload_carrier` | f567cfc | 6 | 0 |
| `use_field` | f567cfc | 7 | 0 |
| `wager` | f567cfc | 6 | 0 |
| `win_combat` | f567cfc | 6 | 2 |
| `win_game` | f567cfc | 1 | 0 |
