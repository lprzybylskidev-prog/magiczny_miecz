# Dziennik prac

Dopisujemy wpis po istotnej zmianie lub zakończeniu części etapu. Wpis obejmuje datę, etap, wykonane zadania i wynik sprawdzenia. Jeśli praca pozostaje otwarta, zapisujemy następny krok lub konkretną blokadę.

## 26 listopada 2026 — planowanie i audyt zasobów

- Audyt objął 75 PDF-ów i 108 stron. Wyniki i wyjątki zapisano w [zasobach i danych gry](ZASOBY.md#materiały-wejściowe-i-wynik-audytu).
- Uporządkowano ustalenia w dokumentach tematycznych, rozpisano 13 etapów w [planie](PLAN.md) i dodano zasady ich utrzymania w [AGENTS.md](../AGENTS.md).
- Następny etap to przygotowanie devcontainera i sprawdzenie współpracy z edytorem Godota na hoście.

## 26 listopada 2026 — uporządkowanie materiałów źródłowych

- Przeniesiono 75 PDF-ów i 2 JPG do `asset_sources/skany/`, ujednolicono nazwy plików i katalogów oraz zaktualizowano przykład odwołania w katalogu JSON.
- Sumy SHA-256 wszystkich 77 plików są zgodne przed i po przeniesieniu. Utworzono katalog gotowych zasobów `game/assets/` oraz katalogi koncepcji i plików roboczych.
- Cięcie i OCR pozostają zadaniami etapu 2. [Plan prac](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — ustalenia przed budową środowiska

- Zapisano adres GitHuba, autora commitów, polski język dokumentacji i opisów commitów oraz angielski język kodu.
- W punktach dotyczących środowiska, OCR i ComfyUI zapisano obowiązek dostarczenia skilla razem z narzędziem. Następny krok obejmuje sprawdzenie GitHuba, Godota na hoście i istniejących skilli. [Instrukcje projektu](../AGENTS.md) · [Plan prac](PLAN.md)

## 26 listopada 2026 — uruchomienie środowiska pracy

- Skonfigurowano lokalny Git. Zdalne repozytorium `origin` jest publiczne i jeszcze puste. Poleceniem `git check-ignore` potwierdzono pomijanie skanów, plików roboczych i sesji Godota. Na dysku pozostało 77 plików skanów. [Repozytorium](SRODOWISKO.md#repozytorium)
- Dev Containers CLI uruchomiło kontener z Godotem 4.7.2 .NET, zgodnym z wersją na hoście. Kompilacja C# zakończyła się bez ostrzeżeń i błędów. Scena startowa wykonała kod C# w trybie headless i po uruchomieniu z edytora na hoście. [Pierwsze uruchomienie](SRODOWISKO.md#pierwsze-uruchomienie)
- Zrównano UID i GID użytkownika kontenera z kontem hosta po błędzie odczytu prywatnego pliku sesji MCP. Test odczytał scenę z `backend=editor`, a Codex wykrył 17 narzędzi MCP i oba skille projektu. Skille przeszły walidację. Diagnostyka jest w lokalnym `.cache/checks/`. Rozszerzenie Codexa w VS Code właściciel instaluje ręcznie. [Most MCP](SRODOWISKO.md#godot-na-hoście-i-most-mcp) · [Skille](SRODOWISKO.md#zasady-pracy-i-skille)
- Kolejny etap zaczyna się od wdrożenia pierwszego lokalnego modelu OCR razem z jego skillem. [Plan prac](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — rozszerzenia VS Code do Pythona

- Dodano Python, Pylance i Python Debugger do listy automatycznie instalowanych rozszerzeń. Dev Containers CLI odczytało wszystkie wpisy, a `bash scripts/check-game.sh` w kontenerze `dev` potwierdził kompilację, import i `BOOTSTRAP_READY`. Instalacja rozszerzeń w sesji VS Code nastąpi przy przebudowie kontenera. [Pierwsze uruchomienie](SRODOWISKO.md#pierwsze-uruchomienie)

## 26 listopada 2026 — plan narzędzi do obróbki i korekty zasobów

- Zapisano uzgodnienia o pakiecie Pythona, przeglądarce kart i pól oraz zapisie poprawek OCR do katalogu gry. Sprawdzono przypisanie prac i kryteriów weryfikacji do etapów 2–4. Pierwszy krok wdrożenia to kontener OCR. [Narzędzia](NARZEDZIA.md) · [Plan](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — uruchomienie lokalnego OCR

- Zbudowano usługę Compose `ocr` z Tesseractem 5.3.4, polskim modelem `tessdata_best`, Popplerem 24.02.0, Pythonem 3.12.3 i Pillow 10.2.0. Walidator potwierdził poprawność struktury nowego skilla. [Uruchamianie i wersja modelu](SRODOWISKO.md#lokalny-ocr)
- Pierwsza strona instrukcji Jaskini dała 24 znaki i nie spełniła progu testu dla dłuższego tekstu. Na drugiej stronie uzyskano 5884 znaki, a na wycinku 121. W obu wynikach potwierdzono obecność polskich znaków oraz zgodność numeru strony, sum plików, modelu i ustawień. Dla wycinka zweryfikowano współrzędne. Próba bez numeru strony PDF zwróciła błąd bez zapisu pliku. Wyniki są w `asset_sources/pliki_robocze/ocr_check/`.
- Pillow odczytało PNG z Popplera i zwróciło wycinek o zadanym rozmiarze. W `dev` nadal przechodzi kompilacja, import i start gry z `BOOTSTRAP_READY`. Kolejny krok to reguły cięcia i próba od arkusza kart do wpisu katalogu, wraz z oceną jakości OCR-u. [Plan](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — wspólny start devcontainera i OCR

- Dev Containers CLI w osobnym projekcie testowym uruchomił `ocr` i rozpoczął `dev` po pomyślnym sprawdzeniu gotowości usługi. W terminalu `dev` wykonano render PDF-u, sprawdzono kadrowanie w Pillow i zlecono `python3 -m tools ocr`. Zweryfikowano treść, metadane i właściciela JSON-u oraz odrzucenie ścieżki wyjściowej poza katalogiem roboczym.
- Po restarcie `ocr` ponowne wywołanie z `dev` zwróciło identyczny JSON. Test startu gry zwrócił `BOOTSTRAP_READY`. Istniejąca sesja VS Code zastosuje konfigurację przy przebudowie. [Uruchamianie środowiska](SRODOWISKO.md#pierwsze-uruchomienie)

## 26 listopada 2026 — terminal devcontainera

- Ustawiono domyślny profil Zsh z podpowiedziami, kolorowaniem składni, gałęzią Gita w znaku zachęty i trwałą historią. Dev Containers CLI odczytało profil i zbudowało obraz. W interaktywnym terminalu sprawdzono `Tab`, przyjęcie podpowiedzi strzałką w prawo i odtworzenie polecenia przez `Ctrl+R` po wymianie kontenera.
- `bash scripts/check-game.sh` potwierdził kompilację bez ostrzeżeń i błędów oraz `BOOTSTRAP_READY`. Zmiana pojawi się w oknie VS Code po przebudowie devcontainera. [Terminal devcontainera](SRODOWISKO.md#terminal-devcontainera)

## 26 listopada 2026 — trwałe dane Codexa w devcontainerze

- Potwierdzono w logu, że rozszerzenie przekazywało do `app-servera` ścieżkę `/home/app/.codex`. Dotychczasowy kontener nie miał tego katalogu ani montowania pod tą ścieżką. Dodano CLI i wolumen obejmujący całe `CODEX_HOME`. [Dane Codexa](SRODOWISKO.md#dane-codexa-w-devcontainerze)
- Dev Containers CLI odczytało konfigurację, a Compose zbudował i uruchomił osobny projekt testowy. Zweryfikowano właściciela i tryb `0700`, odczyt i zapis, uruchomienie CLI i `app-servera` z binarki rozszerzenia oraz wspólny odczyt testowego logowania. Po odtworzeniu `dev` sprawdzono trwałość testowej rozmowy, konfiguracji, zapisu logowania i bazy SQLite. Sprawdzenie prawdziwego logowania w panelu pozostaje do wykonania po przebudowie roboczego devcontainera.
- `bash scripts/check-game.sh` w kontenerze testowym potwierdził kompilację bez ostrzeżeń i błędów, import i `BOOTSTRAP_READY`.

## 26 listopada 2026 — próba OCR w roboczym devcontainerze

- Usługa `ocr` odpowiedziała przez gniazdo Unix. Tesseract z kontenera OCR i przypięty polski model `tessdata_best` odczytały przygotowany wcześniej obraz drugiej strony instrukcji Jaskini. Tekst sprawdzono na standardowym wyjściu, bez tworzenia pliku. [Lokalny OCR](SRODOWISKO.md#lokalny-ocr)
- `bash scripts/check-game.sh` potwierdził kompilację, import i `BOOTSTRAP_READY`. Następny krok obejmuje reguły cięcia i próbę od arkusza kart do wpisu katalogu. [Plan](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — próba od arkusza kart do wpisu JSON

- Dodano `cut` i `validate` do `python3 -m tools`. Pierwszą stronę `zdarzenia_1.pdf` wyrenderowano w 300 DPI w Popplerze 24.02.0. Pillow 10.2.0 wycięło 20 PNG w siatce 5 kolumn i 4 wierszy. Sprawdzono położenie linii cięcia, zgodność pikseli, wymiary 472–473 × 778–780 px i sumy SHA-256. Sprawdzono także cięcie z listy prostokątów oraz odrzucenie kadru poza stroną, powtórzonej granicy i nieistniejącej strony PDF. [Reguły cięcia i walidacja](NARZEDZIA.md#cięcie-arkuszy-i-walidacja)
- Tesseract 5.3.4 z polskim modelem `tessdata_best` rozpoznał kartę „Godzina Duchów” z pierwszego wiersza i trzeciej kolumny. Tryb 11 na całym awersie dodał znaki z ilustracji i rozdzielił liczbę od jednostki. Osobne kadry w trybach 7 i 6 dały tytuł i opis z polskimi znakami, trzema zakresami rzutów i liczbą przy odzyskiwaniu Życia. Sprawdzono sumy oraz położenie obu kadrów. Roboczy `catalog.json`, PNG, surowe odczyty, manifest oraz `verification.log` są w `asset_sources/pliki_robocze/card_trial/`. [Procedura OCR kart](../.agents/skills/magiczny-miecz-ocr/SKILL.md#arkusz-kart)
- Walidacja przyjęła próbny wpis i sprawdziła przykładowe powiązanie z rewersem. Odrzuciła powtórzony identyfikator, brak PNG, błędny numer strony, brak rewersu i różne wymiary awersu oraz rewersu. Kompilacja, import i start Godota przeszły z `BOOTSTRAP_READY`. Kolejny krok to ustalenie docelowych rozmiarów PNG i reguł dla rzeczywistych arkuszy mieszanych. [Plan](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — rozmiary kart i reguły cięcia

- Ustalono rozmiary 472 × 780 px dla małych kart, 790 × 980 px dla dużych kart i 1510 × 2490 px dla pomocy Jaskini. Rozszerzono `cut` o dobór formatu w regule i obsługę JPEG. Poppler 24.02.0 renderował PDF-y w 72 lub 300 DPI, a Pillow 10.2.0 wycinało i skalowało PNG filtrem Lanczos. [Formaty](ZASOBY.md#arkusze-kart-i-formaty-grafik) · [Reguły cięcia](NARZEDZIA.md#cięcie-arkuszy-i-walidacja)
- Sprawdzono 90 PNG z dziewięciu plików źródłowych, w tym mieszany arkusz Grodu z pięcioma postaciami i czterema kredytami. Porównano położenie, piksele, rozmiary i sumy SHA-256 z manifestami. Maksymalna zmiana proporcji kadru wyniosła 1,20%. Próbny katalog z czterema parami awers–rewers oraz rewersem JPEG przeszedł walidację. Tesseract 5.3.4 z modelem `tessdata_best` odczytał kontrolny kredyt po skalowaniu. [Procedura pracy](../.agents/skills/magiczny-miecz-ocr/SKILL.md#arkusz-kart)
- Poppler zgłosił błędy składni dwóch PDF-ów z rewersami podstawki, lecz wyrenderował oba pełne arkusze i zakończył się kodem 0. Wyniki i diagnostyka są w `asset_sources/pliki_robocze/card_formats/`. Godot przeszedł kompilację, import i start z `BOOTSTRAP_READY`. Następny krok to wycięcie całego zakresu, rozpoznanie kopii i nadanie identyfikatorów wariantom. [Plan](PLAN.md#2-grafiki-kart-ocr-i-katalog-json)

## 26 listopada 2026 — katalog kart i podgląd

- Zgodnie z aktualizacją zakresu odłożono pomoc Jaskini i instrukcje. Poppler 24.02.0 i Pillow 10.2.0 wycięły karty z 60 skonfigurowanych plików. Katalog zawiera 715 wpisów awersów i 82 wpisy rewersów. Zapisano źródła 104 scalonych kopii. Polecenie `cards audit` uzgodniło wszystkie 819 wycinków z liczbami według zestawów i talii, sprawdziło sumy PNG, pochodzenie, wymiary par i pięć brakujących powiązań Upiorów. Zachowano m.in. warianty Straży z Mieczem 5 i 8 oraz oba warianty Każdemu po równo. [Decyzja o zakresie](DECYZJE.md#26-listopada-2026--pomoc-jaskini-i-instrukcje-poza-etapem-kart) · [Spis kart](https://magiaimiecz.eu/magiczny-miecz/magiczny-miecz-spis-kart/)
- Tesseract 5.3.4 z polskim modelem `tessdata_best` odczytał nazwy i opisy. Dopasowano regiony OCR dla ozdobnych nagłówków, kart pomijających opis i kart Upiór. Sprawdzono przykładowe liczby oraz polskie znaki i poprawiono rozpoznane błędy tytułów na podstawie skanów i spisu. Opisy są dostępne do ręcznej korekty ze statusem „Do weryfikacji”. Raport, dane surowe i diagnostyka Popplera są w `asset_sources/pliki_robocze/card_import/`. [Zasoby i pochodzenie](ZASOBY.md)
- W Chromium sprawdzono awers, rewers, brakujący rewers, podgląd arkusza z ramką, wyszukiwanie, filtr zestawu i surowy OCR. Testowa korekta przetrwała przeładowanie strony, ponowny lokalny odczyt i odbudowę katalogu. Godot zaimportował 797 PNG i zwrócił `BOOTSTRAP_READY`. Kolejny etap obejmuje plansze i definicje pól. [Uruchamianie podglądu](NARZEDZIA.md#przeglądarka-i-edytor-katalogu) · [Plan](PLAN.md)

## 26 listopada 2026 — kategorie kart i pionki w podglądzie

- Rozdzielono kategorię od podtypu i dodano oba filtry. Na podstawie zapisanych nagłówków OCR przypisano 448 podtypów, w tym Spotkanie, Wróg – Bestia i Przedmiot magiczny. Dwa awersy z nadrukiem „Typ Karty” mają oznaczenie „Brak podtypu na skanie”. [Pola katalogu](ZASOBY.md#katalog-json-i-pochodzenie-rekordów)
- Powiązano wszystkie 67 postaci z pionkami po nazwie i zestawie. Sprawdzono cztery grafiki oraz cztery kadry źródłowe dla każdej postaci. W Chromium zweryfikowano zestaw czterech osobnych arkuszy Awanturnika i dwa różne kadry pionka Jasnowidza na wspólnym arkuszu, a także filtry, korektę nazwy i układ mobilny. Audyt uzgodnił 797 wpisów z 819 wycinkami awersów. Test Godota zakończył się `BOOTSTRAP_READY`. [Podgląd kart](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)

## 26 listopada 2026 — statusy weryfikacji kart

- Lista pokazuje 648 kart. 67 pionków jest dostępnych przy postaciach. Filtr podtypu pojawia się przy dostępnych podtypach. Pięć Upiorów bez rewersu i dwie karty z nadrukiem „Typ Karty” oznaczono jako błędne. Pozostałych 641 kart oczekuje na weryfikację. [Podgląd kart](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)
- W Chromium sprawdzono wszystkie filtry statusu, zatwierdzenie, oznaczenie błędu i powrót do weryfikacji. Zmiana statusu zachowała szkic opisu, a zapisana ocena przetrwała przeładowanie i odbudowę testowego katalogu. Audyt potwierdził 797 wpisów oraz 819 wycinków awersów. Test Godota zwrócił `BOOTSTRAP_READY`. [Pola katalogu](ZASOBY.md#katalog-json-i-pochodzenie-rekordów)

## 26 listopada 2026 — poprawianie oceny i układ grafik

- Przywrócono status „Błędna” siedmiu wcześniej oznaczonym kartom. W Chromium sprawdzono, że „Wróć do weryfikacji” pozostawia kartę otwartą przy filtrze „Błędna”. Przycisk „Oznacz jako błędną” pozwolił przywrócić ocenę bez ponownego wyszukiwania karty. [Podgląd kart](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)
- Ułożono 797 PNG według zestawu, kategorii i dostępnego podtypu. Sprawdzono sumy SHA-256 wszystkich obrazów oraz zgodność identyfikatorów, skanów, tekstu i powiązań w katalogu. Poprzednie ścieżki zachowano w lokalnym katalogu roboczym `asset_sources/pliki_robocze/card_import/previous_exports/before_category_layout/`. Audyt, podgląd obu stron postaci i pionka oraz import Godota zakończyły się poprawnie. [Układ zasobów](ZASOBY.md#katalogi-i-nazwy)

## 26 listopada 2026 — akcje i kolory statusów

- Przy każdym statusie pokazano dwie dostępne akcje. Przyciski, oznaczenia statusów i kropki na liście mają wspólną paletę. W Chromium sprawdzono kolory i dostępność akcji dla wszystkich trzech statusów oraz zachowanie otwartej karty podczas zmian przy aktywnym filtrze. [Podgląd kart](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)


## 26 listopada 2026 — plansze i definicje pól

- Zamknięto etap 3. Wyrenderowano pełne grafiki pięciu plansz i zapisano 166 stałych identyfikatorów, obrysów, punktów pionków i przynależności do obszarów. Poppler 24.02.0 renderował w 300 DPI, Pillow 10.2.0 zapisało grafiki i przygotowało wycinki, a Tesseract 5.3.4 z polskim modelem `tessdata_best` odczytał wycinki oraz 14 stron z dodatkowymi zasadami i tabelami. [Katalog i układ pól](ZASOBY.md#plansze-i-definicje-pól)
- Audyt potwierdził 358 połączeń konkretnych pól i 10 przejść o dynamicznym źródle lub celu. Sprawdzono m.in. odgałęzienia Jaskini, ruch wstecz pod warunkiem w Labiryncie i przejścia na przeciwległy brzeg Krypty. Walidator odrzucił samoprzecinający się obrys, punkt pionka poza polem oraz nieistniejące odwołania do pola i karty. Surowe wyniki i diagnostyka są w `asset_sources/pliki_robocze/board_import/`. [Import i audyt](NARZEDZIA.md#ponowny-import-plansz)
- W Chromium kliknięto wszystkie 166 pól bezpośrednio na grafikach. Sprawdzono nawigację między planszami, OCR, odnośnik do PDF-u, wąski ekran, zakładkę kart oraz zapis i odczyt korekty po odświeżeniu. Odbudowa testowego katalogu zachowała korektę. Audyt kart uzgodnił 797 wpisów z 819 wycinkami awersów. Test Godota zaimportował pięć plansz, skompilował projekt bez ostrzeżeń i zwrócił `BOOTSTRAP_READY`. [Podgląd katalogu](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)
- W etapie 4 trzeba rozstrzygnąć m.in. różnicę między instrukcją Grodu i opisem pola Przeprawa. Pozostałe korekty OCR można zapisywać z podglądu. [Plan mechanik](PLAN.md#4-katalog-mechanik-i-zasad)

## 26 listopada 2026 — przywrócenie zakładki plansz na porcie 8765

- Proces uruchomiony przed etapem 3 czytał aktualny HTML z dysku, ale zwracał 404 dla skryptu i API plansz. Uruchomiono ponownie podgląd na porcie 8765. Nawigacja przełącza widok przed ładowaniem modułu plansz i pokazuje komunikat przy błędzie ładowania.
- W Chromium odtworzono brak skryptu i sprawdzono komunikat oraz powrót do kart. Po odświeżeniu na porcie 8765 wybrano planszę Jaskini, kliknięto pole wejścia i sprawdzono, że pozostaje wybrane po przełączeniu zakładek. [Podgląd katalogu](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)

## 26 listopada 2026 — przegląd pól, wycinki i zwykły ruch

- Wszystkie 166 pól ma status „Do weryfikacji”. W Chromium sprawdzono trzy statusy i zachowanie szkicu opisu, a na kopii katalogu potwierdzono zachowanie oceny po odświeżeniu i odbudowie. Próba zapisu ze starym statusem zwróciła konflikt. [Podgląd katalogu](NARZEDZIA.md#przeglądarka-i-edytor-katalogu)
- Podgląd wyświetla kolorowy wycinek wybranego pola i otwiera go w pełnym rozmiarze. Sprawdzono obrót Świątyni Tolimana i Karczmy oraz wycinki Jaskini i Krypty. [Format plansz](ZASOBY.md#plansze-i-definicje-pól)
- Audyt potwierdził 288 połączeń zwykłego ruchu. Świątynia Tolimana prowadzi do Doliny Czaszek i Ruin Twierdzy, a Uroczysko do Karczmy i Stepu. Sprawdzono ruch jednokierunkowy Labiryntu oraz kierunki rzutu w Krypcie. Odwołania dotyczące pozostałych przejść zachowano do etapu 4. Godot zakończył test z `BOOTSTRAP_READY`. [Decyzja](DECYZJE.md#26-listopada-2026--zwykły-ruch-w-katalogu-plansz)

## 26 listopada 2026 — edytor obrysów i tras plansz

- Dodano powiększanie planszy, rysowanie koła, elipsy, prostokąta i dowolnego wielokąta, edycję wierzchołków i punktu pionka. Po zapisie poprawiony obrys określa kolorowy wycinek. [Edytor obrysów i tras](NARZEDZIA.md#edycja-obrysu-i-tras)
- W Chromium sprawdzono przeciąganie uchwytów, figurę w kształcie L, odrzucenie pionka poza polem, cofnięcie i anulowanie. Sprawdzono też dodawanie i usuwanie tras, zmianę kierunku, wynik rzutu w Krypcie oraz podświetlenie pola ze strzałką. Testowa edycja przetrwała odświeżenie i odbudowę kopii katalogu. Próby zapisu ze starszymi danymi zwróciły konflikt.
- Audyt katalogu potwierdził 166 pól i 288 połączeń. Godot skompilował projekt, zaimportował zasoby i zwrócił `BOOTSTRAP_READY`. Ręczna korekta poszczególnych pól i tras jest dostępna w podglądzie.

## 26 listopada 2026 — ergonomia edytorów plansz

- Edytor obrysu ma pasek ikon z podpowiedziami, przesuwanie całego pola z pionkiem, skalowanie kółkiem nad obrysem i przyciski rozmiaru. Przybliżony widok można przesuwać narzędziem dłoni. W edytorze tras kierunki wybiera się przyciskami ze strzałkami, a połączenie usuwa ikoną kosza. Oba tryby chowają wybór planszy, pola i zakładek katalogu. [Edytory plansz](NARZEDZIA.md#edycja-obrysu-i-tras)
- W Chromium sprawdzono przesuwanie razem z pionkiem, powiększanie i pomniejszanie kółkiem oraz przyciskami, cofnięcie, przesuwanie przybliżonego widoku, tworzenie obrysu i edycję tras z podświetleniem. Sprawdzono powrót do podglądu oraz szerokości 1440 i 390 px. Edycje testowe wykonywano na kopii katalogu.

## 26 listopada 2026 — podświetlenie tras w podglądzie

- Podświetlenie celu i strzałka działają również na liście „Następne pola ruchu”, po najechaniu i przy nawigacji klawiaturą. Na szerokim ekranie plansza pozostaje widoczna przy przewijaniu szczegółów. Przyciski edycji są w nagłówkach wycinka i listy ruchu.
- W Chromium sprawdzono podświetlenie obu sąsiadów Świątyni Tolimana, przejście klawiszem Enter, otwarcie obu edytorów, powrót po anulowaniu oraz układ przy szerokości 390 px. [Podgląd tras](NARZEDZIA.md#edycja-obrysu-i-tras)


## 26 listopada 2026 — edycja danych i grafik kart

- W edytorze można zmienić zestaw, kategorię, podtyp, Miecz, Magię, naturę, pole MGR, kolejność rozpatrywania i parametry walki wroga. MGR otwiera planszę na wskazanym polu. Karta Charakter ma wspólną nazwę dla obu stron i pusty opis. [Obsługa edytora](NARZEDZIA.md#edycja-kart-i-grafik)
- Lokalny Tesseract 5.3.4 z polskim modelem `tessdata_best` odczytał obrócone kadry statystyk i górne kadry kart. Uzupełniono Miecz 57 postaci, Magię 59, naturę 66 i przypisano do pól 55 miejsc startowych. Uzupełniono 448 kolejności, w tym 304 bezpośrednio z OCR i 144 według podtypu. Chochlik ma V, a Sobowtór ma Miecz i zmienną siłę. Na podstawie istniejącego OCR instrukcji opracowano sześć zakończeń i pięć opisów kart dla obu talii „Smok i Księżniczka”. Surowe wyniki pozostały w `asset_sources/pliki_robocze/`. [Procedura OCR](../.agents/skills/magiczny-miecz-ocr/SKILL.md#statystyki-i-kolejność-kart)
- W Chromium na kopii zasobów sprawdzono zmianę klasyfikacji, parametry wroga, zapis i odświeżenie postaci, przejście do pola MGR, odnośnik do instrukcji, wąski ekran i podmianę wszystkich czterech stron karty oraz pionka. Pojedyncza zmiana pozostawiła pozostałe karty ze wspólnym rewersem. Masowo dodano rewersy pięciu Upiorom i podmieniono rewersy kart z aktualnego filtra. Odbudowa oraz audyt kopii zachowały edycje i powiązania. Audyt głównego katalogu uzgodnił 797 wpisów i 819 wycinków. Godot przeszedł budowanie, import i start z `BOOTSTRAP_READY`.
- Do ręcznej weryfikacji pozostają niejednoznaczne pola MGR, nieczytelne wartości oraz karty przemiany, które dziedziczą statystyki. Dwie karty z ogólnym nagłówkiem „Typ Karty” mają puste pole kolejności. [Pola katalogu](ZASOBY.md#katalog-json-i-pochodzenie-rekordów)


## 26 listopada 2026 — zakładka Rewersy

- Przeniesiono masową podmianę do osobnego widoku w górnym menu, z samodzielnymi filtrami, listą kart, liczbą wyników i podglądem grafik. Pojedyncza podmiana jest dostępna pod każdą stroną karty. [Obsługa zakładki](NARZEDZIA.md#masowa-podmiana-rewersów)
- W Chromium na kopii katalogu dodano brakujące rewersy pięciu Upiorom, podmieniono ich wspólną grafikę i zapisano zmianę w zakresie wyników filtrowania. Sprawdzono adres zakładki po odświeżeniu, zachowanie szkicu przy powrocie do kart, przejście przez edytor plansz i układ przy 390 px.


## 26 listopada 2026 — wybór kart do zmiany rewersu

- Zakładka „Rewersy” używa miniatur, opisów i oznaczeń statusu z listy kart. Można zaznaczać pojedyncze wiersze, zaznaczyć wyniki albo wyczyścić zaznaczenie. Licznik pokazuje liczbę wybranych kart na tle wyników. [Obsługa zakładki](NARZEDZIA.md#masowa-podmiana-rewersów)
- W Chromium na kopii katalogu sprawdzono wybór myszą i klawiaturą, zaznaczenie wyników, odznaczanie, zmianę filtrów i ekran o szerokości 390 px. Porównanie katalogu przed i po zapisie potwierdziło zmianę rewersów dokładnie dwóch zaznaczonych Upiorów spośród pięciu widocznych kart.
