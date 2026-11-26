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

## Arkusze kart i formaty grafik

- Wycinamy karty z arkuszy do osobnych plików PNG. Regularne siatki tniemy automatycznie. Arkusze mieszane i nieregularne dostają własne reguły cięcia.
- Każdy format karty ma ustalony rozmiar w pikselach wspólny dla podstawki i dodatków. Awers i odpowiadający mu rewers mają identyczne wymiary. Plansze zachowują swoje proporcje. Konkretne wymiary wyjściowe ustalimy przy opracowaniu formatów.
- Identyczne egzemplarze sprowadzamy do jednego wpisu i jednej grafiki. Karty o tej samej nazwie, ale różnej treści lub ilustracji, dostają osobne identyfikatory. Dotyczy to m.in. Straży z Mieczem 5 i Straży z Mieczem 8.

## Katalog JSON i pochodzenie rekordów

Katalog obejmuje karty, rewersy i plansze. Każdy wpis ma stały identyfikator kodowy, zestaw, rodzaj elementu, nazwę oraz ścieżkę do grafiki. Dla kart zapisujemy też stronę i powiązanie ze wspólnym rewersem, jeśli jest dostępny. Źródło wskazuje PDF, stronę i pozycję na arkuszu.

```json
{
  "id": "grod.zdarzenie.ksiazecy_edykt",
  "set": "grod",
  "type": "zdarzenie",
  "face": "awers",
  "name": "Książęcy Edykt",
  "text": "…",
  "image": "grod/zdarzenia/ksiazecy_edykt.png",
  "back_id": "wspolne.zdarzenie.rewers",
  "source": {
    "file": "asset_sources/skany/grod/piony_postaci_zdarzenia.pdf",
    "page": 1,
    "row": 3,
    "column": 2
  }
}
```

`type` określa rodzaj elementu, np. `postac`, `wyposazenie` albo `plansza`. Pole `face` określa awers lub rewers. Wspólny rewers ma własny wpis, do którego mogą odsyłać karty z całej talii. Gdy element nie ma opisu, `text` ma wartość `null`.

Nazwy i opisy odczytamy za pomocą OCR i zweryfikujemy z grafikami. Sprawdzimy szczególnie polskie znaki, liczby i błędne nagłówki. Na tym etapie zapisujemy treść kart. Efekty potrzebne do mechaniki gry można później dopisać pod tymi samymi identyfikatorami.

Kartę i jej źródło można porównać w lokalnej przeglądarce oraz zapisać poprawioną nazwę i opis do katalogu. Dane pól planszy korzystają z tej samej procedury. [Przeglądarka i edytor katalogu](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)

## Plansze i definicje pól

Całą grafikę planszy zachowujemy jako tło. Każde pole jest osobnym elementem gry z klikalnym obrysem nałożonym na grafikę. Kliknięcie pola otwiera panel z nazwą i pełnym, czytelnym opisem. Osobne wycinki ilustracji pól przygotujemy, jeśli przydadzą się w podglądzie.

Dla każdego pola zapisujemy:

- Stały identyfikator, nazwę i pełny opis odczytany lokalnym OCR-em i sprawdzony z planszą.
- Obrys do klikania, dopasowany również do nieregularnych kształtów, oraz punkt ustawienia pionka.
- Połączenia z innymi polami, w tym rozgałęzienia, przejścia jednokierunkowe i warunkowe. Silnik korzysta z tych połączeń przy wyznaczaniu ruchu.
- Efekty i moment ich uruchomienia. Pola korzystają z tego samego katalogu mechanik co karty.

Fanowska plansza korzysta z tego samego formatu. Rozszerzenie dostarcza grafikę planszy, definicje pól i ich połączenia oraz odwołania do mechanik silnika.
