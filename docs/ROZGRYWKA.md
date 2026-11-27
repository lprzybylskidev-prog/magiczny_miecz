# Rozgrywka i mechaniki

Obowiązujące ustalenia o trybach gry, zasadach silnika i funkcjach dostępnych graczom.

## Zakres pierwszej wersji i kolejność trybów

Pierwsza grywalna wersja to partia dla dwóch osób przy jednym komputerze (hot-seat), na planszy bazowej, z dwiema klasami postaci i kilkoma działającymi kartami. Zakres prototypu obejmuje przebieg od rozpoczęcia partii do wyniku. Po rozbudowie gry lokalnej i oprawy dojdą kolejno boty, tryb przez internet i integracja ze Steamem. [Plan prac](PLAN.md)

## Wspólne mechaniki i interakcje

Analiza kart, zdolności postaci i pól plansz korzysta z opracowania instrukcji oraz z tekstów źródłowych. Dla każdego przypadku zapisujemy moment uruchomienia efektu, jego warunek, cel, skutek i odsyłacz do źródła. Niejednoznaczne odczyty i rozbieżności pozostają otwarte do wyjaśnienia. [Zasady ze skanów instrukcji](ZASADY_ZRODLOWE.md)

Bank w `game/assets/mechanics/` definiuje operacje według stałych identyfikatorów. Parametry przyjmują liczby całkowite, wartości logiczne i wartości z zamkniętych list. Parametr z `catalog` dopuszcza również identyfikator istniejącej karty lub pola. `when` określa, przy których wartościach innego parametru pole jest aktywne. API odrzuca parametry spoza aktywnego wariantu.

Uporządkowane akcje kart i pól edytujemy w wybranej wersji SQLite. Przycisk „Eksportuj do Godota” zapisuje przypisania tej wersji w `game/assets/mechanic_assignments.json` razem z danymi kart i plansz. Osobny eksport `mechanics --runtime` tworzy JSON w wersji 1 z mapami `cards` i `fields` zawierającymi pełne strukturalnie reguły. Zgodność reguł z tekstem źródłowym podlega ręcznej ocenie. [Eksport i raport](NARZEDZIA.md#bank-i-przypisania-mechanik)

Silnik wybiera akcje według `trigger` i zachowuje kolejność na liście. Akcja zagnieżdżona z `in_branch` wykonuje się w wybranym wariancie lub zakresie rzutu. Inny moment w wariancie oznacza efekt aktywowany przez ten wariant na wskazany moment. Warunek jest opcjonalny. `condition.all` wymaga spełnienia wszystkich testów, a `condition.any` przynajmniej jednego. Każdy test zawiera typ i parametry z `game/assets/mechanic_conditions.json`. Przykładowo `resource_min` z `resource=gold` i `amount=3` sprawdza posiadanie trzech sztuk złota przez rozpatrującą postać. `optional=true` daje jej możliwość pominięcia akcji wraz z jej wariantami i przejścia do kolejnej akcji nadrzędnej.

Kuglarz ma opcjonalne `choose_action` z dwoma kierunkami wymiany oraz osobne `discard_source` po wyborze. W każdym kierunku `trade` pobiera `offer_amount` jednostek `offer` i przyznaje `receive_amount` jednostek `receive`. Przyjęto kurs 1 za 1. Przy `quantity=player` gracz wybiera dodatnią liczbę wymian. Koszt i nagrodę mnoży się przez tę samą liczbę. Silnik oferuje wyłącznie wymiany dopuszczalne przez stan posiadania, ograniczenia zasobów i dostępność nagrody. Pobranie kosztu i przyznanie nagrody tworzą jedną operację. Po odmowie karta również trafia na stos użytych.

Przypisania powstały z przeglądu 648 kart i 166 pól. Na przykład „1 Sztuka Złota” i „2 Sztuki Złota” korzystają z `grant_resource` z parametrem `resource=gold`, po którym następuje `discard_source`. W broni podstawowy i dodatkowy warunkowy bonus są osobnymi użyciami `bonus_stat`. Opcjonalne pole `opponent` wskazuje stabilny identyfikator karty lub podtyp wroga. Arondight ma bazowe +1 Miecza i dodatkowe +1 przeciw Wilkołakowi.

Rzut przechowuje w `branches` przedziały domknięte `min`–`max`. Każdy przedział zawiera własną uporządkowaną listę `actions`. Wynik może prowadzić do kolejnego rzutu, jak w Komnatach Jaskini. Parametr `adjustment` pozwala przed odczytem tabeli dodać albo odjąć wskazany parametr postaci. Przy `choose_action` każdy wariant zawiera `label` oraz `actions`. Możliwe są również częściowe tabele. W rzucie z korektą parametr `unmatched` określa skutek wyniku poza tabelą. Wybranie `clamp` wymaga ciągłej tabeli i sprowadza skrajny wynik do najbliższej granicy. Każda akcja ma własny `review_status` z wartością `pending`, `approved` lub `invalid`. Eksport reguł do wykonania pomija całe karty i pola, gdy dowolna akcja, również wewnątrz wariantu, ma status `invalid` lub niekompletną strukturę. Akcje z kompletnymi parametrami mogą trafić do tego eksportu podczas weryfikacji.

Trzy odczyty pola Osada przypisują wynikowi 2 u Czarownicy zarówno stratę Miecza, jak i wybór premii. Ten wynik pozostaje otwarty. W Świątyni Tolimana przy wyniku 2 przyjęto odczyt 1 punktu Życia. Przy 12 postać traci po punkcie Życia, Magii i Miecza. Twierdza wymaga 3 sztuk złota przy wyniku 4–5 i 2 przy wyniku 6. Sąd w Wieży przy 6 skazuje na utratę punktu Życia i więzienie do wykupu lub ucieczki. Ofiarny Ołtarz przy wyniku 6 korzysta z utraty Życia według tabeli 2 Jaskini. Rozbieżność z opisem pola odnotowano w opracowaniu źródeł. Karta Charakter służy do oznaczania natury. Zasady karty Wejście do Labiryntu Magów pochodzą z §4–5 instrukcji dodatku. [Zasady źródłowe](ZASADY_ZRODLOWE.md) · [Obsługa banku w edytorze](NARZEDZIA.md#bank-i-przypisania-mechanik)

### Przejścia i kolejność efektów

W materiałach wejściowych przejście bywa częścią ruchu, wynikiem rzutu, skrótem po sprawdzeniu warunku lub efektem z karty. Analiza 117 odwołań między określonymi polami i 10 przypadków z dynamicznym źródłem lub celem potwierdziła odwołania do pól, kart, kręgów i stron instrukcji. Parametry `move`, `relocate`, `pay_cost` i `roll_dice` umożliwiają opis takich sytuacji razem z warunkiem. W przeniesieniu trzeba wskazać, czy po dotarciu następuje badanie pola, osobna czynność, koniec tury czy kontynuacja w kolejnej turze. [Zebrane źródła przejść](../tools/data/board_mechanic_sources.json) · [Przeniesienia i powrót na pole](ZASADY_ZRODLOWE.md#przeniesienia-i-powrót-na-pole)

Przebieg tury, kolejność kart i walki oraz granice czasu działania wynikają z instrukcji i opisu konkretnego efektu. Przy analizie zapisujemy moment rozpoczęcia, jednostkę czasu i warunek wygaśnięcia. Efekt trwający jedną turę i utrata jednej następnej tury mają różny moment rozliczenia. Przeprawa, limit zaklęć przy Magii 5, kolejność kart o równym numerze i cykle przeniesień mają propozycje oczekujące na uzgodnienie. [Źródłowy przebieg tury](ZASADY_ZRODLOWE.md#tura-ruch-i-badanie-pola) · [Weryfikacja rozbieżności](ZASADY_ZRODLOWE.md#weryfikacja-rozbieżności)

### Minimum do pierwszej grywalnej partii

| Zakres | Mechaniki potrzebne w prototypie | Przykład do późniejszej weryfikacji |
| --- | --- | --- |
| Tura i ruch | `roll_dice`, `move`, kolejność tur z instrukcji | Rzut 3 umożliwia trzy legalne kroki. Po zakończeniu tury decyzje przejmuje drugi gracz. |
| Badanie pola | `fill_card_slots`, `draw_cards` | Na polu z limitem 2, na którym leży już jedna karta, dobierana jest jedna karta. |
| Skutki kart i pól | `grant_resource`, `gain_stat`, `lose_stat`, `combat` | Przegrana z wrogiem i pole odbierające Życie korzystają z tej samej operacji utraty punktu. |
| Koniec partii | `win_game` | Spełnienie warunku finału kończy partię i pokazuje zwycięzcę. |

## Fanowskie rozszerzenia

Rozszerzenie będzie mogło dodawać karty, postacie i plansze jako paczkę plików JSON i grafik. Autor moda będzie składać ich zachowanie z dostępnych efektów, warunków i wyborów. Zachowania wykraczające poza ten zestaw mogą wymagać rozszerzenia silnika.

Możliwość tworzenia przez graczy własnych efektów rozważymy na końcu, po uruchomieniu podstawowego systemu modów. Najpierw sprawdzimy konkretne przypadki, których nie da się wygodnie opisać gotowymi elementami. Jedna z opcji to zapisanie kombinacji istniejących efektów pod własną nazwą i używanie jej na wielu kartach. Zakres tej funkcji pozostaje do ustalenia.

## Tryb deweloperski

Po wpisaniu kodu gracz może otworzyć panel deweloperski. Panel umożliwia:

- Ustawienie wyniku następnego rzutu i kolejności kart dobranych przy najbliższym rozpatrzeniu pola. Silnik rozpatruje ustawiony wynik i wskazane karty według zwykłych reguł gry.
- Wybranie dowolnej postaci i zmianę jej złota, Życia, Miecza, Magii oraz ekwipunku.
- Przeniesienie dowolnej postaci na wybrane pole, także na planszy dodatku. Dostępne są dwie akcje, „Przenieś” do przygotowania scenariusza oraz „Przenieś i rozpatrz pole” do natychmiastowego sprawdzenia jego efektu.
- Zapisanie punktu kontrolnego i przywrócenie go, żeby powtórzyć tę samą sytuację z innym rzutem, kartą lub wyborem.
- Podgląd dziennika rozpatrywania efektów. Dziennik pokazuje źródło efektu, sprawdzone warunki i zmiany stanu gry. Służy do testowania interakcji między kartami, polami, postaciami i efektami fanowskich rozszerzeń.

## Zapisy, historia partii i osiągnięcia

- Menu umożliwia kontynuowanie ostatniej partii oraz wybranie wcześniejszego zapisu z listy i wznowienie go.
- Historia partii zapisuje wynik, liczbę graczy, użyte postacie i ich przebieg w rozgrywce. Ranking graczy przewidujemy na etap gry przez internet.
- Postacie i dodatki są dostępne od początku. Progresja polega na zdobywaniu osiągnięć, np. za pierwsze zwycięstwo daną postacią lub ukończenie partii z określonym dodatkiem.

## Gracze komputerowi

Silnik przekazuje graczowi komputerowemu listę legalnych akcji i stan gry dostępny dla tej postaci. Bot wybiera akcję, a silnik ją wykonuje według wspólnych reguł. Ukryte informacje, takie jak karty innych graczy, pozostają poza stanem dostępnym dla bota. Strategię wyboru akcji można podmieniać niezależnie od reguł gry.

1. Zaczniemy od klasycznego bota, który ocenia legalne akcje według ryzyka, stanu postaci i szansy na postęp. Karty i pola z fanowskich rozszerzeń ocenia przez wspólne efekty silnika. W trybie deweloperskim zobaczymy, co wpłynęło na jego wybór.
2. Jeśli ocena pojedynczej akcji okaże się zbyt krótkowzroczna, sprawdzimy symulowanie kilku tur z różnymi wariantami. Symulacje przydadzą się też do sprawdzania interakcji mechanik.
3. Gdy silnik będzie mógł szybko rozgrywać partie bez grafiki, rozważymy lokalny trening małego modelu oceniającego legalne akcje. Klasyczny bot może być przeciwnikiem treningowym i punktem odniesienia. Porównamy jakość decyzji, czas ruchu oraz zachowanie po włączeniu fanowskich rozszerzeń.
