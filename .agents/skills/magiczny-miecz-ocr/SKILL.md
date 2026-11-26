---
name: magiczny-miecz-ocr
description: Odczytuj polski tekst ze skanów Magicznego Miecza w lokalnym kontenerze OCR. Przygotowuj wejścia z PDF-ów i sprawdzaj surowy JSON oraz jego pochodzenie.
---

# Lokalny OCR Magicznego Miecza

1. Otwórz lub przebuduj devcontainer. `ocr` uruchomi się wraz z `dev`. Przy diagnozowaniu użyj na hoście `docker compose ps` i `docker compose logs ocr`. Model `pol` jest sprawdzany przy starcie usługi.
2. Przygotuj wejście w `asset_sources/pliki_robocze/`. Dla PDF-u zachowaj ścieżkę oryginału i numer strony od 1. Przy wyciętym kadrze zachowaj jego pozycję w pikselach na obrazie strony przed obróbką OCR.
3. W `dev` przygotuj PNG za pomocą Popplera lub Pillow i uruchom `python3 -m tools ocr` według [sprawdzonego przykładu](../../../docs/SRODOWISKO.md#lokalny-ocr). Dla całej strony zacznij od domyślnego `--psm 3`, dla pojedynczego bloku tekstu od `--psm 6`, a dla jednej linii od `--psm 7`.
4. Sprawdź w wyniku UTF-8 pola `source`, `input`, `ocr` i surowy `text`. Powiąż wynik z odpowiednią stroną i kadrem, sprawdź sumy plików, wersję Tesseracta, język, sumę modelu i ustawienia segmentacji. Zachowaj diagnostykę polecenia przy błędzie. Korektę tekstu zapisuj podczas pracy z katalogiem według [ustaleń projektu](../../../docs/NARZEDZIA.md#przeglądarka-i-edytor-katalogu).

## Arkusz kart

1. W `dev` uruchom `python3 -m tools cut tools/data/sheets/podstawka_zdarzenia_1.json --output asset_sources/pliki_robocze/zdarzenia_1`. Oczekiwany wynik to 20 PNG po 472 × 780 px i manifest. Porównaj współrzędne skrajnych kadrów z liniami siatki oraz sumy plików z manifestem. Dla arkusza mieszanego uruchom `python3 -m tools cut tools/data/sheets/grod_postacie_i_kredyty.json --output asset_sources/pliki_robocze/postacie_i_kredyty` i sprawdź pięć kart postaci i cztery kredyty po 790 × 980 px. [Format reguł i manifestu](../../../docs/NARZEDZIA.md#cięcie-arkuszy-i-walidacja)
2. Dla OCR karty przepisz ścieżkę źródła i numer strony z manifestu oraz podaj `--box` odczytanej karty. Sprawdzony kadr `r01_c03.png` ma `--box 1004 59 472 780`. Tryb `--psm 11` na całej karcie może rozpoznawać znaki w ilustracji.
3. Przy takim wyniku wytnij w Pillow osobne obszary tytułu i opisu z obrazu przed skalowaniem. Dodaj położenie karty do lewego górnego rogu każdego obszaru, aby otrzymać współrzędne w skanie. Dla sprawdzonej karty użyto `--psm 7 --box 1019 109 440 50` dla tytułu i `--psm 6 --box 1027 509 427 200` dla opisu. Sprawdź liczby, polskie znaki i zgodność surowych wyników z wpisem.
4. Zapisany wpis sprawdź poleceniem `python3 -m tools validate`. Dla katalogu roboczego użyj `--images` ze ścieżką do PNG. [Przykład walidacji](../../../docs/NARZEDZIA.md#cięcie-arkuszy-i-walidacja)

## Seryjny import i korekta

1. W `dev` uruchom `python3 -m tools cards all`. Polecenie korzysta z konfiguracji arkuszy i istniejącego gniazda OCR. Pomoc Jaskini i instrukcje mają osobny zakres. Sprawdź komunikat końcowy i `asset_sources/pliki_robocze/card_import/audit.json`. PNG trafiają do katalogów zestawu, kategorii i podtypu. Przykładowe Zdarzenie jest w `game/assets/cards/grod/zdarzenia/spotkanie/ksiazecy_edykt.png`. [Ponowny import kart](../../../docs/NARZEDZIA.md#ponowny-import-kart)
2. Uruchom `python3 -m tools browse`. Pod lokalnym adresem `http://127.0.0.1:8765` odszukaj kartę po nazwie, kategorii lub podtypie. Porównaj jednocześnie dostępne strony karty, a przy postaci także obie strony pionka. W widoku „Arkusze” sprawdź, czy każda ramka wskazuje właściwy wycinek i czy link otwiera jego źródło.
3. Rozwiń „Surowy odczyt OCR”, porównaj treść z kartą i zapisz korektę. Źródłem nazwy i opisu po zapisie jest `game/assets/cards.json`. Po odświeżeniu strony sprawdź zapisany tekst. Jeżeli odświeżasz OCR przez `python3 -m tools cards ocr --refresh-ocr`, po wykonaniu `python3 -m tools cards build` zweryfikuj, że katalog nadal zawiera ręczną korektę.
4. Użyj filtra „Status”, aby wybrać karty do przejrzenia. Po sprawdzeniu grafiki, nagłówka i tekstu użyj „Zatwierdź” lub „Oznacz jako błędną”. Sprawdź, czy karta pozostaje otwarta po zapisie i czy lista odzwierciedla aktywny filtr. Po odbudowie katalogu sprawdź zapisane oceny.
