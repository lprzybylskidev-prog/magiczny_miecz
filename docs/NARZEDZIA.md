# Narzędzia do pracy nad grą

## Pakiet Pythona

Narzędzia rozwijamy w jednym pakiecie `tools/`. Wspólny punkt wejścia `python3 -m tools` udostępnia `cut`, `ocr`, `validate`, seryjny import `cards` i lokalny podgląd `browse`. Moduły przechowują logikę operacji, a CLI przyjmuje argumenty i wyświetla wynik. [Uruchamianie OCR](SRODOWISKO.md#lokalny-ocr)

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
- **Etap 3 — plansze.** W tej samej aplikacji można otworzyć pełną grafikę planszy i kliknąć obrys każdego pola. Widok pola pokazuje nazwę, opis i przejścia oraz pozwala poprawić nazwę i opis.
- **Etap 4 — mechaniki.** Gdy katalog mechanik będzie gotowy, przeglądarka pokaże mechaniki przypisane do kart i pól.

Każda karta ma status „Do weryfikacji”, „Zatwierdzona” albo „Błędna”. Po sprawdzeniu karty użyj „Zatwierdź” lub „Oznacz jako błędną”. „Wróć do weryfikacji” przywraca status oczekujący. Po zapisie otwarta karta pozostaje widoczna, a lista od razu uwzględnia aktywny filtr. Nazwę i opis można poprawić niezależnie od oceny, porównując je z kartą i surowym OCR.

Podgląd pokazuje dwie akcje dostępne dla bieżącego statusu. Statusy i przyciski używają wspólnych kolorów dla weryfikacji, zatwierdzenia i błędu.

Zapis z przeglądarki aktualizuje katalog gry. Surowy odczyt z metadanymi pozostaje w katalogu roboczym. Ponowny OCR może odświeżyć surowy odczyt. Odbudowa katalogu zachowuje zapisane oceny i ręczne poprawki tekstu. [Katalog i pochodzenie rekordów](ZASOBY.md#katalog-json-i-pochodzenie-rekordów)

W terminalu devcontainera uruchom `python3 -m tools browse` i otwórz lokalny adres `http://127.0.0.1:8765`.

### Ponowny import kart

```sh
python3 -m tools cards all
python3 -m tools cards audit
```

`cards all` czyta reguły arkuszy, wywołuje cięcie i kontener OCR, buduje katalog i sprawdza go. Fazy można uruchomić osobno poleceniami `cards cut`, `cards ocr` i `cards build`. `cards ocr --refresh-ocr` ponawia lokalny odczyt. `cards build` zachowuje edycje zapisane w przeglądarce. Wyniki pośrednie, manifesty i raport audytu są w `asset_sources/pliki_robocze/card_import/`. [Reguły arkuszy](../tools/data/card_sheets.json) · [Liczby z audytu według zestawów i talii](../tools/data/card_audit.json)
