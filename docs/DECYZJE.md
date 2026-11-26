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
