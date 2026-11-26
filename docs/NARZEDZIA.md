# Narzędzia do pracy nad grą

## Pakiet Pythona

Narzędzia rozwijamy w jednym pakiecie `tools/`. Wspólny punkt wejścia `python3 -m tools` udostępnia `cut`, `ocr`, `validate`, seryjny import `cards` i `boards` oraz lokalny podgląd `browse`. Moduły przechowują logikę operacji, a CLI przyjmuje argumenty i wyświetla wynik. [Uruchamianie OCR](SRODOWISKO.md#lokalny-ocr)

Arkusz, układ cięcia i rekord katalogu mają własne modele z regułami dotyczącymi ich danych. Proste operacje, np. przeliczenie współrzędnych, zapisujemy jako funkcje. Poppler obsługuje PDF-y, Pillow wycina obrazy, a lokalny model OCR odczytuje tekst. [Formaty i pochodzenie danych](ZASOBY.md)

### Cięcie arkuszy i walidacja

Reguła w `tools/data/sheets/` wskazuje `source` względem katalogu projektu. Dla PDF-u podajemy też numer `page` od 1 i rozdzielczość renderowania `dpi` dobraną do rozdzielczości osadzonego skanu, którą pokazuje `pdfimages -list`. Dla JPEG-u używamy natywnych pikseli zapisanych w pliku i pomijamy oba pola.

Jeśli kolejne rzędy i kolumny dzielą wspólne granice, podajemy `grid` z rosnącymi listami linii `x_edges` i `y_edges`. Gdy granice lub formaty zmieniają się między kartami albo trzeba wybrać tylko niektóre pola, podajemy `rectangles`, czyli listę obiektów z unikatowym `name` i `box` w kolejności `[x, y, szerokość, wysokość]`. Pozycje liczymy od lewego górnego rogu obrazu źródłowego. Prawa i dolna granica kadru są wyłączne. [Siatka Zdarzeń](../tools/data/sheets/podstawka_zdarzenia_1.json) · [Postacie i kredyty Grodu](../tools/data/sheets/grod_postacie_i_kredyty.json)

Pole `format` w `grid` albo w pojedynczym obiekcie `rectangles` wybiera rozmiar z `tools/data/card_formats.json`. Pillow skaluje pełny wycinek do tego rozmiaru filtrem Lanczos i zachowuje orientację skanu. Po pominięciu `format` PNG zachowuje rozmiar wycinka. [Formaty grafik](ZASOBY.md#arkusze-kart-i-formaty-grafik)

```sh
python3 -m tools cut tools/data/sheets/podstawka_zdarzenia_1.json \
  --output asset_sources/pliki_robocze/zdarzenia_1
```

Wynik trafia do nowego katalogu roboczego. `manifest.json` zawiera ścieżkę i sumę skanu, dane renderowania PDF-u, sumę reguły cięcia oraz pozycje wycinków z sumami PNG. Dla siatki podaje też wiersz i kolumnę od 1. Przy normalizacji zapisuje format, wynikowe wymiary i filtr. Współrzędne w `box` zawsze odnoszą się do skanu przed skalowaniem.

`validate` przyjmuje plik JSON zawierający listę rekordów. Sprawdza wymagane pola, unikatowe identyfikatory, PNG, ścieżki skanów, format danych o położeniu i odwołania do rewersów wraz z ich wymiarami. Ścieżki grafik są względne wobec `game/assets/`. Podczas próby można wskazać roboczy katalog grafik.

```sh
python3 -m tools validate asset_sources/pliki_robocze/card_trial/catalog.json \
  --images asset_sources/pliki_robocze/card_trial/cards
```

## Przeglądarka i edytor katalogu

Jedna lokalna aplikacja w HTML, CSS i JavaScripcie korzysta z danych JSON oraz grafik używanych przez Godota. Lokalny serwer w pakiecie `tools/` udostępnia katalog i zapisuje zmiany po walidacji danych, zastępując plik atomowo.

- **Etap 2 — karty.** Lista kart ma wyszukiwarkę i filtry zestawu, kategorii oraz statusu. Filtr podtypu pojawia się, gdy dostępny jest co najmniej jeden oznaczony podtyp. „Grafiki” pokazują awers i rewers jednocześnie, a przy postaci dodają obie strony pionka. Pionki są dostępne w widoku postaci. „Arkusze” pokazują źródła grafik z granicami wycinków, a link „Oryginał” otwiera odpowiednią stronę skanu.
- **Etap 3 — plansze.** W tej samej aplikacji można otworzyć pełną grafikę planszy i kliknąć obrys każdego pola. Lista „Pole” daje dostęp do tych samych pól z klawiatury. Po wyborze pole zostaje podświetlone z punktem pionka. Szczegóły pokazują obrócony wycinek w kolorze, opis, następne pola zwykłego ruchu, surowy OCR i dostępne źródła zasad. Kliknięcie następnego pola wybiera je na tej samej planszy. „Zapisz korektę” aktualizuje nazwę i opis w katalogu Godota. Przyciski oceny pola zapisują status osobno, więc można nadal pracować nad otwartym szkicem opisu.
- **Etap 4 — mechaniki.** Gdy katalog mechanik będzie gotowy, przeglądarka pokaże mechaniki przypisane do kart i pól.

Każda karta ma status „Do weryfikacji”, „Zatwierdzona” albo „Błędna”. Po sprawdzeniu karty użyj „Zatwierdź” lub „Oznacz jako błędną”. „Wróć do weryfikacji” przywraca status oczekujący. Po zapisie otwarta karta pozostaje widoczna, a lista od razu uwzględnia aktywny filtr. Nazwę i opis można poprawić niezależnie od oceny, porównując je z kartą i surowym OCR.

Podgląd pokazuje dwie akcje dostępne dla bieżącego statusu. Statusy i przyciski używają wspólnych kolorów dla weryfikacji, zatwierdzenia i błędu.

Zapis z przeglądarki aktualizuje katalog gry. Surowy odczyt z metadanymi pozostaje w katalogu roboczym. Ponowny OCR może odświeżyć surowy odczyt. Odbudowa katalogu zachowuje oceny, korekty danych i grafiki wgrane w edytorze. [Katalog i pochodzenie rekordów](ZASOBY.md#katalog-json-i-pochodzenie-rekordów)

W terminalu devcontainera uruchom `python3 -m tools browse` i otwórz lokalny adres `http://127.0.0.1:8765`. Po zmianie tras serwera uruchom proces ponownie i odśwież otwartą stronę.

### Edycja kart i grafik

W sekcji „Dane karty” wybierz zestaw i kategorię. Dla Zdarzeń oraz kart Grodu, Jaskini, Labiryntu i Krypty dostępny jest podtyp i kolejność I–VI. Po wybraniu podtypu wroga możesz wpisać statystykę walki i jej wartość. Na karcie postaci edytujesz Miecz, Magię, naturę i MGR. Lista MGR grupuje pola według planszy. Odnośnik otwiera planszę ze wskazanym polem w osobnej karcie przeglądarki. Dane zatwierdzasz przyciskiem „Zapisz korektę”.

Pod każdą stroną karty i pionka użyj „Podmień grafikę” lub „Dodaj grafikę”, gdy pliku brakuje. Wybór pliku zapisuje daną stronę od razu. Możesz użyć PNG, JPEG lub WebP do 16 MB. Grafika zachowuje proporcje na płótnie w formacie karty lub pionka. Zakładka „Arkusze” nadal prowadzi do skanu, jeśli dla tej strony istnieje źródło.

### Masowa podmiana rewersów

Wybierz „Rewersy” w górnym menu. Sekcja „Filtruj karty” zawęża listę według zestawu, kategorii, podtypu, statusu oraz wyszukiwanej nazwy lub treści. W sekcji „Karty do podmiany” kliknij wybrane karty z miniaturami albo użyj „Zaznacz wyniki”, aby zaznaczyć całą widoczną listę. Po zmianie filtra zaznaczenie zachowują karty, które nadal są widoczne. Zapis podmienia rewersy zaznaczonych kart. Gdy zaznaczone karty mają wspólną grafikę, możesz porównać ją z nowym plikiem. [Widok masowej podmiany](http://127.0.0.1:8765/?view=rewersy)

### Edycja obrysu i tras

Wybierz pole w zakładce „Plansze” i otwórz „Edytuj obrys” w nagłówku wycinka. Pasek ikon pokazuje nazwę narzędzia po najechaniu lub przejściu na nie klawiaturą. Narzędzie „Przesuń obrys” przesuwa cały kształt z punktem pionka. Kółko myszy nad obrysem oraz przyciski „−” i „+” w sekcji „Rozmiar obrysu” zmieniają rozmiar wokół środka. Uchwyty pozwalają przesuwać wierzchołki, a osobne narzędzia dodają je lub usuwają. Nowy wielokąt zamkniesz kliknięciem pierwszego punktu lub przyciskiem „Zamknij wielokąt”. Prostokąt i elipsę rysujesz przeciągnięciem po przekątnej. Przytrzymanie Shift daje kwadrat lub koło. Narzędzie „Punkt pionka” pozwala ustawić miejsce pionka wewnątrz obrysu.

Otwórz „Edytuj trasy” przy nagłówku „Następne pola ruchu” i kliknij drugie pole na planszy lub wybierz je z listy. Wybierz kierunek przyciskiem ze strzałką i dodaj trasę do szkicu. Kliknięcie wiersza pozwala edytować trasę, a ikona kosza ją usuwa. Najechanie na wiersz lub przejście na niego klawiaturą podświetla wskazane pole i rysuje strzałkę zarówno w podglądzie, jak i w edytorze tras. Na szerokim ekranie mapa pozostaje widoczna podczas przewijania szczegółów. W Krypcie można przypisać wynik rzutu 1–4 i zaznaczyć ruch przez brzeg.

W obu trybach wybór planszy i pola jest schowany. Przyciski nad mapą zmieniają powiększenie widoku. W edytorze obrysu ikona dłoni przesuwa przybliżoną planszę. Oba tryby mają „Cofnij”, „Anuluj” i „Zapisz”. Dopiero „Zapisz” zmienia katalog. Serwer odrzuca przecinające się obrysy, punkty pionka poza obrysem oraz nieprawidłowe i zduplikowane trasy. Można zapisać pole bez połączeń podczas poprawiania układu.

### Ponowny import kart

```sh
python3 -m tools cards all
python3 -m tools cards audit
```

`cards all` czyta reguły arkuszy, wywołuje cięcie i kontener OCR, buduje katalog i sprawdza go. Fazy można uruchomić osobno poleceniami `cards cut`, `cards ocr` i `cards build`. `cards ocr --refresh-ocr` ponawia lokalny odczyt. `cards build` zachowuje edycje zapisane w przeglądarce. Wyniki pośrednie, manifesty i raport audytu są w `asset_sources/pliki_robocze/card_import/`. [Reguły arkuszy](../tools/data/card_sheets.json) · [Liczby z audytu według zestawów i talii](../tools/data/card_audit.json)


### Ponowny import plansz

```sh
python3 -m tools boards all
python3 -m tools boards audit
```

`boards all` odczytuje [reguły plansz](../tools/data/boards.json), renderuje pełne strony w Popplerze, przygotowuje wycinki w Pillow i wysyła je do istniejącej usługi OCR. Fazy można uruchomić osobno przez `boards render`, `boards ocr` i `boards build`. Opcja `--refresh-ocr` ponawia odczyty. `boards ocr` czyta też strony instrukcji i tabel wskazane w regułach pól i zwykłego ruchu. Konfiguracja wskazuje wycinek, obrót oraz linie opisu lub zweryfikowane brzmienie przyjęte na podstawie OCR-u.

Grafiki trafiają do `game/assets/boards/`, a dane do `game/assets/boards.json`. Audyt sprawdza inwentarz, sumy plików, położenie i pochodzenie wycinków, poprawność wielokątów, dostępność punktów pionków, referencje oraz spójność domyślnych tras zwykłego ruchu w każdym obszarze. Raport `audit.json`, pełne rendery, wycinki, surowy OCR i logi renderowania są w `asset_sources/pliki_robocze/board_import/`. Korekty tekstu, oceny, obrysy i trasy z podglądu przetrwają `boards build` i `boards all`.
