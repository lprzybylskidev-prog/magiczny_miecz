# Rozgrywka i mechaniki

Obowiązujące ustalenia o trybach gry, zasadach silnika i funkcjach dostępnych graczom.

## Zakres pierwszej wersji i kolejność trybów

Menu gry lokalnej pozwala skonfigurować od dwóch do sześciu osób przy jednym komputerze, w granicach zatwierdzonej puli postaci. Silnik wykonuje partię w Dolnym Kręgu w próbach .NET. Po rozbudowie gry lokalnej i oprawy dojdą kolejno boty, tryb przez internet i integracja ze Steamem. [Plan prac](PLAN.md)

Pierwszy przegląd objął dwie postacie, Charakter, Kamień, wyposażenie, zaklęcia i Zdarzenia. Następnie opublikowano sześć kolejnych postaci z podstawki wraz z zależnościami. W opracowaniu instrukcji sprawdzamy kolejność czynności i źródła reguł. [Pierwszy dobór wpisów](DECYZJE.md#27-listopada-2026--wstępny-dobór-wpisów-do-przeglądu) · [Przywrócenie puli podstawki](DECYZJE.md#27-listopada-2026--przywrócenie-puli-postaci-podstawki)

### Nowa gra w Dolnym Kręgu

Otwórz `game/project.godot` w Godot .NET, naciśnij **F5** i wybierz **Nowa gra**. Konfiguracja zaczyna się od dwóch pustych miejsc. **Dodaj gracza** pozwala dodać kolejne do limitu sześciu lub wyczerpania puli postaci. Na kafelku wpisz nazwę gracza i naciśnij Enter albo przejdź do kolejnej kontrolki. **Wybierz postać** otwiera listę z podglądem, statystykami, zdolnościami, naturą i polem MGR. Zajęta karta jest oznaczona nazwą gracza. **Losowa postać** na kafelku zapisuje wybór od razu, a na liście pokazuje wynik do zatwierdzenia. **Anuluj** zachowuje aktualny wybór. [Zasady konfiguracji](OPRAWA.md#nazwy-i-wybór-postaci)

`NewGameDraft` przechowuje nazwy, postacie i stabilne identyfikatory miejsc. Silnik dostaje zatwierdzone nazwy i dane wybranych postaci przez `LocalMatchCatalog.CreateMatch(draft)`. Wywołanie wymaga pełnego składu z tej samej migawki katalogu.

**Rozpocznij grę** jest nieaktywne również po obsadzeniu wszystkich miejsc. Poniższe zachowania wykonują próby silnika. Postacie zaczynają na swoich polach MGR. Pierwszego gracza wyznacza losowanie. Kolejność kolejnych tur odpowiada miejscom w konfiguracji. Na wspólnym polu gracz wskazuje, kogo spotyka. Reakcje na zaklęcia przechodzą po kolei do następnych graczy, z ukrytą ręką rzucającego.

Gra wykonuje reguły czternastu pól Dolnego Kręgu. Uroczysko dobiera kartę, a wyprawa do Lasu Błędnych Ogni i przeniesienie do Świątyni Nemed są zablokowane. Pełny finał z Bestią i zasady śmierci postaci są w zakresie rozbudowy.

W Studni Wieczności dobra postać wybiera uleczenie do wartości początkowej albo rzut. Chaotyczna pomija efekt, a zła traci 1 Życie. Posiadany Relikwiarz zapobiega tej stracie u złej postaci oraz stracie dobrej postaci w Czarcim Młynie. Jego właściciel pokonuje wszystkie napotkane demony bez rzutu. [Przyjęta korekta i źródła](ZASADY_ZRODLOWE.md#uroczysko-i-studnia-wieczności)

Przy wyniku 5 w Karczmie cel wskazuje gracz. Po przeniesieniu można rozpatrzyć pole lub spotkać obecną tam postać jeszcze w tej samej turze. W trakcie jednej sekwencji przeniesień gra pomija wcześniej odwiedzone pola. Wynik 6 zachowuje cel ze zwykłego eksportu. Silnik pomija przeniesienie, gdy tego pola brakuje w dostępnej puli. Eksport zgłasza niedostępne pole docelowe i pomija wariant przeprawy z Uroczyska. Reguła przeprawy przy dostępnej trasie wciąż wymaga rozstrzygnięcia. [Gotowość pól](NARZEDZIA.md#gotowość-pól-dolnego-kręgu) · [Przeniesienia i powrót na pole](ZASADY_ZRODLOWE.md#przeniesienia-i-powrót-na-pole)

Płatnerz sprzedaje Miecz za 2 sztuki złota, Sztylet za 3 i Hełm za 1. Miecz i Sztylet dodają po jednym punkcie Miecza w walce po wybraniu danej broni. Płatnerz udostępnia przedmioty wskazane w przypisaniu pola i pobiera je ze wspólnego zapasu Wyposażenia. Zapas uwzględnia egzemplarz z rekordu i dodatkowe skany w `copies`. Przydzielone wyposażenie startowe schodzi z zapasu przed pierwszą turą. Zużyte wyposażenie wraca do zapasu, a zostawiony przedmiot pozostaje na polu. [Instrukcja podstawki, s. 9, §21](../asset_sources/skany/podstawka/instrukcja.pdf#page=9)

### Postacie dostępne w Nowej grze

Standardowy eksport wersji 1 udostępnia osiem postaci z podstawki. Menu i silnik odczytują ich dane z tej samej paczki. [Publikacja i diagnostyka](NARZEDZIA.md#publikacja-danych-partii-5a3)

| Postać | MGR | Zdolności i dane startowe |
| --- | --- | --- |
| Awanturnik | Karczma | Kradzież zaklęcia i wybór wyższego z dwóch rzutów w walce na Miecz. |
| Barbarzyńca | Kurhan | Ponowienie wygranego ataku po skutku innym niż utrata Życia. Reakcje na Bagnach, Urwisku i w Wilczym Parowie zależą od publikacji tych pól. |
| Czarodziej | Studnia Wieczności | Dwa zaklęcia i automatyczne uzupełnianie zapasu według dotychczasowej implementacji. Może pominąć dobrane Spotkania i Nieznajomych oraz Uroczą Diablicę. |
| Demon | Czarci Młyn | Jedno zaklęcie, ignorowanie Demonów, próba odparcia zaklęcia i przejęcie Życia po wygranej walce magicznej z postacią. Udostępnione spotkania postaci używają walki na Miecz. |
| Kapłan | Krąg Mocy | Jedno zaklęcie i egzorcyzm. Przerzut działa przy tabeli oznaczonej jako modlitwa. Takie pola leżą poza Dolnym Kręgiem. |
| Książę | Gród | Pięć sztuk złota, Hełm i Miecz. Może pominąć badanie pola i zostawić dobrane karty zakryte. Odzyskiwanie wyposażenia jest przypisane do Zamku poza Dolnym Kręgiem. |
| Troll | Mroźne Pustkowie | Może pominąć rzut na Kurhanie i w Kręgu Mocy oraz przepędzić pokonaną postać. |
| Zdobywca | Osada | Miecz i Tarcza, wymiana Przyjaciela na Życie i możliwość odebrania dwóch punktów Życia po zwykłej walce. |

Talie zawierają 37 egzemplarzy Zdarzeń oraz pięć egzemplarzy czterech Zaklęć. Zapas Wyposażenia obejmuje 13 egzemplarzy pięciu kart. Maksymalny przydział początkowy w dowolnym składzie to cztery Zaklęcia. Stosy Zdarzeń i Zaklęć są tasowane osobno. Po wyczerpaniu stosu Zaklęć silnik tasuje odłożone zaklęcia i używa ich ponownie. Zdarzenia w tej wersji zachowują dotychczasową zasadę odkładania na osobny stos zużytych. Znaczniki natury i stanu, pionki oraz rewersy pozostają poza taliami.

### Karty testowe podstawki

Poniższe 26 kart ma w katalogu status „Zatwierdzona” zgodnie z decyzją właściciela. Zatwierdzono także przypisania tych kart, w tym akcje wewnątrz tabel i wyborów.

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

Dane historycznej partii testowej z celem przy Studni Wieczności są zapisane w katalogu prób. Służą do regresji silnika. [Konfiguracja edytora](NARZEDZIA.md#bank-i-przypisania-mechanik)

Zachowania kart i pól składa się z wielokrotnego użytku akcji, parametrów, momentów uruchomienia i warunków z banku. Kod realizuje wspólne operacje. Każde rozszerzenie banku trzeba sprawdzić od zapisu przypisania do wyniku w grze. [Instrukcje projektu](../AGENTS.md#reguły-gry-i-edytor)

Ochrona ekwipunku składa się z momentu „Przed utratą karty”, warunków pola lub zasobu, opcjonalnej tabeli rzutu i akcji „Anuluj bieżącą utratę karty”. Rzut może mieć zmienną liczbę kości, ścian i przedziały wyników. Anulowanie zatrzymuje konkretną stratę, a kolejne skutki pola wykonują się dalej. Rzut Barbarzyńcy i stała ochrona Kija i Sznura korzystają z tego samego zdarzenia. Reakcję można przypisać postaci lub posiadanej karcie.

### Uruchomienie scenariusza technicznego

Scenariusz techniczny sprawdza polecenie `dotnet run --project tests/LocalMatchChecks -- tests/LocalMatchChecks/fixtures/stage5_base.json`. Dla Dolnego Kręgu użyj `dotnet run --project tests/LocalMatchChecks -- --lower-ring tests/LocalMatchChecks/fixtures/dolny_krag.json`.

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
| `choose` | Udostępnia semantyczną decyzję z opcjami wskazywanymi po `id`. Opcja ma `effects` i może mieć `requirements`. Flaga `optional` pozwala odmówić. Po wyborze lub odmowie wraca do pozostałych efektów źródła. Jeśli żadna opcja nie spełnia warunków, silnik przechodzi do dalszych efektów. |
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

Rzut przechowuje w `branches` przedziały domknięte `min`–`max`. Każdy przedział zawiera własną uporządkowaną listę `actions`. Wynik może prowadzić do kolejnego rzutu, jak w Komnatach Jaskini. Parametr `adjustment` pozwala przed odczytem tabeli dodać albo odjąć wskazany parametr postaci. Przy `choose_action` każdy wariant zawiera `id` oraz `actions`. Możliwe są również częściowe tabele. W rzucie z korektą parametr `unmatched` określa skutek wyniku poza tabelą. Wybranie `clamp` wymaga ciągłej tabeli i sprowadza skrajny wynik do najbliższej granicy. Każda akcja ma własny `review_status` z wartością `pending`, `approved` lub `invalid`. Eksport reguł do wykonania pomija całe karty i pola, gdy dowolna akcja, również wewnątrz wariantu, ma status `invalid` lub niekompletną strukturę. Akcje z kompletnymi parametrami mogą trafić do tego eksportu podczas weryfikacji.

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
| Koniec partii | `win_game` | Spełnienie warunku finału kończy partię i udostępnia zwycięzcę w stanie silnika. |

## Założenia silnika po refaktoryzacji

Poniżej opisano kontrakt silnika po 5A. Menu uruchamia się według instrukcji „Nowa gra”, a scenariusze techniczne służą regresjom w .NET. [Plan i kryteria](PLAN.md#5a-refaktoryzacja-architektury-gry-lokalnej)

### Dane i wykonanie reguł

- Istniejący edytor definiuje zawartość i zachowania. Zatwierdzony eksport dostarcza komplet danych, z którego silnik oraz konfiguracja graczy wyznaczają dostępną zawartość. Kod silnika obsługuje wspólne reguły, np. przebieg tury i limit zaklęć. Konkretne zachowania kart, postaci i pól wynikają z przypisań, także w adapterach i narzędziach. Identyfikatory mogą wiązać dane, np. cel przeniesienia, bez wiązania kodu z konkretną kartą lub polem.
- Wykonanie przypisań zachowuje identyfikatory operacji, typowane parametry, momenty, kolejność, warunki `all` i `any`, opcjonalność, wybory gracza i zagnieżdżone akcje. Uwzględnia tabele rzutów, w tym zakresy, korekty i zachowanie poza tabelą, zdarzenia reakcji oraz kontekst celu i źródła. Zakres implementacji wynika z zaakceptowanej zawartości. Rozszerzenia banku służą wielokrotnemu użyciu i wymagają zapisu w edytorze, walidacji, wykonania i syntetycznej próby.
- Kolejność rozpatrywania pól, kart, walki i pozostałych efektów wynika z istniejącego modelu oraz opracowania zasad. Szczegóły zachowane z dotychczasowych testów, takie jak reakcje na utratę karty, dodatkowy ruch, usługi pól i startowe zdolności postaci, podlegają regresji. Wątpliwości źródłowe rozpatrujemy według procedury projektu. [Reguły i rozbieżności](ZASADY_ZRODLOWE.md)
- Silnik wyznacza legalne akcje i cele na podstawie aktualnego stanu, pozycji, rzutu lub aktywnej mechaniki, tras i warunków. Uwzględnia znaczenie `start`, `end`, `two_way`, `kind`, `roll` i `direction` z edytora, a przejścia wykonywane przez przypisania pozostają operacjami banku. Wszystkie operacje zmiany pozycji egzekwują dostępność celu. Pierwszy zakres to 14 przygotowanych pól Dolnego Kręgu. Zależności od pozostałych obszarów trzeba ocenić na podstawie danych i zasad, z jawną diagnostyką konfiguracji, których silnik nie wykona. [Format planszy i tras](ZASOBY.md#plansze-i-definicje-pól)
- Skład talii, pula wyposażenia i pozostałe zasoby wynikają z przeznaczenia kart, typów, podtypów, zestawów, kopii i zasad. Pozycje startowe, statystyki, natura, efekty startowe i kolejność rozpatrywania pochodzą z istniejących danych oraz reguł. Rekordy pionków i rewersów służą do odczytu grafik. Wykorzystać `MatchDecks` i zachować zasady dobierania, tasowania, odrzucania oraz ponownego użycia. Brakującą wartość najpierw sprawdzić w istniejących danych i regułach, a dopiero potem rozważać rozszerzenie schematu.

### Inicjalizacja i źródła losowości

- Inicjalizacja bez GUI odczytuje spójną paczkę, sprawdza konfigurację, przygotowuje postacie, pozycje, zasoby, talie, reguły i źródło losowości, a następnie tworzy stan początkowy `LocalMatch`. Użyteczne modele wewnętrzne mogą być zasilane danymi przygotowanymi podczas standardowego eksportu albo przy odczycie. Wybór miejsca konwersji pozostaje otwarty do audytu.
- Błędy wymaganych danych, zależności i obsługi mechanik oraz niepoprawna konfiguracja powinny dać odpowiedź z kontekstem karty, postaci, pola lub przypisania. Poprawna, niewykonywalna dziś reguła wymaga obsługi lub jawnego wskazania braku. Trwająca partia zachowuje użyty zestaw danych, a kolejna widzi nowy eksport. Pełne zapisy i odtwarzanie stanu pozostają późniejszym etapem.
- Produkcyjna losowość obejmuje rzuty ruchu, walki i efektów, tasowanie, losowanie postaci i inne losowe wybory. Modyfikowanie lub wybór wyniku, ponowny rzut i wymuszony ruch mogą wynikać z prawidłowych reguł. W `tests/` można wstrzykiwać źródło losowości, ustalać wyniki, ziarna i kolejność kart oraz tworzyć syntetyczne stany, karty, plansze i postacie. Scenariusze demonstracyjne oraz ich listy i ścieżki uruchomienia zostaną wycofane z normalnej gry.

### Audyt generatorów 5A.1

W chwili audytu obie komendy `local-test` były dostępne w pakiecie Pythona. `export_scenario` pobiera migawkę SQLite, sprawdza bank i zapisuje model silnika z obrazami odwołującymi się do archiwum wybranej wersji. Domyślne pliki docelowe były pod `game/assets/scenarios/`. Ten obieg omija filtrowanie gotowej zawartości przez standardowy eksport. [Porównanie rekordów i stan ocen](NARZEDZIA.md#punkt-odniesienia-5a1)

| Miejsce | Obecna konwersja | Przeznaczenie w kolejnych krokach |
| --- | --- | --- |
| `local_test.py` → `LocalTestScenario`, `data/local_test_cards.json` | Lista 26 jawnie wskazanych ID. Przekłada kategorie i przypisania na konkretne efekty, reakcje i flagi `CardSetup`, m.in. walki, bonusy, utratę kart, pulę życia, przemianę, dobieranie i reakcje na zaklęcia. Buduje 57 pól i tylko wybrane instrukcje. Modeluje kierunki przez kolejność końców tras oraz wyjątki Kamiennego Mostu i Magicznych Wrót. | Pokryć dotychczasowe interpretacje testami. Użyć danych, klas efektów i zachowań rdzenia w nowej ścieżce zgodnie z rzeczywistymi przypisaniami. Wyjątki potrzebne do prób mogą zostać w danych testowych. |
| `local_game.py` → `LowerRingScenario(LocalTestScenario)`, `data/local_game_cards.json` | Dołącza sześć postaci i pięć kart przez listę oraz trzy dalsze karty wyposażenia z przypisań. Ogranicza pola do `dolny_krag`, normalizuje punkt pionka dzieląc go przez wymiary obrazu, tworzy linki `forward` i `backward`. Tłumaczy m.in. tabele rzutu, warianty, warunki natury, leczenie, handel i funkcje zaklęć. Filtruje przeprawę i przeniesienie poza krąg. | Standardowy eksport zachowuje planszę, obszary, geometrię, trasy, karty i przypisania. Zabezpieczyć konwersje i pokryć ich odpowiedniki ogólną adaptacją oraz testami danych. Szczegółowe miejsce adaptacji rozstrzygamy w 5A.3. |
| `local_test.py:player`, `local_characters.py:CharacterRules` | Przekłada MGR, Miecz, Magię i naturę. Kompiluje zasoby startowe, wybór wyposażenia, odzyskiwanie karty, rezerwę zaklęć, odporność, ignorowanie spotkań, egzorcyzm, przerzut, wybór łupów i inne reakcje. Warunki pól i część zdolności są tłumaczone w metodzie bazowej. `compile_trial` projektuje wyniki tabeli na przedziały sukcesu. | Zabezpieczyć działające konwersje i przenieść inicjalizację postaci oraz egzekwowanie wspólnych zasad do ścieżki bez GUI. Zachować warunki, momenty, kolejność i zależności startowe z danych. |
| Talie i reguły startu | `match_data` ustawia startowego gracza, Życie 4, Złoto 1, walkę między graczami, limit zaklęć oraz talie. „Nowa gra” tasuje Zdarzenia i Zaklęcia, recykling włącza dla Zaklęć, a wyposażenie zbiera z usług pól i zdolności startowych. Do `MatchSetup.Players` trafiają początkowo dwie pierwsze postacie, podczas gdy konfiguracja korzysta z ośmiu w `CharacterPool`. | Zasady tur, zasobów i talii przypisać rdzeniowi i inicjalizacji, z wykorzystaniem `MatchDecks`. Pula i kopie wynikają z opublikowanych danych i zasad. Konfiguracja graczy przekazuje docelowy skład. |
| Założenia techniczne | Pula 26 i rozszerzenie do 40 są ręcznym wyborem. `stage5_base` dokłada cel postępu i Studnię jako pole zakończenia, warianty pozycji i wyposażenia, stały ruch na Moście oraz początkowe karty i odwrócony stos Zaklęć. `dolny_krag` dziedziczy format celu z `progressGoal=1`, ale nie ma `isFinish`. | Zachować cele, warianty i ustawiane rzuty dla testów. Produkcyjna partia ma opierać się na katalogu i wspólnych regułach. Finał należy do rozbudowy. |

Kompilatory obsługują określone kombinacje i potrafią zawęzić albo pominąć fragment poprawnego przypisania. Przykłady to obsługa głównie warunków natury w `field_action`, wybranych warunków `all` w zdolnościach postaci, zwężenie zagnieżdżonego wyboru Arondighta do listy premii oraz przyjęcie dla Hełmu tabeli sukcesów odczytanej z gałęzi bez zachowania całego zdarzenia. `compile_roll_table` przyjmuje określone parametry i ograniczenia. Walidacja banku sama nie dowodzi równoważności. Przed wycofaniem generatorów warto zabezpieczyć szczególnie zagnieżdżone wybory, warunki, reakcje i gałęzie zależne od dostępności, razem z diagnostyką niewykonywalnych kombinacji. [Inwentaryzacja zależności](NARZEDZIA.md#dolny-krąg-i-zależności-pól)

### Mapa punktów wejścia silnika 5A.1

Stan sprzed wycofania prototypu. [Stan po 5A.2](#silnik-i-konfiguracja-po-5a2)

- `project.godot` ładuje `scenes/bootstrap.tscn` i autoload `DisplaySettings`. `Bootstrap.OpenNewGame` wczytuje na stałe `res://assets/scenarios/dolny_krag.json`, konstruuje próbny `LocalMatch` do walidacji i otwiera szkic składu. `Bootstrap.NewGame` tworzy programowo miejsca, wybór i podgląd postaci. „Rozpocznij grę” podstawia wybranych graczy i wywołuje `Render`. `--local-match` wchodzi przez `LoadScenario` i może od razu uruchomić oba scenariusze albo dowolny zgodny plik JSON. `ReadScenario` używa JSON z odrzucaniem nieznanych pól. Zwykłe pliki `cards.json`, `boards.json` i `mechanic_assignments.json` nie są wejściem tego kodu.
- `Gameplay/MatchSetup.cs` opisuje `BoardSpace`, `BoardLink`, `LocalPlayer`, `CardSetup`, `DeckSetup` i warianty `MatchEffect`. `MatchRules` waliduje i zamraża reguły oraz liczy statystyki, wymagania i limity. `MatchDecks` obsługuje dostępne karty, odłożenia, powrót i recykling. `LocalMatch` waliduje i przechowuje stan, wystawia fazę, graczy, cele ruchu, dostępną rękę, spotkania i wybory oraz wykonuje intencje od `AcceptTurn` po `EndTurn`. `LocalMatch.CharacterRules` rozpatruje zdolności i reakcje. Kod w `Gameplay/` jest używany bez Godota przez projekt .NET.
- Rzut ruchu przekazuje `Bootstrap.CreateMatch`, a niestandardowe kości i talie domyślnie korzystają z `Random.Shared`. Testy podstawiają kontrolowane wyniki i ziarna. Losowość nie zmienia zadeklarowanej kolejności talii, gdy jej dane wyłączają tasowanie.
- `Bootstrap.Render` buduje stary HUD, panel tury i wynik. `ShowTurnAction` oraz `ShowHand` przekładają fazy, dostępne decyzje i indeksy wyboru na kontrolki i wywołania `LocalMatch`. `MatchBoard` rysuje planszę, cel, dostępne ruchy i pozycje graczy z `MatchSetup` i stanu silnika. Przy usuwaniu widoku trzeba zabezpieczyć wywołania i odczyty stanu w próbach bez GUI, szczególnie wybory z kolejką reakcji, widoczność rąk i rewanż. Geometrię oraz pochodzenie grafik przejmuje katalog. [Wyświetlanie i regresje interfejsu](OPRAWA.md#audyt-interfejsu-5a1)

### Silnik i konfiguracja po 5A.2

- [MatchSetupJson](../game/scripts/Gameplay/MatchSetupJson.cs) odczytuje ten sam format dla Godota i prób .NET. Odrzuca nieznane właściwości, a typ zagnieżdżonej akcji może występować w dowolnym miejscu obiektu JSON.
- [NewGameDraft](../game/scripts/Gameplay/NewGameDraft.cs) odpowiada za przydział postaci, kolejność, dostępność miejsc i gotowość składu. Próby inicjalizacji przekazują jego wynik jako `MatchSetup.Players`. Silnik udostępnia fazę, ruchy, decyzje, reakcje, widoczną rękę i wynik przez `LocalMatch`. Ponowna inicjalizacja z tego samego opisu tworzy odrębny stan.
- W chwili zamknięcia 5A.2 generatory dostarczały dane dla prób silnika i konfiguracji postaci. W 5A.3 odczyt zastąpiła zatwierdzona paczka. [Weryfikacja danych generatorów](NARZEDZIA.md#konwersje-zabezpieczone-w-5a2)

### Inicjalizacja z katalogu po 5A.3

`LocalMatchCatalog.Read` odczytuje migawkę wykonawczą z numerem formatu, wersją, rewizją i listą problemów. Ta sama pula zasila wybór postaci i `CreateMatch`. Metoda przyjmuje od dwóch do sześciu unikatowych ID w kolejności miejsc, sprawdza dostępność i tworzy `LocalMatch`. Dane, pozycje, ręce i talie są odrębne dla każdej inicjalizacji. Pierwszy gracz, tasowanie i rzuty korzystają z losowości procesu. Próby mogą przekazać źródło losowości i wyniki kości. [Wejście silnika](../game/scripts/Gameplay/LocalMatchCatalog.cs) · [Próby integracyjne](../tests/LocalMatchChecks/CatalogChecks.cs)

```csharp
var catalog = LocalMatchCatalog.Read(File.ReadAllText(path));
var match = catalog.CreateMatch(catalog.CharacterIds.Take(2).ToArray());
match.AcceptTurn();
match.RollForMovement();
```

Zwykły ruch podąża tyle kroków w wybranym kierunku, ile wskazuje kość. Trasy z wynikiem kości jako warunkiem wyznaczają jeden krok, także przez krawędź planszy. W tym trybie rzut 5 pozwala zbadać obecne pole, a 6 wybrać dostępny kierunek. Ruch, przeniesienia i przepędzenie wymagają dostępnego celu. Pula pól wynika z eksportu. Wybory, odmowa, tabele rzutów i warunki natury są wykonywane także w zagnieżdżeniach. Dobierając zaklęcie z Chochlikiem, gracz może dobrać zwyczajnie albo użyć zdolności wyboru. [Format tras](ZASOBY.md#plansze-i-definicje-pól)

Eksport wskazuje niedostępność tras z Uroczyska i Karczmy, reakcji Barbarzyńcy i Kija i Sznura poza Dolnym Kręgiem oraz przypisań Czarodziejskiej Kości do pułapek i rzutów przy dalszych polach. Przeprawa po udostępnieniu celu, niektóre kombinacje momentów i warunków i reguły dodatków wymagają dalszej obsługi. Pełny finał i zasady śmierci pozostają w rozbudowie. [Rozbieżności źródłowe](ZASADY_ZRODLOWE.md#uroczysko-i-studnia-wieczności)

### API dla przyszłego ekranu partii

Nawigacja po 5A zapamiętuje treść migawki i szkic. Przy podłączaniu startu użyj `LocalMatchCatalog.Read(json)`, następnie `CreateDraft()` i zachowaj instancję katalogu razem ze szkicem. Po obsadzeniu miejsc `CreateMatch(draft)` tworzy silnik z nazwami, ID postaci i kolejnością z tego szkicu. Obie metody są dostępne wewnątrz projektu gry. Bez GUI publiczne `CreateMatch(characterIds)` przyjmuje wybrane ID i używa domyślnych nazw z katalogu. Przykład powyżej korzysta z tego wejścia. `Diagnostics` podaje problemy publikacji, a odczyt i start zgłaszają odpowiednio błędny JSON lub niedostępny albo niespójny skład. [Katalog i inicjalizacja](../game/scripts/Gameplay/LocalMatchCatalog.cs) · [Konfiguracja graczy](../game/scripts/Gameplay/NewGameDraft.cs)

| Zadanie widoku | Odczyt | Intencja przekazywana do silnika |
| --- | --- | --- |
| Tura i pozycje | `Phase`, `ActivePlayerIndex`, `Players`, `CurrentSpace`, `LastRoll` i `Winner` | `AcceptTurn()`, `RollForMovement()`, `MoveTo(id)` dla pola z `Destinations`, `EndTurn()` |
| Pole i spotkanie | `CurrentSpace`, `EncounterPlayers`, `NextEncounter`, `OtherEncounterCards`, `CanSkipFieldFaceDown` | `ResolveSpace()`, `MeetOtherPlayer(index)`, `ResolveEncounter()`, `SkipFieldFaceDown()` |
| Decyzje | `Decision`, `SaleOptions`, `CompanionLifeOptions`, `EquipmentRecoveryOptions` | `ChooseOption(id)`, `SkipChoice()`, `SellItem(index)`, `ExchangeCompanionForLife(index)`, `RecoverEquipment(index)` |
| Zaklęcia i ręka | `VisibleHand`, `HandCapacity`, `MustDiscard`, `CanStealSpellFrom(index)` oraz w fazie `SpellReaction` także `ReactionPlayer`, `HasAcceptedReaction`, `MayCounter` i `MayResistSpell` | `PlayHandCard(index)`, `DiscardExcessCard(index)`, `StealSpell(index)`, `AcceptSpellReaction()`, `ResolveSpellReaction(counter)`, `TryResistSpell()` |
| Wynik operacji | `LastChallenge` zawiera m.in. statystykę, rzuty i wynik. `Automatic` oznacza rozstrzygnięcie wygenerowanego starcia bez rzutu. `LastTableRoll`, `SpellDefenseRoll`, `Decks` i `AlignmentMarker(index)` uzupełniają stan. | Po każdej intencji odczytaj bieżący stan. |

Metody działają synchronicznie. Aktualizuj akcje po każdej zmianie i przekazuj ID opcji z bieżącej decyzji. `Decision` udostępnia rodzaj, źródło, uczestnika, możliwość odmowy i dostępne opcje. Cele, wartości, wymagania i skutki zależą od rodzaju decyzji. Koszty wymiany i zakupu są w efektach opcji. Identyfikator wariantu katalogowego jest przypisany w źródle. Opcje tworzone w trakcie partii obowiązują w obrębie bieżącej decyzji. Prezentacja pobiera podpis wariantu po identyfikatorze rekordu i opcji z sekcji `choiceCaptions` migawki. Odrębne akcje ekwipunku wskazują identyfikator karty i pozycję. `ReactionPlayer` zwraca indeks bieżącego uczestnika reakcji, a znacznik natury zwraca ID karty, naturę i stronę. `StatusCardId` wskazuje kartę widocznego stanu, a `Status` przekazuje identyfikator z przypisania. Starsze migawki mogą zawierać samą kartę stanu. [Modele decyzji](../game/scripts/Gameplay/MatchDecision.cs) · [Opisy decyzji](../game/scripts/Presentation/DecisionText.cs)

`VisibleHand` jest puste podczas przekazania tury, reakcji i po wyniku. Silnik sprawdza fazy, zajęte decyzje i poprawność przekazanych celów. [Kod tury, decyzji i reakcji](../game/scripts/Gameplay/LocalMatch.cs) · [Komponenty silnika](#odpowiedzialności-komponentów-silnika)

`CardView` przekazuje ID, nazwę i opis, a `HandCardView` nazwę, opis i dostępność zagrania. Definicje i ścieżki grafik pozostają w `MatchSetup` wewnątrz paczki. W 5B trzeba udostępnić z tej samej migawki odczyt pełnej geometrii planszy i powiązań grafik, w tym identyfikację kart ręki i postaci graczy. Aktualne API przedstawia wyniki przez właściwości. Uporządkowany strumień operacji dla animacji i pełna lista legalnych intencji są do zaprojektowania w 5B wraz z integracją przycisku startu. [Modele danych](../game/scripts/Gameplay/MatchSetup.cs) · [Modele kart i talii](../game/scripts/Gameplay/MatchDecks.cs) · [Plan 5B](PLAN.md#5b-docelowy-ekran-rozgrywki-lokalnej)

### Odpowiedzialności komponentów silnika

| Komponent | Odpowiedzialność |
| --- | --- |
| `LocalMatchCatalog`, `NewGameDraft`, `MatchInitialization` | Odczyt jednej migawki, skład, sprawdzenie powiązań, przygotowanie definicji, wyposażenia startowego i talii. |
| `MatchSetup`, `MatchEffect`, `EffectDefinitions`, `MatchRules` | Opis danych, walidacja i kopiowanie drzew efektów oraz obliczenia statystyk, wymian i pojemności ręki. Typy wewnętrzne wznowień są w `EffectContinuations.cs`. |
| `LocalMatch` | API intencji i odczytu, strażnicy faz, kolejność i pomijanie tur, przejścia pomiędzy ruchem, polem, spotkaniem i reakcją, warunek końca partii. |
| `MatchPlayers` | Jedyny zapis pozycji, postępu, natury, statystyk, ekwipunku oraz statusów uczestnika i ich czasu. Widoki stanu udostępnia jako rekordy z kolekcjami tylko do odczytu. |
| `BoardNavigation` i `FieldEncounters` | Obliczanie tras i celów ruchu z dostarczonych danych. Kolejka spotkania, karty na polach, odkrycie, zapas, dobieranie, połączenie wrogów i rozliczenie źródła należą do spotkań. |
| `EffectSequence` i `EffectComposition` | Stos, wybór, wznowienie i callback zakończenia. Kompozycja układa ramki dzieci grupy, warunku i wyboru adresata. Lista warunków `all` lub `any` przechowuje jedną gałąź wykonania. Cele obszaru wynikają z planszy i obszaru podmiotu ramki. Stan kart sprawdza ekwipunek i rękę rozpatrywanej postaci. |
| `MatchDecision` i `DecisionText` | Semantyczny widok dostępnych opcji i polskie opisy do wyświetlenia. Podpisy historyczne rozwiązuje prezentacja według źródła i ID opcji. |
| `OpponentGroups` | Sprawdzenie i utrwalenie członkostw przy inicjalizacji partii. `FieldEncounters` i `MatchCombat` korzystają z tego samego dopasowania grup z migawki. |
| `MatchDice` i `MatchCombat` | Losowanie, dostosowanie wyniku tabeli i jej gałąź. Walka wybiera zasady rzutu, rozlicza starcie, ochronę przed stratą i łup przez operacje uczestników. |
| `MatchInventory`, `MatchSpells`, `MatchDeck` | Handel, odzyskanie i reakcja na utratę. Ręce, rezerwy, dobieranie i kolejka odpowiedzi na zaklęcie. Każda talia odpowiada za swój stos oraz odłożenia. |

`EffectSequence` zapisuje w każdej ramce efekt, opcjonalnego uczestnika i opcjonalny egzemplarz karty. Dzieci wchodzą na stos w odwrotnej kolejności, więc wykonują się zgodnie z przypisaniem. Indeks opcji odpowiada pierwotnej liście. Dostępność jest sprawdzana dla kontekstu decyzji także przy wyborze, a odroczone czynności reakcji są typowanymi efektami. Wykonawcy kolejkują następne ramki lub zgłaszają wstrzymanie. Koordynator uruchamia kontynuację odpowiedniej fazy, m.in. po zmianie miejsca lub reakcji na zaklęcie.

Kierunek zależności biegnie od punktu wejścia do wykonawców i właścicieli stanu. Walka, wyposażenie, spotkania i zaklęcia proszą model uczestników o zmianę zasobów. Modele domenowe przyjmują tylko dane i operacje używane w danej odpowiedzialności. Nową sekcję wybierz na podstawie właściciela stanu i kolejności operacji. Przypisania edytora nadal określają moment, cel, warunek i konsekwencje. [Kontrakt banku](../AGENTS.md#kontrakt-zmiany-banku-mechanik) · [Testy komponentów](../tests/LocalMatchChecks/ComponentChecks.cs)

## Fanowskie rozszerzenia

Rozszerzenie będzie mogło dodawać karty, postacie i plansze jako paczkę plików JSON i grafik. Autor moda będzie składać ich zachowanie z dostępnych efektów, warunków i wyborów. Zachowania wykraczające poza ten zestaw mogą wymagać rozszerzenia silnika.

Możliwość tworzenia przez graczy własnych efektów rozważymy na końcu, po uruchomieniu podstawowego systemu modów. Najpierw sprawdzimy konkretne przypadki, których nie da się wygodnie opisać gotowymi elementami. Jedna z opcji to zapisanie kombinacji istniejących efektów pod własną nazwą i używanie jej na wielu kartach. Zakres tej funkcji pozostaje do ustalenia.

## Tryb deweloperski

Poniższy zakres pozostaje planem po refaktoryzacji. W etapie 5A kontrolowane przebiegi służą testom. Sposób udostępnienia późniejszych narzędzi deweloperskich wymaga doprecyzowania z zachowaniem normalnej inicjalizacji partii. [Plan trybu deweloperskiego](PLAN.md#6-tryb-deweloperski)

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

## Kompozycja mechanik po 5A

Karty spotkań i pola używają wspólnego kompilatora akcji. Tabela, wybór i grupa zawierają uporządkowane akcje. Grupa wiąże wskazaną postać albo egzemplarz karty na czas wykonania, także po wyborze gracza. Przeniesienie zleca czynności po rzeczywistym dotarciu. Reakcja na utratę obejmuje najbliższą rozpatrywaną stratę. Stan czasowy przechowuje znacznik, czas i ograniczenia. Czynności jednorazowe karty stanu wykonują się według kolejności przypisań. [Raport i granice obsługi](BANK_MECHANIK.md)

## Dane ruchu i tabel rzutów

Nawigacja wybiera cele w ruchu krokowym, przechodząc po połączeniach zachowujących kierunek, i dodaje cele odpowiadające wynikowi na połączeniach zależnych od rzutu. Każda opublikowana trasa ma własny kierunek i opcjonalny wynik. Jeżeli pole ma skonfigurowany wynik ponownego badania, taki rzut prowadzi do bieżącego pola. Wynik wyboru udostępnia wszystkie dostępne trasy zależne od rzutu. Wymagania zasobów i ekwipunku nadal filtrują cele.

Tabela rzutu korzysta z sumy kości i ewentualnej korekty parametrem postaci. Niepokrywające się przedziały wskazują sekwencje do wykonania. Zwykła tabela opisuje całą dziedzinę lub określa zachowanie poza przedziałami. Jawny brak efektu pozwala zostawić dowolne luki. Ograniczenie do skrajnych wartości wymaga ciągłej tabeli. Decyzje i reakcje związane z konkretnymi okolicznościami rzutu pozostają obsługiwane przez komponent kości. [Zmiany i próby](AUDYT_EDYTORA_PRZED_5B.md)


## Warunki walki, cele zaklęć i stan postaci

Silnik ocenia dostępność wyposażenia przed rzutem. Sprawdza parametr starcia, selektor przeciwnika i warunki całego wariantu względem postaci używającej wyposażenia. Następnie filtruje poszczególne premie według ich własnych selektorów i warunków. Wariant bez dostępnych premii znika. Gdy żaden wariant ani zdolność rzutu nie wymaga wyboru, następuje zwykłe starcie. Po wybraniu wyposażenia odmowa pojedynczej dobrowolnej premii wznawia rozpatrywanie kolejnych premii.

Przy zaklęciu odrzucającym albo przenoszącym kartę zdarzenia opcjonalność wyboru wynika z przypisania danego momentu. W przeniesieniu karty ta sama zasada obejmuje wskazanie zdarzenia i pola docelowego. Pole musi leżeć na tej samej planszy i w tym samym obszarze. Odmowa pozostawia kartę w ręce i zachowuje fazę tury. Wybranie wszystkich celów rozpoczyna reakcję na zaklęcie.

Stan na określoną liczbę tur można nałożyć na rozpatrywaną postać, wskazaną postać, uczestników obszaru lub wszystkich graczy. Ograniczenia pochodzą z przypisań karty stanu. Silnik odlicza tury adresata oraz przechowuje identyfikator stanu i kartę osobno dla każdego gracza. [Próby odbioru](AUDYT_EDYTORA_PRZED_5B.md#odbiór-końcowy-przed-5b)

## Widok partii i planowanie w 5B

`LocalMatch` udostępnia widok `MatchPerspective` z numerem rundy, adresatem decyzji oraz dozwolonymi intencjami i celami. `LocalMatchSession` tworzy widok po przekazaniu kontroli. Akceptuje tylko obiekt akcji z bieżącego widoku, po czym odświeża go jednym odczytem. Ruch zachowuje ścieżkę wybraną przez nawigację domenową i emituje ją w zdarzeniu. Obowiązkowe, jednoznaczne badanie silnik może wykonać automatycznie, kiedy sam jest gotów i nie udostępnia alternatywnej akcji.

Widok otrzymuje awersy własnej ręki podczas własnej kontroli, a dla cudzej ręki wyłącznie rewersy. Zdarzenia prywatne dobierania, kradzieży zaklęć oraz kolejki są filtrowane według właściciela przed wyświetleniem. Zdarzenie rozegranego, jawnego zaklęcia może wskazać jego kartę. Jawność jest sprawdzana w `MatchPerspectiveChecks`, który czyta dane bez Godota.

Plan opcjonalnej zdolności spotkania wskazuje przypisanie bieżącej postaci. Czeka na pierwszą sytuację, w której zwykła reguła zaoferowałaby tę zdolność. Wtedy rozstrzyga jej przyjęcie i korzysta z istniejącego wykonania. Pozostałe decyzje zachowują kolejność wynikającą z mechanik. Do tego momentu właściciel może usunąć plan z prywatnej kolejki. [Próby na różnych źródłach](ETAP_5B.md#planowanie-zdolności-postaci)

`MatchPerspective` przekazuje identyfikator egzemplarza jawnej karty w ekwipunku oraz własnej odkrytej ręce. Panel wykorzystuje go do odtworzenia zaznaczenia po zmianie indeksu karty. Powiadomienia odczytują nowe zdarzenia publiczne i nieodebrane zdarzenia prywatne bieżącej perspektywy. Po ruchu kolejka animacji nadal korzysta z bieżącego pakietu zdarzeń. [Próby w Godocie](ETAP_5B.md#ekwipunek-i-powiadomienia)

`MatchPlans` zachowuje właściciela, źródłowy egzemplarz karty, operację, cel i oczekiwane okno. Aktualne możliwości obejmują zaklęcie w otwarciu własnej tury, legalną wymianę z ekwipunku i kontrę na zaklęcie wskazanego gracza. W momencie wykonania silnik sprawdza źródło, fazę, warunek i cel przy użyciu reguł bieżącej akcji. Anulowanie na żądanie oraz anulowanie po ponownej walidacji usuwają akcję i zapisują prywatne zdarzenie z przyczyną. [Weryfikacja i granice](ETAP_5B.md)
