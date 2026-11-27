# Rejestr decyzji

Każdy nowy wpis zawiera datę, zakres, uzgodnioną decyzję, powód lub skutek oraz link do bieżącego ustalenia. Przy zmianie koncepcji dopisujemy nowy wpis i wskazujemy decyzję, którą zastępuje. Poniższe wpisy porządkują ustalenia podjęte do 26 listopada 2026.

## 27 listopada 2026 — zawartość pierwszej partii

**Zmiana.** Plan zakładał dobór postaci i kart na początku etapu 5. Właściciel przygotuje i przekaże dwie postacie oraz co najmniej dwie karty każdego typu z podstawki po przygotowaniu kodu. Podczas pracy odniesieniem dla przebiegu zasad jest opracowanie instrukcji. Właściciel rozstrzyga wątpliwości przed wdrożeniem danej reguły. [Bieżące ustalenia](ROZGRYWKA.md#zakres-pierwszej-wersji-i-kolejność-trybów)

## 27 listopada 2026 — wstępny dobór wpisów do przeglądu

**Zmiana.** Właściciel przekazał wstępny dobór Codexowi i wskazał kolejność katalogu jako kryterium. Zakres obejmuje po dwie pozycje, z wyjątkiem pojedynczych wpisów Charakteru i Kamienia. Zmiana zastępuje wcześniejsze ustalenie o wyborze przez właściciela. Sam dobór ma status listy do przeglądu. [Bieżące ustalenia](ROZGRYWKA.md#zakres-pierwszej-wersji-i-kolejność-trybów)

## Środowisko uruchamiane etapami

**Zmiana.** Pierwsza wersja środowiska obejmuje devcontainer, Godota i połączenie z edytorem hosta. OCR uruchomimy przy obróbce kart, a ComfyUI przy oprawie. Rozszerzenie Codexa właściciel instaluje ręcznie ze względu na problemy z automatyczną instalacją w devcontainerze. [Środowisko](SRODOWISKO.md)

## Plansza w ramie na tle nocnego nieba

**Zmiana.** Początkową koncepcję planszy widocznej na stole zastąpiła drewniana rama z okuciami na tle animowanego nocnego nieba. Rzut 2D pod łagodnym kątem i kartonowe pionki na podstawkach pozostają częścią projektu. Plansza zachowuje pełną grafikę i dostaje osobne klikalne definicje pól. [Oprawa](OPRAWA.md) · [Definicje pól](ZASOBY.md#plansze-i-definicje-pól)

## Wspólne mechaniki i fanowskie rozszerzenia

**Decyzja.** Karty, pola i zdolności składają się z parametryzowanych efektów silnika. Paczki fanowskie dostarczają dane i grafiki. Mechanizm tworzenia nowych efektów przez graczy rozważymy po sprawdzeniu podstawowej obsługi modów. [Rozgrywka](ROZGRYWKA.md)

## Gra lokalna przed botami i online

**Decyzja.** Pierwszy grywalny zakres to partia dwóch osób przy jednym komputerze. Najpierw rozbudowujemy lokalną grę. Później dojdą kolejno gracze komputerowi, gra sieciowa z rankingiem i Steam. [Plan prac](PLAN.md)

## Progresja przez osiągnięcia

**Decyzja.** Postacie i dodatki są dostępne od początku. Osiągnięcia i historia partii mają pokazywać postęp bez ograniczania wyboru zawartości grupie. [Zapisy, historia partii i osiągnięcia](ROZGRYWKA.md#zapisy-historia-partii-i-osiągnięcia)

## Oprawa rozwijana po uruchomieniu rozgrywki

**Decyzja.** Zaczynamy od prostego wspólnego motywu interfejsu i możliwości podpięcia audio. Docelowa grafika i nagrania pojawią się później. Dźwięki i utwory są losowane z pul niezależnie od rozgrywki. [Oprawa](OPRAWA.md)

## Podział dokumentacji

**Zmiana.** Notatki z głównego `PLAN.md` zostały przeniesione do dokumentów tematycznych w `docs/`. Plan zawiera checklistę 13 etapów. Rejestr decyzji zachowuje zmiany koncepcji, a dziennik pokazuje wykonane prace. [Spis dokumentacji](README.md)

## 26 listopada 2026 — podział katalogów zasobów

**Decyzja.** Projekt Godot będzie w `game/`, a używane przez grę zasoby w `game/assets/`. Skany, koncepcje i pliki robocze mają osobne katalogi w `asset_sources/`. Nazwy plików i katalogów zasobów zapisujemy w `snake_case` z użyciem ASCII. [Katalogi i nazwy](ZASOBY.md#katalogi-i-nazwy)

## 26 listopada 2026 — język projektu i skille

**Decyzja.** Dokumentację i opisy commitów piszemy po polsku ze względu na polskie korzenie gry. Kod i komentarze w kodzie piszemy po angielsku. Skille przygotowujemy od etapu 1, wykorzystując istniejące rozwiązania dla Godota i C#, jeśli pasują do projektu. Każde nowe narzędzie, model lub workflow dostaje odpowiedni skill w tej samej zmianie. [Środowisko](SRODOWISKO.md)

## 26 listopada 2026 — wspólne narzędzia i lokalna korekta danych

**Decyzja.** Pipeline zasobów rozwijamy w jednym pakiecie Pythona. Przeglądarka kart i pól służy również do ręcznej korekty treści w katalogu gry. Wspólny katalog pozwala sprawdzić w przeglądarce dane używane przez Godota, a zachowanie surowego OCR pozwala porównać odczyt po korekcie. [Narzędzia do pracy nad grą](NARZEDZIA.md)

## 26 listopada 2026 — wspólny start devcontainera i narzędzi

**Zmiana.** Używane usługi narzędziowe startują wraz z `devcontainerem`. Pierwszy wariant uruchamiał kontener OCR osobno z terminala hosta. Automatyczny start i dostęp z poziomu `dev` pozwalają Codexowi wykonać cały odczyt w terminalu VS Code. Moment wdrożenia kolejnych usług wynika z planu. [Usługi lokalne](SRODOWISKO.md#usługi-lokalne)

## 26 listopada 2026 — pomoc Jaskini i instrukcje poza etapem kart

**Zmiana.** Wcześniejsze próby obejmowały pomiar obu stron pomocy Jaskini i osobny format PNG. Na polecenie właściciela etap 2 obejmuje teraz karty i ich rewersy. Pomoc Jaskini oraz instrukcje wrócą w osobnym zadaniu po kartach. [Zakres etapu 2](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — porównanie stron kart i pionków

**Zmiana.** Podgląd pokazuje strony karty jednocześnie, a przy postaci dodaje powiązany pionek i jego rewers. Widok arkuszy pozwala porównać pochodzenie wszystkich grafik bez przełączania stron pojedynczo. Kategoria karty i podtyp wydrukowany w nagłówku są osobnymi polami katalogu i filtrami. [Podgląd kart](NARZEDZIA.md#przeglądarka-i-edytor-katalogu) · [Pola katalogu](ZASOBY.md#katalog-json-i-pochodzenie-rekordów)

## 26 listopada 2026 — ocena kart i uproszczenie listy

**Zmiana.** Informację o korekcie OCR uzupełnia niezależna ocena całej karty w trzech stanach. Karty bez rewersu i z nieoznaczonym podtypem startują jako błędne. Pionki są dostępne w widoku postaci, a filtr podtypu pojawia się, gdy ma dostępne podtypy. [Podgląd kart](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)

## 26 listopada 2026 — układ grafik kart według kategorii

**Zmiana.** Katalogi PNG w obrębie zestawów odpowiadają kategoriom i podtypom z podglądu. Wcześniej folder i nazwa pliku wynikały z arkusza, wiersza i kolumny. Te informacje pozostają w danych pochodzenia i stałych identyfikatorach. [Katalogi i nazwy zasobów](ZASOBY.md#katalogi-i-nazwy)


## 26 listopada 2026 — korekty kart podczas dalszych prac

**Decyzja.** Właściciel zaakceptował przejście do plansz po wstępnym przeglądzie kart. Brakujące rewersy i literówki pozostają dostępne do późniejszej korekty w bieżącym katalogu i podglądzie. [Katalog kart](ZASOBY.md#katalog-json-i-pochodzenie-rekordów)

## 26 listopada 2026 — zwykły ruch w katalogu plansz

**Zmiana.** Pierwsza wersja katalogu obejmowała zarówno sąsiednie pola, jak i przeprawy, skutki akcji oraz przejścia między planszami. Po przeglądzie właściciel zawęził etap 3 do kolejnych pól zwykłego ruchu. Reguły z kart, warunkowych przejść i akcji na polach przechodzą do etapu 4. [Format plansz](ZASOBY.md#plansze-i-definicje-pól)


## 26 listopada 2026 — opisy kart z instrukcji i podmiana rewersów

W etapie kart instrukcje pozostawiono poza zakresem odczytu. Przy rozbudowie edytora wykorzystano dwa fragmenty potrzebne do uzupełnienia brakujących opisów. Strona 5 instrukcji Labiryntu Magów opisuje wszystkie alternatywne zakończenia, a strona 3 instrukcji Krypty Upiorów określa wynik pojedynków kart „Smok i Księżniczka”. Pełne opracowanie instrukcji pozostaje częścią katalogu mechanik. [Katalog kart](ZASOBY.md#katalog-json-i-pochodzenie-rekordów) · [Plan mechanik](PLAN.md#4-katalog-mechanik-i-zasad)

Podmiana na widoku karty zmienia rewers tej karty. Do zmiany wspólnej grafiki służy osobna operacja grupowa, która przyjmuje karty dzielące obraz albo karty z aktualnych wyników. Oryginalny skan pozostaje dostępny do porównania. [Edycja grafik](NARZEDZIA.md#edycja-kart-i-grafik)


## 26 listopada 2026 — osobny widok masowej podmiany rewersów

Masowa podmiana była dostępna w oknie otwieranym z podglądu wybranej karty. Przeniesiono ją do „Rewersów” w górnym menu, żeby zakres, lista kart i podglądy grafik były widoczne razem. Własne filtry strony pozwalają wybrać grupę bez otwierania pojedynczej karty. [Masowa podmiana rewersów](NARZEDZIA.md#masowa-podmiana-rewersów)


## 26 listopada 2026 — zaznaczanie kart do podmiany rewersu

Pole „Zakres” zastąpiono listą z miniaturami i polami wyboru, żeby można było wskazać dowolny podzbiór wyników. Filtrowanie określa widoczną listę, a zapis obejmuje zaznaczone karty. Gdy filtr ukryje kartę, jej zaznaczenie znika. [Masowa podmiana rewersów](NARZEDZIA.md#masowa-podmiana-rewersów)

## 26 listopada 2026 — przypisania opracowane z opisów kart i pól

Pierwszy bank proponował akcje na podstawie wzorców tekstowych i zapisywał wybrane dopasowania. Pomijał nawet wymianę karty na jedną sztukę złota. Zgodnie z decyzją właściciela opracowujemy efekty z całej bazy, porównujemy pokrewne przypadki i zapisujemy instancje wspólnych mechanik bezpośrednio w danych. Korekty wprowadzamy w edytorze. [Format banku](ROZGRYWKA.md#wspólne-mechaniki-i-interakcje)

## 26 listopada 2026 — edytor katalogu na komputerze

**Zmiana.** Na prośbę właściciela zastąpiono układ o ograniczonej szerokości i formularzu mechanik pod danymi widokiem na całe okno z regulowanymi panelami. Docelowym urządzeniem jest komputer; wcześniejsze dopasowanie do smartfonów nie jest już wymaganiem edytora. Powodem była niewykorzystana przestrzeń monitora i konieczność długiego przewijania przy edycji mechanik. [Bieżąca obsługa](NARZEDZIA.md#układ-edytora-na-komputerze)

## 26 listopada 2026 — format reguł dla silnika

Pierwszy bank dopuszczał polskie opisy warunków, zasobów i skutków bezpośrednio w przypisaniach. Ułatwiało to spisanie materiału, ale silnik nie miał sposobu wykonania takiej akcji. W edytorze autor wybiera operację, warunki, moment i typowane parametry. Niejasną treść zachowujemy do opracowania i pomijamy całą kartę lub pole w eksporcie do gry. [Kontrakt danych i przykład Kuglarza](ROZGRYWKA.md#wspólne-mechaniki-i-interakcje)


## 27 listopada 2026 — wersje SQLite i oceny akcji

Katalog edytora był zestawem JSON-ów współdzielonych z grą. Ponowny import przepisywał ręczne korekty rozpoznane po identyfikatorach. Właściciel wybrał samodzielne wersje, aby porównywać odczyty i wracać do przeskanowanych lub opracowanych danych. Każdy udany import zapisuje wersję w SQLite. Kilka wersji może być jednocześnie chronionych przed usunięciem. Zapis danych gry wymaga jawnego eksportu.

Przypisania wcześniej miały opcjonalne pole `review` z nieprzetworzonym fragmentem zasady. Właściciel wybrał trzy stany oceny na każdej akcji i usunięcie tekstowych notatek. Początkowe „Błędna” wynika z jednoznacznego braku, np. nieustalonego parametru, warunku lub brakującego wyniku rzutu. Pozostałe akcje są do weryfikacji. [Obsługa wersji](NARZEDZIA.md#wersje-katalogu-i-eksport-do-godota) · [Format reguł](ROZGRYWKA.md#wspólne-mechaniki-i-interakcje)

## 27 listopada 2026 — grupowanie kart według rewersu

W widoku masowej podmiany można było zaznaczać karty z różnymi rewersami. Właściciel ustalił, że pierwsze zaznaczenie zawęża wyniki do wspólnej grafiki, żeby szybciej znaleźć karty przeznaczone do tej samej podmiany. Karty bez rewersu tworzą wspólną grupę. [Obsługa rewersów](NARZEDZIA.md#masowa-podmiana-rewersów)

## 27 listopada 2026 — instrukcje kart w dokumentacji

Edytor wcześniej wyświetlał odsyłacze do stron instrukcji zapisane w rekordach kart. Użytkownik zdecydował o ich usunięciu z kart, ponieważ dokumentacja jest miejscem korzystania z instrukcji, a odsyłacze nie były edytowalne. Strony i OCR użyte do przygotowania streszczeń pozostają w konfiguracji importu na potrzeby audytu. [Instrukcje i opracowanie zasad](ZASADY_ZRODLOWE.md)

## 27 listopada 2026 — zachowania kart konfigurowane w edytorze

Właściciel uzgodnił, że zachowania kart, postaci i pól wynikają z przypisań banku. Braki uzupełnia się wspólnymi mechanikami, parametrami, warunkami lub momentami uruchomienia. Przebieg tury i limit ręki mogą być częścią rdzenia. Lista testowa obejmuje 26 kart zatwierdzonych na polecenie właściciela. [Instrukcje projektu](../AGENTS.md#reguły-gry-i-edytor) · [Lista kart](ROZGRYWKA.md#karty-testowe-podstawki)

Uzgodniono rzut obronny Barbarzyńcy przed stratą na Bagnach, utratę tury tylko dla postaci z kręgu rozpatrującego Burzę oraz limit dwóch zaklęć przy Magii 5. Pierwszy zapis Burzy obejmował wszystkie postacie zgodnie z dosłownym zdaniem karty. Właściciel wybrał zakres wskazany w zdaniu o kręgu. Wybrał też przykład z instrukcji zamiast sprzecznej liczby wydrukowanej w tabeli. [Ustalenia o regułach](ZASADY_ZRODLOWE.md#otwarte-reguły-po-przeglądzie-26-kart-podstawki)

## 27 listopada 2026 — zdarzenie utraty karty

Ochronę Barbarzyńcy oraz Kija i Sznura pierwotnie uruchamiano przy wejściu na pole. Sukces pomijał instrukcję pola, ponieważ pola przewidywały samą stratę karty. Ochrona reaguje teraz na wspólne zdarzenie przed utratą karty. Dzięki temu działa również w instrukcji zawierającej dalsze skutki. [Opis partii testowej](ROZGRYWKA.md#karty-testowe-podstawki) · [Zasady architektury](../AGENTS.md#reguły-gry-i-edytor)
