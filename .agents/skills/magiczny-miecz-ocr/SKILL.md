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

1. W `dev` uruchom `python3 -m tools cards all`. Polecenie korzysta z konfiguracji arkuszy i istniejącego gniazda OCR. Pomoc Jaskini i instrukcje mają osobny zakres. Sprawdź komunikat końcowy i `asset_sources/pliki_robocze/card_import/audit.json`. Import tworzy wersję SQLite, a grafiki zapisuje według sum SHA-256. Potwierdź numer nowej wersji w komunikacie i odśwież listę w edytorze. [Ponowny import kart](../../../docs/NARZEDZIA.md#ponowny-import-kart)
2. Uruchom `python3 -m tools browse`. Pod lokalnym adresem `http://127.0.0.1:8765` odszukaj kartę po nazwie, kategorii lub podtypie. Porównaj jednocześnie dostępne strony karty, a przy postaci także obie strony pionka. W widoku „Arkusze” sprawdź, czy każda ramka wskazuje właściwy wycinek i czy link otwiera jego źródło.
3. Rozwiń „Surowy odczyt OCR”, porównaj treść z kartą i zapisz korektę. Źródłem nazwy i opisu jest otwarta wersja SQLite. Po `cards ocr --refresh-ocr` i `cards build` porównaj czysty odczyt w nowej wersji i ręczną korektę w poprzedniej.
4. Użyj filtra „Status”, aby wybrać karty do przejrzenia. Po sprawdzeniu grafiki, nagłówka i tekstu użyj „Zatwierdź” lub „Oznacz jako błędną”. Sprawdź, czy karta pozostaje otwarta po zapisie i czy lista odzwierciedla aktywny filtr. Po ponownym imporcie sprawdź zapisane oceny w poprzedniej wersji.


## Statystyki i kolejność kart

1. W `dev` uruchom `python3 -m tools cards ocr --jobs 8` oraz `python3 -m tools cards build`. Dodatkowe kadry kart postaci zapisują się jako `character_info.json`, `sword.json` i `magic.json`. Boczne napisy są obrócone o 90 stopni do czytania w poziomie. Kadr numeru karty zapisuje się jako `order.json`. Profile w `tools/card_import.py` określają położenie i obróbkę każdego wycinka.
2. W podglądzie porównaj wartości Awanturnika, MGR i numer V Chochlika z surowym OCR. Kiedy cyfra rzymska jest nieczytelna, sprawdź kolejność przypisaną według rozdziałów 15–16 instrukcji podstawki. Gdy nazwa MGR ma kilka pasujących pól, wybór pozostaje do ręcznej weryfikacji.
3. Opisy kart specjalnych opierają się na OCR strony 5 instrukcji Labiryntu Magów i strony 3 instrukcji Krypty Upiorów. Uruchom `python3 -m tools cards audit`, aby sprawdzić stronę i sumę PDF-u wskazanego w konfiguracji. W edytorze sprawdź treść opisu i surowy OCR skanu karty. [Źródła instrukcji](../../../tools/data/card_instruction_text.json)

## Plansze

1. W `dev` wykonaj `python3 -m tools boards all` i `python3 -m tools boards audit`. Konfiguracja `tools/data/boards.json` wskazuje skan i stronę, układ, połączenia pól oraz wycinki OCR. Spodziewaj się 5 grafik i 166 pól. Sprawdź raport i logi w `asset_sources/pliki_robocze/board_import/`.
2. Aby poprawić odczyt, zmień `ocr_box` w pikselach obrazu referencyjnego i w razie potrzeby `ocr_rotation`. Uruchom `boards ocr` po `boards render`. Obrys i punkt pionka odnoszą się do grafiki Godota, a kadr zapisany w surowym OCR odnosi się do nieobróconej strony PDF. Sprawdź m.in. ukośny opis Świątyni Nemed i jasny tekst na ciemnej etykiecie korytarza Jaskini. Obrót i korekta kontrastu mają wpływ na wycinek OCR. [Format plansz](../../../docs/ZASOBY.md#plansze-i-definicje-pól)
3. W `python3 -m tools browse` wybierz „Plansze”, kliknij pole i otwórz „Surowy odczyt OCR”. Pola Komnata w Jaskini odsyłają do tabeli 1, a Ściana Ognia i pozostałe pola z odsyłaczem do instrukcji obszarów do tabeli 2. Surowe odczyty tych stron są pod `board_import/rules/`. Zapisz korektę pola, odśwież widok i sprawdź, czy korekta została zapisana w otwartej wersji.

4. W zakładce „Plansze” porównaj kolorowy wycinek z opisem. Kliknięcie wycinka otwiera pełny rozmiar. Sprawdź obrót Świątyni Tolimana i Karczmy. Oceń pole przez „Zatwierdź”, „Oznacz jako błędne” lub „Wróć do weryfikacji”. Zmiana oceny zachowuje szkic w formularzu. Ponowny import tworzy nowe dane i statusy pól.

## Instrukcje i tabele zasad

1. Ustal liczbę stron za pomocą `pdfinfo`. Dla każdego PDF-u utwórz osobny katalog w `asset_sources/pliki_robocze/instruction_ocr/` i renderuj strony w 300 DPI za pomocą `pdftoppm -f STRONA -l STRONA -r 300 -png -singlefile PDF WYJŚCIE`. Użyj nazw od `page_001`, także gdy numer widoczny w druku jest inny.
2. Sprawdź usługę poleceniem `python3 -m tools.ocr_service --check`. Dla każdej strony uruchom `python3 -m tools ocr WEJŚCIE.png --source PDF --page STRONA --output WYJŚCIE.json`. Jeżeli terminal nie ma ustawionego gniazda, dla zlecenia do usługi ustaw `OCR_SOCKET=/run/ocr/worker.sock`.
3. Porównaj komplet numerów stron z `pdfinfo`, a także sumy PDF-ów i PNG oraz wersję i sumę modelu w wynikach z faktycznymi plikami i konfiguracją kontenera. Sprawdź strony z pustym tekstem i zanotuj nieczytelne miejsca. Dla uszkodzonych tabel lub urwanych wierszy odczytaj mniejszy kadr z `--box` i `--psm 6`. W Jaskini dodatkowy kadr `--box 10 1690 1490 790` z tabeli 2 przywrócił końcowy wynik rzutu dla Ołtarza Ofiarnego.
4. Opracowanie zasad zapisuj ze wskazaniem stron PDF. Rozbieżności między instrukcjami i polami odnotowuj przy konkretnym przypadku. Surowe wyniki OCR zostają w katalogu roboczym. [Opracowanie zasad](../../../docs/ZASADY_ZRODLOWE.md)
5. Gdy OCR skleja kolumny tabeli, odczytaj każdą komórkę z osobnego kadru. W tabeli §2.6 podstawki na stronie 5 użyto środka kolumny przy x równym 630, 661, 691, 720, 750 lub 779. Kadry miały po 26 pikseli szerokości, wiersz Magii obejmował y od 2627 do 2656, a wiersz limitu od 2664 do 2694. W Pillow zwiększono kontrast, skalę pięciokrotnie i dodano 25 pikseli białego marginesu. Odczyt `--psm 7` z `--box` pierwotnej komórki pozwolił porównać cyfry kolumna po kolumnie.
