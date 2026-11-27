# Rozgrywka i mechaniki

Obowiązujące ustalenia o trybach gry, zasadach silnika i funkcjach dostępnych graczom.

## Zakres pierwszej wersji i kolejność trybów

Obecna gra lokalna obsługuje od dwóch do sześciu osób przy jednym komputerze. Uczestnicy wybierają spośród ośmiu postaci podstawki i grają w Dolnym Kręgu z pierwszą pulą kart. Po rozbudowie gry lokalnej i oprawy dojdą kolejno boty, tryb przez internet i integracja ze Steamem. [Plan prac](PLAN.md)

Do przeglądu wskazujemy pierwsze wpisy podstawki w każdej uzgodnionej kategorii. Przegląd obejmuje dwie postacie, Charakter, Kamień, dwa wyposażenia, dwa zaklęcia i po dwie karty z każdego podtypu Zdarzeń. W opracowaniu instrukcji sprawdzamy kolejność czynności i źródła reguł. Wątpliwość dotyczącą konkretnej reguły zgłaszamy właścicielowi przed jej implementacją. [Ustalenie o doborze zawartości](DECYZJE.md#27-listopada-2026--wstępny-dobór-wpisów-do-przeglądu) · [Ruch i badanie pola](ZASADY_ZRODLOWE.md#tura-ruch-i-badanie-pola)

### Nowa gra w Dolnym Kręgu

Otwórz `game/project.godot` w Godot .NET, naciśnij **F5** i wybierz **Nowa gra**. Konfiguracja zaczyna się od dwóch pustych miejsc. Dodawanie i usuwanie pozwala ustalić od dwóch do sześciu graczy. Do wyboru jest typ „Człowiek”, a opcja komputera jest wyszarzona. Przycisk **Wybierz postać** otwiera listę kart z osobnym podglądem. Po kliknięciu nazwy widać awers, zdolności, statystyki, naturę i pole MGR. Kartę przypisaną innemu graczowi można obejrzeć. Zatwierdzenie jest dostępne, gdy karta jest wolna albo już należy do tego miejsca.

**Rozpocznij grę** jest dostępne po obsadzeniu wszystkich miejsc. Postacie zaczynają na swoich polach MGR. Kolejność odpowiada miejscom w konfiguracji. Na wspólnym polu gracz wskazuje, kogo spotyka. Reakcje na zaklęcia przechodzą po kolei do następnych graczy, z ukrytą ręką rzucającego.

Gra wykonuje reguły czternastu pól Dolnego Kręgu. Uroczysko dobiera kartę, a wyprawa do Lasu Błędnych Ogni i przeniesienie do Świątyni Nemed są zablokowane. Studnia Wieczności wykonuje własną instrukcję pola. Pełny finał z Bestią i zasady śmierci postaci są w zakresie rozbudowy.

Przy wyniku 5 w Karczmie cel wskazuje gracz. Po przeniesieniu można rozpatrzyć pole lub spotkać obecną tam postać jeszcze w tej samej turze. W trakcie jednej sekwencji przeniesień gra pomija wcześniej odwiedzone pola. Zapas Płatnerza zawiera co najmniej jeden egzemplarz każdej przypisanej karty i uwzględnia liczbę kopii potrzebnych jako wyposażenie startowe w całej puli postaci. Wydane egzemplarze schodzą z zapasu przed pierwszą turą. Odłożony przedmiot wraca do zapasu. [Przeniesienia i powrót na pole](ZASADY_ZRODLOWE.md#przeniesienia-i-powrót-na-pole) · [Instrukcja podstawki, s. 9, §21](../asset_sources/skany/podstawka/instrukcja.pdf#page=9)

Obecna „Nowa gra” odczytuje `game/assets/scenarios/dolny_krag.json`. Do prób technicznych plik można odtworzyć poleceniem `python3 -m tools local-test --new-game --version 1`. Przejście „Nowej gry” na zatwierdzony katalog jest zapisane w planie. [Plan etapu 5](PLAN.md#5-pierwsza-grywalna-partia-lokalna) · [Sprawdzenie w devcontainerze](../.agents/skills/magiczny-miecz-environment/SKILL.md#nowa-gra-w-dolnym-kręgu)

### Postacie dostępne w nowej grze

| Postać | Pole MGR | Zdolności i wyposażenie |
| --- | --- | --- |
| Awanturnik | Karczma | Kradzież losowego zaklęcia od spotkanej postaci oraz wybór wyższego wyniku z dwóch rzutów w walce na Miecz. |
| Barbarzyńca | Kurhan | Możliwość ponowienia wygranego ataku po skutku innym niż utrata Życia. Ochrona na Bagnach, Urwisku i w Wilczym Parowie czeka na udostępnienie tych pól. |
| Czarodziej | Studnia Wieczności | Dwa zaklęcia na start i uzupełnianie zapasu. Może zignorować dobrane Spotkania i Nieznajomych oraz Uroczą Diablicę. |
| Demon | Czarci Młyn | Jedno zaklęcie na start, ignorowanie kart Demonów i opcjonalna próba zignorowania zaklęcia skierowanego do postaci. Przejęcie Życia w magicznym pojedynku jest obsłużone przez silnik. Dostępna pula postaci spotyka się na razie w zwykłej walce. |
| Kapłan | Krąg Mocy | Jedno zaklęcie na start i egzorcyzmy. Powtórzenie rzutu działa przy tabeli oznaczonej jako modlitwa. Pola modlitwy są poza Dolnym Kręgiem. |
| Książę | Gród | Pięć sztuk złota, Hełm i Miecz. Może pominąć badanie pola i zostawić dobrane karty zakryte do następnej wizyty. Odzyskanie wyposażenia jest przypisane do Zamku, poza Dolnym Kręgiem. |
| Troll | Mroźne Pustkowie | Może pominąć rzut w Kręgu Mocy i na Kurhanie. Po rozliczeniu skutku zwycięstwa może przepędzić pokonaną postać. |
| Zdobywca | Osada | Miecz i Tarcza na start, wymiana Przyjaciela na Życie i wybór utraty dwóch punktów Życia przez pokonaną postać w zwykłej walce. |

Talie nowej gry obejmują sześć zaklęć. Pięć kart uzupełniających pulę zapisano w danych nowej gry razem z sześcioma dodatkowymi postaciami. Wykonywanie zaklęć korzysta z dostępnych akcji bieżącej tury i reakcji innych graczy. Przypisania edytuje się w katalogu wersji SQLite. [Dane puli](../tools/data/local_game_cards.json) · [Instrukcja podstawki, §13 i §17–19](../asset_sources/skany/podstawka/instrukcja.pdf#page=7) · [Dyskusja o badaniu pól przez Księcia](https://forum.magiaimiecz.eu/viewtopic.php?t=1406)

### Karty testowe podstawki

Poniższe 26 kart ma w katalogu status „Zatwierdzona” zgodnie z decyzją właściciela. Zatwierdzono także przypisania tych kart, w tym akcje wewnątrz tabel i wyborów. [Lista identyfikatorów używana przez generator](../tools/data/local_test_cards.json)

| Karta | Typ |
| --- | --- |
| [Awanturnik](http://127.0.0.1:8765/?catalog=1#podstawka.postacie_1.r01_c01) | Postać |
| [Barbarzyńca](http://127.0.0.1:8765/?catalog=1#podstawka.postacie_1.r01_c02) | Postać |
| [Hełm](http://127.0.0.1:8765/?catalog=1#podstawka.wyposazenie.r01_c01) | Wyposażenie |
| [Kij i Sznur](http://127.0.0.1:8765/?catalog=1#podstawka.wyposazenie.r01_c03) | Wyposażenie |
| [Władca Zaklęć](http://127.0.0.1:8765/?catalog=1#podstawka.wyposazenie_i_zaklecia.r03_c01) | Zaklęcie |
| [Władca Zdarzeń](http://127.0.0.1:8765/?catalog=1#podstawka.wyposazenie_i_zaklecia.r03_c03) | Zaklęcie |
| [Burza Siedmiu Słońc](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_1.r01_c01) | Spotkanie |
| [Danina](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_1.r01_c02) | Spotkanie |
| [Cyklop](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_2.r01_c01) | Wróg |
| [Nobbin](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_2.r03_c01) | Wróg |
| [Czarna Hybryda](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_2.r01_c02) | Wróg — Bestia |
| [Czerwona Hybryda](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_2.r01_c03) | Wróg — Bestia |
| [Duch Ciemności](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_3.r01_c03) | Wróg — Demon |
| [Duch Zagłady](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_3.r01_c04) | Wróg — Demon |
| [Cudotwórca](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_3.r03_c03) | Nieznajomy |
| [Czarodziej](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_3.r03_c04) | Nieznajomy |
| [1 Sztuka Złota](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_4.r02_c05) | Przedmiot |
| [2 Sztuki Złota](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_5.r01_c05) | Przedmiot |
| [Arondight](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_6.r02_c03) | Przedmiot magiczny |
| [Czarodziejska Kość](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_6.r02_c04) | Przedmiot magiczny |
| [Alchemik](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_7.r03_c03) | Przyjaciel |
| [Chochlik](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_7.r03_c04) | Przyjaciel |
| [Drzewo Życia](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_8.r03_c03) | Miejsce |
| [Grota](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_8.r03_c04) | Miejsce |
| [Zaklęty w Kamień](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_9_dobry_zly_kamien_piony.r02_c01) | Znacznik stanu |
| [Charakter](http://127.0.0.1:8765/?catalog=1#podstawka.zdarzenia_9_dobry_zly_kamien_piony.r02_c05) | Znacznik natury |

Dane techniczne zachowują trzy historyczne konfiguracje i cel testowy przy Studni Wieczności. Służą do regresji silnika i można je odtworzyć poleceniem `python3 -m tools local-test --version 1`. Uruchomienie przyjmuje ścieżkę zgodnie z opisem poniżej. [Konfiguracja edytora](NARZEDZIA.md#bank-i-przypisania-mechanik)

Zachowania kart i pól składa się z wielokrotnego użytku akcji, parametrów, momentów uruchomienia i warunków z banku. Kod realizuje wspólne operacje. Każde rozszerzenie banku trzeba sprawdzić od zapisu przypisania do wyniku w grze. [Instrukcje projektu](../AGENTS.md#reguły-gry-i-edytor)

Ochrona ekwipunku składa się z momentu „Przed utratą karty”, warunków pola lub zasobu, opcjonalnej tabeli rzutu i akcji „Anuluj bieżącą utratę karty”. Rzut może mieć zmienną liczbę kości, ścian i przedziały wyników. Anulowanie zatrzymuje konkretną stratę, a kolejne skutki pola wykonują się dalej. Rzut Barbarzyńcy i stała ochrona Kija i Sznura korzystają z tego samego zdarzenia. Reakcję można przypisać postaci lub posiadanej karcie.

### Uruchomienie scenariusza technicznego

Scenariusz techniczny uruchamia polecenie `godot --path game -- --local-match /ścieżka/do/scenariusza.json`. Przekazanie błędnej ścieżki lub uszkodzonych danych wyświetla komunikat w menu. Na ekranie wyniku można zacząć kolejną partię z tymi samymi danymi albo wrócić do menu.

| Klucz | Wartość |
| --- | --- |
| `boardImage` | Opcjonalna ścieżka grafiki względem `game/assets/`. Punkty `spaces[].pawn` mają współrzędne `x` i `y` od 0 do 1, liczone od lewego górnego rogu grafiki. |
| `players` | Od dwóch do sześciu wpisów z nazwą gracza `name` i polem startowym `startSpace`. Opcjonalne `initialStats` nadpisują wartości startowe. `setupEffects` wykonują się raz, `turnStartEffects` przy przejęciu każdej tury. |
| `characterPool` | Opcjonalna lista dostępnych w konfiguracji kart postaci. Przy zatwierdzeniu wybrane karty zasilają `players` według kolejności miejsc. |
| `spellDeck` | Opcjonalny identyfikator prywatnej talii używanej do startowego rozdania i uzupełniania zapasu postaci. |
| `firstPlayer` | Indeks gracza otwierającego partię. Pierwszy wpis ma indeks 0. |
| `spaces` | Pola z unikatowym `id`, nazwą `name` i listą `links`. Opcjonalne `description`, `effects`, `progressReward` i `isFinish`. Warunki finału przyjmują progi statystyk w `finishRequirements` oraz identyfikatory kart z ekwipunku w `finishCards`. Obiekt `draw` wskazuje jawną talię `deck` i docelową liczbę kart `slots`. |
| `spaces[].links` | Połączenie ma `destination` i etykietę `direction`. Opcjonalne `continueAs` zmienia etykietę od następnego kroku. `requirements` i `requiredCards` ograniczają dostęp na podstawie statystyk lub kart z ekwipunku. |
| `progressGoal` | Dodatni próg punktów postępu potrzebny do wygrania na polu końcowym. |
| `stats` | Opcjonalna lista statystyk z `id`, `name`, wartością `initial` i granicami `minimum` oraz `maximum`. `useInitialAsMinimum` ustawia dolną granicę według wartości startowej danego gracza. |
| `cards` | Opcjonalna lista definicji z `id`, `name`, `description` i `effects`. Pole `image` wskazuje awers względem `game/assets/`. `collect` przekazuje rozpatrzoną kartę pola do jawnego ekwipunku. `endsEncounter` kończy bieżące badanie i zostawia pozostałe karty na polu. |
| `decks` | Opcjonalna lista talii. Każda ma `id` i kolejność identyfikatorów w `cards`. Powtórzony identyfikator oznacza kolejny egzemplarz. Flagi `shuffle` i `isPrivate` określają tasowanie oraz dostęp z ręki. Wyczerpanie talii ogranicza liczbę dobranych kart do dostępnych. |
| `handLimit` | Opcjonalny obiekt z identyfikatorem statystyki `stat` i listą progów `bands` po `minimum` i `capacity`. Obowiązuje najwyższy osiągnięty próg. Przy nadmiarze gracz odrzuca kartę swojej ręki przed dalszymi akcjami. |
| `playerContest` | Opcjonalna reguła spotkania dwóch graczy na tym samym polu. Zamiast badania pola gracze porównują `stat` z osobnym rzutem każdego z nich. Reguła przyjmuje efekty `onSuccess`, `onFailure` i `onTie`. |

Prototyp daje wybór spośród pól osiągalnych w tylu krokach, ile wypadło oczek. Przy braku trasy udostępnia oddanie tury. Po rozpatrzeniu efektów pola dobiera brakujące karty i rozpatruje je w kolejności dołożenia do pola. Warunek zwycięstwa sprawdza postęp i wszystkie `finishRequirements` po zamknięciu spotkania. Punkty postępu i kolejność dołożenia określają zachowanie scenariusza technicznego. W partii testowej przy Magii 5 obowiązuje limit dwóch zaklęć. Niezależne karty o tym samym numerze zachowują kolejność dołożenia do pola do czasu rozstrzygnięcia reguły ogólnej. [Rozbieżności w instrukcji](ZASADY_ZRODLOWE.md#weryfikacja-rozbieżności)

Karta prywatna ma `handTiming` ustawione na `beforeRoll` lub `afterEncounter`. Opcjonalne `requirements` określa listę progów z polami `stat` i `minimum`. Po zagraniu karta trafia na stos zużytych. Ekran przekazania tury ukrywa rękę, a po przejęciu pokazuje rękę bieżącego gracza.

Efekty pola, karty i gracza mają wspólną strukturę. Każdy efekt wskazuje rodzaj w polu `type`.

| Rodzaj | Parametry i działanie |
| --- | --- |
| `changeStat` | Zmienia `stat` o `amount`. Flaga `otherPlayer` wskazuje statystykę drugiego gracza. |
| `drawHand` | Dobiera do aktywnej ręki do `count` kart z prywatnej talii `deck`. |
| `challenge` | Porównuje `stat` powiększoną o rzut z `target`. Flaga `rollAgainst` dodaje rzut drugiej strony i umożliwia remis. Listy `onSuccess`, `onFailure` i `onTie` zawierają efekty wyniku. |
| `rollTable` | Wykonuje rzut i uruchamia `effects` z pasującego przedziału w `ranges`. Przedziały `minimum`–`maximum` mogą obejmować część wyników od 1 do 6. |
| `conditional` | Sprawdza wszystkie progi `requirements` i wykonuje `onMatch` albo `otherwise`. |
| `choose` | Wyświetla `prompt` i opcje z `options`. Każda ma `label`, `effects` i opcjonalne `requirements`. Flaga `optional` pozwala odmówić. Po wyborze lub odmowie wraca do pozostałych efektów źródła. Jeśli żadna opcja nie spełnia warunków, silnik przechodzi do dalszych efektów. |
| `trade` | Przenosi `giveAmount` z zasobu `give` w zamian za `receiveAmount` zasobu `receive`. Gdy któraś granica uniemożliwia wymianę, oba zasoby zachowują wartość i wykonuje się opcjonalne `onUnavailable`. |
| `winMatch` | Przyznaje zwycięstwo bieżącemu graczowi, domyka źródło efektu i kończy rozpatrywanie. |

`dotnet run --project tests/LocalMatchChecks` sprawdza przejście scenariusza z syntetycznymi danymi oraz obsługę starszego scenariusza z samymi polami.

## Wspólne mechaniki i interakcje

Analiza kart, zdolności postaci i pól plansz korzysta z opracowania instrukcji oraz z tekstów źródłowych. Dla każdego przypadku zapisujemy moment uruchomienia efektu, jego warunek, cel, skutek i odsyłacz do źródła. Niejednoznaczne odczyty i rozbieżności pozostają otwarte do wyjaśnienia. [Zasady ze skanów instrukcji](ZASADY_ZRODLOWE.md)

Bank w `game/assets/mechanics/` definiuje operacje według stałych identyfikatorów. Parametry przyjmują liczby całkowite, wartości logiczne i wartości z zamkniętych list. Parametr z `catalog` dopuszcza również identyfikator istniejącej karty lub pola. `when` określa, przy których wartościach innego parametru pole jest aktywne. API odrzuca parametry spoza aktywnego wariantu.

Uporządkowane akcje kart i pól edytujemy w wybranej wersji SQLite. Przycisk „Eksportuj do Godota” zapisuje przypisania zatwierdzonych kart, postaci i pól w `game/assets/mechanic_assignments.json` razem z ich danymi. Osobny eksport `mechanics --runtime` tworzy JSON w wersji 1 z mapami `cards` i `fields` zawierającymi pełne strukturalnie reguły. Zgodność reguł z tekstem źródłowym podlega ręcznej ocenie. [Eksport i raport](NARZEDZIA.md#bank-i-przypisania-mechanik)

Docelowo silnik wybiera akcje według `trigger` i zachowuje kolejność na liście. Partia testowa tłumaczy obsługiwane przypisania na operacje silnika. Na przykład tabela rzutu z dodawaniem Miecza jest dostępna w banku, a generator reakcji na utratę karty wykonuje obecnie tabele bez korekty sumy. Akcja zagnieżdżona z `in_branch` wykonuje się w wybranym wariancie lub zakresie rzutu. Inny moment w wariancie oznacza efekt aktywowany przez ten wariant na wskazany moment. Warunek jest opcjonalny. `condition.all` wymaga spełnienia wszystkich testów, a `condition.any` przynajmniej jednego. Każdy test zawiera typ i parametry z `game/assets/mechanic_conditions.json`. Przykładowo `resource_min` z `resource=gold` i `amount=3` sprawdza posiadanie trzech sztuk złota przez rozpatrującą postać. `optional=true` daje jej możliwość pominięcia akcji wraz z jej wariantami i przejścia do kolejnej akcji nadrzędnej.

Kuglarz ma opcjonalne `choose_action` z dwoma kierunkami wymiany oraz osobne `discard_source` po wyborze. W każdym kierunku `trade` pobiera `offer_amount` jednostek `offer` i przyznaje `receive_amount` jednostek `receive`. Przyjęto kurs 1 za 1. Przy `quantity=player` gracz wybiera dodatnią liczbę wymian. Koszt i nagrodę mnoży się przez tę samą liczbę. Silnik oferuje wyłącznie wymiany dopuszczalne przez stan posiadania, ograniczenia zasobów i dostępność nagrody. Pobranie kosztu i przyznanie nagrody tworzą jedną operację. Po odmowie karta również trafia na stos użytych.

Przypisania powstały z przeglądu 648 kart i 166 pól. Na przykład „1 Sztuka Złota” i „2 Sztuki Złota” korzystają z `grant_resource` z parametrem `resource=gold`, po którym następuje `discard_source`. W broni podstawowy i dodatkowy warunkowy bonus są osobnymi użyciami `bonus_stat`. Opcjonalne pole `opponent` wskazuje stabilny identyfikator karty lub podtyp wroga. Arondight ma bazowe +1 Miecza i dodatkowe +1 przeciw Wilkołakowi.

Rzut przechowuje w `branches` przedziały domknięte `min`–`max`. Każdy przedział zawiera własną uporządkowaną listę `actions`. Wynik może prowadzić do kolejnego rzutu, jak w Komnatach Jaskini. Parametr `adjustment` pozwala przed odczytem tabeli dodać albo odjąć wskazany parametr postaci. Przy `choose_action` każdy wariant zawiera `label` oraz `actions`. Możliwe są również częściowe tabele. W rzucie z korektą parametr `unmatched` określa skutek wyniku poza tabelą. Wybranie `clamp` wymaga ciągłej tabeli i sprowadza skrajny wynik do najbliższej granicy. Każda akcja ma własny `review_status` z wartością `pending`, `approved` lub `invalid`. Eksport reguł do wykonania pomija całe karty i pola, gdy dowolna akcja, również wewnątrz wariantu, ma status `invalid` lub niekompletną strukturę. Akcje z kompletnymi parametrami mogą trafić do tego eksportu podczas weryfikacji.

Tabela Czarownicy w Osadzie korzysta z korekty społeczności z 2007 r. Przy 1–2 gracz wybiera stratę punktu Miecza lub Magii, przy 3–4 wybiera premię jednego punktu w jednym z tych parametrów, przy 5 dobiera zaklęcie, a przy 6 wizyta kończy się bez skutku. [Ustalenie źródłowe](ZASADY_ZRODLOWE.md#czarownica-w-osadzie)

W Świątyni Tolimana przy wyniku 2 przyjęto odczyt 1 punktu Życia. Przy 12 postać traci po punkcie Życia, Magii i Miecza. Twierdza wymaga 3 sztuk złota przy wyniku 4–5 i 2 przy wyniku 6. Sąd w Wieży przy 6 skazuje na utratę punktu Życia i więzienie do wykupu lub ucieczki. Ofiarny Ołtarz przy wyniku 6 korzysta z utraty Życia według tabeli 2 Jaskini. Rozbieżność z opisem pola odnotowano w opracowaniu źródeł. Karta Charakter służy do oznaczania natury. Zasady karty Wejście do Labiryntu Magów pochodzą z §4–5 instrukcji dodatku. [Zasady źródłowe](ZASADY_ZRODLOWE.md) · [Obsługa banku w edytorze](NARZEDZIA.md#bank-i-przypisania-mechanik)

### Przejścia i kolejność efektów

W materiałach wejściowych przejście bywa częścią ruchu, wynikiem rzutu, skrótem po sprawdzeniu warunku lub efektem z karty. Analiza 117 odwołań między określonymi polami i 10 przypadków z dynamicznym źródłem lub celem potwierdziła odwołania do pól, kart, kręgów i stron instrukcji. Parametry `move`, `relocate`, `pay_cost` i `roll_dice` umożliwiają opis takich sytuacji razem z warunkiem. W przeniesieniu trzeba wskazać, czy po dotarciu następuje badanie pola, osobna czynność, koniec tury czy kontynuacja w kolejnej turze. [Zebrane źródła przejść](../tools/data/board_mechanic_sources.json) · [Przeniesienia i powrót na pole](ZASADY_ZRODLOWE.md#przeniesienia-i-powrót-na-pole)

Przebieg tury, kolejność kart i walki oraz granice czasu działania wynikają z instrukcji i opisu konkretnego efektu. Przy analizie zapisujemy moment rozpoczęcia, jednostkę czasu i warunek wygaśnięcia. Efekt trwający jedną turę i utrata jednej następnej tury mają różny moment rozliczenia. Przeprawa, kolejność kart o równym numerze i cykle przeniesień mają propozycje oczekujące na uzgodnienie. [Źródłowy przebieg tury](ZASADY_ZRODLOWE.md#tura-ruch-i-badanie-pola) · [Weryfikacja rozbieżności](ZASADY_ZRODLOWE.md#weryfikacja-rozbieżności)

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
