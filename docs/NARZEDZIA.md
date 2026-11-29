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

Przy pierwszym otwarciu edytora lub imporcie narzędzia tworzą wersję „Katalog początkowy” z pełnych danych w `asset_sources/katalog/` i oznaczają ją jako główną. Edytor zapisuje dane w `asset_sources/pliki_robocze/catalog/versions.sqlite3`. Katalog `versions.sqlite3.assets/` obok bazy zawiera grafiki i kopie surowych wyników OCR według sum SHA-256. Do przeniesienia całego katalogu potrzebna jest baza wraz z tym katalogiem. Akcja „Skopiuj wersję” tworzy odrębny katalog z tymi samymi przypisaniami, grupami, podpisami, odwołaniami do grafik i OCR. Kopia może mieć własne poprawki, status główny i publikację. Automatyczny import nadal korzysta z ostatniej wersji źródłowej właściwego rodzaju.

W górnym pasku wybierz wersję. Każdą można edytować. Przycisk odświeżania listy pokazuje nowo zakończone importy. Ikona gwiazdki ustawia oznaczenie „Wersja główna” i chroni wersję przed usunięciem. Możesz oznaczyć kilka wersji. Po usunięciu wersji pozostałe zachowują współdzielone grafiki i odczyty OCR.

„Eksportuj do Godota” zapisuje w `game/assets/` wszystkie zatwierdzone karty, postacie i pola z wybranej wersji. Eksport obejmuje ich przypisania, rewersy, pionki i grafiki. Plansza trafia do `boards.json`, gdy ma zatwierdzone pole. Trasy są zapisywane między zatwierdzonymi polami. Jeżeli przypisana mechanika straciła zatwierdzenie, cały eksport zatrzymuje się z informacją o elemencie i mechanice. Kolejny udany eksport usuwa wycofane rekordy oraz zbędne grafiki z katalogu `catalog_export/`. Dane już wyeksportowane są dostępne dla gry po usunięciu wersji z edytora. Reguły gotowe strukturalnie do wykonania można wyeksportować osobno poleceniem `mechanics --runtime`.

Do prób używaj osobnej bazy z opcją `--database`. W `browse` opcja `--game-assets` wskazuje osobny katalog docelowy eksportu.

Warianty `choose_action` zawierają stabilne ID i kolejność czynności. Formularz opisuje je na podstawie przypisań. SQLite w schemacie 9 przenosi zachowane podpisy do `choice_captions` każdej wersji. Standardowy eksport zapisuje podpisy w sekcji `choiceCaptions` poza `setup` i wybiera podpisy po identyfikatorach opublikowanych wariantów. Warstwa prezentacji dobiera podpis albo opis skutków. [Decyzje i podpisy](AUDYT_EDYTORA_PRZED_5B.md#decyzje-i-podpisy)

### Eksport w refaktoryzacji

Standardowy eksport ma wystarczać do użycia przygotowanej zawartości. Obieg obejmuje zapis w wybranej wersji edytora, przypisanie mechanik, weryfikację i zatwierdzenie, „Eksportuj do Godota” oraz wczytanie paczki przy następnej partii. Osobny audyt `mechanics --runtime` służy obecnie analizie i ma własne kryteria strukturalne. Ścieżka gry ma korzystać z danych zatwierdzonych w zwykłym eksporcie.

Zachować działające filtrowanie kart, postaci i pól, dołączanie powiązanych grafik, filtrowanie tras według końców, walidację wszystkich poziomów przypisań, usuwanie wycofanych rekordów i bezpieczne publikowanie. Przed zmianą formatu sprawdzić, czy potrzebne dane już istnieją. Każde konieczne rozszerzenie wymaga uzasadnienia w zasadach gry, zachowania istniejących danych, zgodności edytora, walidacji, eksportu i silnika oraz testu i aktualizacji dokumentacji. Poprawne przypisania i statusy zachowujemy podczas adaptacji silnika. Potrzebne zatwierdzenia, niespójności i przypadki niewykonywalne zgłaszamy z odniesieniem do konkretnego rekordu.

#### Publikacja danych partii 5A.3

Przycisk **Eksportuj do Godota** przygotowuje `match_catalog.json` z tej samej migawki SQLite co trzy pliki katalogowe i grafiki. Konwersja działa po filtrowaniu zatwierdzonych rekordów i walidacji zagnieżdżonych przypisań. Zachowane są metadane plansz, obszarów, tras i grafik powiązanych. Konwersja wiąże rekordy przez ID zapisane w katalogu i przypisaniach. [Implementacja konwersji](../tools/match_catalog.py) · [Format źródłowy](ZASOBY.md#plansze-i-definicje-pól)

Eksporty do jednego katalogu zapisują się kolejno. Dane wykonawcze trafiają na miejsce przez atomową podmianę jednego pliku po zapisaniu katalogu i grafik. Błąd instalacji przywraca poprzednie pliki, także usunięte obrazy i metadane importu. Cofnięcie zatwierdzenia usuwa rekord z następnej publikacji, a eksport usuwa nieużywaną kopię obrazu w `catalog_export/`. W presetach Godota należy zachować `assets/match_catalog.json` i wskazane zasoby graficzne. [Zapis paczki](../tools/catalog_versions.py)

### Grupy przeciwników

Zakładka **Grupy przeciwników** znajduje się obok Kart, Plansz i Rewersów. Po lewej wybierz grupę albo utwórz nową. W galerii awersów szukaj po nazwie lub identyfikatorze karty i filtruj według zestawu, podtypu albo członkostwa. Zaznaczenie zachowuje się po zmianie filtrów. Prawy panel zawiera nazwę, liczbę kart i odwołania do grupy z mechanik kart i pól, także zagnieżdżonych. Odwołanie wskazuje przypisanie i otwiera używający go rekord w tej samej wersji.

Karta może należeć do kilku grup. Grupę można zachować pustą, na przykład dla generowanych starć. **Zapisz grupę** zapisuje nazwę i członkostwo w wybranej wersji SQLite przy zachowaniu ID. Z zakładek można wrócić do niezapisanego szkicu podczas tej samej sesji strony. **Odrzuć zmiany** przywraca zapisane wartości. Usunięcie używanej grupy wymaga uprzedniego odpięcia odwołań. Zapis odrzuca brakującą kartę i zmianę klasyfikacji członka na kartę inną niż wróg.

W premii bojowej wybierz grupę w polu **Tylko przeciwko**. W automatycznej wygranej użyj parametru **Przeciwnik**. W **Rozegraj starcie** można wskazać kilka grup generowanego przeciwnika. Przy starciu z rozpatrywaną kartą członkostwo pochodzi z definicji grup. Standardowy eksport zapisuje członkostwa w `setup.opponentGroups` migawki partii. Wycofana karta znika z członkostwa wykonawczego, a edytor pokazuje diagnostykę przy przypisaniach korzystających z grupy. [Próby zapisu i publikacji](AUDYT_EDYTORA_PRZED_5B.md#grupy-przeciwników)

Po eksporcie edytor pokazuje **Diagnostykę partii**. Każdy wpis wskazuje rekord, mechanikę lub pozycję w przypisaniach i przyczynę. Rekord postaci bez dostępnego MGR albo z nieobsługiwaną zdolnością wypada z puli. Zdolność pomijania konkretnej karty spotkania jest pomijana z informacją o brakującym celu, jeśli karta nie została opublikowana. Brak minimalnej zawartości, niewykonywalna instrukcja dostępnego pola lub nieobsługiwana mechanika karty z talii mogą uniemożliwić rozpoczęcie partii. Ograniczenia dotyczące pól poza paczką są zgłaszane oddzielnie. [Inicjalizacja i dostępność](ROZGRYWKA.md#inicjalizacja-z-katalogu-po-5a3)

Wersja główna 1 w rewizji 43 publikuje 39 kart i 14 pól z podstawki. Osiem kart postaci zawiera powiązania z pionkami i rewersami. Cztery rekordy dołączono razem z sześcioma postaciami. Tarcza jest wyposażeniem startowym Zdobywcy, Czarodziej może pominąć Uroczą Diablicę, a Odrodzenie i Siewca Spustoszenia powiększają talię zaklęć do pięciu egzemplarzy. [Aktualna pula](ROZGRYWKA.md#postacie-dostępne-w-nowej-grze)

Panel przypisań pokazuje nieuzupełnione parametry i wynik próbnej kompilacji wybranego rekordu na danych aktualnej wersji. Szkic można zachować także wtedy, gdy kompilator zgłasza brak wykonania. Standardowy eksport sprawdza dostępność zależności w zatwierdzonej paczce. Filtr przeciwnika wskazuje awers wroga, grupę albo rodzaj przeciwnika. Parametr karty stanu wskazuje awers karty stanu. Przy zmianie klasyfikacji edytor sprawdza użycia w tej samej wersji. [Próby przed 5B](AUDYT_EDYTORA_PRZED_5B.md#kontynuacja-odbioru)

#### Podział odpowiedzialności w edycji i publikacji

- `card_viewer.py` obsługuje trasę HTTP, parsowanie wejścia i odpowiedź. `catalog_editor.py` wykonuje edycje kart i pól oraz sprawdza konflikty. `catalog_previews.py` odpowiada za podglądy z archiwum. Formularz masowej podmiany rewersów ma własny stan zaznaczenia i podglądu w `bulk_backs.js`, a zmienione rekordy przekazuje głównemu widokowi.
- `CatalogVersions` prowadzi odczyt, transakcje i migracje SQLite. `CatalogPublication` blokuje miejsce docelowe, wybiera zatwierdzone rekordy i zależności, przygotowuje pliki, instaluje migawkę na końcu i odtwarza poprzednią paczkę przy awarii. Test wymusza błąd w instalacji po wycofaniu grafiki.
- `MatchCatalog` składa migawkę oraz diagnostykę. Zleca kompilację postaci, kart, plansz i tras odpowiednio do `match_characters.py`, `match_cards.py` i `match_boards.py`. Wspólny `EffectCompiler` w `match_effects.py` tłumaczy drzewo czynności, sprawdza cele i wykrywa cykle odwołań stanów. Reakcje wejścia i utraty przechodzą przez `match_field_rules.py`. Kompilacja pracuje na przekazanej migawce, a dostęp do SQLite i instalacja zasobów pozostają na granicach transportu danych.
- Dodanie przypisania lub typu efektu wymaga sprawdzenia całego obiegu. Zmiana organizacji kompilatora powinna przejść porównanie tego samego eksportu i wykonanie tej paczki w silniku. [Regresja publikacji](../tests/check_catalog_export.py) · [Odbiór kompozycji](BANK_MECHANIK.md#odtworzenie-prób)

#### Powtórzenie prób publikacji

Uruchom `PYTHONPATH=. python3 tests/check_catalog_export.py .cache/checks/nowa_proba` z katalogu repozytorium. Test odczytuje bazę przez SQLite Backup API i zapisuje osobne migawki `initial.json`, `edited.json`, `retired.json` oraz `unsupported.json`. Korzysta z domyślnej bazy lub wskazanej przez `--database`. Bez lokalnej bazy domyślnej test odtwarza katalog z danych początkowych. Skład i reguły wszystkich migawek sprawdza próba C# z argumentem `--catalog`. [Polecenia prób](../.agents/skills/magiczny-miecz-environment/SKILL.md#partia-testowa-z-katalogu)

Porównując dwa eksporty, porównaj rekordy po ID, a zasoby graficzne po sumach treści. Eksport może użyć istniejącej grafiki pod czytelną ścieżką albo utworzyć w `catalog_export/` kopię o nazwie opartej na sumie zawartości. Przy sprawdzaniu edytora użyj osobnej bazy z archiwum `.assets` i osobnego celu eksportu. W Chromium sprawdź zapis i ponowny odczyt, zmianę zatwierdzenia, eksport przyciskiem i diagnostykę partii.

#### Punkt odniesienia 5A.1

Odczytano lokalne `asset_sources/pliki_robocze/catalog/versions.sqlite3`, wersję 1 „Katalog początkowy”, oznaczoną jako główna, rewizja 12. SQLite zwrócił `integrity_check = ok`. Kopia przez SQLite Backup API z archiwum grafik i OCR oraz sumy kontrolne są w `.cache/checks/5a1/`. Próby zapisu używają oddzielnej bazy oraz celu eksportu. Wersja 1, rewizja 12, jest punktem odniesienia audytu. Odbiór używa tej samej wersji w rewizji 15.

| Źródło | Zawartość stwierdzona w audycie |
| --- | --- |
| SQLite i `asset_sources/katalog/` | Zgodne 797 rekordów kart, pięć plansz, 166 pól, wszystkie trasy, przypisania i sumy grafik. Różnią się ścieżki grafik, które SQLite wskazuje w archiwum według skrótu. Świeżo zainicjalizowana baza dała ten sam zestaw. |
| Zwykły eksport `game/assets/` | 26 zatwierdzonych wpisów gry i 10 rekordów powiązanych grafik. 74 zatwierdzone akcje licząc zagnieżdżenia. Puste `boards.json` i mapa przypisań pól. Odtworzony eksport dał te same dane i zawartość grafik przy osobnym katalogu docelowym. |
| Techniczny `stage5_base.json` | 26 rekordów gry i 57 pól podstawki. Używa tego samego zestawu awersów co zwykły eksport oraz grafiki planszy i pól spoza niego. |
| „Nowa gra” `dolny_krag.json` | 40 rekordów gry, 14 pól i osiem postaci. Oprócz 26 zatwierdzonych kart zawiera 14 kart i 42 akcje oczekujące na weryfikację. Oba scenariusze odtworzono z SQLite z identycznym JSON-em po uzgodnieniu ścieżek i sprawdzeniu sum grafik. |

W rewizji 12 wszystkie 166 pól miało status `pending`. `CatalogVersions.ready_entries` publikuje planszę po zatwierdzeniu przynajmniej jednego pola, a trasę po zatwierdzeniu obu jej końców. Przed publikacją sprawdza oceny akcji na wszystkich poziomach. Generator scenariusza wybiera pola według obszaru i korzysta z pełnej wersji SQLite. Dlatego obieg scenariusza widzi pola i karty oczekujące na weryfikację. W paczce z punktu odniesienia Awanturnik i Barbarzyńca mają poprawne identyfikatory MGR, lecz paczka nie zawiera tych pól. [Stan po przeglądzie](#gotowość-pól-dolnego-kręgu)

#### Obieg zapisu i publikacji

| Wejście | Zapis i sprawdzenie |
| --- | --- |
| `python3 -m tools cards …`, `boards …` | `card_catalog.py` buduje awersy, rewersy, pionki i kopie ze źródeł, łączy grafikę i wzbogaca metadane, w tym statystyki i MGR. `catalog.py` sprawdza rekordy, powiązania, ścieżki i PNG. `board_import.py` buduje plansze i odwołania do materiałów źródłowych, a `board_catalog.py` sprawdza geometrię, punkty pionków, spójność układu, źródła i trasy. `CatalogVersions` zapisuje migawkę po imporcie albo inicjalizuje ją z katalogu początkowego. |
| `python3 -m tools browse`, `card_view/versions.js`, `app.js` | Edytor dołącza `catalog=<id>` do żądań. `card_viewer.Library` zapisuje dane przez `/api/cards`, status przez `/api/review`, a grafikę przez trasy plików. `card_fields.apply_details` sprawdza typ i podtyp, statystyki walki, kolejność, naturę i istnienie pola MGR. |
| `boards.js`, `board_edit.js` | `/api/fields` i `/api/field-review` zapisują nazwę, tekst i ocenę. `/api/field-geometry` sprawdza wielokąt i punkt w rozmiarze planszy. `/api/field-links` zastępuje połączenia wybranego pola po sprawdzeniu końców, obszaru, rodzaju, kierunków, duplikatów i zakresu rzutu. Zapisy porównują poprzednie wartości w transakcji. |
| `mechanics.js`, `/api/mechanics` | Interfejs składa uporządkowane akcje, parametry, momenty, opcjonalność, `all` i `any`, wybory i zakresy rzutów. `MechanicBank` sprawdza typy i odwołania oraz rekurencyjnie waliduje gałęzie. Zapis porównuje poprzednie przypisania. Raport `review_catalog` wykrywa m.in. nierozstrzygnięte wartości i niepełne tabele. Osobny `mechanics --runtime` wybiera strukturalnie gotowe wpisy i usuwa oceny akcji. |
| „Eksportuj do Godota”, `/api/catalog-export` | `CatalogVersions.export` odczytuje jedną migawkę w transakcji, sprawdza bank, filtruje zaakceptowane rekordy i dołącza rewersy oraz pionki. Publikuje trzy JSON-y i grafiki, usuwa wycofane pliki `catalog_export/` wraz z ich `.import` oraz przywraca wcześniejszą paczkę przy błędzie instalacji. Podmiana odbywa się plik po pliku. Czytelnik równoległy w grze będzie wymagał gwarancji spójnej migawki. |

Bank sprawdza typy, domenę wartości, zależności i odwołania niezależnie od formularza. Przy zatwierdzaniu i publikacji sprawdzana jest gotowość przypisań w całym drzewie. Diagnostyka migawki opisuje odwołania do znanej zawartości poza opublikowaną pulą oraz przypisania bez ścieżki wykonania. Przed rozpoczęciem partii silnik sprawdza definicje z migawki i buduje stan dla wybranego składu. Pełne pokrycie formularzy, zależności i diagnostyki pozostaje w audycie przed 5B. [Zakres walidacji](AUDYT_EDYTORA_PRZED_5B.md#ponowna-kontrola-po-9aa2734)

#### Dolny Krąg i zależności pól

Pola mają przedrostek `podstawka.`. Źródłem wszystkich wierszy jest plansza `podstawka` z `boards.json` i mapa `fields` z przypisań wersji 1. Plansza ma metadane skanu i odwołania do OCR pól. Wszystkie 14 pól ma `text_status: ocr`, pełny obrys `polygon` i punkt pionka `pawn`. Poniższe trasy tworzą zamkniętą pętlę 14 krawędzi `path` z `two_way: true`. W scenariuszu każdy wiersz daje ruch `forward` i połączenie powrotne `backward`. Do publikacji każdego pola potrzeba zatwierdzenia pola i wszystkich jego akcji, a do publikacji trasy zatwierdzenia obu końców.

| Pole i ID | Przypisania w kolejności zapisu | Pionek w pikselach | Koniec trasy zapisanej od tego pola |
| --- | --- | --- | --- |
| Step · `step_polnoc` | `fill_card_slots` | 1681, 2109 | `mokradla_polnoc` |
| Mokradła · `mokradla_polnoc` | `fill_card_slots` | 1675, 1480 | `czarci_mlyn` |
| Czarci Młyn · `czarci_mlyn` | `lose_stat`, `roll_dice`, `roll_dice` | 2315, 1690 | `krag_mocy` |
| Krąg Mocy · `krag_mocy` | `roll_dice` | 2980, 1690 | `studnia_wiecznosci` |
| Studnia Wieczności · `studnia_wiecznosci` | `choose_action`, `no_effect`, `lose_stat` | 3699, 1690 | `bezdroza` |
| Mroźne Pustkowie · `mrozne_pustkowie` | `fill_card_slots` | 5139, 2100 | `karczma` |
| Karczma · `karczma` | `roll_dice` | 5128, 3175 | `uroczysko` |
| Uroczysko · `uroczysko` | `fill_card_slots`, `choose_action` | 4403, 3167 | `step_poludnie` |
| Step · `step_poludnie` | `fill_card_slots` | 3665, 3167 | `mokradla_poludnie` |
| Mokradła · `mokradla_poludnie` | `fill_card_slots` | 3051, 3167 | `kurhan` |
| Kurhan · `kurhan` | `roll_dice` | 2462, 3167 | `osada` |
| Osada · `osada` | `choose_action` | 1735, 3167 | `step_polnoc` |
| Bezdroża · `bezdroza` | `fill_card_slots` | 4392, 1690 | `grod` |
| Gród · `grod` | `choose_action` | 5125, 1520 | `mrozne_pustkowie` |

- **Uroczysko** `podstawka.uroczysko` ma zatwierdzone dobieranie oraz opcjonalną przeprawę do `podstawka.las_blednych_ogni`. Przeprawa ma tabelę `2k6 − Magia`, która przy wyniku do 0 wskazuje przejście, a przy wyniku dodatnim utratę 1 Życia i zatrzymanie ruchu. Zwykły eksport zachowuje całą tabelę. Bieżąca partia pomija wariant przeprawy, gdy jego cel leży poza dostępnym obszarem. [Reguły przeprawy](ZASADY_ZRODLOWE.md#uroczysko-i-studnia-wieczności)
- **Karczma** `podstawka.karczma` zachowuje pod wynikiem 6 `relocate` do `podstawka.swiatynia_bogini_nemed`. Silnik pomija efekt, ponieważ celu brakuje w puli pól partii. Wynik 5 nadal pozwala wybrać pole w tym samym kręgu.
- **Osada** `podstawka.osada` ma tabelę Czarownicy, leczenie i wybór usług Płatnerza. `shop` wskazuje zatwierdzone i opublikowane karty Miecza, Sztyletu i Hełmu. **Gród** `podstawka.grod` używa przy przemianie zatwierdzonej karty „Zaklęty w Kamień” oraz akcji odsprzedaży. Znacznik i jego powiązania wymagają zachowania podczas adaptacji.
- **Zależności kart od pól.** Barbarzyńca i Kij i Sznur mają reakcje dotyczące pól w innych kręgach. Czarodziejska Kość ma premie przy przejściu przez Kamienny Most. Generator filtruje część reguł pól z aktywnej puli, a część referencji pozostawia w metadanych karty. W 5A.3 trzeba zachować przypisania, zweryfikować dostępność celów i opisać, co stanie się z nieaktywną regułą po wczytaniu paczki Dolnego Kręgu.

#### Gotowość pól Dolnego Kręgu

Rewizja 15 dodała Studnię Wieczności i kartę Relikwiarza do wcześniej zatwierdzonej zawartości. Standardowy eksport w `game/assets/` zawiera jedną planszę, wszystkie 14 pól Dolnego Kręgu, pełną pętlę 14 tras i 29 zatwierdzonych wpisów kart. Opis Studni w edytorze uwzględnia korektę reguły. [Korekta i źródła](ZASADY_ZRODLOWE.md#uroczysko-i-studnia-wieczności) · [Przebieg sprawdzenia](DZIENNIK.md#27-listopada-2026--studnia-wieczności-i-relikwiarz)

#### Karty, wyposażenie i grafiki

Tabela zachowuje stan z audytu 5A.1 i opis ówczesnego scenariusza. Identyfikatory mają przedrostek `podstawka.`. Identyfikator karty można odczytać w `cards.json` razem z `source`, `image`, `back_id`, `pawn_id` i zapisanymi kopiami. Liczba kopii obejmuje awers użyty jako rekord i dodatkowe pozycje skanów w `copies`. [Aktualny eksport](#publikacja-danych-partii-5a3)

| Karta i ID | Użycie w „Nowej grze” | Kopie w źródle | Ocena karty · akcji | Dalszy krok |
| --- | --- | --- | --- | --- |
| Awanturnik · `postacie_1.r01_c01` | MGR `karczma`, Miecz 3, Magia 3, chaotyczna | 1 | `approved` · 2 `approved` | Włączyć po publikacji MGR |
| Barbarzyńca · `postacie_1.r01_c02` | MGR `kurhan`, Miecz 5, Magia 1, chaotyczna | 1 | `approved` · 8 `approved` | Włączyć po publikacji MGR |
| Hełm · `wyposazenie.r01_c01` | pula wyposażenia | 2 | `approved` · 3 `approved` | Odczytać ze zwykłego eksportu |
| Kij i Sznur · `wyposazenie.r01_c03` | poza pulą sklepu | 3 | `approved` · 2 `approved` | Odczytać ze zwykłego eksportu |
| Władca Zaklęć · `wyposazenie_i_zaklecia.r03_c01` | Zaklęcia | 2 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| Władca Zdarzeń · `wyposazenie_i_zaklecia.r03_c03` | Zaklęcia | 1 | `approved` · 2 `approved` | Odczytać ze zwykłego eksportu |
| Burza Siedmiu Słońc · `zdarzenia_1.r01_c01` | Zdarzenia | 1 | `approved` · 2 `approved` | Odczytać ze zwykłego eksportu |
| Danina · `zdarzenia_1.r01_c02` | Zdarzenia | 1 | `approved` · 8 `approved` | Odczytać ze zwykłego eksportu |
| Cyklop · `zdarzenia_2.r01_c01` | Zdarzenia | 1 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| Nobbin · `zdarzenia_2.r03_c01` | Zdarzenia | 2 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| Czarna Hybryda · `zdarzenia_2.r01_c02` | Zdarzenia | 1 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| Czerwona Hybryda · `zdarzenia_2.r01_c03` | Zdarzenia | 1 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| Duch Ciemności · `zdarzenia_3.r01_c03` | Zdarzenia | 1 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| Duch Zagłady · `zdarzenia_3.r01_c04` | Zdarzenia | 1 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| Cudotwórca · `zdarzenia_3.r03_c03` | Zdarzenia | 1 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| Czarodziej · `zdarzenia_3.r03_c04` | Zdarzenia | 1 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| 1 Sztuka Złota · `zdarzenia_4.r02_c05` | Zdarzenia | 15 | `approved` · 2 `approved` | Odczytać ze zwykłego eksportu |
| 2 Sztuki Złota · `zdarzenia_5.r01_c05` | Zdarzenia | 3 | `approved` · 2 `approved` | Odczytać ze zwykłego eksportu |
| Arondight · `zdarzenia_6.r02_c03` | Zdarzenia | 1 | `approved` · 3 `approved` | Odczytać ze zwykłego eksportu |
| Czarodziejska Kość · `zdarzenia_6.r02_c04` | Zdarzenia | 1 | `approved` · 9 `approved` | Odczytać ze zwykłego eksportu |
| Alchemik · `zdarzenia_7.r03_c03` | Zdarzenia | 1 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| Chochlik · `zdarzenia_7.r03_c04` | Zdarzenia | 1 | `approved` · 3 `approved` | Odczytać ze zwykłego eksportu |
| Drzewo Życia · `zdarzenia_8.r03_c03` | Zdarzenia | 1 | `approved` · 2 `approved` | Odczytać ze zwykłego eksportu |
| Grota · `zdarzenia_8.r03_c04` | Zdarzenia | 1 | `approved` · 7 `approved` | Odczytać ze zwykłego eksportu |
| Zaklęty w Kamień · `zdarzenia_9_dobry_zly_kamien_piony.r02_c01` | znacznik stanu | 4 | `approved` · 8 `approved` | Odczytać ze zwykłego eksportu |
| Charakter · `zdarzenia_9_dobry_zly_kamien_piony.r02_c05` | znacznik natury | 4 | `approved` · 1 `approved` | Odczytać ze zwykłego eksportu |
| Czarodziej · `postacie_1.r02_c01` | MGR `studnia_wiecznosci`, Miecz 2, Magia 4, dobra | 1 | `pending` · 5 `pending` | Sprawdzić i zatwierdzić |
| Demon · `postacie_1.r02_c02` | MGR `czarci_mlyn`, Miecz 2, Magia 4, zła | 1 | `pending` · 5 `pending` | Sprawdzić i zatwierdzić |
| Kapłan · `postacie_2.r01_c01` | MGR `krag_mocy`, Miecz 2, Magia 4, chaotyczna | 1 | `pending` · 4 `pending` | Sprawdzić i zatwierdzić |
| Książę · `postacie_2.r02_c03` | MGR `grod`, Miecz 4, Magia 3, chaotyczna | 1 | `pending` · 6 `pending` | Sprawdzić i zatwierdzić |
| Troll · `postacie_3.r03_c01` | MGR `mrozne_pustkowie`, Miecz 6, Magia 1, chaotyczna | 1 | `pending` · 2 `pending` | Sprawdzić i zatwierdzić |
| Zdobywca · `postacie_3.r03_c03` | MGR `osada`, Miecz 4, Magia 3, chaotyczna | 1 | `pending` · 4 `pending` | Sprawdzić i zatwierdzić |
| Kamień Filozoficzny · `zaklecia.r01_c01` | Zaklęcia | 1 | `pending` · 1 `pending` | Sprawdzić i zatwierdzić |
| Magiczna Wędrówka · `zaklecia.r01_c05` | Zaklęcia | 1 | `pending` · 1 `pending` | Sprawdzić i zatwierdzić |
| Odrodzenie · `zaklecia.r02_c03` | Zaklęcia | 1 | `pending` · 1 `pending` | Sprawdzić i zatwierdzić |
| Siewca Spustoszenia · `zaklecia.r04_c01` | Zaklęcia | 1 | `pending` · 2 `pending` | Sprawdzić i zatwierdzić |
| Urocza Diablica · `zdarzenia_4.r01_c05` | Zdarzenia | 1 | `pending` · 7 `pending` | Sprawdzić i zatwierdzić |
| Miecz · `wyposazenie.r03_c04` | pula wyposażenia ×2 | 3 | `pending` · 1 `pending` | Sprawdzić i zatwierdzić |
| Sztylet · `wyposazenie.r04_c05` | pula wyposażenia | 3 | `pending` · 1 `pending` | Sprawdzić i zatwierdzić |
| Tarcza · `wyposazenie_i_zaklecia.r01_c03` | pula wyposażenia | 2 | `pending` · 2 `pending` | Sprawdzić i zatwierdzić |

- Książę zaczyna z Hełmem i Mieczem, a Zdobywca z Mieczem i Tarczą. Prototyp używa wspólnej puli pięciu sztuk, w tym dwóch Mieczy. Sześć miejsc i cztery początkowe zaklęcia w aktualnym składzie postaci z taką zdolnością wymagają sprawdzenia dostępności talii. Sama paczka bazowa zawiera dwa rekordy Zaklęć, w tym Władcę Zaklęć z jedną dodatkową kopią. Zachowanie dostępności zależy także od rozstrzygnięcia liczby kopii i odtwarzania stosu.
- Osobne role w eksporcie mają dwa awersy i dwa rewersy pionków oraz sześć wspólnych rewersów kart. W katalogu są też pary pionków sześciu niezatwierdzonych postaci. Zostaną osiągalne przez `pawn_id → back_id` po publikacji postaci. Awersy wszystkich 40 kart i obraz planszy istnieją w bieżącej paczce przez scenariusze. Zwykły eksport sam dostarcza 26 z tych awersów. Po publikacji pól dołączy także obraz planszy wraz z geometrią.
- `stage5_base` używa tych samych 26 zatwierdzonych wpisów gry, lecz sztucznie przydziela wyposażenie i pierwsze zaklęcie oraz dobiera po jednym egzemplarzu z każdego wybranego rekordu. W „Nowej grze” pozostają uproszczenia liczebności i dostępności. W obu przypadkach rewersy i pionki są zasobami prezentacji. Charakter i Zaklęty w Kamień to znaczniki reguł poza stosami dobierania.

#### Konwersje zabezpieczone w 5A.2

Oba generatory uruchomiono z wersji 1 na osobnej kopii SQLite i w osobnym katalogu wyjściowym. Dolny Krąg zawiera 41 kart i 14 pól, a scenariusz techniczny 26 kart i 57 pól. Po porównaniu treści wskazywanych grafik uzgodniono ich ścieżki. Wygenerowane dane były identyczne z ówczesnymi plikami gry, w tym trasy, punkty pionków, pule postaci, talie i efekty. Próby .NET uruchomione na tych wynikach sprawdzają wykonanie konwersji przed ich zastąpieniem w 5A.3. [Polecenia prób](ROZGRYWKA.md#uruchomienie-scenariusza-technicznego)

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

Rozwiń wiersz wyniku rzutu, aby edytować dolną i górną granicę oraz akcje tego wyniku. Możesz dodać lub usunąć zakres, wstawić kilka kolejnych akcji oraz zagnieździć następny rzut lub wybór. Pusty jawnie zapisany zakres oznacza brak akcji. Granice zwykłej tabeli mieszczą się od liczby kości do ich liczby pomnożonej przez liczbę ścian. Zatwierdzenie wymaga pełnej tabeli lub jawnego skutku dla pominiętych wyników. Ograniczenie do skrajnych granic wymaga ciągłego zakresu. Przy korekcie statystyką wybierz skutek poza tabelą. Pustą tabelę można zapisać jako szkic. Grupa czynności i przeniesienie przechowują bezpośrednią uporządkowaną listę. Dziecko wykonuje się w ramach odnośnej gałęzi lub listy. Formularz wskazuje stare momenty wymagające weryfikacji. Przy mechanice „Wybierz wariant” edytujesz nazwę każdej możliwości i jej akcje. Strzałki w górę i w dół zmieniają kolejność akcji w obrębie tej samej listy.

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

Zapis, zatwierdzenie pola i publikacja sprawdzają, czy obrys zawiera punkt własnego pionka oraz czy nie zasłania punktów pionków innych pól. Zmiana kategorii wyposażenia używanego w sklepie lub w doborze wyposażenia postaci wymaga wcześniejszej korekty wskazanego przypisania. Komunikat podaje rekord zawierający odwołanie. Silnik po wczytaniu migawki sprawdza współrzędne pionków i zależności wykonywane w partii. [Próby odbioru](AUDYT_EDYTORA_PRZED_5B.md#odbiór-końcowy-przed-5b)

Otwórz „Edytuj trasy” przy nagłówku „Następne pola ruchu” i kliknij drugie pole na planszy lub wybierz je z listy. Wybierz kierunek przyciskiem ze strzałką i dodaj trasę do szkicu. Kliknięcie wiersza pozwala edytować trasę, a ikona kosza ją usuwa. Najechanie na wiersz lub przejście na niego klawiaturą podświetla wskazane pole i rysuje strzałkę zarówno w podglądzie, jak i w edytorze tras. Na szerokim ekranie mapa pozostaje widoczna podczas przewijania szczegółów. Na każdej planszy można podać wynik K6 i kierunek, zaznaczyć przejście przez brzeg oraz wybrać pole w innym obszarze tej planszy. Trasa dwukierunkowa ma osobne ustawienia wyniku i kierunku dla powrotu. Pusty wynik oznacza odcinek ruchu krokowego. Osobne ustawienia planszy określają wyniki ponownego badania pola i wyboru dostępnej trasy na polach z trasami zależnymi od rzutu. W Krypcie są to odpowiednio 5 i 6.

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

## Migracja kompozycji banku

Edytor zapisuje kolejne grupy czynności oraz czynności po dotarciu w tych samych wersjonowanych przypisaniach co zakresy i wybory. Przy otwarciu dotychczasowej bazy migrator przegląda wszystkie wersje w jednej transakcji. Podnosi rewizję zmienionych wersji i utrwala numer schematu. Nazwy, oznaczenie wersji głównej, grafiki i oceny pozostają w swoich rekordach. Brakujący odpowiednik karty złota wymaga uzupełnienia w edytorze. Zwykły eksport publikuje format wykonawczy 2. Starszą pochodną migawkę odtwarza się przez eksport z jej wersji katalogu. [Odbiór banku](BANK_MECHANIK.md)

### Dane planszy i HUD-u w etapie 5B

W zakładce **Plansze** przycisk **Kręgi planszy** edytuje listę obszarów używanych przez kamerę do szybkiego wyboru kręgu. Schemat SQLite 10 uzupełnia tę listę w istniejących wersjach na podstawie konfiguracji importu, zachowując pozostałe dane. Zapis wykrywa konflikt edycji i odrzuca obszary spoza planszy. Publikacja pomija krąg, którego pola są jeszcze w szkicu lub zostały wycofane.

Ta sama paczka `match_catalog.json` zawiera `setup.boards` z nazwą, grafiką, wymiarami i kręgami oraz `setup.spaces` z opisem, punktem pionka, obrysem w jednostkach od 0 do 1 i kątem orientacji podglądu. Kompilator publikuje kategorię i podtyp karty oraz nazwę i rewers talii. Gra sprawdza powiązania plansz, współrzędne i przynależność pionka do obrysu. Starsze paczki pozostają czytelne dla silnika i wyboru postaci. Uruchomienie ekranu partii potrzebuje eksportu zawierającego geometrię. [Sprawdzenie 5B](ETAP_5B.md)

### Tożsamość definicji

Schemat SQLite 11 nadaje UUID kartom, rewersom, pionom, planszom, polom i grupom. Wersje tej samej zawartości zachowują UUID przy edycji, kopiowaniu katalogu i imporcie aktualizacji po kluczu źródłowym. Nowe niezależne rekordy otrzymują własną tożsamość. Mechaniki i warunki mają UUID w modelu banku. Narzędzie **Szukaj UUID** w wybranej wersji udostępnia wynik i przejście do właściwego widoku, a panele rekordów pozwalają skopiować identyfikator. Standardowy eksport przenosi tożsamość do paczki gry. [Migracja i próby](ETAP_6.md#migawka-i-publikacja)

Podczas migracji grupy bez UUID dziedziczą identyfikator z wersji, z której skopiowano katalog. Niezależne wersje dostają różne UUID również wtedy, gdy zawierają grupę o tym samym kluczu. Migracja zachowuje wcześniej zapisany UUID. W wynikach wyszukiwania karty, pola i grupy prowadzą do ich paneli, a definicje mechanik i warunków otwierają opis w oknie wyszukiwania.
