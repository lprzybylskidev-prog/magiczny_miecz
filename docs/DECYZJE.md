# Rejestr decyzji

Każdy nowy wpis zawiera datę, zakres, uzgodnioną decyzję, powód lub skutek oraz link do bieżącego ustalenia. Przy zmianie koncepcji dopisujemy nowy wpis i wskazujemy decyzję, którą zastępuje. Poniższe wpisy porządkują ustalenia podjęte do 26 listopada 2026.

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
