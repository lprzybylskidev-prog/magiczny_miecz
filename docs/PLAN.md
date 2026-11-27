# Plan prac

- [x] 1. [Środowisko pracy](#1-środowisko-pracy)
- [x] 2. [Grafiki kart, OCR i katalog JSON](#2-grafiki-kart-ocr-i-katalog-json)
- [x] 3. [Plansze i definicje pól](#3-plansze-i-definicje-pól)
- [x] 4. [Katalog mechanik i zasad](#4-katalog-mechanik-i-zasad)
- [x] 5. [Pierwsza grywalna partia lokalna](#5-pierwsza-grywalna-partia-lokalna)
- [ ] 6. [Tryb deweloperski](#6-tryb-deweloperski)
- [ ] 7. [Zapis i wznawianie partii](#7-zapis-i-wznawianie-partii)
- [ ] 8. [Rozbudowa zawartości i mechanik](#8-rozbudowa-zawartości-i-mechanik)
- [ ] 9. [Historia, osiągnięcia i mody](#9-historia-osiągnięcia-i-mody)
- [ ] 10. [Oprawa audiowizualna](#10-oprawa-audiowizualna)
- [ ] 11. [Gracze komputerowi](#11-gracze-komputerowi)
- [ ] 12. [Gra przez internet](#12-gra-przez-internet)
- [ ] 13. [Integracja ze Steamem](#13-integracja-ze-steamem)

Sprawdzono środowisko pracy, katalogi kart i plansz, bank mechanik oraz pierwszą grywalną partię lokalną. Kolejny etap obejmuje tryb deweloperski. Odhaczamy zadania po sprawdzeniu wyniku. [Spis dokumentacji](README.md) prowadzi do obowiązujących ustaleń, rejestru decyzji i dziennika prac.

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

Dwie osoby mogły przejść wariant techniczny Dolnego Kręgu do wyniku przy Studni Wieczności. Etap 5 trwa dalej. Etap 6 czeka na dopracowanie gry lokalnej.

- [x] Zastąpić wybór wariantów przyciskiem „Nowa gra”. W Godocie sprawdzić ekran ustawień dwóch graczy ludzkich, zmianę postaci, podgląd kart, danych startowych i przejście do partii.
- [x] Rozpoczynać partię na polach MGR i ograniczyć wszystkie drogi do Dolnego Kręgu. Sprawdzić obie kolejności postaci, legalne kierunki i brak celu testowego przy Studni Wieczności.
- [x] Wykonać przypisania wszystkich pól Dolnego Kręgu. Sprawdzić dobieranie, rzuty, walki, usługi, naturę, dodatkowy ruch i przeniesienie przez edytor, eksport i testy deterministyczne. Zapisać przyjęte interpretacje i ograniczenia.
  - [x] Uzgodnić tabelę Czarownicy z materiałem społeczności, zapisać opis i przypisanie w edytorze. Sprawdzić sześć wyników, obie opcje zmiany statystyk i sumę kontrolną grafiki planszy. [Korekta Osady](ZASADY_ZRODLOWE.md#czarownica-w-osadzie)
- [x] Przygotować listę miejsc dla 2–6 graczy i osobny wybór postaci. W Godocie sprawdzić dodawanie, usuwanie, anulowanie, zachowanie wyborów i blokadę startu przy pustym miejscu.
- [x] Dodać sześć postaci z kart podstawki i przypisaniami z Banku Mechanik. Sprawdzić pola MGR, statystyki, efekty startowe i wykonanie zdolności. Zdolności zależne od pól i rodzaju walki sprawdzić także na danych syntetycznych. [Pula postaci](ROZGRYWKA.md#postacie-dostępne-w-nowej-grze)
- [x] Sprawdzić pełną kolejkę sześciu graczy, wybór celu na wspólnym polu, rozliczenie starcia i kolejność reakcji na zaklęcie.
- [ ] W późniejszym terminie podłączyć „Nową grę” bezpośrednio do zatwierdzonego katalogu. Sprawdzić Dolny Krąg, wybór postaci, budowę talii i dostępność nowej zatwierdzonej karty po zwykłym eksporcie.
- [ ] Po sprawdzeniu ekranu ustawień, postaci i zasad pól przejść do widoku mapy.

### Ustawienia wyświetlania

- [x] Dodać tryby okna, wybór monitora i rozmiaru oraz skrót Alt+Enter. Sprawdzić trzy tryby i odłączenie ekranu na X11 oraz obsługiwane tryby na natywnym Waylandzie.
- [x] Zapisać zatwierdzone ustawienia w `user://`. Sprawdzić wartości domyślne, uszkodzony plik, ponowny start i automatyczne cofnięcie po 15 sekundach.
- [x] Udostępnić ustawienia z menu i partii. Sprawdzić sześć skal HUD, reakcję na odmowę VSync, limit FPS oraz zachowanie stanu partii.
- [x] Sprawdzić układ w 13 rozmiarach i obejrzeć zrzuty sześciu proporcji. Sprawdzić planszę, podgląd karty i dostępność dialogów. Zapisać [wyniki i ograniczenia](OPRAWA.md#ustawienia-wyświetlania).
- [x] Zastąpić formularz w oknie sceną „Opcje” z górnymi zakładkami. Sprawdzić otwarcie z menu i partii, wypełnienie widoku, powrót do tury i potwierdzenie zmian.
- [x] Umieścić „Opcje” i „Wyjdź z gry” na liście akcji menu głównego. Sprawdzić zamknięcie procesu z zapisem bieżącego rozmiaru okna.
- [ ] Sprawdzić eksport i działanie okna na Windowsie. Potwierdzić VSync na sterowniku z obsługą przełączania i przejścia między fizycznymi monitorami o różnych DPI.

## 6. Tryb deweloperski

- [ ] Dodać panel odblokowywany kodem.
- [ ] Umożliwić ustawienie następnego rzutu i kolejności najbliżej dobieranych kart z zachowaniem zwykłych reguł rozpatrywania.
- [ ] Dodać edycję złota, Życia, Miecza, Magii i ekwipunku dowolnej postaci.
- [ ] Dodać przenoszenie pionka z opcją rozpatrzenia pola lub bez niej.
- [ ] Dodać zapisanie i przywrócenie punktu kontrolnego oraz dziennik rozpatrywania efektów.
- [ ] Sprawdzić, czy ten sam scenariusz można przywrócić i rozegrać z innym wyborem, rzutem lub kartą.

## 7. Zapis i wznawianie partii

- [ ] Ustalić momenty zapisu i zakres stanu wymagany do wiernego wznowienia partii.
- [ ] Zapisać i odtworzyć stan, w tym aktywnego gracza, pozycje, talie i efekty obowiązujące po wczytaniu.
- [ ] Dodać „Kontynuuj” i listę wcześniejszych zapisów.
- [ ] Sprawdzić wznawianie najnowszego i wcześniejszego zapisu po ponownym uruchomieniu gry. Dodać czytelny komunikat dla zapisu, którego gra nie może wczytać.

## 8. Rozbudowa zawartości i mechanik

- [ ] Uzgodnić otwarte interpretacje przed wdrożeniem reguł źródłowych. Rozbudować obsługę pól, przejścia między kręgami i finał z Bestią. [Opracowanie instrukcji](ZASADY_ZRODLOWE.md)
- [ ] Dodawać kolejne karty, postacie i plansze w partiach, zaczynając od przypadków obsługiwanych przez gotowe mechaniki.
- [ ] Uzupełniać wspólne mechaniki wymagane przez kolejną porcję danych i sprawdzać ich interakcje w trybie deweloperskim.
- [ ] Zweryfikować odwołania między zestawami, przejścia między planszami i współdziałanie rozszerzeń.
- [ ] Sprawdzić pokrycie zaplanowanej zawartości oraz przejść pełne partie z dodatkami i po wczytaniu zapisu.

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
