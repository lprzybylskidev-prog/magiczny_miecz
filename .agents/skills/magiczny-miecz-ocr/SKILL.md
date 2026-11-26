---
name: magiczny-miecz-ocr
description: Odczytuj polski tekst ze skanów Magicznego Miecza w lokalnym kontenerze OCR. Przygotowuj wejścia z PDF-ów i sprawdzaj surowy JSON oraz jego pochodzenie.
---

# Lokalny OCR Magicznego Miecza

1. Otwórz lub przebuduj devcontainer. `ocr` uruchomi się wraz z `dev`. Przy diagnozowaniu użyj na hoście `docker compose ps` i `docker compose logs ocr`. Model `pol` jest sprawdzany przy starcie usługi.
2. Przygotuj wejście w `asset_sources/pliki_robocze/`. Dla PDF-u zachowaj ścieżkę oryginału i numer strony od 1. Przy wyciętym kadrze zachowaj jego pozycję w pikselach na obrazie strony przed obróbką OCR.
3. W `dev` przygotuj PNG za pomocą Popplera lub Pillow i uruchom `python3 -m tools ocr` według [sprawdzonego przykładu](../../../docs/SRODOWISKO.md#lokalny-ocr). Dla całej strony zacznij od domyślnego `--psm 3`, dla pojedynczego bloku tekstu od `--psm 6`, a dla jednej linii od `--psm 7`.
4. Sprawdź w wyniku UTF-8 pola `source`, `input`, `ocr` i surowy `text`. Powiąż wynik z odpowiednią stroną i kadrem, sprawdź sumy plików, wersję Tesseracta, język, sumę modelu i ustawienia segmentacji. Zachowaj diagnostykę polecenia przy błędzie. Korektę tekstu zapisuj podczas pracy z katalogiem według [ustaleń projektu](../../../docs/NARZEDZIA.md#przeglądarka-i-edytor-katalogu).
