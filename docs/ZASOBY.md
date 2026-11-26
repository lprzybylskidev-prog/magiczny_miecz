# Zasoby i dane gry

Obowiązujące ustalenia o materiałach wejściowych, grafikach i katalogu danych. Kolejność importu opisują etapy 2 i 3 w [planie prac](PLAN.md).

## Katalogi i nazwy

| Katalog | Przeznaczenie |
| --- | --- |
| `game/assets/` | Gotowe zasoby używane w Godocie, w tym zaakceptowane grafiki i gotowe sceny wielokrotnego użytku, jeśli gra z nich korzysta. |
| `asset_sources/skany/` | Materiały wejściowe z podziałem na podstawkę, dodatki i osobny katalog rewersów. |
| `asset_sources/koncepcje/` | Grafiki koncepcyjne, warianty i materiały referencyjne. |
| `asset_sources/pliki_robocze/` | Pliki do dalszej obróbki, w tym edytowalne materiały i robocze prefabrykaty. |

Projekt Godot będzie w `game/`. Po zatwierdzeniu wyniku potrzebny plik trafia do `game/assets/`. Skany PDF i JPG pozostają materiałami wejściowymi.

Nazwy plików i katalogów zasobów stosują `snake_case`. Używamy małych liter ASCII, cyfr i podkreśleń. Kropka oddziela rozszerzenie, np. `karty_grodu_1.pdf` albo `ksiazecy_edykt.png`. Nazwy widoczne dla gracza zachowują polskie znaki.

Grafiki w `game/assets/cards/` układamy według zestawu, kategorii i dostępnego podtypu. Przykładowe ścieżki to `grod/zdarzenia/spotkanie/ksiazecy_edykt.png` i `podstawka/postacie/awanturnik.png`. Obie strony pionka leżą w `postacie/pionki/` danego zestawu. Wspólne rewersy leżą w `wspolne/` w katalogach odpowiednich kategorii.

Nazwa PNG pochodzi z nazwy karty ustalonej podczas importu. Przy tej samej nazwie w jednym katalogu wariant może otrzymać przyrostek ze statystyką, np. `straz_miecz_5.png`, lub z numerem wariantu. Arkusz i położenie wycinka są zapisane w `source` i identyfikatorze karty.

## Materiały wejściowe i wynik audytu

W `asset_sources/skany/` znajduje się co najmniej jeden awers każdej karty z pierwszego wydania „Magicznego Miecza” Sfery i wszystkich pięciu oficjalnych dodatków. Audyt objął 75 PDF-ów i 108 stron. [Spis kart](https://magiaimiecz.eu/magiczny-miecz/magiczny-miecz-spis-kart/)

| Zestaw | Ustalenie |
| --- | --- |
| Podstawka | Komplet awersów. Część kart Wyposażenia ma nagłówek „NAZWA KARTY”. Nazwę można ustalić z ilustracji i opisu. |
| Gród | Komplet, w tym oba warianty Straży i oba warianty Żebraka. |
| Jaskinia | Komplet, w tym obie strony karty pomocy. |
| Labirynt Magów | Komplet, w tym sześć alternatywnych zakończeń na dwóch arkuszach. Książę Wampirów występuje na arkuszach raz, choć spis wymienia dwie kopie. |
| Krypta Upiorów | Komplet, w tym obaj Strażnicy Grobowca i oba zestawy kart Smok i Księżniczka. |
| Magia | Komplet, w tym po dwa warianty Sakiewki, Przewodnika Krypty, Książęcego Przywileju oraz Każdemu po równo. |

We wszystkich sprawdzonych plikach brakuje osobnego rewersu „UPIÓR”. Awersy pięciu Upiorów z Krypty i Magii są obecne. [Wzór rewersu](https://magiaimiecz.eu/wp-content/uploads/magiczny-miecz-crd_upior.jpg)

Etap 2 obejmuje 819 zeskanowanych awersów, w tym piony, oraz dostępne rewersy. W katalogu jest 715 wpisów awersów i 82 wpisy rewersów. Każdy z 104 scalonych egzemplarzy zachowuje pozycję na arkuszu w polu `copies`. Pięć wpisów talii Upiór ma puste powiązanie z rewersem. Na skanie Labiryntu jest jeden egzemplarz Księcia Wampirów. Pomoc Jaskini i instrukcje mają osobny zakres. [Spis kart](https://magiaimiecz.eu/magiczny-miecz/magiczny-miecz-spis-kart/) · [Decyzja o zakresie](DECYZJE.md#26-listopada-2026--pomoc-jaskini-i-instrukcje-poza-etapem-kart)

## Arkusze kart i formaty grafik

- Wycinamy karty z arkuszy do osobnych plików PNG. Regularne siatki tniemy automatycznie. Arkusze mieszane i nieregularne dostają własne reguły cięcia.
- Każdy format karty ma ustalony rozmiar w pikselach wspólny dla podstawki i dodatków. Awers i odpowiadający mu rewers mają identyczne wymiary. Plansze zachowują swoje proporcje.
- Identyczne egzemplarze sprowadzamy do jednego wpisu i jednej grafiki. Karty o tej samej nazwie, ale różnej treści lub ilustracji, dostają osobne identyfikatory. Dotyczy to m.in. Straży z Mieczem 5 i Straży z Mieczem 8.

| Format | PNG (szer. × wys.) | Zastosowanie |
| --- | ---: | --- |
| `small_card` | 472 × 780 px | Karty talii, m.in. Zdarzenia, Zaklęcia, Wyposażenie i karty dodatków. Ten sam format mają prostokątne piony postaci na wspólnych arkuszach. |
| `large_card` | 790 × 980 px | Karty postaci i kredyty Grodu. |

Rozmiary wynikają z pomiarów awersów i rewersów w rozdzielczości zbliżonej do natywnej. Przykładowe kadry małych kart mają 472–473 × 778–787 px, a dużych 788–793 × 980–993 px. Skala docelowa jest zapisana we [wspólnej konfiguracji formatów](../tools/data/card_formats.json).

## Katalog JSON i pochodzenie rekordów

Katalog kart jest w `game/assets/cards.json`, a PNG w `game/assets/cards/`. Każdy wpis ma stały identyfikator kodowy, zestaw, rodzaj elementu, nazwę oraz ścieżkę do grafiki. Identyfikator awersu korzysta z klucza arkusza, wiersza i kolumny, dzięki czemu korekta OCR nie zmienia odwołań. Dla kart zapisujemy też stronę i powiązanie z dostępnym rewersem. Źródło wskazuje skan i pozycję na arkuszu. Katalog plansz dojdzie w etapie 3.

```json
{
  "id": "grod.piony_postaci_zdarzenia.r03_c02",
  "set": "grod",
  "type": "zdarzenie",
  "subtype": "spotkanie",
  "face": "awers",
  "name": "Książęcy Edykt",
  "text": "…",
  "image": "cards/grod/zdarzenia/spotkanie/ksiazecy_edykt.png",
  "back_id": "wspolne.zdarzenie.rewers",
  "source": {
    "file": "asset_sources/skany/grod/piony_postaci_zdarzenia.pdf",
    "page": 1,
    "row": 3,
    "column": 2
  }
}
```

`type` określa kategorię, np. `zdarzenie`, `zaklecie` albo `wyposazenie`. Awersy kart Zdarzeń, Grodu, Jaskini, Krypty i Labiryntu mają też `subtype` z nagłówka, np. `spotkanie` lub `wrog_bestia`. Wydrukowany zastępczy nagłówek „Typ Karty” otrzymuje wartość `nieoznaczony`. Pole `face` określa awers lub rewers. Wspólny rewers ma własny wpis, do którego mogą odsyłać karty z całej talii. Gdy element nie ma opisu, `text` ma wartość `null`.

`pawn_id` na awersie postaci wskazuje awers odpowiadającego jej pionka w tym samym zestawie. Przeglądarka korzysta z jego `back_id` oraz metadanych źródła wszystkich czterech grafik. Import wiąże postać z pionkiem przed zastosowaniem ręcznych korekt nazwy i opisu.

Wpis utworzony z manifestu cięcia może w `source` przechować także sumę SHA-256 skanu w `sha256` i kadr w `box`. Dla PDF-u kadr podajemy wraz z `dpi` renderu. Dla JPEG-u współrzędne odnoszą się do natywnych pikseli pliku. Kadr wskazuje pozycję również na arkuszach o nieregularnym układzie. [Reguły cięcia](NARZEDZIA.md#cięcie-arkuszy-i-walidacja)

Nazwy i opisy pochodzą z lokalnego OCR-u. Sprawdzenie objęło m.in. polskie znaki, różne liczby w wariantach i nagłówek „NAZWA KARTY” w Wyposażeniu. Surowy OCR i metadane odczytu zachowujemy w katalogu roboczym. Efekty potrzebne do mechaniki gry można później dopisać pod tymi samymi identyfikatorami.

`review_status` oznacza ocenę całej karty i może mieć wartość `pending` („Do weryfikacji”), `approved` („Zatwierdzona”) lub `invalid` („Błędna”). Przy pierwszym imporcie status „Błędna” dostają karty bez rewersu i karty z nieoznaczonym podtypem. Pozostałe trafiają do weryfikacji. Korektę OCR nadal oznacza osobne pole `text_status`.

Kartę i jej źródło można porównać w lokalnej przeglądarce oraz zapisać poprawioną nazwę i opis do katalogu. Dane pól planszy korzystają z tej samej procedury. [Przeglądarka i edytor katalogu](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)

## Plansze i definicje pól

Całą grafikę planszy zachowujemy jako tło. Każde pole jest osobnym elementem gry z klikalnym obrysem nałożonym na grafikę. Kliknięcie pola otwiera panel z nazwą i pełnym, czytelnym opisem. Osobne wycinki ilustracji pól przygotujemy, jeśli przydadzą się w podglądzie.

Dla każdego pola zapisujemy:

- Stały identyfikator, nazwę i pełny opis odczytany lokalnym OCR-em i sprawdzony z planszą.
- Obrys do klikania, dopasowany również do nieregularnych kształtów, oraz punkt ustawienia pionka.
- Połączenia z innymi polami, w tym rozgałęzienia, przejścia jednokierunkowe i warunkowe. Silnik korzysta z tych połączeń przy wyznaczaniu ruchu.
- Efekty i moment ich uruchomienia. Pola korzystają z tego samego katalogu mechanik co karty.

Fanowska plansza korzysta z tego samego formatu. Rozszerzenie dostarcza grafikę planszy, definicje pól i ich połączenia oraz odwołania do mechanik silnika.
