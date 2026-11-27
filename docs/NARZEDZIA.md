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

`validate` przyjmuje plik JSON zawierający listę rekordów. Sprawdza wymagane pola, unikatowe identyfikatory, PNG, ścieżki skanów, format danych o położeniu i odwołania do rewersów wraz z ich wymiarami. Domyślny katalog grafik to `asset_sources/katalog/`. Dla danych wyeksportowanych do gry użyj `--images game/assets`.

```sh
python3 -m tools validate asset_sources/pliki_robocze/card_trial/catalog.json \
  --images asset_sources/pliki_robocze/card_trial/cards
```

## Przeglądarka i edytor katalogu

Jedna lokalna aplikacja w HTML, CSS i JavaScripcie korzysta z wersji katalogu i przypisanych do nich grafik. Lokalny serwer w pakiecie `tools/` udostępnia wersje katalogu i zapisuje zweryfikowane zmiany w transakcjach SQLite.

- **Etap 2 — karty.** Lista kart ma wyszukiwarkę i filtry zestawu, kategorii oraz statusu. Filtr podtypu pojawia się, gdy dostępny jest co najmniej jeden oznaczony podtyp. „Grafiki” pokazują awers i rewers jednocześnie, a przy postaci dodają obie strony pionka. Pionki są dostępne w widoku postaci. „Arkusze” pokazują źródła grafik z granicami wycinków, a link „Oryginał” otwiera odpowiednią stronę skanu.
- **Etap 3 — plansze.** W tej samej aplikacji można otworzyć pełną grafikę planszy i kliknąć obrys każdego pola. Lista „Pole” daje dostęp do tych samych pól z klawiatury. Po wyborze pole zostaje podświetlone z punktem pionka. Szczegóły pokazują obrócony wycinek w kolorze, opis, następne pola zwykłego ruchu, surowy OCR i dostępne źródła zasad. Kliknięcie następnego pola wybiera je na tej samej planszy. „Zapisz korektę” aktualizuje nazwę i opis w wybranej wersji katalogu. Przyciski oceny pola zapisują status osobno, więc można nadal pracować nad otwartym szkicem opisu.
- **Etap 4 — mechaniki.** Osobny panel pokazuje i edytuje mechaniki przypisane do otwartej karty lub pola.

Każda karta ma status „Do weryfikacji”, „Zatwierdzona” albo „Błędna”. Po sprawdzeniu karty użyj „Zatwierdź” lub „Oznacz jako błędną”. „Wróć do weryfikacji” przywraca status oczekujący. Po zapisie otwarta karta pozostaje widoczna, a lista od razu uwzględnia aktywny filtr. Nazwę i opis można poprawić niezależnie od oceny, porównując je z kartą i surowym OCR.

Podgląd pokazuje dwie akcje dostępne dla bieżącego statusu. Aby zatwierdzić kartę, postać lub pole, najpierw zatwierdź wszystkie przypisane mechaniki i zapisz je, również akcje w tabelach i wariantach. Komunikat przy zapisie wskazuje mechaniki wymagające zmiany oceny.

Zapis z przeglądarki aktualizuje otwartą wersję katalogu. Podgląd surowego OCR korzysta z wyników dołączonych do tej wersji. [Katalog i pochodzenie rekordów](ZASOBY.md#katalog-json-i-pochodzenie-rekordów)

Instrukcje gry są dostępne przez dokumentację projektu. Przy pierwszym otwarciu starszej bazy narzędzia usuwają odsyłacze do instrukcji zapisane przy kartach we wszystkich wersjach katalogu. [Instrukcje i opracowanie zasad](ZASADY_ZRODLOWE.md)

W terminalu devcontainera uruchom `python3 -m tools browse` i otwórz lokalny adres `http://127.0.0.1:8765`. Po zmianie tras serwera uruchom proces ponownie i odśwież otwartą stronę.

### Wersje katalogu i eksport do Godota

Przy pierwszym otwarciu edytora lub imporcie narzędzia tworzą wersję „Katalog początkowy” z pełnych danych w `asset_sources/katalog/` i oznaczają ją jako główną. Edytor zapisuje dane w `asset_sources/pliki_robocze/catalog/versions.sqlite3`. Katalog `versions.sqlite3.assets/` obok bazy zawiera grafiki i kopie surowych wyników OCR według sum SHA-256. Do przeniesienia całego katalogu potrzebna jest baza wraz z tym katalogiem.

W górnym pasku wybierz wersję. Każdą można edytować. Przycisk odświeżania listy pokazuje nowo zakończone importy. Ikona gwiazdki ustawia oznaczenie „Wersja główna” i chroni wersję przed usunięciem. Możesz oznaczyć kilka wersji. Po usunięciu wersji pozostałe zachowują współdzielone grafiki i odczyty OCR.

„Eksportuj do Godota” zapisuje w `game/assets/` wszystkie zatwierdzone karty, postacie i pola z wybranej wersji. Eksport obejmuje ich przypisania, rewersy, pionki i grafiki. Plansza trafia do `boards.json`, gdy ma zatwierdzone pole. Trasy są zapisywane między zatwierdzonymi polami. Jeżeli przypisana mechanika straciła zatwierdzenie, cały eksport zatrzymuje się z informacją o elemencie i mechanice. Kolejny udany eksport usuwa wycofane rekordy oraz zbędne grafiki z katalogu `catalog_export/`. Dane już wyeksportowane są dostępne dla gry po usunięciu wersji z edytora. Reguły gotowe strukturalnie do wykonania można wyeksportować osobno poleceniem `mechanics --runtime`.

Do prób używaj osobnej bazy z opcją `--database`. W `browse` opcja `--game-assets` wskazuje osobny katalog docelowy eksportu.

### Układ edytora na komputerze

Edytor zajmuje całe okno i jest przeznaczony do pracy na komputerze (od 1180 px szerokości). Lista kart znajduje się po lewej. Obok są trzy niezależnie przewijane panele: grafiki, dane karty i mechaniki. Plansze mają analogiczny podział na mapę, dane pola i mechaniki. Nie ma limitu szerokości widoku ani układu dla smartfonów.

Przeciągnij separator między panelami, aby zmienić ich szerokości. Po ustawieniu fokusu na separatorze można używać strzałek w lewo i prawo. Przeglądarka zapamiętuje proporcje osobno dla kart i plansz. Dwuklik separatora przywraca domyślny układ. W trybie edycji obrysu lub tras mapa dostaje większą przestrzeń, a panel mechanik jest schowany do zakończenia edycji.

Panel mechanik ma stale widoczny nagłówek i dolny pasek dodawania, odrzucania i zapisu zmian. Przypisania mają numer, nazwę i skrót parametrów, momentu uruchomienia oraz warunku. Pierwsze przypisanie jest otwarte; pozostałe można rozwijać pojedynczo albo przyciskami „Rozwiń wszystkie” i „Zwiń wszystkie”. Zwijanie zachowuje szkic. Informacja „Niezapisane zmiany” dotyczy przypisań otwartego rekordu. „Odrzuć zmiany” odtwarza ostatni zapis przypisań wraz z kolejnością, warunkami i akcjami wewnątrz wariantów. Przyciski ikonowe pokazują podpowiedź po najechaniu lub po przejściu na nie klawiszem Tab.

### Edycja kart i grafik

W sekcji „Dane karty” wybierz zestaw i kategorię. Dla Zdarzeń oraz kart Grodu, Jaskini, Labiryntu i Krypty dostępny jest podtyp i kolejność I–VI. Po wybraniu podtypu wroga możesz wpisać statystykę walki i jej wartość. Na karcie postaci edytujesz Miecz, Magię, naturę i MGR. Lista MGR grupuje pola według planszy. Odnośnik otwiera planszę ze wskazanym polem w osobnej karcie przeglądarki. Dane zatwierdzasz przyciskiem „Zapisz korektę”.

Pod każdą stroną karty i pionka użyj „Podmień grafikę” lub „Dodaj grafikę”, gdy pliku brakuje. Wybór pliku zapisuje daną stronę od razu. Możesz użyć PNG, JPEG lub WebP do 16 MB. Grafika zachowuje proporcje na płótnie w formacie karty lub pionka. Zakładka „Arkusze” nadal prowadzi do skanu, jeśli dla tej strony istnieje źródło.

### Bank i przypisania mechanik

Sekcja „Mechaniki” w edytorze kart i pól wczytuje opracowane przypisania w kolejności rozpatrywania. Po dodaniu wiersza wybierz typ akcji. Formularz pokazuje parametry tego typu. W ruchu na określoną liczbę tur pojawia się licznik i wybór pierwszej tury. Przy odrzucaniu wszystkich kart znika pole liczby kart. W kontekście walki pole „Tylko przeciwko” pozwala wskazać konkretną kartę przeciwnika albo drukowany rodzaj wroga. Drukowany rodzaj samej karty zmienia się w polu „Podtyp” sekcji „Dane karty”.

Mechanika ma status „Do weryfikacji”, „Zatwierdzona” albo „Błędna”, widoczny też w zwiniętym wierszu. Akcje wewnątrz rzutów i wyborów mają własne oceny. „Dodaj warunek” pozwala składać testy i określić, czy mają obowiązywać wszystkie, czy wystarczy dowolny. „Gracz może odmówić” włącza decyzję w rozgrywce. Rozwiń komunikat o eksporcie reguł, aby zobaczyć braki wykryte automatycznie.

Rozwiń wiersz wyniku rzutu, aby edytować dolną i górną granicę oraz akcje tego wyniku. Możesz dodać lub usunąć zakres, wstawić kilka kolejnych akcji oraz zagnieździć następny rzut lub wybór. Pusty jawnie zapisany zakres oznacza brak akcji. Pominięty zakres może wymagać uzupełnienia. Przy mechanice „Wybierz wariant” edytujesz nazwę każdej możliwości i jej akcje. Strzałki w górę i w dół zmieniają kolejność akcji w obrębie tej samej listy.

„Zapisz mechaniki” zapisuje cały zestaw dla otwartej karty lub pola. Po równoczesnej edycji serwer sygnalizuje konflikt. „Wczytaj ponownie” pobiera aktualny zapis. Tekst opisowy i przypisania mają oddzielne przyciski zapisu. Po korekcie OCR zmień odpowiednie parametry lub efekty.

```sh
python3 -m tools mechanics --version 1 --output asset_sources/pliki_robocze/mechanics/review.json --runtime asset_sources/pliki_robocze/mechanics/runtime.json
python3 -m tools browse
```

Audyt sprawdza definicje, wartości parametrów, odwołania do katalogów, zakresy i akcje zagnieżdżone. Podsumowanie liczy także akcje wewnątrz wariantów. Raport zawiera źródło i zapisane przypisania dla każdego rekordu. Bez `--version` audyt wybiera najstarszą wersję główną, a przy jej braku najnowszą dostępną wersję. [Format danych](ROZGRYWKA.md#wspólne-mechaniki-i-interakcje)

### Masowa podmiana rewersów

Wybierz „Rewersy” w górnym menu. Użyj wyszukiwarki i filtrów, a następnie zaznacz karty w siatce awersów. Pierwsze zaznaczenie zawęża listę do kart z tą samą grafiką rewersu. Jeśli wybrana karta nie ma rewersu, lista pokazuje karty bez rewersu. Ikona „Zaznacz wyniki” wybiera widoczne karty o wspólnym rewersie. Odznaczenie ostatniej karty przywraca wyniki bieżących filtrów. Po zmianie filtra zaznaczenie zachowują karty, które nadal są widoczne.

Panel „Grafika rewersu” pokazuje liczbę zaznaczonych kart. Jeśli mają ten sam rewers, pokazuje go obok nowej grafiki. Przy braku rewersu panel pokazuje odpowiedni komunikat. Wybierz plik PNG, JPEG lub WebP i sprawdź podgląd. Ikona obok nazwy pliku pozwala go usunąć z formularza. „Podmień rewersy” zapisuje zmianę dla zaznaczonych kart. [Widok masowej podmiany](http://127.0.0.1:8765/?view=rewersy)

### Edycja obrysu i tras

Wybierz pole w zakładce „Plansze” i otwórz „Edytuj obrys” w nagłówku wycinka. Pasek ikon pokazuje nazwę narzędzia po najechaniu lub przejściu na nie klawiaturą. Narzędzie „Przesuń obrys” przesuwa cały kształt z punktem pionka. Kółko myszy nad obrysem oraz przyciski „−” i „+” w sekcji „Rozmiar obrysu” zmieniają rozmiar wokół środka. Uchwyty pozwalają przesuwać wierzchołki, a osobne narzędzia dodają je lub usuwają. Nowy wielokąt zamkniesz kliknięciem pierwszego punktu lub przyciskiem „Zamknij wielokąt”. Prostokąt i elipsę rysujesz przeciągnięciem po przekątnej. Przytrzymanie Shift daje kwadrat lub koło. Narzędzie „Punkt pionka” pozwala ustawić miejsce pionka wewnątrz obrysu.

Otwórz „Edytuj trasy” przy nagłówku „Następne pola ruchu” i kliknij drugie pole na planszy lub wybierz je z listy. Wybierz kierunek przyciskiem ze strzałką i dodaj trasę do szkicu. Kliknięcie wiersza pozwala edytować trasę, a ikona kosza ją usuwa. Najechanie na wiersz lub przejście na niego klawiaturą podświetla wskazane pole i rysuje strzałkę zarówno w podglądzie, jak i w edytorze tras. Na szerokim ekranie mapa pozostaje widoczna podczas przewijania szczegółów. W Krypcie można przypisać wynik rzutu 1–4 i zaznaczyć ruch przez brzeg.

W obu trybach wybór planszy i pola jest schowany. Przyciski nad mapą zmieniają powiększenie widoku. W edytorze obrysu ikona dłoni przesuwa przybliżoną planszę. Oba tryby mają „Cofnij”, „Anuluj” i „Zapisz”. Dopiero „Zapisz” zmienia katalog. Serwer odrzuca przecinające się obrysy, punkty pionka poza obrysem oraz nieprawidłowe i zduplikowane trasy. Można zapisać pole bez połączeń podczas poprawiania układu.

### Ponowny import kart

```sh
python3 -m tools cards all
python3 -m tools cards audit
```

`cards all` czyta reguły arkuszy, wycina grafiki, korzysta z lokalnego OCR-u i buduje czysty katalog kart. Każde udane `cards all` i `cards build` po audycie zapisuje nową wersję. `cards cut`, `cards ocr` i `cards audit` służą do przygotowania i sprawdzenia danych wejściowych. Opcja `--refresh-ocr` ponawia lokalny odczyt. Wycinki, manifesty i raport są w `asset_sources/pliki_robocze/card_import/`. [Reguły arkuszy](../tools/data/card_sheets.json) · [Liczby z audytu według zestawów i talii](../tools/data/card_audit.json)

### Ponowny import plansz

```sh
python3 -m tools boards all
python3 -m tools boards audit
```

`boards all` odczytuje [reguły plansz](../tools/data/boards.json), renderuje pełne strony w Popplerze, przygotowuje wycinki w Pillow i wysyła je do istniejącej usługi OCR. Fazy można uruchomić osobno przez `boards render`, `boards ocr` i `boards build`. Opcja `--refresh-ocr` ponawia odczyty. `boards ocr` czyta też strony instrukcji i tabel wskazane w regułach pól i zwykłego ruchu. Konfiguracja wskazuje wycinek, obrót oraz linie opisu lub zweryfikowane brzmienie przyjęte na podstawie OCR-u.

Rendery, OCR i raport są w `asset_sources/pliki_robocze/board_import/`. Audyt sprawdza sumy plików, inwentarz, obrysy, pozycje pionków i zwykłe trasy. Udane `boards all` i `boards build` tworzą nową wersję plansz.

Przy imporcie jednego rodzaju danych drugi rodzaj jest pobierany z najnowszego importu tego rodzaju lub z katalogu początkowego. Dzięki temu w nowej wersji kart można otworzyć pola MGR. Nowa wersja zaczyna z pustym katalogiem przypisań mechanik. Eksport do Godota jest osobną akcją w edytorze.
