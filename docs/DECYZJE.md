# Rejestr decyzji

Każdy nowy wpis zawiera datę, zakres, uzgodnioną decyzję, powód lub skutek oraz link do bieżącego ustalenia. Przy zmianie koncepcji dopisujemy nowy wpis i wskazujemy decyzję, którą zastępuje. Poniższe wpisy porządkują ustalenia podjęte do 26 listopada 2026.

## 27 listopada 2026 — zawartość pierwszej partii

**Zmiana.** Plan zakładał dobór postaci i kart na początku etapu 5. Właściciel przygotuje i przekaże dwie postacie oraz co najmniej dwie karty każdego typu z podstawki po przygotowaniu kodu. Podczas pracy odniesieniem dla przebiegu zasad jest opracowanie instrukcji. Właściciel rozstrzyga wątpliwości przed wdrożeniem danej reguły. [Bieżące ustalenia](ROZGRYWKA.md#zakres-pierwszej-wersji-i-kolejność-trybów)

## 27 listopada 2026 — wstępny dobór wpisów do przeglądu

**Zmiana.** Właściciel przekazał wstępny dobór Codexowi i wskazał kolejność katalogu jako kryterium. Zakres obejmuje po dwie pozycje, z wyjątkiem pojedynczych wpisów Charakteru i Kamienia. Zmiana zastępuje wcześniejsze ustalenie o wyborze przez właściciela. Sam dobór ma status listy do przeglądu. [Bieżące ustalenia](ROZGRYWKA.md#zakres-pierwszej-wersji-i-kolejność-trybów)

## 27 listopada 2026 — dopracowanie partii przed etapem 6

**Decyzja.** Po przejściu próbnej partii właściciel pozostawił projekt w etapie 5. Menu gry zaczyna od „Nowej gry”, wyboru dwóch graczy ludzkich i postaci, a rozgrywka obejmuje pełny obieg pól Dolnego Kręgu. Po tym zakresie zajmiemy się widokiem mapy. Dotychczasowe scenariusze zachowujemy do testów technicznych. [Plan etapu 5](PLAN.md#5-pierwsza-grywalna-partia-lokalna) · [Uruchomienie](ROZGRYWKA.md#nowa-gra-w-dolnym-kręgu)

## 27 listopada 2026 — tabela Czarownicy w Osadzie

**Zmiana.** Poprzedni opis odwzorowywał dwukrotnie podany wynik 2 z oryginalnej planszy, więc ten przypadek pozostawał otwarty. Właściciel przyjął tabelę opracowaną przez społeczność w 2007 r. jako świadomą korektę oryginalnego błędu. Wdrożono wybór straty przy 1–2 i wybór premii przy 3–4. Podstawą decyzji jest reguła społeczności. Oficjalna errata wydawcy nie była podstawą tej zmiany. Zachowano oryginalną grafikę, surowy OCR oraz pozostałe zasady Osady. Przy kolejnych niejasnościach przegląd ustaleń społeczności poprzedza pytanie do właściciela. [Tabela w dokumentacji](ZASADY_ZRODLOWE.md#czarownica-w-osadzie) · [Dyskusja społeczności, pkt 13](https://forum.magiaimiecz.eu/viewtopic.php?start=250&t=1192)

## 27 listopada 2026 — miejsca graczy i osobny wybór postaci

**Zmiana.** Poprzedni ekran przydzielał od razu Awanturnika i Barbarzyńcę i pokazywał dwie karty w konfiguracji. Właściciel ustalił dwa puste miejsca na start, zakres 2–6 osób i osobny ekran wyboru. Karty są unikatowe w obrębie partii. Zatwierdzenie przydziela postać do jednego miejsca, a anulowanie zachowuje poprzedni wybór. Do puli dołączono sześć kart podstawki z polami MGR w Dolnym Kręgu. [Ustawienia i postacie](ROZGRYWKA.md#nowa-gra-w-dolnym-kręgu)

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

## 27 listopada 2026 — pełnoekranowa scena opcji

Pierwsza implementacja pokazywała ustawienia wyświetlania w małym, osadzonym oknie. Właściciel doprecyzował docelową nawigację. „Opcje” otwierają osobną scenę wypełniającą obszar gry, z zakładkami nad formularzem. Pierwsza zakładka to „Wyświetlanie”. Powrót prowadzi do poprzedniego widoku, również po otwarciu z trwającej partii. [Układ sceny](OPRAWA.md#ustawienia-wyświetlania)

W menu głównym „Opcje” należą do listy akcji obok „Nowa gra” i „Wyjdź z gry”. Podczas partii przycisk „Opcje” jest nad panelem akcji. [Menu główne](OPRAWA.md#motyw-interfejsu-menu-i-okładki)

## 27 listopada 2026 — eksport zatwierdzonego katalogu

Eksport wcześniej kopiował całą wybraną wersję z grafikami. Właściciel ustalił, że eksport obejmuje zatwierdzone elementy, których wszystkie przypisane akcje są zatwierdzone. Pełny katalog początkowy z grafikami jest źródłem edytora poza projektem Godota. Usunięto przycisk „Partia testowa” z edytora. Scenariusz regresji można odtworzyć z terminala. Właściciel potwierdził gotowość wcześniej przygotowanych 26 kart i polecił zatwierdzić ich przypisania. [Eksport i statusy](NARZEDZIA.md#wersje-katalogu-i-eksport-do-godota)

## 27 listopada 2026 — wycofanie eksportu scenariuszy z edytora

Edytor udostępniał osobny eksport Dolnego Kręgu aktualizujący pulę „Nowej gry”. Właściciel polecił usunąć tę funkcję z edytora i odłożył przebudowę gry. Docelowo „Nowa gra” pobiera zawartość Dolnego Kręgu z zatwierdzonego katalogu. [Plan etapu 5](PLAN.md#5-pierwsza-grywalna-partia-lokalna)

## 27 listopada 2026 — refaktoryzacja przed dalszym rozwojem gry

Dotychczasowa „Nowa gra” używa scenariusza przygotowanego z myślą o sprawdzeniu reguł. Właściciel wyznaczył etap refaktoryzacji przed dalszą rozbudową, aby kolejne fragmenty rozwijały tę samą grę na istniejącym silniku i zatwierdzonych danych edytora. Produkcyjna inicjalizacja będzie korzystać ze standardowego eksportu. Dotychczasowe scenariusze służą jako punkt odniesienia do zabezpieczenia danych i zachowań, a kontrolowane przebiegi pozostają w testach. Silnik ma zachować przygotowane reguły i egzekwować dostępność zawartości. Zakres można poszerzać przez zatwierdzanie zawartości korzystającej z obsługiwanych mechanik.

Po zabezpieczeniu użytecznej logiki dotychczasowy ekran partii zostanie usunięty. W tym etapie pozostają menu, konfiguracja, wybór postaci i opcje oparte na scenach, wspólnym Theme i komponentach. Konfiguracja zyska własne nazwy i losowy wybór postaci. „Rozpocznij grę” będzie czasowo nieaktywne, a odbiór silnika odbędzie się bez GUI. Docelową scenę partii, planszę i HUD odłożono do osobnego zadania. Wybór sposobu adaptacji danych i inne decyzje techniczne pozostają otwarte do audytu. [Etap 5A i zadania następcze](PLAN.md#5a-refaktoryzacja-architektury-gry-lokalnej)

## 27 listopada 2026 — wyjścia z Dolnego Kręgu

**Decyzja.** Właściciel potwierdził, że przejście z Uroczyska i przeniesienie z Karczmy do Świątyni Nemed mają być zapisane w edytorze i czasowo niedostępne podczas partii ograniczonej do Dolnego Kręgu. Zewnętrzne cele pozostają w zwykłym eksporcie jako parametry przypisań. Regułę Studni Wieczności rozstrzygnie właściciel. [Bieżące ustalenia](NARZEDZIA.md#gotowość-pól-dolnego-kręgu)

## 27 listopada 2026 — Studnia Wieczności i Relikwiarz

**Zmiana.** Poprzednia konfiguracja uruchamiała tę samą tabelę Studni dla złej i chaotycznej postaci. Właściciel rozstrzygnął rozbieżność między nadrukiem planszy i ochroną opisaną na Relikwiarzu. Dobra postać wybiera uleczenie lub dotychczasowy rzut, chaotyczna pomija efekt, a zła traci 1 Życie, chyba że posiada Relikwiarz. Zmieniono opis w edytorze z zachowaniem oryginalnej grafiki. Relikwiarz otrzymał wszystkie trzy przypisania wynikające z awersu. [Zasady i pochodzenie korekty](ZASADY_ZRODLOWE.md#uroczysko-i-studnia-wieczności) · [Dyskusja społeczności](https://forum.magiaimiecz.eu/viewtopic.php?t=1079)

## 27 listopada 2026 — inicjalizacja partii ze standardowego eksportu

W prototypie osobne generatory budowały scenariusze z ręcznie dobranymi kartami i odczytywały także rekordy oczekujące na przegląd. Od 5A.3 standardowy eksport edytora przelicza zatwierdzoną migawkę na dane wykonywalne. Menu i silnik odczytują tę samą paczkę. Scenariusze zachowano w katalogu prób wraz z testami wcześniejszych zachowań.

Umieszczenie konwersji w publikacji pozwala wykorzystać walidację banku, obrazy i zapis jednej rewizji. Uruchomiona partia przechowuje własny stan, a kolejne otwarcie „Nowej gry” odczytuje opublikowaną rewizję. [Publikacja i diagnostyka](NARZEDZIA.md#publikacja-danych-partii-5a3) · [Wejście silnika](ROZGRYWKA.md#inicjalizacja-z-katalogu-po-5a3)


## 27 listopada 2026 — nazwy i zachowanie konfiguracji 5A.4

Domyślna nazwa korzystała wcześniej z pozycji na liście, więc zmieniała się po usunięciu sąsiada. Model nadaje teraz rosnący identyfikator niezależny od kolejności i przydziela najniższy wolny numer nazwy domyślnej. Zapis nazwy używa NFC, porównania bez rozróżniania wielkości liter i limitu 24 widocznych znaków. Taki limit obejmuje m.in. znaki złożone i sekwencje emoji.

Wcześniej powrót do menu porzucał skład. Obecnie skład przeżywa odtworzenie sceny w ramach bieżącej sesji, dopóki paczka katalogu jest identyczna. Zmieniona paczka rozpoczyna nową konfigurację, żeby wybory odzwierciedlały aktualnie opublikowaną dostępność postaci. [Obsługa składu](OPRAWA.md#nazwy-i-wybór-postaci) · [Nawigacja](OPRAWA.md#sceny-i-nawigacja)

## 27 listopada 2026 — przywrócenie puli postaci podstawki

Standardowy eksport podczas odbioru 5A udostępniał dwie zatwierdzone postacie. Sześć kolejnych miało już pola MGR i zdolności używane w demonstracji, a ich status oczekiwał na przegląd. Właściciel wskazał Czarodzieja, Demona i Zdobywcę oraz poprosił o co najmniej siedem dostępnych postaci wyłącznie z podstawki. Po przeglądzie opublikowano wszystkie osiem. Uzupełniono standardową pulę o Tarczę Zdobywcy, Uroczą Diablicę pomijaną przez Czarodzieja i dwa zaklęcia do obsłużenia startowych rąk. [Aktualna pula i zdolności](ROZGRYWKA.md#postacie-dostępne-w-nowej-grze)

## 27 listopada 2026 — potwierdzenie pełnego ekranu

Dotąd odliczanie zaczynało się w chwili wysłania żądania, a naciśnięcie „Zachowaj ustawienia” wymagało natychmiastowej zgodności trybu i rozmiaru. Właściciel zgłosił cofnięcie pełnego ekranu i potwierdził wymóg X11, natywnego Waylanda i Windowsa przed odbiorem. Gra czeka na odpowiedź systemu przed włączeniem zapisu i rozpoczęciem odliczania. Na Waylandzie wcześniejszą pozycję „Okno bez ramek” opisuje teraz „Pełny ekran”, z zachowaniem zapisanej wartości trybu. [Aktualne zachowanie](OPRAWA.md#ustawienia-wyświetlania)

## 27 listopada 2026 — kompozycje przed ekranem partii

Właściciel zlecił dodatkowy etap przed 5B. W etapie 5 akceptowano próby funkcjonalne wykonywane na tych samych regułach po podmianie identyfikatora. Pozwalało to utrwalić tabelę, ruch i straty w jednej procedurze. Nowy odbiór wymaga zmiany konsekwencji i kompozycji w danych oraz wykonania obu wariantów po zwykłym eksporcie. Usunięte identyfikatory obsługuje migracja katalogu. [Raport](BANK_MECHANIK.md)

## 28 listopada 2026 — właściciele stanu przed 5B

`LocalMatch` skupiał inicjalizację, przejścia faz i wykonanie domenowe. Część zdolności korzystała z pól tego samego obiektu przez deklarację `partial`. Wybrano koordynator faz ze stosem ramek efektów, jawny kontekst decyzji i osobnych właścicieli stanu. Mały router typów efektów przekazuje konkretne operacje ich wykonawcom. W publikacji kompilatory współpracują przez kompozycję, a przygotowanie i instalacja paczki mają własną granicę. Wybór wynika z przepływu stanu podczas reakcji i granic transakcji. [Silnik](ROZGRYWKA.md#odpowiedzialności-komponentów-silnika) · [Narzędzia](NARZEDZIA.md#podział-odpowiedzialności-w-edycji-i-publikacji) · [Odbiór](DZIENNIK.md#28-listopada-2026--podział-odpowiedzialności-przed-5b)

## 28 listopada 2026 — jawne dane ruchu i bezpośrednie sekwencje

Wyniki tras i powrotów oraz reguły ponownego badania i wyboru zapisuje się w danych planszy. Dawne zachowanie Krypty wynikało częściowo z formularza, kompilatora i stałych nawigacji. Migracja przenosi wykonalne przypisania bez zmiany ich wyniku, a importer odczytuje właściwe wartości z danych układu planszy.

Grupa i przeniesienie przechowują bezpośrednie listy czynności. Dawne nazwy list były pomijane przy kompilacji, więc migrator zachowuje niestandardowe nazwy w metadanych źródłowych. Zwroty tabel, które wcześniej milcząco rozstrzygały nieprzypisany wynik, zyskują jawną politykę przy migracji zatwierdzonych przypisań. [Audyt i próby](AUDYT_EDYTORA_PRZED_5B.md)

## 28 listopada 2026 — tożsamość i prezentacja decyzji

Warianty przechowywały podpis obok listy czynności, a silnik udostępniał opis i pozycję na liście. Wprowadzono stabilny identyfikator wariantu oraz opis decyzji oparty na rodzaju, źródle, celu i skutkach. Dzięki temu zmiana tekstu lub odfiltrowanie niedostępnej opcji nie zmienia tożsamości wariantu. Dawne podpisy zachowano jako dane prezentacji, a w edytorze służą do odczytu. Prezentacja generuje opisy nowych wariantów oraz decyzji zgłaszanych przez wykonawców. Dotychczasowe wejście po indeksie i odczyt tekstów pozostają dostępne dla istniejących wywołujących. [Audyt i próby](AUDYT_EDYTORA_PRZED_5B.md#decyzje-i-podpisy)

## 28 listopada 2026 — zakres odbioru przed 5B

W poprzednim odbiorze uznano regresję Dolnego Kręgu za wystarczającą do zamknięcia przygotowań i zapisano przeniesienie walidacji. Właściciel skorygował tę interpretację po audycie `9aa2734`. Zgoda na etap 8 obejmuje implementację brakujących mechanik, uzupełnienie ich możliwości wykonawczych, integrację tych mechanik i ich próby wykonawcze. Walidacja konfiguracji całego banku, infrastruktura, separacja prezentacji i działanie istniejących narzędzi podlegają odbiorowi przed 5B. [Checklista](PLAN.md#edytor-zawartości-i-wykonanie-mechanik-przed-5b)

## 28 listopada 2026 — ekran grup w nawigacji edytora

Grupy otwierały się w dialogu z paska wersji i korzystały z wielokrotnego pola wyboru kart. Na prośbę właściciela konfigurator stał się samodzielną zakładką głównego katalogu. Układ wykorzystuje listę, galerię i panel szczegółów, aby ułatwić wyszukiwanie, rozpoznawanie kart po awersie i przechodzenie do mechanik korzystających z grupy. [Obsługa zakładki](NARZEDZIA.md#grupy-przeciwników)


## 28 listopada 2026 — próby końcowe przed 5B

Właściciel polecił zakończyć otwarte zadania na podstawie aktualnego kodu, używając klas równoważności, wartości granicznych i reprezentatywnych scenariuszy. Zastępuje to wcześniejsze wymaganie powtarzania prób dla wszystkich kombinacji ustawień. Atomowość pozostaje właściwością pojedynczych operacji rozliczających koszt i skutek. Decyzje oraz reakcje przechowują kontekst wznowienia sekwencji. Zakres mechanik przewidzianych dla etapu 8 wynika z wcześniejszej decyzji. [Wynik odbioru](AUDYT_EDYTORA_PRZED_5B.md#odbiór-końcowy-przed-5b)

## 28 listopada 2026 — kolejność prac nad finałem partii

Właściciel wybrał zachowanie kolejności etapów po potwierdzeniu, że produkcyjna paczka Dolnego Kręgu nie ma drogi do finału. Przejścia między kręgami i reguły finału z Bestią pozostają zakresem etapu 8. Przebieg zwykłej partii do wyniku jest otwartym kryterium 5B zależnym od tej publikacji. Próba syntetyczna potwierdza obsługę wyniku w interfejsie. [Odbiór 5B](ETAP_5B.md#wynik-odbioru) · [Zakres etapu 8](PLAN.md#8-rozbudowa-zawartości-i-mechanik)

## 28 listopada 2026 — przeniesienie próby zwykłej partii do etapu 8

Właściciel przeniósł próbę zwykłej partii do wyniku z odbioru 5B na koniec etapu 8, kiedy będą opublikowane przejścia i finał. W 5B ekran wyniku jest sprawdzany w scenariuszu syntetycznym. [Checklista etapu 8](PLAN.md#8-rozbudowa-zawartości-i-mechanik) · [Odbiór 5B](ETAP_5B.md#wynik-odbioru)

## 28 listopada 2026 — połączenie trybu deweloperskiego i trwałych zapisów

Właściciel połączył dotychczasowe etapy 6 i 7 w etap 6A–6E, ponieważ cofanie, scenariusze DEV i trwałe zapisy wymagają tego samego kompletnego stanu. Dotychczasowy plan przewidywał panel odblokowywany kodem, kolejki przyszłych wyników, ręczne punkty kontrolne i dziennik diagnostyczny. Przyjęty zakres opiera się na kontrolkach w istniejących widokach, wyborze wyniku bieżącej operacji i migawkach zwykłego dziennika. Numeracja i zakres etapu 8 są zachowane. [Plan i kryteria](ETAP_6.md)
