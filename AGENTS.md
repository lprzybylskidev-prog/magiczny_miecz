# Instrukcje projektu

## Kontekst i bieżąca praca

- Przed rozpoczęciem pracy przeczytaj [plan](docs/PLAN.md), odpowiedni dokument z [indeksu](docs/README.md) i ostatnie wpisy [dziennika](docs/DZIENNIK.md).
- Rozwijaj checklistę w `docs/PLAN.md` w trakcie prac. Przy rozpoczęciu etapu dopisz potrzebne podzadania i sposób zweryfikowania wyniku. Odhaczaj tylko wykonane i sprawdzone pozycje. Zgłaszaj zmiany kolejności i zakresu do uzgodnienia.
- Zaakceptowane ustalenia dopisuj do właściwego dokumentu tematycznego. Po zmianie koncepcji zaktualizuj obowiązujący opis, a poprzednią decyzję i powód zmiany zachowaj w [rejestrze decyzji](docs/DECYZJE.md). Propozycje oczekujące na akceptację opisuj jako otwarte.
- Po istotnym kroku dopisz do dziennika, co zrobiono, jak to sprawdzono i co zostało do wykonania. Utrzymuj rozdział między checklistą, bieżącymi ustaleniami, historią decyzji i historią prac. Odsyłaj linkami do istniejących opisów.

## Zakres i odbiór

- Końcowy przegląd manualny całego punktu planu i dokumentację tego odbioru prowadzi właściciel. Agent zajmuje się nimi tylko na jego wyraźną prośbę. W pozostałych przypadkach informuje, że przegląd manualny pozostaje do wykonania, i pozostawia jego pozycję w planie właścicielowi. Sprawdzenia techniczne własnej zmiany nadal należą do agenta.
- Agent nie może samodzielnie ograniczać uzgodnionego zakresu ani przenosić otwartych wymagań do kolejnych etapów bez wyraźnej zgody właściciela. Zgoda dotyczy wyłącznie wskazanego wymagania.
- Działanie bieżącego katalogu testowego oraz samo istnienie kodu, dokumentacji lub testu nie dowodzą kompletności. Oznacz zadanie jako zakończone dopiero po sprawdzeniu wszystkich obowiązujących kryteriów odbioru. Jeżeli którekolwiek pozostaje niespełnione, oznacz zadanie jednoznacznie jako nieukończone.
- Nowe funkcje edytora muszą zachować spójność wizualną, nawigacyjną i funkcjonalną z istniejącym interfejsem. Korzystaj z istniejących komponentów i układu. Unikaj prowizorycznych formularzy, przypadkowego rozmieszczenia akcji oraz odstających stylistycznie kontrolek.

## Reguły gry i edytor

- Rozwijaj przyrostowo jeden projekt i jeden silnik gry. Edytor i wybrana wersja katalogu SQLite są źródłem konfiguracji. Publikuj zatwierdzone wpisy, poprawne przypisania i grafiki jednym poleceniem „Eksportuj do Godota”. Gra odczytuje pochodną migawkę `match_catalog.json`. Korekty wykonuj u źródła i ponawiaj eksport. [Obieg publikacji](docs/NARZEDZIA.md#publikacja-danych-partii-5a3)
- Zaczynaj zmianę silnika od sprawdzenia zasad, rekordów, aktualnych przypisań, banku i kodu wykonującego daną regułę. Wybierz istniejącą operację albo uzasadnij wspólny element, którego brakuje. Sprawdź zapis i ponowny odczyt w edytorze, zwykły eksport i zachowanie silnika. Uwzględnij zagnieżdżenia, dostępność celów oraz zachowanie po wycofaniu wpisu.
- Inicjalizuj skład i partię z tej samej migawki. Weryfikuj dostępność kart, postaci, pól, połączeń i innych zależności przy publikacji oraz użyciu. Diagnostyka ma wskazywać rekord, przypisanie i skutek dla partii. Nowa partia odczytuje aktualną migawkę, rozpoczęta używa własnego stanu.
- Zwykła partia losuje kolejność startu, talie i rzuty przez silnik. W DEV wybór dotyczy bieżącej operacji i wraca do wykonawcy reguły. Ziarna, kolejki wymuszonych wyników i ustawione pule trzymaj w odrębnych próbach. Scenariusze techniczne i dane syntetyczne należą do `tests/`. [API silnika](docs/ROZGRYWKA.md#api-dla-przyszłego-ekranu-partii)

- Przy niejasnej regule albo błędzie oryginalnej gry sprawdź ustalenia społeczności Magicznego Miecza przed pytaniem do właściciela. Zapisuj pochodzenie przyjętych korekt w opracowaniu zasad.
- Zachowania kart, postaci i pól konfiguruj w edytorze przez przypisania z banku mechanik. Silnik wykonuje wspólne operacje, a konkretne efekty, parametry, warunki, kolejność i momenty uruchomienia wynikają z danych. Rdzeń zasad, np. limit zaklęć i przebieg tury, może być częścią kodu.
- Najpierw sprawdź, czy regułę da się złożyć z istniejących elementów. Brak uzupełniaj wielokrotnego użytku akcją, parametrem, warunkiem, wyzwalaczem, modyfikatorem lub wyborem celu. Rozszerzaj bank na podstawie rzeczywistych reguł.
- Każdy nowy element banku używany przez grę musi działać w edytorze i silniku. Sprawdź zapis oraz wykonanie reguły i dodaj automatyczny test na danych niezależnych od oryginalnej karty. Zgłaszaj konfiguracje, których silnik jeszcze nie wykonuje.
- Autor moda ma móc zmienić i przypisać dostępną regułę oraz składać własne karty i dodatki bez pisania kodu. Zakaz wiązania zachowania z nazwą lub identyfikatorem konkretnej karty, postaci i pola obowiązuje też w generatorach i prototypach. Odstępstwa od zasad podstawowych konfiguruj w danych.

## Architektura silnika i narzędzi

- Utrzymuj `LocalMatch` jako publiczne API i koordynator faz. Nowe zachowanie umieszczaj u właściciela stanu lub reguły. Komponent domenowy otrzymuje potrzebny podmiot, dane i operacje. Używaj typów i operacji domenowych. Zakaz przekazywania całej instancji `LocalMatch`, dzielenia silnika przez `partial` i dodawania odpowiedzialności niezwiązanych z rolą komponentu. [Właściciele stanu i granice](docs/ROZGRYWKA.md#odpowiedzialności-komponentów-silnika)
- Składaj wykonanie z ramek efektów i typowanych kontynuacji. Decyzja przechowuje kontekst swojej ramki. Kontynuacja reakcji ma wrócić do właściwego momentu partii zgodnie z jej regułą. Nowy typ kieruj do wykonawcy odpowiedzialnego za jego stan i sprawdź kolejność, zachowanie po wznowieniu i brak celu.
- Wydziel komponent, gdy ma odrębny cykl życia stanu, źródło danych lub regułę dającą się zweryfikować samodzielnie. Oceniaj zależności i miejsca mutacji. Liczba linii służy orientacji. Interfejs lub warstwę pośrednią wprowadzaj dla konkretnej granicy wykonania.
- W narzędziach utrzymuj oddzielne role edycji SQLite, kompilacji migawki i publikacji plików. Kompilatory współpracują przez kompozycję. Zachowuj diagnostykę i sprawdzaj równoważność eksportu dla tych samych danych. [Granice narzędzi](docs/NARZEDZIA.md#podział-odpowiedzialności-w-edycji-i-publikacji)

## Interfejs Godota

- Zaczynaj ekran od istniejących scen, [wariantów Theme](docs/OPRAWA.md#theme-i-responsywność) i [katalogu komponentów](docs/OPRAWA.md#katalog-komponentów). Definiuj układ w edytowalnych scenach. Do dynamicznej zawartości instancjonuj wspólne komponenty. Wspólne style rozwijaj w Theme, a nowe komponenty dopisuj do katalogu.
- Bootstrap uruchamia aplikację, a nawigacja przełącza sceny, zwalnia zamknięte widoki i przywraca fokus. Kontrolki wyświetlają dane i zgłaszają intencje. Skład, stan i reguły należą do niezależnych modeli. Zmiany wyświetlania obsługuje wspólna usługa.
- Buduj układ na kontenerach i testuj przewijanie oraz dostępność akcji w małym oknie, w różnych proporcjach, przy obsługiwanych skalach i długich nazwach. Sprawdź klawiaturę, fokus, powroty i blokadę interakcji pod modalem. Otwórz zmienione sceny w edytorze, uruchom próby funkcjonalne i obejrzyj grę lub zrzuty z istotnych rozmiarów. [Próby interfejsu](docs/OPRAWA.md#weryfikacja)

## Środowisko i lokalne narzędzia

- Rozwijaj grę tak, aby ten sam projekt Godot .NET dało się skompilować i wyeksportować na Linuksa oraz Windowsa. Kod zależny od systemu izoluj za wspólnym interfejsem i zapewnij działające ścieżki dla obu platform.
- Pracuj w uzgodnionym środowisku Godota. Konfiguracja VS Code w devcontainerze pomija automatyczną instalację rozszerzenia Codexa. Rozszerzenie instaluje ręcznie właściciel.
- OCR, generowanie grafik i pozostałe zadania, dla których projekt ma lokalne modele lub narzędzia, zlecaj tym narzędziom. Codex przygotowuje wejścia, kolejkuje pracę, odbiera wyniki i sprawdza ich format oraz kompletność. Zapisuj pochodzenie wyniku oraz faktycznie użyte narzędzie, model lub workflow.
- W razie awarii zgłoś problem i zachowaj diagnostykę. Samodzielne odczytywanie materiałów graficznych jako zastępstwo OCR, tworzenie grafiki przez Codexa lub skrypt oraz korzystanie z ImageGen lub innej usługi zewnętrznej w pipeline wymagają wyraźnej prośby użytkownika.
- Przygotuj skille już w etapie 1. Przed napisaniem nowego skilla sprawdź istniejące skille, zwłaszcza dla Godota i C#, i wykorzystaj pasujące rozwiązania.
- Dodawaj lub aktualizuj odpowiedni skill w tej samej zmianie, w której wprowadzasz nowe narzędzie, model lub workflow, w tym pierwszy lokalny model OCR. Zapisz w nim sprawdzone polecenia, procedury i sposób weryfikacji. Etapy uruchomienia usług określa [plan](docs/PLAN.md).
- W działającym devcontainerze sprawdzaj kompilację, import i start gry poleceniem `bash scripts/check-game.sh`. Odczyt otwartego projektu z edytora na hoście sprawdzaj poleceniem `python3 scripts/check-mcp.py`. [Skill środowiska](.agents/skills/magiczny-miecz-environment/SKILL.md) · [Skill Godota i C#](.agents/skills/magiczny-miecz-godot/SKILL.md)
- Narzędzia Pythona do pracy nad grą rozwijaj w jednym pakiecie `tools/` z podkomendami `python3 -m tools`. Rozdzielaj odpowiedzialności między moduły, stosuj klasy do modelowania danych i reguł domeny, a konfigurację źródeł trzymaj w danych. [Architektura narzędzi](docs/NARZEDZIA.md)
- Z devcontainera zlecaj lokalny OCR poleceniem `python3 -m tools ocr`. Usługi narzędziowe dopisuj do `runServices`, aby były dostępne po otwarciu środowiska. Surowy JSON OCR z pochodzeniem tekstu zapisuj w katalogu roboczym. [Skill OCR](.agents/skills/magiczny-miecz-ocr/SKILL.md)

## Język i Git

- Dokumentację projektu i opisy commitów pisz po polsku. Kod, identyfikatory i komentarze w kodzie pisz po angielsku.
- Używaj repozytorium [magiczny_miecz](https://github.com/lprzybylskidev-prog/magiczny_miecz) jako `origin`. Tożsamość autora ustaw w lokalnej konfiguracji tego repozytorium zgodnie z [ustaleniami środowiska](docs/SRODOWISKO.md#repozytorium).

## Zasoby

- Gotowe zasoby Godota umieszczaj w `game/assets/`. Skany, koncepcje i pliki robocze przechowuj w `asset_sources/` zgodnie z [podziałem katalogów](docs/ZASOBY.md#katalogi-i-nazwy).
- W nazwach plików i katalogów zasobów używaj małych liter ASCII, cyfr i podkreśleń. Polskie nazwy wyświetlane w grze zapisuj z zachowaniem polskich znaków.

## Kontrakt zmiany banku mechanik

- Przed edycją opisz regułę bez nazw własnych. Wskaż moment, podmiot, cel, warunek, koszt, kolejność, rozgałęzienia, czas i skutki. Wypisz identyfikatory sprawdzonych operacji oraz próbę złożenia reguły w edytorze.
- Jeśli da się zapisać regułę obecnymi przypisaniami, zmieniaj wyłącznie dane źródłowe. Jeżeli zmienia się tylko cel, parametr albo dostępny wynik jednej operacji, rozszerz tę operację. Nowy element banku wymaga wskazania brakującej odpowiedzialności oraz dwóch różnych zastosowań z inną konsekwencją lub innym układem operacji.
- Próg rzutu, statystyka, filtr, identyfikator celu, kolejność i skutki każdej gałęzi należą do przypisania. Przykład poprawny to rzut, przedział, przeniesienie i osobna grupa po dotarciu. Zabronione są typ „pułapka”, rozpoznawanie nazwy, ID, opisu OCR, konkretnej listy akcji, konkretnej liczby ścian lub zestawu parametrów jako sygnatury karty. Zakaz dotyczy także eksporterów, generatorów, prototypów, demonstracji i refaktoryzacji.
- Zachowuj atomowość zapłaty i wymiany oraz standardowe reguły tury i walki. Gdy podmiana kary na nagrodę, zmiana kolejności albo dodanie drugiej czynności wymaga nowego przypadku w silniku, wróć do modelu kompozycji. Nie kopiuj specjalizacji do innego języka ani nie zastępuj zachowania ukrytymi flagami.
- Nie pomijaj warunków, opcjonalności ani zagnieżdżonych operacji przy kompilacji. Nieobsługiwane przypisanie wymaga diagnostyki. Migracja wszystkich wersji zachowuje rekordy, treść użytkownika, oceny i własne parametry.
- Odbiór wymaga odczytu po zapisie przez edytor, zwykłego eksportu, uruchomienia partii z tej paczki i testu drugiej kompozycji po zmianie wyłącznie danych. Uwzględnij odmienny typ elementu, kolejność, warunek niespełniony, brak zależności, reakcję i zagnieżdżenie. Uruchom kontrolę architektury oraz regresje z [procedury odbioru](docs/BANK_MECHANIK.md). Sam inny identyfikator w tej samej próbie nie wystarcza.

## Wspólny rozwój edytora i silnika

- Każdą poprawną semantycznie konfigurację mechaniki udostępnioną w edytorze wykonuj w silniku. Każdą nową konfigurowalną operację silnika udostępniaj w edytorze w tym samym zadaniu. Zmiana obejmuje bank, formularz, walidację, wersjonowany zapis, publikację, wykonanie i testy.
- Brak wykonania pozostaje jawnie otwartym zadaniem. Nie oznaczaj go jako zakończone i nie ukrywaj poprawnej konfiguracji, żeby dostosować formularz do ograniczeń bieżącego wykonania.
- Mechanika i jej migawka przekazują semantyczne typy decyzji, źródła, cele, koszty oraz skutki. Teksty interfejsu rozgrywki należą do prezentacji. Nie dodawaj ich w formularzach mechanik, kompilatorach ani modelach wykonawczych. Reguły pozostają w silniku i danych.
- Wyprowadzaj kontekst bezpośrednich czynności ze struktury. Odrębne zdarzenie albo odroczenie reprezentuj uniwersalną operacją lub jawnym wyzwalaczem.
- Każdy nowy parametr, warunek i zależność sprawdzaj w formularzu, zapisie API, publikacji i ładowaniu danych. W miarę możliwości współdziel deklarację ograniczeń. Testuj dane niepoprawne, szkic, zmianę zależnego pola i publikację oraz wykonanie poprawnego przykładu.
- Stosuj dane także do konfiguracji grup przeciwników, ruchu, plansz i pól. Wykonanie i formularze nie rozpoznają konkretnych identyfikatorów zawartości. Rozwijaj operacje u właściciela stanu i rozszerzaj automatyczne kontrole o sprawdzalne granice.

## Wspólny rozwój edytora, gry i trybu deweloperskiego

- Przy każdej nowej lub zmienianej funkcji sprawdź konfigurację w edytorze, wykonanie przez silnik, prezentację w grze, kontrolę i testowanie w trybie DEV oraz zapis i odtworzenie rozpoczętego działania. Wprowadzaj wynikające z analizy zmiany w tym samym zadaniu. DEV jest stałą częścią gry, dostępną także dla twórców modów.
- Tryb DEV korzysta z tego samego katalogu, reguł, typowanych kontynuacji i zapisu stanu co zwykła partia. Wymuszony wynik losowania ma trafiać do zwykłego wykonawcy danej operacji. [Etap 6](docs/ETAP_6.md)
