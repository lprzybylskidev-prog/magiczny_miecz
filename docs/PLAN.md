# Plan prac

- [x] 1. [Środowisko pracy](#1-środowisko-pracy)
- [x] 2. [Grafiki kart, OCR i katalog JSON](#2-grafiki-kart-ocr-i-katalog-json)
- [x] 3. [Plansze i definicje pól](#3-plansze-i-definicje-pól)
- [x] 4. [Katalog mechanik i zasad](#4-katalog-mechanik-i-zasad)
- [x] 5. [Pierwsza grywalna partia lokalna](#5-pierwsza-grywalna-partia-lokalna)
- [x] 5A. [Refaktoryzacja architektury gry lokalnej](#5a-refaktoryzacja-architektury-gry-lokalnej)
- [x] [Przebudowa banku mechanik](#przebudowa-banku-mechanik)
- [x] [Podział odpowiedzialności przed 5B](#podział-odpowiedzialności-przed-5b)
- [x] [Edytor zawartości i wykonanie mechanik przed 5B](#edytor-zawartości-i-wykonanie-mechanik-przed-5b)
- [x] 5B. [Docelowy ekran rozgrywki lokalnej](#5b-docelowy-ekran-rozgrywki-lokalnej)
- [ ] 6. [Stan rozgrywki, tryb deweloperski oraz zapis i wznawianie partii](#6-stan-rozgrywki-tryb-deweloperski-oraz-zapis-i-wznawianie-partii)
- [ ] 8. [Rozbudowa zawartości i mechanik](#8-rozbudowa-zawartości-i-mechanik)
- [ ] 9. [Historia, osiągnięcia i mody](#9-historia-osiągnięcia-i-mody)
- [ ] 10. [Oprawa audiowizualna](#10-oprawa-audiowizualna)
- [ ] 11. [Gracze komputerowi](#11-gracze-komputerowi)
- [ ] 12. [Gra przez internet](#12-gra-przez-internet)
- [ ] 13. [Integracja ze Steamem](#13-integracja-ze-steamem)

Sprawdzono środowisko pracy, katalogi kart i plansz, bank mechanik oraz prototyp partii lokalnej. Właściciel zaakceptował etap 5A po sprawdzeniu pełnego ekranu. Docelowy widok partii ma własny etap 5B. Odhaczamy zadania po sprawdzeniu wyniku. [Spis dokumentacji](README.md) prowadzi do ustaleń, rejestru decyzji i dziennika prac.

## 1. Środowisko pracy

- [x] Zapisać adres repozytorium, tożsamość autora, zasady językowe i obowiązek przygotowania skilli wraz z narzędziami.
- [x] Połączyć katalog projektu z repozytorium GitHub. Sprawdzić adres `origin`, historię zdalną, lokalną tożsamość autora i zakres plików śledzonych przez Git.
- [x] Sprawdzić wersję Godota na hoście i dobrać zgodną wersję w devcontainerze.
- [x] Przygotować konfigurację VS Code Dev Containers i Docker Compose z usługą `dev`, katalogiem projektu oraz Godotem do uruchomień headless.
- [x] Przygotować minimalny projekt i sprawdzić, czy otwiera się oraz uruchamia w edytorze Godota na hoście.
- [x] Sprawdzić rozwiązanie z Vorna i skonfigurować most MCP lub odpowiednik do pracy Codexa z edytorem Godota. Zweryfikować połączenie i odczyt stanu otwartego projektu.
- [x] Skonfigurować zestaw rozszerzeń VS Code do pracy z Godotem. Rozszerzenie Codexa właściciel instaluje ręcznie.
- [x] Dodać rozszerzenia VS Code do pracy z Pythonem i sprawdzić konfigurację Dev Containers oraz start gry.
- [x] Zapisać w `AGENTS.md` zasady dokumentacji i lokalnego AI.
- [x] Sprawdzić istniejące skille do Godota i C#. Wykorzystać pasujące skille i zapisać ich źródła.
- [x] Przygotować brakujące skille obsługi środowiska oraz pracy z Godotem. Zweryfikować strukturę skilli, sprawdzić opisane polecenia i uzupełnić `AGENTS.md`.
- [x] Udokumentować uruchomienie środowiska i sprawdzić ścieżkę od otwarcia devcontainera do uruchomienia projektu na hoście i w trybie headless.
- [x] Ustawić Zsh jako domyślny terminal devcontainera. Sprawdzić podpowiedzi, uzupełnianie, wyszukiwanie historii i zachowanie jej po odtworzeniu kontenera oraz uruchomić test gry.
- [x] Utrwalić `CODEX_HOME` w devcontainerze. Sprawdzić uprawnienia, uruchomienie CLI i `app-servera` oraz odczyt danych Codexa po odtworzeniu kontenera testowego.
- [ ] Sprawdzić logowanie w panelu Codexa w VS Code i otwarcie rozmowy po przebudowie roboczego devcontainera.

Etap jest gotowy, gdy projekt da się uruchomić obiema ścieżkami, a Codex ma działające połączenie z edytorem. OCR uruchomimy w etapie 2, a ComfyUI w etapie 10. [Ustalenia techniczne](SRODOWISKO.md)

## 2. Grafiki kart, OCR i katalog JSON

Zakres obejmuje karty i dostępne rewersy. Pomoc Jaskini oraz instrukcje odkładamy do osobnego zadania. [Decyzja](DECYZJE.md#26-listopada-2026--pomoc-jaskini-i-instrukcje-poza-etapem-kart)

- [x] Rozdzielić katalog gotowych zasobów Godota od materiałów źródłowych i roboczych. Ujednolicić nazwy skanów i sprawdzić zgodność plików po przeniesieniu.
- [x] Przygotować osobny kontener lokalnego OCR i w tej samej zmianie dodać skill dla pierwszego modelu. Sprawdzić w praktyce procedurę zapisu źródła oraz użytego modelu lub narzędzia.
- [x] Zbudować `ocr` z Tesseractem, polskim modelem z przypiętą sumą kontrolną, Popplerem i Pillow. Sprawdzić odczyt polskiego skanu i zapis surowego JSON-u przez `python3 -m tools ocr`.
- [x] Uruchamiać kontenery narzędziowe razem z `dev`. Sprawdzić gotowość `ocr`, przygotowanie skanu i zapis wyniku poleceniem wykonanym wewnątrz devcontainera.
- [x] Rozwijać polecenia do cięcia, OCR, walidacji i przeglądania danych w jednym pakiecie `tools/`.
  - [x] Wczytać układ siatki albo listę prostokątów z JSON-u. Sprawdzić nazwy podkomend, wymiary PNG i odrzucanie kadrów poza stroną.
  - [x] Zweryfikować próbny katalog pod kątem identyfikatorów, grafik i pochodzenia. Sprawdzić poprawny wpis oraz przypadki błędne.
  - [x] Podłączyć uruchamianie lokalnej przeglądarki do wspólnego CLI po zbudowaniu katalogu.
- [x] Zrobić próbę od PDF-a do wpisu JSON na jednym arkuszu.
  - [x] Wyciąć arkusz podstawki i sprawdzić skrajne kadry, liczbę i wymiary PNG oraz pochodzenie zapisane w manifeście.
  - [x] Odczytać wycinki lokalnym OCR-em i złożyć roboczy wpis. Sprawdzić polskie znaki, liczby, jakość segmentacji i powiązanie z PDF-em oraz surowym OCR-em.
- [x] Ustalić rozmiary PNG dla poszczególnych formatów kart i reguły dla arkuszy regularnych oraz mieszanych.
  - [x] Zmierzyć reprezentatywne awersy i rewersy, w tym duże karty, i zapisać rozmiary docelowe we wspólnej konfiguracji.
  - [x] Sprawdzić reguły na siatce i rzeczywistym arkuszu z różnymi typami kart. Zweryfikować orientację, wymiary wyjściowe i zachowanie współrzędnych źródłowych.
- [x] Wyciąć awersy i dostępne rewersy, rozpoznać identyczne kopie i nadać różnym wariantom osobne identyfikatory.
  - [x] Porównać każdy wpis z wycinkiem wskazanym w manifeście i sprawdzić znane warianty z audytu.
- [x] Odczytać lokalnie nazwy i opisy oraz sprawdzić liczby w wariantach, polskie znaki i błędne nagłówki. Udostępnić opisy z OCR do ręcznej korekty.
- [x] Zbudować katalog JSON. Sprawdzić identyfikatory, ścieżki, przypisania rewersów, wymiary i pokrycie względem audytu. Zapisać brakujące zasoby, w tym rewers „UPIÓR”.
- [x] Po zbudowaniu katalogu uruchomić lokalną przeglądarkę kart. Sprawdzić wyszukiwanie, filtr zestawu, awers, dostępny rewers, nazwę, opis i dostęp do źródła.
- [x] Dodać korektę nazwy i opisu obok podglądu skanu i surowego OCR. Sprawdzić zapis tych zmian do katalogu Godota oraz zachowanie ich po ponownym odczycie OCR.
- [x] Pokazać kategorię i podtyp z nagłówka, dodać filtry obu pól i sprawdzić klasyfikację na skanach kart.
- [x] Powiązać postacie z pionkami. Sprawdzić równoczesny podgląd obu stron karty oraz obu stron pionka i zaznaczenie czterech kadrów na arkuszach.
- [x] Ograniczyć listę do kart, ukrywać pusty filtr podtypu i sprawdzić, że pionki pozostają dostępne w widoku postaci.
- [x] Wprowadzić trzy statusy przeglądu. Sprawdzić początkowe oznaczenia, filtrowanie i zachowanie ręcznej oceny po ponownym imporcie.
- [x] Zachować otwartą kartę po zmianie statusu, nawet gdy wypadnie z bieżącego filtra. Sprawdzić przywrócenie oceny przyciskiem „Oznacz jako błędną”.
- [x] Pokazywać tylko akcje zmiany statusu i oznaczać je kolorami zgodnymi ze statusem docelowym. Sprawdzić wszystkie trzy stany w podglądzie.
- [x] Przenieść grafiki do katalogów dodatku, kategorii i podtypu. Sprawdzić wszystkie ścieżki, sumy grafik i zachowanie danych katalogu.

### Uzupełnienia edytora kart

- [x] Dodać edycję zestawu, kategorii, podtypu i pól zależnych od rodzaju karty. Sprawdzić zapis, filtry, formularze kart dodatków i przejście z MGR do pola planszy.
- [x] Usunąć odsyłacze do instrukcji z kart w edytorze, SQLite oraz katalogu JSON. Sprawdzić migrację istniejących wersji i ponowny import z opisami kart specjalnych.
- [x] Dodać wybór pliku dla każdej strony karty i pionka. Sprawdzić brakujący rewers, niezależność kart ze wspólnym rewersem oraz zachowanie zmian przy odbudowie.
- [x] Uzupełnić dane z OCR i opisy z instrukcji. Sprawdzić przykłady, pochodzenie danych, audyt katalogu oraz start Godota.
- [x] Przenieść masową podmianę do widoku „Rewersy” w górnym menu. Sprawdzić samodzielny wybór kart, podgląd zakresu, zapis grupowy i nawigację w wąskim oknie.
- [x] Zastąpić wybór zakresu listą kart z miniaturami i zaznaczaniem. Sprawdzić pojedyncze karty, zaznaczenie wyników, zmianę filtrów i zapis wyłącznie zaznaczonych rewersów.

Etap jest gotowy, gdy katalog obejmuje wszystkie karty ze sprawdzonego zakresu, każdy wpis ma sprawdzoną grafikę i odsyła do źródła, a jego tekst można poprawić w przeglądarce. [Ustalenia o zasobach](ZASOBY.md)

## 3. Plansze i definicje pól

- [x] Uzgodnić inwentarz z lokalnymi plikami plansz i sprawdzić orientację oraz kompletność każdego skanu.
- [x] Zapisać reguły importu i pochodzenie OCR. Sprawdzić odbudowę katalogu po ręcznej korekcie.
- [x] Porównać graf ruchu z oznaczeniami plansz i lokalnym OCR-em odpowiednich fragmentów instrukcji.
- [x] Sprawdzić walidację błędnych obrysów, punktów pionka i odwołań, podgląd w przeglądarce oraz import i start Godota.

- [x] Sprawdzić na fragmencie planszy, czy można poprawnie oznaczyć nieregularne pola i odczytać ich opisy lokalnym OCR-em.
- [x] Zachować pełne grafiki plansz i nadać planszom oraz polom stałe identyfikatory.
- [x] Zapisać obrysy do klikania, punkty ustawienia pionków i przynależność pól do obszarów używanych przez zasady.
- [x] Odczytać i sprawdzić nazwy oraz opisy wszystkich pól względem plansz.
- [x] Zapisać następne pola zwykłego ruchu i jego kierunki. Zachować źródła pozostałych przejść do etapu 4.
- [x] Sprawdzić kompletność danych, referencje połączeń i zgodność obrysów z grafiką.
- [x] Dodać do przeglądarki zakładkę plansz z klikalnymi obrysami pól. Sprawdzić dostęp do każdego pola, opis i przejścia oraz zapis ręcznej korekty nazwy i opisu.
  - [x] Sprawdzić otwarcie zakładki na domyślnym porcie po restarcie serwera i komunikat przy niedostępnej obsłudze plansz.
  - [x] Dodać status pól i rozpocząć od „Do weryfikacji”. Sprawdzić zmianę statusu, zachowanie szkicu i odbudowę katalogu.
  - [x] Pokazać obrócony wycinek pola. Sprawdzić tekst na krawędzi podstawki, pole ukośne i pole na planszy dodatku.
  - [x] Zapisać wyłącznie następne pola zwykłego ruchu. Sprawdzić Świątynię Tolimana, Uroczysko, Labirynt i kierunki rzutu w Krypcie. Źródła akcji, zdarzeń i warunkowych przejść zachować do etapu 4.
  - [x] Dodać edycję obrysu i punktu pionka. Sprawdzić koło, prostokąt, obrys L, cofnięcie i walidację zapisu.
  - [x] Dodać edycję połączeń i wskazanie celu na planszy. Sprawdzić kierunek, wynik rzutu, usunięcie oraz zachowanie poprawek po odbudowie.
  - [x] Usprawnić edytory obrysu i tras. Sprawdzić przesuwanie, skalowanie kółkiem i przyciskami, cofanie oraz widok edycji na szerokim i wąskim ekranie.
  - [x] Pokazać wskazane pole także podczas przeglądania tras. Sprawdzić najechanie, fokus i przyciski edycji w odpowiednich sekcjach.

Sprawdzono pięć plansz i wszystkie 166 pól. Każde pole można kliknąć, przejrzeć jego połączenia i zapisać korektę tekstu. Weryfikację odnotowano w dzienniku. [Ustalenia o zasobach](ZASOBY.md)

## 4. Katalog mechanik i zasad

- [x] Przebudować parametry i warunki pod silnik. Sprawdzić migrację wszystkich przypisań, eksport całych rekordów oraz zależne kontrolki i zapis Kuglarza w przeglądarce.

- [x] Opracować przypisania z przeglądu pełnej bazy i sprawdzić edycję tabel rzutu, premii warunkowych oraz przypadki wymagające korekty.

- [x] Zestawić instrukcje z opisami kart i pól oraz zachować powiązania z materiałem źródłowym.
  - [x] Odczytać lokalnym OCR-em wszystkie strony instrukcji podstawki i dodatków oraz tabele Jaskini. Sprawdzić komplet stron, sumy źródeł, parametry OCR i miejsca wymagające korekty.
  - [x] Zapisać w [opracowaniu zasad](ZASADY_ZRODLOWE.md) odsyłacze do stron PDF i oznaczyć rozbieżności przed wykorzystaniem ich w banku mechanik.
  - [x] Zweryfikować cztery rozbieżności dotyczące Przeprawy, limitu zaklęć, kart o równym numerze i kolejnych przeniesień. Porównać skany, przykładowe dane i odpowiedzi społeczności oraz [opisać propozycje wymagające decyzji](ZASADY_ZRODLOWE.md#weryfikacja-rozbieżności).
  - [x] Przeanalizować przeprawy, warunkowe skróty, wyniki akcji na polach i przejścia między planszami, w tym przejścia za pomocą kart. Skorzystać z [zebranych źródeł](../tools/data/board_mechanic_sources.json).
- [x] Przygotować wielokrotnego użytku definicje mechanik, parametry i format przypisań z momentem uruchomienia i warunkiem.
  - [x] Zapisać każdą mechanikę w osobnym JSON-ie z nazwą kodową, polskim opisem oraz typami i ograniczeniami parametrów. Sprawdzić zgodność nazw, wartości i odwołań.
  - [x] Zapisać odczytane akcje pod identyfikatorami kart i pól. Sprawdzić obie wartości złota, przedmioty obronne, premie zależne od przeciwnika, wybór nagrody i rzuty z kolejnymi tabelami.
  - [x] Sprawdzić odwołania, edycję zakresów i wariantów, odczyt po odświeżeniu oraz konflikt zapisu.
- [x] Opisać przebieg tury, kolejność i czas efektów. Przeanalizować kolejne przeniesienia oraz zebrać otwarte przypadki wymagające uzgodnienia przed implementacją.
- [x] Wskazać minimalny zestaw mechanik potrzebny do etapu 5 i przygotować przykłady do późniejszej weryfikacji.
- [x] Pokazać w przeglądarce mechaniki przypisane do kart i pól. Sprawdzić odczyt powiązań ze wspólnego katalogu.
  - [x] Pokazać opisy i parametry mechanik w edytorze kart i pól. Sprawdzić dodawanie, podmianę, odpinanie i zapis parametrów wybranego przypisania.

- [x] Porównać trzy odczyty OCR sześciu niejasnych pól, sprawdzić tabele po odbudowie plansz i uzupełnić warunkowe skutki ekwipunku oraz kart Grodu.

Bank obejmuje 71 definicji, 1661 przypisań na 647 kartach oraz 744 na 166 polach, razem z akcjami wewnątrz tabel i wyborów. Przejrzano także kartę Charakter, która służy do oznaczenia natury. Po migracji ocen eksport strukturalny obejmuje 277 kart i 104 pola. Raport wskazuje braki przy pozostałych wpisach. [Format i przypadki do korekty](ROZGRYWKA.md#wspólne-mechaniki-i-interakcje) · [Obsługa banku](NARZEDZIA.md#bank-i-przypisania-mechanik)

### Uzupełnienie — wygodny edytor na komputer

- [x] Rozdzielić podgląd, dane i mechaniki na panele wykorzystujące całe okno, z niezależnym przewijaniem i regulacją szerokości.
- [x] Uporządkować listę mechanik, udostępnić zwijanie przypisań i stale widoczne akcje zapisu.
- [x] Sprawdzić w Chromium karty, postacie, plansze, rewersy, edytory obrysów i tras oraz zapis zagnieżdżonych mechanik na kopii danych przy rozdzielczościach komputerowych.

### Uzupełnienie — wersje katalogu i ocena mechanik

- [x] Przenieść obecne dane do chronionej wersji SQLite. Porównać identyfikatory, treści, powiązania i sumy grafik z katalogiem wyjściowym.
- [x] Zapisywać kolejne importy jako osobne wersje. Sprawdzić dwa importy, izolację zapisanych korekt i eksport JSON wybranej wersji do Godota.
- [x] Dodać w edytorze przełączanie, oznaczanie i usuwanie wersji. Sprawdzić ochronę kilku wersji i zapis z dwóch otwartych widoków.
- [x] Zastąpić notatki trzema ocenami akcji, także w wariantach. Sprawdzić migrację, zapis, filtrowanie eksportu reguł i czytelność formularza w Chromium.
- [x] Ograniczyć eksport wybranej wersji do gotowej zawartości. Sprawdzić kartę, postać, pole, rewers, pionek, trasy oraz ponowny eksport po cofnięciu statusu.
- [x] Zablokować zatwierdzenie elementu z niegotową mechaniką, także w tabelach i wyborach. Sprawdzić odmowę zapisu i zatrzymanie eksportu po zmianie oceny mechaniki.
- [x] Usunąć metadane po imporcie i przenieść katalog źródłowy poza zasoby Godota. Porównać przypisania mechanik, utworzyć świeżą bazę edytora i uruchomić grę z pozostałymi zasobami.
- [x] Usunąć eksport scenariuszy z edytora. Sprawdzić w Chromium przycisk eksportu katalogu oraz odpowiedzi 404 z dawnych tras scenariuszy.

### Uzupełnienie — czytelność formularzy i nawigacji

- [x] Uporządkować odstępy i separatory mechanik. Sprawdzić kilka warunków, parametry i zagnieżdżone akcje w szerokim i wąskim panelu.
- [x] Przejrzeć przyciski w całym edytorze, ujednolicić ikony i podpowiedzi oraz poprawić górny pasek. Sprawdzić karty, plansze, rewersy i wersje w Chromium, także za pomocą klawiatury.
- [x] Dodać odrzucanie szkicu mechanik. Sprawdzić przywrócenie kolejności, statusu zagnieżdżonej akcji i warunków oraz kolejny zapis.

### Uzupełnienie — widok masowej podmiany rewersów

- [x] Przebudować wybór kart i podgląd rewersów. Sprawdzić układ przy szerokościach 1180, 1440 i 2560 px oraz pusty widok i różne rewersy.
- [x] Sprawdzić filtrowanie, wybór klawiaturą, podgląd pliku, zapis na kopii katalogu i zachowanie pozostałych kart.
- [x] Po pierwszym zaznaczeniu zawęzić wyniki do wspólnego rewersu. Sprawdzić odblokowanie listy, karty bez rewersu i zaznaczanie grupowe.

## 5. Pierwsza grywalna partia lokalna

- [x] Wskazać pierwsze wpisy z podstawki do przeglądu. Sprawdzić w katalogu dwie postacie, Charakter, Kamień, dwa wyposażenia, dwa zaklęcia i po dwie karty z dziewięciu podtypów Zdarzeń.
- [x] Porównać 26 wybranych awersów i źródła zasad z odczytami OCR oraz przypisaniami mechanik. Zapisać korekty i [wskazać braki banku](ZASADY_ZRODLOWE.md#otwarte-reguły-po-przeglądzie-26-kart-podstawki).
- [x] Odczytać korekty bezpośrednio z aktywnej wersji SQLite. Sprawdzić komplet kart, statusy także wewnątrz wariantów i linki edytora.
- [x] Porównać reguły użyte w prototypie z [opracowaniem instrukcji](ZASADY_ZRODLOWE.md). Zapisać stosowane uproszczenia i [otwarte rozstrzygnięcia](ZASADY_ZRODLOWE.md#otwarte-reguły-po-przeglądzie-26-kart-podstawki).
- [x] Sprawdzić rdzeń lokalnych tur na abstrakcyjnym grafie bez kart i postaci. Zweryfikować przekazanie kolejki, odrzucenie ruchu poza dostępną trasą, wykonanie efektu pola oraz wynik końcowy.
- [x] Przygotować miejsce na jawnie przekazany scenariusz. Sprawdzić, czy pusta konfiguracja otwiera ekran oczekiwania na dane.
- [x] Wczytać dane prototypu i zbudować stan partii, kolejność graczy, pozycje, podstawowe statystyki i talię.
  - [x] Sprawdzić w technicznym scenariuszu odrębne talie, odrzucenie uszkodzonych odwołań, początkowe statystyki i efekty gracza oraz widoczność ręki po zmianie tury.
- [x] Zaimplementować przebieg tury dla dwóch osób przy jednym komputerze. Obsłużyć przekazanie tury oraz prywatny widok, jeśli uczestnicy otrzymują ukryte informacje.
- [x] Zaimplementować rzut, wybór legalnego ruchu, wejście na pole oraz rozpatrzenie jego efektu w scenariuszu technicznym.
- [x] Wprowadzić dobieranie kart i podstawowe efekty scenariusza technicznego. Sprawdzić zachowanie współdzielone przez kartę i pole.
  - [x] Sprawdzić dopełnianie pola z niezerową liczbą kart, wyczerpanie talii, zmianę statystyki ze wspólnej akcji oraz sukces, porażkę i remis w próbach z rzutem.
  - [x] Sprawdzić limit ręki określony danymi, w tym utratę miejsca i wybór karty do odrzucenia bez przyjmowania spornego progu z instrukcji.
  - [x] Sprawdzić wybór, odmowę i kontynuację efektów, warunkowe dojście do pola, spotkanie drugiego gracza, płatność oraz alternatywne zakończenie partii w danych technicznych.
- [x] Obsłużyć zakończenie partii i wyświetlenie wyniku.
- [x] Przygotować prosty interfejs ze wspólnym motywem. Pokazać aktywnego gracza, dostępne akcje i opisy pola lub karty. Udostępnić zdarzenia do podpięcia audio i animacji.
  - [x] Sprawdzić otwarcie scenariusza z okna gry, komunikat walidacji, ponowną próbę i rozpoczęcie kolejnej partii po wyniku.
- [x] Sprawdzić podstawowe reguły w trybie headless i rozegrać scenariusz techniczny od startu do wyniku.
- [x] Zapisać [listę 26 kart testowych](ROZGRYWKA.md#karty-testowe-podstawki) i zatwierdzić rekordy w aktywnej wersji SQLite zgodnie z decyzją właściciela. Sprawdzić identyfikatory i statusy.
- [x] Przygotować uruchamialne warianty partii testowej z wybranych kart, statystyk postaci i pól podstawki. Sprawdzić start trzech wariantów w Godocie i przejście Dolnego Kręgu do testowego wyniku.
- [x] Uzupełnić bank o operacje, parametry, warunki i momenty potrzebne do tej partii. Sprawdzić ścieżkę od zmiany przedziału rzutu Barbarzyńcy w edytorze po wynik gry przy tym samym rzucie.
- [x] Skontrolować podział na rdzeń, bank i zawartość w zakresie ochrony ekwipunku. Rozliczać ochronę przed utratą jako reakcję na konkretną stratę. Sprawdzić konfigurowalny typ straty, kości, pole, wyniki i niezależne skutki w syntetycznym scenariuszu i w edytorze.
- [x] Uzgodnić rzut obronny na Bagnach, zakres Burzy i limit zaklęć przy Magii 5. Sprawdzić te przypadki w testach z danymi katalogu.
- [x] Przygotować dane pierwszej partii z zatwierdzonej listy kart i sprawdzić obsługiwane przypisania w testach katalogu.
- [x] Udostępnić pierwszą partię bezpośrednio w menu gry. Sprawdzić planszę, pozycje graczy, pole celu, wskazania legalnego ruchu i awers odkrytej karty.
- [x] Przejść pełną partię w oknie Godota przez zwykłe akcje z menu do wyniku. Sprawdzić także rozpoczęcie rewanżu.

Dwie osoby mogły przejść wariant techniczny Dolnego Kręgu do wyniku przy Studni Wieczności. Poniższe wyniki dokumentują dotychczasową ścieżkę lokalną. Jej dalsze zadania przeniesiono do etapów 5A i 5B.

- [x] Zastąpić wybór wariantów przyciskiem „Nowa gra”. W Godocie sprawdzić ekran ustawień dwóch graczy ludzkich, zmianę postaci, podgląd kart, danych startowych i przejście do partii.
- [x] Rozpoczynać partię na polach MGR i ograniczyć wszystkie drogi do Dolnego Kręgu. Sprawdzić obie kolejności postaci, legalne kierunki i brak celu testowego przy Studni Wieczności.
- [x] Wykonać przypisania wszystkich pól Dolnego Kręgu. Sprawdzić dobieranie, rzuty, walki, usługi, naturę, dodatkowy ruch i przeniesienie przez edytor, eksport i testy deterministyczne. Zapisać przyjęte interpretacje i ograniczenia.
  - [x] Uzgodnić tabelę Czarownicy z materiałem społeczności, zapisać opis i przypisanie w edytorze. Sprawdzić sześć wyników, obie opcje zmiany statystyk i sumę kontrolną grafiki planszy. [Korekta Osady](ZASADY_ZRODLOWE.md#czarownica-w-osadzie)
- [x] Przygotować listę miejsc dla 2–6 graczy i osobny wybór postaci. W Godocie sprawdzić dodawanie, usuwanie, anulowanie, zachowanie wyborów i blokadę startu przy pustym miejscu.
- [x] Dodać sześć postaci z kart podstawki i przypisaniami z Banku Mechanik. Sprawdzić pola MGR, statystyki, efekty startowe i wykonanie zdolności. Zdolności zależne od pól i rodzaju walki sprawdzić także na danych syntetycznych. [Pula postaci](ROZGRYWKA.md#postacie-dostępne-w-nowej-grze)
- [x] Sprawdzić pełną kolejkę sześciu graczy, wybór celu na wspólnym polu, rozliczenie starcia i kolejność reakcji na zaklęcie.

### Ustawienia wyświetlania

- [x] Dodać tryby okna, wybór monitora i rozmiaru oraz skrót Alt+Enter. Sprawdzić trzy tryby i odłączenie ekranu na X11 oraz obsługiwane tryby na natywnym Waylandzie.
- [x] Zapisać zatwierdzone ustawienia w `user://`. Sprawdzić wartości domyślne, uszkodzony plik, ponowny start i automatyczne cofnięcie po 15 sekundach.
- [x] Udostępnić ustawienia z menu i partii. Sprawdzić sześć skal HUD, reakcję na odmowę VSync, limit FPS oraz zachowanie stanu partii.
- [x] Sprawdzić układ w 13 rozmiarach i obejrzeć zrzuty sześciu proporcji. Sprawdzić planszę, podgląd karty i dostępność dialogów. Zapisać [wyniki i ograniczenia](OPRAWA.md#ustawienia-wyświetlania).
- [x] Zastąpić formularz w oknie sceną „Opcje” z górnymi zakładkami. Sprawdzić otwarcie z menu i partii, wypełnienie widoku, powrót do tury i potwierdzenie zmian.
- [x] Umieścić „Opcje” i „Wyjdź z gry” na liście akcji menu głównego. Sprawdzić zamknięcie procesu z zapisem bieżącego rozmiaru okna.
- [x] Sprawdzić kompilację i eksport Windows x86-64. Odczytać PCK i potwierdzić format pliku wykonywalnego oraz obecność bibliotek. [Wyniki odbioru](ODBIOR_5A.md#próby-odbioru)
- [ ] Uruchomić wyeksportowane wydanie na Windowsie i sprawdzić działanie okna. Potwierdzić VSync na sterowniku z obsługą przełączania i przejścia między fizycznymi monitorami o różnych DPI.

## 5A. Refaktoryzacja architektury gry lokalnej

Zakres kończy się działającym menu i silnikiem uruchamianym z zatwierdzonego katalogu bez GUI. Produkcyjny obieg obejmuje istniejący edytor, standardowy eksport, silnik i warstwę prezentacji. Docelowy ekran partii, plansza, HUD i jego tymczasowy zamiennik są poza zakresem. „Rozpocznij grę” pozostaje nieaktywne przy każdej konfiguracji. Na później pozostają oprawa fantasy, animacje, efekty i audio, AI, pełne zapisy, zarządzanie modami, nowe karty i postacie, kolejne kręgi oraz finał. [Uzgodnienie zakresu](DECYZJE.md#27-listopada-2026--refaktoryzacja-przed-dalszym-rozwojem-gry)

Pracę dzielimy na poniższe pakiety. Przy wznowieniu bierzemy pierwszy otwarty pakiet z gotowymi zależnościami. Po każdym istotnym kroku zapisujemy w dzienniku sprawdzony wynik, polecenie lub dowód, blokady i najbliższe zadanie. Decyzje architektoniczne zapisujemy po uzgodnieniu. Zmiany kolejności lub zakresu zgłaszamy do uzgodnienia.

### 5A.1. Audyt i zabezpieczenie punktu odniesienia

- [x] Spisać zakres, kolejność i warunki odbioru z załącznika. Powiązać checklistę z dokumentami tematycznymi, decyzją i dziennikiem.
- [x] Przeczytać instrukcje projektu, dokumentację, dziennik i skille środowiska oraz Godota. Sporządzić mapę faktycznych punktów wejścia, zależności i testów. Przejrzeć `Bootstrap*`, `MatchBoard`, `options.tscn`, `UI/OptionsScreen`, `Display/`, `Gameplay/`, testy .NET, próby Godota oraz dostępne testy edytora, katalogu, eksportu i banku.
- [x] Prześledzić obieg od SQLite i edytorów kart, postaci, pól, geometrii, tras, mechanik i warunków po walidator i standardowy eksport. Sprawdzić `tools/catalog_versions.py`, `catalog.py`, `card_catalog.py`, `card_fields.py`, `board_catalog.py`, `mechanic_catalog.py`, `card_viewer.py` i `card_view/`, w tym `board_edit.js` oraz `mechanics.js`, lub ich aktualne odpowiedniki.
- [x] Odczytać wybraną wersję lokalnego SQLite i porównać ją z katalogiem początkowym, zwykłym eksportem i danymi scenariuszy. Ustalić przyczynę pustego eksportu plansz. Dla 14 pól, tras, reguł, ośmiu dotychczasowych postaci, kart, wyposażenia i grafik przypisać źródło, status, użycie i brakujący krok. Odróżnić wpisy gry od rekordów wyłącznie graficznych. Zapisać wymagane zatwierdzenia lub korekty do rozstrzygnięcia. Sprawdzenia zapisu i eksportu wykonywać na osobnej bazie i w osobnym celu eksportu. [Punkt odniesienia](NARZEDZIA.md#eksport-w-refaktoryzacji)
- [x] Prześledzić `LowerRingScenario` → `LocalTestScenario`, `local_game.py`, `local_test.py`, `local_characters.py`, obie listy `tools/data/local_*_cards.json` i oba JSON-y z `game/assets/scenarios/`. Rozpoznać konwersję przypisań, postaci, kart, pól, tras i talii oraz założenia demonstracyjne. Ustalić, które elementy przejmą silnik, istniejący eksport lub testy.
- [x] Zapisać bazowe wyniki testów silnika, narzędzi, menu i wyświetlania. Ustalić, które próby wymagają dostosowania po usunięciu starego ekranu. Udokumentować faktycznie uruchomione polecenia oraz rozbieżności.
  - [x] Zabezpieczyć odczyt wersji SQLite i sumy paczki, porównać rekordy po identyfikatorach i grafiki po sumach treści. Sprawdzić publikację z odrębnej kopii oraz zachowanie paczki po odmowie publikacji.
  - [x] Powtórzyć próby .NET, start Godota, konfigurację graczy, opcje i próbę eksportu z edytora. Zapisać logi i opisać zależności prób od starego ekranu.

Wyniki audytu opisano w [narzędziach](NARZEDZIA.md#punkt-odniesienia-5a1), [rozgrywce](ROZGRYWKA.md#audyt-generatorów-5a1), [oprawie](OPRAWA.md#audyt-interfejsu-5a1) i [dzienniku](DZIENNIK.md#27-listopada-2026--audyt-i-punkt-odniesienia-5a1).

### 5A.2. Zabezpieczenie logiki i usunięcie starego ekranu

- [x] Wydzielić użyteczną logikę ze starego widoku i zabezpieczyć konwersje oraz dane znalezione w generatorach. Zachować użyteczne modele `LocalMatch`, `MatchSetup`, `BoardSpace`, `BoardLink`, `CardSetup`, `DeckSetup` i `MatchDecks`, jeśli odpowiadają nowej ścieżce. Pokryć przenoszone zachowania próbami przed usunięciem ich dotychczasowego źródła.
  - [x] Wydzielić odczyt JSON i szkic składu z Bootstrap. Uruchomić próby odczytu, konfiguracji graczy, reakcji, widoczności rąk, ruchu, wyniku i ponownej inicjalizacji przed wycofaniem widoku.
  - [x] Odtworzyć oba scenariusze poza paczką gry na kopii katalogu. Porównać dane i grafiki oraz sprawdzić wykonanie konwersji w testach .NET.
- [x] Wycofać widok planszy, HUD, panel partii i wyniku, programowe kontrolki, kod renderowania i odnośniki nawigacji do partii. Zachować reguły, dane, grafiki oraz geometrię. Sprawdzić start aplikacji, brak wejścia na usunięty ekran i blokadę „Rozpocznij grę” także przy poprawnej konfiguracji. Komunikat o pracach nad ekranem jest opcjonalny.
  - [x] Uruchomić Godota w trybie headless oraz na X11. Sprawdzić menu, blokadę przy pustym i pełnym składzie, dawny argument CLI, opcje, fokus, 13 rozmiarów, ponowny odczyt ustawień i wyjście z zapisem rozmiaru okna.

Wyniki prób zapisano w [dzienniku](DZIENNIK.md#27-listopada-2026--wycofanie-ekranu-partii-5a2). Wejście przez `--local-match` usunięto razem z ekranem partii.

### 5A.3. Katalog, silnik i inicjalizacja bez scenariusza

- [x] Włączyć konwersję do standardowej publikacji i wczytywać jedną migawkę danych wykonawczych. Sprawdzić eksport dwóch rewizji, wycofanie wpisu oraz przywrócenie paczki przy awarii.
- [x] Odtworzyć regresje z plików w `tests/` i przeprowadzić rozgrywkę na zatwierdzonym eksporcie. Sprawdzić też trasę o niezależnych ID, brak celu, zmianę z edytora i uruchomienie menu w Godocie.

- [x] Usunąć scenariusze ze ścieżki normalnej gry, w tym pozostałe stałe ścieżki, metody startu i wejścia demonstracyjne. Przenieść potrzebne dane i generowanie techniczne do `tests/`. Wycofać stare pliki z paczki gry i produkcyjne listy oraz generatory po zabezpieczeniu użytecznej logiki i potwierdzeniu pochodzenia danych w 5A.1–5A.2. Usunąć nieaktualne instrukcje i sprawdzić odwołania oraz paczkę zasobów.
- [x] Ustalić na podstawie audytu miejsce adaptacji danych (standardowy eksport, odczyt w grze lub istniejące warstwy obu). Zachować jeden obieg publikacji, filtrowanie, walidację zagnieżdżonych akcji, zasoby powiązane, usuwanie wycofanych wpisów i bezpieczną podmianę plików. Sprawdzić regresje eksportu, w tym eksport po cofnięciu zatwierdzenia i zachowanie poprzedniej paczki w razie błędu. [Kontrakt narzędzi](NARZEDZIA.md#eksport-w-refaktoryzacji)
- [x] Wykonać wymagane konfiguracje istniejącego banku, zachowując reguły kart, postaci, pól, tur, walki i kolejność rozpatrywania. Sprawdzić akcje, warunki, reakcje, opcjonalność, wybory i zagnieżdżenia na danych eksportowanych oraz syntetycznych. Wskazać nieobsługiwane kombinacje z identyfikatorem rekordu i przypisania. [Kontrakt silnika](ROZGRYWKA.md#założenia-silnika-po-refaktoryzacji)
- [x] Wczytać obszary, zatwierdzone pola i trasy standardowego eksportu. Sprawdzić 14 pól Dolnego Kręgu i ich reguły, kierunki, połączenia jedno- i dwukierunkowe, warunkowe i szczególne trasy w zakresie wymaganym przez dane. Sprawdzić legalne ruchy oraz odrzucenie błędnych decyzji. Wymusić dostępność pól przy każdym sposobie zmiany pozycji, w tym przeniesieniu i dodatkowym ruchu. Sprawdzić działanie na niezależnych identyfikatorach.
- [x] Przygotować postacie, dane początkowe, talie i zasoby na podstawie katalogu i zasad. Sprawdzić MGR, statystyki, naturę, wyposażenie, kopie, zasady dobierania, tasowania, odkładania i ponownego użycia oraz brak grafik pomocniczych w taliach. Opisać braki danych zamiast odtwarzać demonstracyjne pule.
- [x] Uruchomić `LocalMatch` z zatwierdzonej paczki i zwalidowanej konfiguracji graczy bez zależności od GUI. Korzystać z tego samego źródła dostępności w konfiguracji i inicjalizacji. Sprawdzić diagnostykę niespójnej paczki, niedostępnych zależności, braku zawartości, nieobsługiwanych przypisań i błędnej konfiguracji. Zmiana eksportu ma być widoczna dla nowej partii, z zachowaniem spójnych danych już trwającej.
- [x] Sprawdzić produkcyjne źródło losowości bez demonstracyjnych ziaren, narzuconych rzutów i kolejności kart. Zachować mechaniki wpływające na losowanie i wstrzykiwanie kontrolowanej losowości w testach.
- [x] W teście integracyjnym utworzyć rzeczywistą partię i wykonać kolejne legalne tury, rzuty, ruchy, badanie pól, dobieranie, walkę i inne obsługiwane interakcje. Pełne zwycięstwo zależy od dostępności zasad finału. Na kopii bazy dodać lub zmienić wpis korzystający z obsługiwanej mechaniki, zatwierdzić go i sprawdzić jego wpływ na następną partię po zwykłym eksporcie, bez zmiany kodu ani generowania scenariusza.

Opublikowano wersję 1, rewizję 15. Próby potwierdziły zachowanie 14 pól, ruch, kilka tur, dobieranie i walkę na nowej paczce. Zatwierdzona pula zawiera dwie postacie. Stany pozostałych reguł i zależności zapisano w [diagnostyce publikacji](NARZEDZIA.md#publikacja-danych-partii-5a3) i [opisie silnika](ROZGRYWKA.md#inicjalizacja-z-katalogu-po-5a3). [Wyniki 5A.3](DZIENNIK.md#27-listopada-2026--inicjalizacja-partii-z-katalogu-5a3)

### 5A.4. Sceny, konfiguracja graczy i nawigacja

- [x] Wdrożyć osobne sceny ekranów i komponentów. W próbie Godota sprawdzić wielokrotne przejścia, zwolnienie zamkniętych scen oraz fokus po powrocie i zamknięciu modala.
- [x] Rozszerzyć model składu i próbę .NET o stabilne ID, walidację Unicode, losowanie, pojemność oraz przekazanie nazw do silnika. W Godocie sprawdzić te operacje z zatwierdzoną paczką i na izolowanej puli testowej.
- [x] Zebrać wyniki kompilacji, importu, testów menu i wyświetlania oraz zrzuty ekranów. Zapisać osobno wyniki prób monitorów i ograniczenia środowiska.

- [x] Wydzielić menu główne, konfigurację nowej gry i wybór postaci do edytowalnych scen `.tscn`. Dostosować istniejące `options.tscn`. Ograniczyć Bootstrap do uruchamiania aplikacji. Sprawdzić ścieżki przejść, powrót i fokus, zachowanie konfiguracji, zwalnianie scen i jednokrotne wywołanie sygnałów po wielokrotnym otwarciu. Zachować „Wyjdź z gry” i zapis rozmiaru okna.
- [x] Utworzyć wspólny Theme i sceny kafelka gracza, podglądu karty oraz modala z wykorzystaniem obecnego mechanizmu potwierdzenia wyświetlania. Przyjąć prostą stylistykę. Sprawdzić użycie Theme, warianty i stany kontrolek, proporcje kart, brak grafiki, nawigację klawiaturą i blokowanie interakcji pod modalem. [Wymagania interfejsu](OPRAWA.md#interfejs-po-refaktoryzacji)
- [x] Przenieść konfigurację poza kontrolki. Sprawdzić 2–6 miejsc, stabilne identyfikatory po edycji i usunięciu sąsiada, wolne nazwy domyślne, ręczne nazwy do 24 znaków, odrzucanie pustych i powtórzeń, obcięcie skrajnych spacji, przekazanie nazw do silnika i oznaczenie zajętych postaci.
- [x] Ustalić porównanie nazw Unicode, limit 24 znaków i zachowanie składu po powrocie do menu. Udokumentować interfejs i sposób przekazania składu do silnika. [Decyzja](DECYZJE.md#27-listopada-2026--nazwy-i-zachowanie-konfiguracji-5a4) · [Sceny](OPRAWA.md#sceny-i-nawigacja) · [Silnik](ROZGRYWKA.md#nowa-gra-w-dolnym-kręgu)
- [x] Dodać losowanie na kafelku i w wyborze postaci. Przetestować ręczny wybór, ponowne losowanie, pomijanie zajętych postaci, pomijanie obecnej przy dostępnych alternatywach, brak dostępnych wyników, zatwierdzenie ze zwolnieniem poprzedniej postaci i anulowanie z przywróceniem zatwierdzonego wyboru.
- [x] Sprawdzić funkcjonalnie i wizualnie wszystkie ekrany oraz modal przy minimalnym oknie, różnych proporcjach, wszystkich skalach, długich nazwach, dynamicznych 2–6 miejscach i klawiaturze. Sprawdzić tryby okna, monitory i rozmiary, Alt+Enter, VSync, limit FPS, zapis, przywrócenie, potwierdzenie i automatyczne cofnięcie ustawień. Wykorzystać Godot MCP, gdy dostępny. [Dotychczasowe próby](OPRAWA.md#weryfikacja)

Próby Godota i .NET przeszły na zatwierdzonej paczce i osobnej puli sześciu postaci. Sprawdzono X11, dwa wirtualne monitory i natywny Wayland. Włączenie VSync na obsługiwanym sterowniku, fizyczne monitory o różnych DPI i Windows pozostają w sprawdzeniach platformowych. [Wyniki 5A.4](DZIENNIK.md#27-listopada-2026--sceny-i-konfiguracja-graczy-5a4)

### 5A.5. Odbiór, dokumentacja i przekazanie

- [x] Powtórzyć regresje z tej samej rewizji paczki, porównać świeży eksport SQLite z plikami gry i sprawdzić zapis oraz publikację w Chromium na kopii.
- [x] Powtórzyć próby Godota na odizolowanych profilach, otworzyć sceny w edytorze i zapisać dowody w `.cache/checks/5a5/`. Rozdzielić kompilację zarządzaną, paczkę, eksport aplikacji i start na każdej platformie.
- [x] Zweryfikować instrukcje i odnośniki. Do raportu odbioru dołączyć inwentarz zmian względem punktu odniesienia i wskazać zależności 5B.

- [x] Uaktualnić dokumenty rozgrywki, oprawy, narzędzi i zasobów wraz z instrukcjami uruchamiania. Udokumentować faktyczne API inicjalizacji i silnika oraz katalog komponentów UI wskazany w `AGENTS.md`. [Zakres API](ROZGRYWKA.md#api-dla-przyszłego-ekranu-partii) · [Katalog komponentów](OPRAWA.md#katalog-komponentów)
- [x] Utrwalić standardy kolejnych etapów w `AGENTS.md`, zachowując pozostałe instrukcje. Objąć przyrostowe rozwijanie jednej gry, nadrzędność edytora, standardowy eksport, dostępność i diagnostykę, granicę reguł i danych, inicjalizację i losowość, separację testów, sceny i nawigację, Theme, ponowne użycie komponentów, granice logiki i UI, responsywność oraz weryfikację funkcjonalną i wizualną.
  - [x] Opisać procedurę rozwoju silnika od sprawdzenia danych, zasad, banku i obecnej implementacji, przez ponowne użycie albo uzasadnione rozszerzenie, po sprawdzenie zgodności edytora, eksportu i silnika. Powiązać procedurę budowy ekranów z istniejącymi scenami, wariantami Theme, katalogiem komponentów i testami. Szczegóły pozostawić w dokumentach tematycznych.
  - [x] Dostosować lokalne skille Godota/C# i środowiska do wdrożonej organizacji, powtarzalnych poleceń i aktualnych ścieżek testów. Sprawdzić zgodność instrukcji, skilli i dokumentów, w tym odnośniki z `AGENTS.md`.
- [x] Przejść testy C#, edytora, katalogu, banku, eksportu i interfejsu oraz audyt granic warstw. Sprawdzić brak ścieżek demonstracyjnych, list produkcyjnych, duplikatów źródeł, komponentów i stylów. Otworzyć sceny w edytorze. Rozważyć automatyczną kontrolę zależności od scenariuszy, jeśli obecne testy jej nie pokrywają.
- [x] W devcontainerze wykonać `bash scripts/check-game.sh` oraz `python3 scripts/check-mcp.py` z otwartym projektem na hoście. Zapisać osobno wyniki kompilacji, eksportu i uruchomienia dla Linuksa i Windowsa oraz ograniczenia sprzętu i środowiska. Zaliczać wyłącznie faktycznie wykonane próby.
- [x] Przygotować raport zamknięcia. Zebrać wykonany zakres i decyzje, listę plików dodanych, zmienionych i usuniętych, logikę odzyskaną z UI i generatorów, usunięte zależności, obieg danych i wykonanie reguł, zmiany i uzasadnienia dotyczące modelu, edytora i eksportu, niespójności danych, sceny, Theme, komponenty i granice warstw, zmiany instrukcji i skilli, wyniki i pominięte próby, niespełnione kryteria, ograniczenia oraz informacje potrzebne do etapu 5B.

Odbiór zamknięty na wersji 1, rewizji 15. Eksport obu wydań x86-64 i start wydania linuksowego potwierdzone. Próby na Windowsie i sprzęcie pozostają w [ustawieniach wyświetlania](#ustawienia-wyświetlania). [Raport i inwentarz](ODBIOR_5A.md)

### Ustalenia etapu 5A

- [x] Zweryfikować 14 pól Dolnego Kręgu na podstawie OCR, zasad, przypisań i próby silnika. Zatwierdzić 10 sprawdzonych pól oraz potwierdzić zakres standardowego eksportu na kopii katalogu. [Wynik przeglądu](NARZEDZIA.md#gotowość-pól-dolnego-kręgu)
- [x] Zapisać i zatwierdzić reguły Uroczyska i Karczmy z wyjściami czasowo niedostępnymi w partii Dolnego Kręgu. Sprawdzić zapis w edytorze, eksport, dobieranie w Uroczysku i zachowanie obu wyników przeniesienia w Karczmie.
- [x] Zweryfikować Miecz i Sztylet, zatwierdzić je razem z akcjami Płatnerza w Osadzie i sprawdzić zakup oraz premię w walce.
- [x] Zapisać uzgodniony opis Studni Wieczności i jej cztery przypadki. Sprawdzić dane i przebieg w silniku z kartą oraz bez niej.
- [x] Zweryfikować pełne źródło Relikwiarza, skonfigurować ochronę w dwóch polach i zwycięstwo nad demonami, sprawdzić zapis, eksport i próby syntetyczne, zatwierdzić pole i kartę. [Reguły źródłowe](ZASADY_ZRODLOWE.md#uroczysko-i-studnia-wieczności)
- [x] Ustalić bazę do odbioru i wyjaśnić różnice puli. Odbiór używa wersji głównej 1 w rewizji 15. Braki zatwierdzeń i zależności od dalszych pól opisuje [raport](ODBIOR_5A.md#dane-i-silnik).
- [x] Ustalić miejsce adaptacji danych i reguły dostępności. Konwersja działa w standardowym eksporcie, a przed inicjalizacją silnik sprawdza migawkę i skład. [Obieg i diagnostyka](NARZEDZIA.md#publikacja-danych-partii-5a3)

### Przywrócenie puli postaci podstawki

- [x] Porównać dawne postacie z bieżącym katalogiem SQLite i sprawdzić reguły, pola startowe oraz zależności kart.
- [x] Opublikować co najmniej siedem postaci z podstawki przez standardowy eksport. Sprawdzić ponowny odczyt w edytorze, diagnostykę zależności i dostępność po wycofaniu rekordu.
- [x] Sprawdzić wybór w Godocie oraz inicjalizację wszystkich sześcioosobowych składów i zdolności w aktualnej partii Dolnego Kręgu. [Aktualna pula postaci](ROZGRYWKA.md#postacie-dostępne-w-nowej-grze)

### Pełny ekran przed akceptacją refaktoryzacji

- [x] Odtworzyć cofnięcie pełnego ekranu i sprawdzić sposób odczytu trybu oraz rozmiaru w Godocie.
- [x] Poprawić przejście i potwierdzanie pełnego ekranu bez utraty bezpiecznego cofania zmian. Sprawdzić natywny Wayland, X11 i kompilację oraz eksport Windows. [Wyniki](DZIENNIK.md#27-listopada-2026--potwierdzenie-pełnego-ekranu)
- [x] Sprawdzić uruchomienie osadzone w Godocie i osobne okno na układzie ekranów hosta. Zweryfikować komunikat w osadzeniu i przejście w pełny ekran w samodzielnej grze.
- [ ] Sprawdzić uruchomienie i przełączanie pełnego ekranu na Windowsie.

## Przebudowa banku mechanik

- [x] Prześledzić bank od f567cfc do bieżących przypisań i wskazać specjalizacje.
- [x] Zastąpić złożone efekty kompozycjami w źródle i przenieść wszystkie wersje SQLite z zachowaniem ocen.
- [x] Sprawdzić zapis w edytorze, eksport, wykonanie zmienionych kompozycji i regresje.
- [x] Utrwalić kryteria odbioru, kontrolę architektury i raport.

[Raport, inwentarz i próby](BANK_MECHANIK.md)

## Podział odpowiedzialności przed 5B

- [x] Przejrzeć kod produkcyjny i ustalić granice na podstawie miejsc zapisu stanu oraz zależności. Zabezpieczyć wyniki prób silnika i eksportu z rewizji po przebudowie banku.
- [x] Oddzielić przygotowanie danych od stanu partii. Wydzielić właścicieli stanu uczestników, planszy, spotkań i zaklęć. Sprawdzić dotychczasowe próby po każdym wydzieleniu.
- [x] Oddzielić stos i decyzje od operacji domenowych. Sprawdzić podmiot, kartę, kolejność, reakcje i przerwania.
- [x] Oddzielić kompilację przypisań od składania migawki i publikacji. Porównać wynik eksportu z punktem odniesienia i uruchomić go w silniku.
- [x] Utrwalić granice w instrukcjach i sprawdzić kontrolę architektury, regresje, kompilację, import, start Godota i MCP. Zapisać wyniki oraz otwarte problemy w raporcie.

[Pomiary, audyt i wyniki odbioru](DZIENNIK.md#28-listopada-2026--podział-odpowiedzialności-przed-5b)

## Edytor zawartości i wykonanie mechanik przed 5B

Zakończono odbiór edytora i silnika dla istniejących mechanik. Próby obejmują odrębne ścieżki wykonania, klasy równoważności i wartości graniczne. Dolny Krąg stanowi jedną z prób regresji. [Raport końcowy](AUDYT_EDYTORA_PRZED_5B.md#odbiór-końcowy-przed-5b)

- [x] Sporządzić macierz definicji, parametrów, warunków i ścieżek kompilacji oraz wskazać luki. [Macierz banku](MACIERZ_BANKU_PRZED_5B.md)
- [x] Uporządkować trasy i zweryfikować migrację, zapis przez edytor, eksport oraz legalne cele ruchu.
- [x] Uprościć grupy i listy po dotarciu. Sprawdzić kolejność, zachowanie starych niestandardowych nazw w metadanych, zapis i wykonanie.
- [x] Wyprowadzić kontekst bezpośrednich czynności z drzewa w edytorze. Zachować zastane niestandardowe momenty, wskazać je do weryfikacji i sprawdzić zagnieżdżony zapis.
- [x] Wprowadzić semantyczne dane decyzji i przenieść teksty do prezentacji. Sprawdzić tożsamość wyboru, migrację tekstów oraz wykonanie po wznowieniu. [Odbiór](AUDYT_EDYTORA_PRZED_5B.md#decyzje-i-podpisy)
  - [x] Nadać wariantom stabilne identyfikatory i przenieść zastane podpisy do danych prezentacji. Sprawdzić migrację kilku wersji, zapis i ponowny odczyt oraz zwykły eksport.
  - [x] Udostępnić źródło, rodzaj decyzji i skutki opcji w API partii. Sprawdzić wybór po identyfikatorze przy filtrowaniu, zagnieżdżeniu i wznowieniu.
  - [x] Usunąć tekstowe API i zależność silnika od prezentacji. Sprawdzić rozdzielone dane wykonania i prezentacji, migrację oraz testy decyzji po ID.
- [x] Wprowadzić wersjonowane grupy przeciwników z kontrolą zależności. Sprawdzić przypisania kart i przeciwników generowanych oraz kilka nakładających się grup. [Odbiór](AUDYT_EDYTORA_PRZED_5B.md#grupy-przeciwników)
  - [x] Zapisać grupy pod stałymi identyfikatorami w każdej wersji. Sprawdzić migrację, zmianę nazwy, konflikt zapisu i blokadę usuwania używanej grupy.
  - [x] Udostępnić członkostwo kart i grupy przeciwnika generowanego w edytorze. Sprawdzić zapis, ponowny odczyt, publikację i wycofanie karty.
  - [x] Sprawdzić premie i automatyczną wygraną na niezależnych danych, w tym brak dopasowania, nakładające się grupy i wznowienie walki po wyborze.
- [x] Przenieść konfigurator grup do głównej nawigacji. Sprawdzić układ w małym i dużym oknie, klawiaturę, wyszukiwanie, filtry, zachowanie zaznaczenia, przejście do używającego rekordu oraz zapis i eksport wersji w Chromium. [Odbiór](AUDYT_EDYTORA_PRZED_5B.md#ekran-grup-przeciwników)
- [x] Wykonać warunki pustego pola i dostępności planszy dla zwykłych efektów. Sprawdzić formularz, szkic, odmowę zapisu błędnego odwołania, zwykły eksport, zmianę dostępności, kolejność względem spotkania i wznowienie po opcjonalnej decyzji. [Wyniki](AUDYT_EDYTORA_PRZED_5B.md#warunki-pola-i-planszy)
- [x] Uzgodnić walidację tabel rzutów w formularzu, API, publikacji i silniku. Sprawdzić szkic, zmianę kości, luki, korektę statystyką oraz przypadki błędne.
- [x] Ujednolicić selektor dowolnego przeciwnika, karty i grupy. Sprawdzić współdzielone dopasowanie we wszystkich zaimplementowanych kontekstach.
  - [x] Sprawdzić filtr grupy wewnątrz reakcji na przegraną z alternatywnymi warunkami pola, ekwipunku i parametru walki.
  - [x] Sprawdzić próbę zwycięstwa przed walką z przeciwnikiem generowanym, z odmową oraz wynikiem należącym do niewłaściwej grupy.
  - [x] Porównać wartości selektora z dopasowaniem silnika i diagnostyką kompilatora. Sprawdzić filtr dla karty, grupy, statystyki, przeciwnika generowanego i starcia łączonego.
  - [x] Sprawdzić, czy selektor filtra odrzuca kartę, która przestała być wrogiem między otwarciem formularza a zapisem.
  - [x] Sprawdzić linki użyć kart, postaci i pól, kopiowanie wersji oraz odrębny zapis grup po skopiowaniu.
  - [x] Wykonać selekcję na potrzeby wyposażenia, dodatkowych rzutów postaci i generowanego przeciwnika. Sprawdzić kilka grup i brak dopasowania.
  - [x] Sprawdzić filtr statystyki i oddzielne grupy w wynikach jednego rzutu zdolności oraz zachowanie po odmowie wcześniejszej reakcji.
- [x] Zweryfikować kompletną walidację formularza, bezpośredniego API, publikacji i ładowania. Sprawdzić klasy danych kart, postaci, plansz, pól, geometrii, tras, grup i mechanik oraz klasy parametrów, warunków i zależności.
  - [x] Sprawdzić zagnieżdżenia, warianty, koszty, nagrody, ilości, czasy trwania, cykle, granice typów, statusy, szkice, edycję, usuwanie, referencje oraz równoczesne zapisy i izolację wersji.
  - [x] Sprawdzić komunikaty przy inputach, niepoprawne żądania i dane konfiguracyjne niezaimplementowanych mechanik.
  - [x] Sprawdzić diagnostykę kompilacji w panelu przypisania, zwykłą publikację rekordu z nieobsługiwanym przypisaniem i zachowanie szkicu poprawnego strukturalnie.
  - [x] Przejść wszystkie definicje mechanik i warunków w Chromium. Porównać kontrolki i wartości domyślne z bankiem oraz sprawdzić zgodność zależnej widoczności.
  - [x] Sprawdzić eksport zagnieżdżonych alternatyw przy granicznej liczbie warunków oraz jednokrotne wykonanie gałęzi przez silnik.
  - [x] Sprawdzić granice typu liczbowego, szkic karty bez MGR, sprawdzenie błędnego parametru w formularzu, cykl kart stanu i konflikt zapisu karty.
  - [x] Sprawdzić zależności `when` zadeklarowane w banku, równoczesną edycję pola, błędny format JSON, nakładające się wyniki zdolności oraz nieprywatną talię zaklęć.
  - [x] Sprawdzić typ celu przy stosowaniu karty stanu, zmianę jej klasyfikacji podczas użycia, usuwanie wersji oraz blokadę usuwania grupy wskazanej jako cel pominięcia spotkania.
  - [x] Sprawdzić nieznany obszar, błędną adnotację i nadmiarową właściwość trasy przy publikacji oraz powtórzoną trasę w ładowanej migawce.
- [x] Ujednolicić odmowę dla zaimplementowanych czynności, grup, wariantów i reakcji. Sprawdzić warunki, niedostępny cel, koszt, zagnieżdżenia i wznowienie.
  - [x] Sprawdzić przyjęcie i odmowę automatycznej wygranej z karty oraz wygraną ze wskazanym przeciwnikiem generowanym. Zmierzyć skutki dla kart, zasobów i zużycia rzutów.
  - [x] Sprawdzić dostępność wariantu z deterministycznymi zmianami statystyk, warunkiem i zagnieżdżoną wymianą przed pobraniem kosztu. Osobno sprawdzić zakup przy dolnej granicy złota i sprzedaż przekraczającą limit nagrody.
  - [x] Sprawdzić przyjęcie, odmowę i brak kosztu dla niedostępnej wymiany po rzucie oraz odmowę celu zaklęcia przy różnych ustawieniach momentu.
  - [x] Sprawdzić pełne rozliczenie pojedynczej wymiany po wyborze, wznowienie po reakcji i odmowę na odrębnych ścieżkach celowania zaklęć.
  - [x] Sprawdzić obowiązkową obronę przed skutkiem zaklęcia oraz dobrowolną obronę z możliwą odmową po przekazaniu reakcji.
  - [x] Sprawdzić wznowienie utraty tej samej karty po zmianie pozycji w ekwipunku oraz zakończenie utraty po usunięciu ostatniego celu w reakcji.
- [x] Sklasyfikować 15 historycznych momentów uruchomienia na podstawie źródeł. Zapisać zależności wykonawcze oraz otwarte rozstrzygnięcie, zachowując przypisania i oceny. [Analiza wpisów](AUDYT_EDYTORA_PRZED_5B.md#historyczne-momenty-zagnieżdżonych-przypisań)
- [x] Domknąć otwarte ustalenia pierwotnego audytu dotyczące kontrolek, ignorowanych parametrów, powielonych kontraktów i zależności istniejących mechanik.
  - [x] Sprawdzić cele pominięcia tury w kompozycji i po decyzji. Porównać obszar bieżącej planszy, krąg i wskazaną postać oraz skutek odmowy.
  - [x] Sprawdzić warunek minimalnej liczby przedmiotów, przyjaciół i zaklęć względem podmiotu ramki.
  - [x] Sprawdzić cele obszaru i wszystkich graczy dla zmian statystyk, leczenie w obszarze oraz wskazanie i prywatną rękę adresata zaklęcia.
  - [x] Sprawdzić wybór adresata stanu, czas u adresata, ochronę właściciela przed stratą obszarową oraz ograniczenie celu przenoszonej karty do tej samej planszy i obszaru.
- [x] Domknąć walidację zależności i geometrii. Sprawdzić odmowę błędnego zapisu i publikacji na kopii oraz odczyt migawki.
- [x] Sprawdzić warunki premii bojowych i pomijanie wariantu bez dostępnej premii na danych z edytora.
- [x] Sprawdzić wymagany i opcjonalny cel zaklęcia, oba etapy przeniesienia karty i zachowanie ręki po odmowie.
- [x] Powiązać nazwę stanu z danymi wykonania oraz sprawdzić zastosowanie i wygaśnięcie na wskazanej postaci.
- [x] Powtórzyć odbiór. Sprawdzić przypadki poprawne, niepoprawne i graniczne, API, Chromium, migrację, niezależność wersji, zwykły eksport, ładowanie i wykonanie, Dolny Krąg, architekturę, kompilację i start Godota oraz MCP. Zapisać wyniki i granice prób w raporcie końcowym.
  - [x] Powtórzyć istniejące regresje i eksport bieżącej rewizji na kopii. Sprawdzić ładowanie paczki oraz kompilację, import, start Godota i dostęp do sceny edytora przez MCP. [Wyniki prób](AUDYT_EDYTORA_PRZED_5B.md#kontynuacja-odbioru)

## 5B. Docelowy ekran rozgrywki lokalnej

Podstawą etapu jest zakończony odbiór edytora i silnika. [Odbiór przed 5B](AUDYT_EDYTORA_PRZED_5B.md#odbiór-końcowy-przed-5b) · [API partii](ROZGRYWKA.md#api-dla-przyszłego-ekranu-partii)

Za zgodą właściciela zamknięto prace etapu po poprawieniu usterek ujawnionych podczas krótkiego przeglądu interfejsu. Dalsze korekty wyglądu właściciel sprawdzi z użyciem [trybu deweloperskiego z etapu 6](#6-stan-rozgrywki-tryb-deweloperski-oraz-zapis-i-wznawianie-partii).

- [x] Potwierdzić odbiór przygotowań i rozpisać implementację oraz próby. [Plan szczegółowy](ETAP_5B.md)
- [x] Rozszerzyć standardową publikację i odczyt geometrii, kręgów, grafiki i klasyfikacji. Potwierdzić zgodność po edycji i eksporcie kopii. [Próby 5B](ETAP_5B.md#odtworzenie-prób)
- [x] Podłączyć start, perspektywę, kontrakt decyzji, zasłonę i wynik. Sprawdzić adresata reakcji, legalność i ochronę przed ponownym wysłaniem. [Próby](ETAP_5B.md#przekazanie-sterowanie-i-prezentacja)
  - [x] Przejść dwa kolejne wybory adresata w zagnieżdżonej grupie, sprawdzić niezależne potwierdzenia oraz statystyki obu odbiorców. [Próby](ETAP_5B.md#kontynuacja-odbioru)
  - [x] Potwierdzić wybór pola klawiaturą i sprawdzić przeniesienie fokusu do potwierdzenia. [Próby](ETAP_5B.md#ekwipunek-i-powiadomienia)
- [x] Zbudować planszę, kamerę, HUD oraz panele graczy, ekwipunku, szczegółów, stosów i talii. Sprawdzić kontrakt wielu plansz oraz interakcje w oknie.
  - [x] Zachować ręczny kadr każdej planszy podczas automatycznego podążania. Sprawdzić powrót do obu kadrów oraz fokus zakładek w próbie dwóch plansz. [Próby](ETAP_5B.md#kontynuacja-odbioru)
  - [x] Sprawdzić wybór każdego z sześciu pionków na wspólnym polu oraz niezależne otwieranie i przewijanie stosu w tym samym miejscu. [Próby](ETAP_5B.md#kontynuacja-odbioru)
  - [x] Sprawdzić długi ekwipunek klawiaturą przy 640 × 480 i w układzie z bocznym panelem. Zweryfikować fokus, przewijanie, zmianę kategorii, utratę karty i dostęp do zakrytych kart przeciwnika. [Próby](ETAP_5B.md#ekwipunek-i-powiadomienia)
  - [x] Podłączyć cztery autorskie ikony statystyk i sprawdzić podpowiedzi oraz czytelność w oknie.
  - [x] Sprawdzić wizualnie zasłonę przekazania, menu, wynik i panele partii w małym oraz szerszym oknie. Zweryfikować czytelność tekstu i dostępność przycisków po korekcie. [Dziennik](DZIENNIK.md#28-listopada-2026--poprawki-układu-i-zamknięcie-prac-5b)
- [x] Dodać domenowe zdarzenia, dziennik, powiadomienia, prezentację walki, dobrania i ruchu. Porównać przebieg przy wszystkich prędkościach. [Próby](ETAP_5B.md#przekazanie-sterowanie-i-prezentacja)
  - [x] Sprawdzić przewijanie powyżej stu zdarzeń, rozwijanie starszych wpisów, fokus klawiatury oraz przejście z dziennika do pola. [Próby](ETAP_5B.md#kontynuacja-odbioru)
  - [x] Sprawdzić prezentację dwóch połączonych przeciwników i zachowanie poprzedniego zaznaczenia po rozstrzygnięciu. [Próby](ETAP_5B.md#kontynuacja-odbioru)
  - [x] Sprawdzić serię powiadomień z pojedynczego rozstrzygnięcia, trwały komunikat decyzji i jawność przy przekazaniu kontroli. [Próby](ETAP_5B.md#ekwipunek-i-powiadomienia)
  - [x] Powtórzyć syntetyczną próbę ekranu wyniku w oknie przy ×1, ×2, ×4 i w trybie natychmiastowym. [Próby](ETAP_5B.md#planowanie-zdolności-postaci)
  - [x] Porównać kolejność ruchu, doboru i walki w tym samym scenariuszu przy czterech prędkościach. Sprawdzić przebieg prezentacji oraz dziennik.
- [x] Dodać planowanie, walidację w momencie wykonania oraz prywatną kolejkę. Sprawdzić różne źródła akcji, odmowę i zmianę dostępności. [Próby](ETAP_5B.md#planowanie-zdolności-postaci)
  - [x] Sprawdzić zaplanowanie zaklęcia z ekwipunku, ręczne anulowanie, ukrycie kolejki przed innym graczem i automatyczne wykonanie przy następnym otwarciu tury. [Próby](ETAP_5B.md#ekwipunek-i-powiadomienia)
  - [x] Udostępnić planowanie opcjonalnych zdolności spotkania z karty postaci. Sprawdzić pominięcie niepasującego spotkania, zachowanie kolejności decyzji, wykonanie przy zgodnym celu oraz ręczne anulowanie w oknie gry.
  - [x] Sprawdzić zaklęcie z celem, który staje się niedostępny. Potwierdzić anulowanie planu z uzasadnieniem i zachowanie zaklęcia w ręce.
- [x] Dodać zapisywane preferencje, zmapowane sterowanie i menu partii. Sprawdzić fokus, konflikty, reset, rozmiary i tryby. [Próby](ETAP_5B.md#przekazanie-sterowanie-i-prezentacja)
  - [x] Sprawdzić ponowne uruchomienie gry po zmianie zwinięcia paneli, prędkości prezentacji i skrótu kamery. [Próby](ETAP_5B.md#kontynuacja-odbioru)
- [ ] Udokumentować wynik każdego wymagania, przebiegi automatyczne i zrzuty z rzeczywistej rozgrywki.
  - Końcowy przegląd manualny i dokumentacja odbioru 5B należą do właściciela.

## 6. Stan rozgrywki, tryb deweloperski oraz zapis i wznawianie partii

[Plan szczegółowy i kryteria techniczne](ETAP_6.md)

- [x] Przeanalizować architekturę, instrukcje, stan pośredni, losowość, dziennik i publikację. Zapisać założenia i próby dla 6A–6E.
- [x] 6A. Wspólna migawka stanu. [Wyniki techniczne](ETAP_6.md#wyniki-techniczne-6a)
  - [x] Zastąpić zamknięcia przechowywane między decyzjami typowanymi kontynuacjami. Przejść regresje pola, walki, reakcji i ruchu.
  - [x] Zapisywać stan właścicieli, instancji, decyzji, efektów i generatora. Porównać odtworzony stan oraz dalsze kroki w trakcie mechanik.
    - [x] Porównać wykonanie legalnych odpowiedzi po zapisie dla decyzji, reakcji i oczekujących losowań z aktualnej publikacji oraz oddzielnych kompozycji próbnych.
    - [x] Sprawdzić dalsze tasowanie i rzuty, odrzucanie sprzecznych odwołań oraz zgodność ze zmienioną i ponownie wydaną paczką.
  - [x] Zweryfikować pełny zakres tożsamości zawartości i trwałość przy kolejnych importach.
    - [x] Sprawdzić migrację SQLite na kopii, dwukrotny import, odrzucenie duplikatu, wyszukiwanie i kopiowanie w Chromium oraz odczyt UUID w zwykłej paczce.
    - [x] Porównać wszystkie definicje i powiązania we wszystkich wersjach przed migracją, po migracji i po ponownym otwarciu. Sprawdzić import kart i plansz, dziedziczenie po skopiowaniu, nowe grupy, wyszukiwanie i eksport do gry.
- [x] 6B. Kontekstowe narzędzia DEV w ekranie partii. [Wyniki techniczne](ETAP_6.md#wyniki-techniczne-6b)
  - [x] Dodać aktywację, stan na pasku, niezależne preferencje, jawność, zasłonę i kopiowanie UUID. Sprawdzić przełączenia i restart.
    - [x] Przejść reakcję z osobnym przełączaniem każdej preferencji. Sprawdzić ukrycie ręki i prywatnego dziennika, adresata decyzji i odczyt ustawień po restarcie.
  - [x] Potwierdzić cały zakres wyboru wyniku bieżącej operacji losowej.
    - [x] Sprawdzić zapis oczekujących kości, pierwszeństwa gracza, doboru na polu i rozdania startowego w próbach silnika. Potwierdzić rozpoczęcie partii w DEV w Godocie.
    - [x] Powtórzyć macierz kości i doboru oraz porównać zwykły wynik z ręcznie wybranym, łącznie z kradzieżą i recyklingiem.
  - [x] Dodać edycję postaci, efektów, ekwipunku, pola i ruchu, z walidacją oraz wpisami dziennika.
    - [x] Potwierdzić ruch DEV bez rozpatrywania i z rozpatrywaniem między dwiema planszami z paczki edytora. Sprawdzić widoczną planszę i liczniki postaci.
    - [x] Sprawdzić usunięcie wyposażenia z zależnym efektem, walidację decyzji po edycji i dalsze wykonanie reakcji oraz badania poza turą po zapisie.
- [x] 6C. Cofanie i zapisy historyczne z istniejącego dziennika. [Wyniki techniczne](ETAP_6.md#wyniki-techniczne-6c)
  - [x] Zweryfikować granice dziennika we wszystkich ścieżkach.
    - [x] Porównać wznowienie od każdego wpisu z końcem operacji w macierzy zwykłej publikacji i kompozycji próbnych. Sprawdzić także zapisy z edycji DEV i złożonych reakcji oraz atomowość wpisów.
      - [x] Powtórzyć macierz na świeżym eksporcie i osobnej paczce próbnej oraz sprawdzić granice atomowej wymiany, edycji DEV i relokacji po zabraniu karty.
    - [x] Potwierdzić odrębne migawki 572 kroków zwykłej publikacji, wyparcie według rozmiaru i zwalnianie pamięci.
    - [x] Zarejestrować przepuszczenie zaklęcia. Sprawdzić migawkę po przekazaniu decyzji następnemu reagującemu i przed wykonaniem skutków po ostatniej reakcji.
    - [x] Porównać zwykły przebieg i wznowienie od wpisów wykonania planu, rzucenia zaklęcia, anulowania kolejnego planu i kontry. Sprawdzić kolejność wpisów, prywatność oraz zachowanie egzemplarzy kart.
    - [x] Odczytać każdą z 625 migawek z próby aktualnej publikacji i porównać ją z ponownym zapisem stanu.
  - [x] Cofnąć wybrany krok, usunąć dalszy przebieg, odtworzyć widok i rozegrać ponownie. Zapisać stan historyczny podczas trwającej partii.
    - [x] W Godocie sprawdzić odrębne kroki rzutu, ruchu, doboru i zmiany zasobów, rozgałęzienie przebiegu oraz dostępność zwykłego dziennika po wyłączeniu historii DEV.
      - [x] Powtórzyć próbę myszy i klawiatury w 640 × 480 i 1200 × 760, wczytać historyczny dobór karty i wznowić reakcję po cofnięciu.
    - [x] Zapisać wpis historyczny przez menu dziennika, sprawdzić stan i prefiks dziennika w pliku oraz zachowanie bieżącej rozgrywki. Sprawdzić przywrócenie tego kroku z menu dziennika.
- [x] 6D. Trwałe zapisy i wczytywanie. [Wyniki techniczne](ETAP_6.md#wyniki-techniczne-6d)
  - [x] Dodać atomowy zapis, wersjonowanie, walidację, metadane i grupowanie według partii. Sprawdzić niekompatybilność oraz błędy.
    - [x] Sprawdzić odrzucenie nieobsługiwanej wersji kontenera i stanu, zgodność katalogu oraz niezależną retencję dwóch partii.
  - [x] Sprawdzić wszystkie ścieżki ręcznego zapisu, rotacji automatycznych, F5 i F9, ustawień i zapisu przy wyjściu.
    - [x] Potwierdzić szybki i ręczny zapis, wczytanie z potwierdzeniem i wznowienie oczekującego rzutu po restarcie.
    - [x] Sprawdzić przez ekran opcji domyślny zapis co turę z retencją pięciu plików, zmianę na co dwie tury z retencją jednego pliku oraz powrót do menu po zapisie przy wyjściu.
    - [x] Sprawdzić zapis i anulowanie wyjścia z ekranu wyniku, błąd wejścia i wyjścia, potwierdzane nadpisanie oraz wczytanie zakończonej partii i jej wcześniejszego zapisu.
    - [x] Sprawdzić anulowanie wyjścia i zapis przy wyjściu podczas reakcji innego gracza. Wczytać zapis po restarcie i dokończyć reakcję.
    - [x] Sprawdzić potwierdzenie automatycznego zapisu na zasłonie oraz przy reakcji w 640 × 480 i 1200 × 760. Sprawdzić jego wyczyszczenie podczas cofnięcia.
    - [x] Sprawdzić anulowanie wyjścia, zapis przy wyjściu i wznowienie na zasłonie, w fazach ruchu i spotkania oraz przy oczekujących decyzjach, kościach i doborze. Powtórzyć ścieżki bez zapisu i po błędzie wczytania.
  - [x] Sprawdzić „Kontynuuj”, pominięcie uszkodzonego najnowszego pliku, listę grupowanych zapisów, zmianę nazwy i potwierdzane usunięcie.
- [x] 6E. Wykonać testy automatyczne, regresje i pomiary. Zaktualizować dokumentację i przygotować raport techniczny oraz scenariusze odbioru. [Wyniki techniczne](ETAP_6.md#wyniki-techniczne-6e)
  - [x] Ponowić próby odtwarzania stanu na zwykłym eksporcie i danych próbnych oraz regresje katalogu, edytora, banku i silnika. Powiązać wyniki z kryteriami 6A–6D.
  - [x] Sprawdzić interfejs partii, zapis, wznowienie, ustawienia i sterowanie. W małym oknie sprawdzić długie nazwy, przewijanie, fokus i blokadę interakcji pod modalem.
  - [x] Zmierzyć tworzenie i odtwarzanie migawek, rozmiar bufora, pamięć procesu i alokacje przed limitem, po jego przekroczeniu i po wyłączeniu historii. [Pomiary](ETAP_6.md#pomiary-historii-dev)
  - [x] Zapisać raport techniczny i przygotować scenariusze końcowego odbioru z oczekiwanymi wynikami. [Scenariusze](ETAP_6.md#scenariusze-końcowego-odbioru-właściciela)
- [ ] Końcowy odbiór manualny przez właściciela.

## 8. Rozbudowa zawartości i mechanik

- [ ] Uzgodnić otwarte interpretacje przed wdrożeniem reguł źródłowych. Rozbudować obsługę pól, przejścia między kręgami i finał z Bestią. [Opracowanie instrukcji](ZASADY_ZRODLOWE.md)
- [ ] Dodawać kolejne karty, postacie i plansze w partiach, zaczynając od przypadków obsługiwanych przez gotowe mechaniki.
- [ ] Uzupełniać wspólne mechaniki wymagane przez kolejną porcję danych i sprawdzać ich interakcje w trybie deweloperskim.
  - [ ] Uzupełnić próby wykonawcze mechanik wdrażanych w etapie 8 oraz ich kombinacji. [Macierz wyjściowa](MACIERZ_BANKU_PRZED_5B.md)
  - [ ] Uzupełnić brakujące operacje i reakcje, ich możliwości wykonawcze oraz integrację z istniejącą infrastrukturą. Potwierdzić je kompozycjami z katalogu i danymi syntetycznymi. [Pozostały zakres](AUDYT_EDYTORA_PRZED_5B.md#pozostały-zakres)
- [ ] Zweryfikować odwołania między zestawami, przejścia między planszami i współdziałanie rozszerzeń.
- [ ] Sprawdzić pokrycie zaplanowanej zawartości oraz przejść pełne partie z dodatkami i po wczytaniu zapisu.
- [ ] Przejść zwykłą partię do wyniku po publikacji przejść i finału z etapu 8. [Decyzja o przeniesieniu próby](DECYZJE.md#28-listopada-2026--przeniesienie-próby-zwykłej-partii-do-etapu-8)

## 9. Historia, osiągnięcia i mody

### Historia partii

- [ ] Zapisywać wynik, liczbę graczy, użyte postacie i ich przebieg w partii.
- [ ] Dodać listę zakończonych partii i widok szczegółów dostępny z menu.

### Osiągnięcia

- [ ] Uzgodnić pierwszą listę osiągnięć i dokładne warunki ich przyznawania.
- [ ] Podłączyć osiągnięcia do zdarzeń z rozgrywki i zapisywać odblokowania. Sprawdzić, że postacie i dodatki są dostępne od początku.

### Fanowskie rozszerzenia

- [ ] Udokumentować format paczki JSON i grafik oraz sposób odwoływania się do istniejących mechanik.
- [ ] Dodać wczytywanie i walidację paczek oraz jasne komunikaty o błędach danych i brakujących zasobach.
- [ ] Sprawdzić przykładową paczkę z kartą, postacią i planszą. Rozszerzanie zestawu efektów przez graczy wróci do oceny po sprawdzeniu podstawowego systemu modów.

## 10. Oprawa audiowizualna

- [ ] Uruchomić osobny kontener ComfyUI i w tej samej zmianie dodać skill. Sprawdzić lokalną generację 2D w docelowej rozdzielczości.
- [ ] Ujednolicić motyw ekranów, ramę planszy, menu i okładki. Przygotować szeroką grafikę menu na podstawie zaakceptowanej kompozycji.
- [ ] Dopasować rzut planszy, klikalne obrysy i pionki na podstawkach. Sprawdzić kilka pionków na jednym polu oraz dostępność pól w pobliżu pionków.
- [ ] Wypróbować filtr postarzający na reprezentatywnych kartach i ocenić czytelność tekstu oraz jednolitość rewersów.
- [ ] Dodać animowane nocne niebo, oznaczenia aktywnych zdarzeń i pogodę dekoracyjną. Sprawdzić czytelność planszy w ruchu.
- [ ] Przygotować muzykę i dźwięki. Podpiąć pule nagrań pod akcje i plansze oraz sprawdzić losowanie wariantów niezależne od rozgrywki.

Szczegóły wyglądu i audio opisuje [oprawa](OPRAWA.md).

## 11. Gracze komputerowi

- [ ] Udostępnić botom legalne akcje i stan widoczny dla kontrolowanej postaci.
- [ ] Dodać klasycznego bota z heurystykami i podgląd przyczyn jego decyzji w trybie deweloperskim.
- [ ] Sprawdzić pełne partie z botem, interakcje mechanik i karty z przykładowej paczki fanowskiej.
- [ ] Ocenić, czy warto dodać symulację kilku tur lub przeprowadzić lokalny eksperyment z małym modelem. Jeśli powstanie, porównać go z klasycznym botem.

## 12. Gra przez internet

- [ ] Ustalić sposób tworzenia i dołączania do partii oraz model prowadzenia wspólnego stanu gry.
- [ ] Obsłużyć synchronizację tur i akcji oraz oddzielne widoki ukrytych informacji.
- [ ] Ustalić i sprawdzić zachowanie po rozłączeniu i ponownym dołączeniu.
- [ ] Rozegrać pełną partię na oddzielnych komputerach i sprawdzić zgodność wyników.
- [ ] Ustalić zasady rankingu i wdrożyć go po zweryfikowaniu wyników partii sieciowych.

## 13. Integracja ze Steamem

- [ ] Ustalić zakres integracji Steam i wymagania dla docelowego wydania.
- [ ] Przygotować oraz uruchomić kompilację w uzgodnionym środowisku testowym Steam.
- [ ] Sprawdzić uruchamianie, rozgrywkę, zapisy oraz uzgodnione funkcje Steam od początku do końca.
