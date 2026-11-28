# Zasoby i dane gry

Obowiązujące ustalenia o materiałach wejściowych, grafikach i katalogu danych. Kolejność importu opisują etapy 2 i 3 w [planie prac](PLAN.md).

## Katalogi i nazwy

| Katalog | Przeznaczenie |
| --- | --- |
| `game/assets/` | Zasoby bieżącej gry, bank mechanik i eksport zatwierdzonych rekordów. |
| `asset_sources/katalog/` | Pełny katalog początkowy edytora z wycinkami kart, renderami plansz i przypisaniami. |
| `asset_sources/skany/` | Materiały wejściowe z podziałem na podstawkę, dodatki i osobny katalog rewersów. |
| `asset_sources/koncepcje/` | Grafiki koncepcyjne, warianty i materiały referencyjne. |
| `asset_sources/pliki_robocze/` | Pliki do dalszej obróbki, w tym edytowalne materiały i robocze prefabrykaty. |

Projekt Godot jest w `game/`. Po zatwierdzeniu wyniku potrzebny plik trafia do `game/assets/`. Godot może lokalnie odtworzyć pliki `.import`, które Git pomija w tym katalogu.

Paczka wykonawcza `game/assets/match_catalog.json` zawiera wersję formatu, rewizję katalogu, dane startowe, pola, trasy, karty, talie i diagnostykę. Ścieżki grafik są względne wobec `game/assets/`. Zwykły eksport może kopiować grafiki do `catalog_export/`. Do eksportu Godota trzeba jawnie dołączyć JSON oraz importowane grafiki wskazywane przez paczkę. Dane dawnych scenariuszy są w `tests/LocalMatchChecks/fixtures/`. [Publikacja i filtry](NARZEDZIA.md#publikacja-danych-partii-5a3)

Nazwy plików i katalogów zasobów stosują `snake_case`. Używamy małych liter ASCII, cyfr i podkreśleń. Kropka oddziela rozszerzenie, np. `karty_grodu_1.pdf` albo `ksiazecy_edykt.png`. Nazwy widoczne dla gracza zachowują polskie znaki.

Grafiki katalogu początkowego w `asset_sources/katalog/cards/` układamy według zestawu, kategorii i dostępnego podtypu. Przykładowe ścieżki to `grod/zdarzenia/spotkanie/ksiazecy_edykt.png` i `podstawka/postacie/awanturnik.png`. Obie strony pionka leżą w `postacie/pionki/` danego zestawu. Wspólne rewersy leżą w `wspolne/` w katalogach odpowiednich kategorii.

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

Pełny katalog kart jest w `asset_sources/katalog/cards.json`, a PNG w `asset_sources/katalog/cards/`. Każdy wpis ma stały identyfikator kodowy, zestaw, rodzaj elementu, nazwę oraz ścieżkę do grafiki. Identyfikator awersu korzysta z klucza arkusza, wiersza i kolumny, dzięki czemu korekta OCR nie zmienia odwołań. Dla kart zapisujemy też stronę i powiązanie z dostępnym rewersem. Źródło wskazuje skan i pozycję na arkuszu.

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

`pawn_id` na awersie postaci wskazuje awers odpowiadającego jej pionka w tym samym zestawie. Przeglądarka korzysta z jego `back_id` oraz metadanych źródła wszystkich czterech grafik. Import wiąże postać z pionkiem na podstawie danych źródłowych.

Wpis utworzony z manifestu cięcia może w `source` przechować także sumę SHA-256 skanu w `sha256` i kadr w `box`. Dla PDF-u kadr podajemy wraz z `dpi` renderu. Dla JPEG-u współrzędne odnoszą się do natywnych pikseli pliku. Kadr wskazuje pozycję również na arkuszach o nieregularnym układzie. [Reguły cięcia](NARZEDZIA.md#cięcie-arkuszy-i-walidacja)

Nazwy i opisy pochodzą z lokalnego OCR-u. Sprawdzenie objęło m.in. polskie znaki, różne liczby w wariantach i nagłówek „NAZWA KARTY” w Wyposażeniu. Surowy OCR i metadane odczytu zachowujemy w katalogu roboczym. Efekty potrzebne do mechaniki gry można później dopisać pod tymi samymi identyfikatorami.

`review_status` oznacza ocenę całej karty i może mieć wartość `pending` („Do weryfikacji”), `approved` („Zatwierdzona”) lub `invalid` („Błędna”). Przy pierwszym imporcie status „Błędna” dostają karty bez rewersu i karty z nieoznaczonym podtypem. Pozostałe trafiają do weryfikacji. Korektę OCR nadal oznacza osobne pole `text_status`.

Kartę i jej źródło można porównać w lokalnej przeglądarce oraz zapisać poprawione dane i grafikę do katalogu. Dane pól planszy korzystają z tej samej procedury. [Przeglądarka i edytor katalogu](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)

Edytor pozwala zmienić `set`, `type` i `subtype`. Identyfikator pozostaje stały po zmianie klasyfikacji. Karta Charakter pokazuje strony „Zły” i „Dobry” na grafikach oraz ma wspólną nazwę „Charakter” i pusty opis.

Postać może zawierać `miecz`, `magia`, `natura` i `mgr_field_id` z [katalogu plansz](#plansze-i-definicje-pól). Przy niejednoznacznym lub ruchomym miejscu startowym `mgr_ocr` zachowuje odczyt do weryfikacji. Miecz i Magia określają wartości początkowe. Karty przemiany z modyfikatorami względem poprzedniej postaci mają surowy odczyt tych modyfikatorów w panelu OCR. Życie i Złoto nie są polami formularza. Instrukcja podstawki podaje domyślne 4 punkty Życia i 1 sztukę Złota, a indywidualne wyjątki pozostają w treści kart.

Karty Zdarzeń, Grodu, Jaskini, Krypty i Labiryntu mają opcjonalny `resolution_order` w zakresie od 1 do 6. Wartość importowana pochodzi z odczytu numeru albo z kolejności odpowiadającej podtypowi według instrukcji podstawki. `resolution_order_source` zapisuje metodę uzupełnienia. Dla wrogów `combat_stat` i `combat_strength` zapisują parametr i siłę z nadruku. Właściwe starcie wykonuje wartości z przypisania `combat`. Sobowtór ma zmienną siłę opisaną na karcie. Alternatywne zakończenia oraz specjalne karty Krypty zawierają streszczenia oparte na instrukcjach. Strony źródłowe i ścieżki OCR są w konfiguracji importu, a audyt porównuje je z sumami PDF-ów. [Źródła opisów](../tools/data/card_instruction_text.json)

Wgrane grafiki trafiają do katalogu grafik wersji jako PNG nazwane sumą SHA-256. `uploaded_art` zapisuje nazwę wgranego pliku i sumę gotowego PNG. Nowe wpisy grafik mają `added_in_editor`. Pojedyncza podmiana rewersu zmienia powiązanie jednej karty, a operacja grupowa zapisuje powiązania wszystkich wskazanych kart w jednym zapisie katalogu. [Obsługa edytora](NARZEDZIA.md#edycja-kart-i-grafik)

## Plansze i definicje pól

[Katalog plansz](../asset_sources/katalog/boards.json) obejmuje wszystkie pięć plansz z lokalnych skanów. Rozszerzenie Magia dostarcza karty do istniejących plansz.

| Plansza | Identyfikator | Liczba pól |
| --- | --- | ---: |
| Magiczny Miecz | `podstawka` | 57 |
| Jaskinia | `jaskinia` | 30 |
| Gród | `grod` | 26 |
| Labirynt Magów | `labirynt_magow` | 25 |
| Krypta Upiorów | `krypta_upiorow` | 28 |

Całą grafikę planszy zachowujemy jako tło. Każde pole jest osobnym elementem gry z klikalnym obrysem nałożonym na grafikę. Kliknięcie pola otwiera panel z nazwą i pełnym, czytelnym opisem. Podgląd pokazuje kolorowy wycinek pola z pełnej grafiki, obrócony do czytania. Kliknięcie wycinka otwiera go w pełnym rozmiarze.

Dla każdego pola zapisujemy:

- Stały identyfikator, nazwę i pełny opis odczytany lokalnym OCR-em i sprawdzony z planszą.
- Obrys do klikania, dopasowany również do nieregularnych kształtów, oraz punkt ustawienia pionka.
- Połączenia z następnymi polami zwykłego ruchu, również gdy kierunek określa rzut, jak w Krypcie, albo plansza narzuca kierunek, jak w Labiryncie.
- Status przeglądu pola `pending`, `approved` lub `invalid`, niezależny od zapisu korekty OCR. Pierwszy import ustawia `pending`.

Grafiki w `asset_sources/katalog/boards/` są pełnymi renderami PDF-ów w 300 DPI zapisanymi jako JPEG. Podstawka jest obrócona o 90° przeciwnie do ruchu wskazówek zegara. Współrzędne klikalnego `polygon` i punktu `pawn` odnoszą się do gotowej grafiki, od jej lewego górnego rogu. `source.box` w polu odnosi się do nieobróconego renderu PDF-u. `source.ocr_rotation` podaje dodatkowy obrót samego wycinka. Identyfikator złożony z identyfikatora planszy i pola pozostaje stały po korekcie tekstu. Zduplikowane nadruki, np. „Ruchome Skały”, mają osobne identyfikatory. W Grodzie obrys obejmuje tabliczkę lub nadruk wskazujący pole. Obszary podstawki odpowiadają kręgom z instrukcji i Kamiennemu Mostowi.

`links` łączy następne pola zwykłego ruchu w tym samym obszarze i na tej samej planszy. `start` i `end` określają kierunek, a `two_way` pozwala przejść w obie strony. `kind` to `path` dla następnego pola lub `wrap` dla przejścia na przeciwległy brzeg Krypty. W Krypcie kierunek i wynik rzutu mają osobne pola `direction` i `roll`. Przy wyniku 5 Postać pozostaje na miejscu, a przy 6 wybiera kierunek.

Przeprawy między kręgami, warunkowe wejście na Kamienny Most, ruch po efektach i przejścia między planszami, w tym wejścia zależne od kart, trafiają do analizy mechanik w etapie 4. Dotychczasowe odwołania do pól, kart i instrukcji są w [materiale do analizy](../tools/data/board_mechanic_sources.json).

Edycja obrysu zapisuje `polygon` i `pawn` z oznaczeniem `geometry_edited`. Pole z poprawionym obrysem korzysta z niego także przy generowaniu kolorowego wycinka. Kadr OCR pozostaje zapisany jako źródło odczytu. Edytowane obrysy i trasy są zapisane w otwartej wersji katalogu. [Edytor obrysów i tras](NARZEDZIA.md#edycja-obrysu-i-tras)

Pole może mieć odwołania `rules` do dalszego opisu, m.in. do tabel Jaskini lub opisu Kamiennego Mostu. Opisy zawierają odczyt OCR lub uporządkowany zapis z tego odczytu. Surowy wynik, wycinek i metadane modelu pozostają w katalogu roboczym. Status `edited` oznacza korektę zapisaną w przeglądarce. Korekta i status przeglądu są przypisane do otwartej wersji. [Procedura importu plansz](NARZEDZIA.md#ponowny-import-plansz)

Fanowska plansza korzysta z tego samego formatu. Rozszerzenie dostarcza grafikę planszy, definicje pól i ich połączenia oraz odwołania do mechanik silnika.

Przy wycofywaniu scenariuszy zachowujemy istniejące grafiki planszy, kart i pionków, powiązania awersów i rewersów, obrysy `polygon`, punkty `pawn` oraz pochodzenie danych. Audyt ma wskazać, które zasoby są osiągalne ze standardowego eksportu i które wymagają zabezpieczenia przed wycofaniem dotychczasowych ścieżek. Dane geometryczne pozostają dostępne dla przyszłego widoku planszy. [Plan refaktoryzacji](PLAN.md#5a-refaktoryzacja-architektury-gry-lokalnej)
