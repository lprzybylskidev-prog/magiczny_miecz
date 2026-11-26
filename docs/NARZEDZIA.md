# Narzędzia do pracy nad grą

## Pakiet Pythona

Narzędzia rozwijamy w jednym pakiecie `tools/`. Wspólny punkt wejścia `python3 -m tools` udostępnia podkomendę do OCR. Pod tym samym poleceniem dodamy cięcie arkuszy, walidację katalogu i uruchamianie przeglądarki danych. Moduły przechowują logikę operacji, a CLI przyjmuje argumenty i wyświetla wynik. [Uruchamianie OCR](SRODOWISKO.md#lokalny-ocr)

Arkusz, układ cięcia i rekord katalogu mają własne modele z regułami dotyczącymi ich danych. Proste operacje, np. przeliczenie współrzędnych, zapisujemy jako funkcje. Dla nowych arkuszy dopisujemy konfiguracje siatki lub prostokątów. Poppler obsługuje PDF-y, Pillow wycina obrazy, a lokalny model OCR odczytuje tekst. [Formaty i pochodzenie danych](ZASOBY.md)

## Przeglądarka i edytor katalogu

Jedna lokalna aplikacja w HTML, CSS i JavaScripcie korzysta z danych JSON oraz grafik używanych przez Godota. Lokalny serwer w pakiecie `tools/` udostępnia katalog i zapisuje zmiany po walidacji danych, zastępując plik atomowo.

- **Etap 2 — karty.** Po zbudowaniu katalogu aplikacja pokazuje listę kart z wyszukiwaniem i filtrem po zestawie. Widok szczegółów zawiera awers, dostępny rewers, nazwę, opis i odwołanie do strony źródłowego skanu. Nazwę i opis można poprawić w tym widoku, porównując treść z awersami i surowym OCR.
- **Etap 3 — plansze.** W tej samej aplikacji można otworzyć pełną grafikę planszy i kliknąć obrys każdego pola. Widok pola pokazuje nazwę, opis i przejścia oraz pozwala poprawić nazwę i opis.
- **Etap 4 — mechaniki.** Gdy katalog mechanik będzie gotowy, przeglądarka pokaże mechaniki przypisane do kart i pól.

Zapis z przeglądarki aktualizuje katalog gry. Surowy odczyt z metadanymi pozostaje w katalogu roboczym. Ponowny OCR może odświeżyć surowy odczyt, a zatwierdzone ręczne poprawki w katalogu zachowujemy. [Katalog i pochodzenie rekordów](ZASOBY.md#katalog-json-i-pochodzenie-rekordów)
