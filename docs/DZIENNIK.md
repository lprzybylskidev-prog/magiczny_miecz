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

## 26 listopada 2026 — instrukcje źródłowe do katalogu mechanik

- Odczytano pięć instrukcji i dwie tabele Jaskini lokalną usługą OCR. Sprawdzono 40 pełnych stron i 11 dodatkowych kadrów względem numeracji PDF, SHA-256 wejść i konfiguracji polskiego modelu Tesseracta. Pierwsze strony instrukcji dały pusty lub śmieciowy odczyt. Dodatkowe kadry uzupełniły opis remisu na Moście, parametry Bestii i ostatni wynik rzutu na Ołtarzu Ofiarnym. Surowe dane, logi i `audit.json` zapisano w `asset_sources/pliki_robocze/instruction_ocr/`. [Procedura OCR](../.agents/skills/magiczny-miecz-ocr/SKILL.md#instrukcje-i-tabele-zasad)
- Zapisano opracowanie zasad podstawki i dodatków oraz sprawdzono 60 odsyłaczy, w tym zakresy wskazanych stron PDF. Otwarte pozostają między innymi rozbieżne zasady Przeprawy i progi w tabeli limitu zaklęć. Plan etapu 4 obejmuje teraz osobne JSON-y mechanik, automatyczne propozycje przypisań i edycję ich parametrów. [Zasady źródłowe](ZASADY_ZRODLOWE.md) · [Plan etapu 4](PLAN.md#4-katalog-mechanik-i-zasad)

## 26 listopada 2026 — sprawdzenie rozbieżności w zasadach

- Lokalny OCR 12 komórek z tabeli §2.6 potwierdził drukowany limit 3 przy Magii 5. Przykład w tej samej instrukcji podaje 2. Sprawdzono sumy źródła i kadrów oraz 71 odsyłaczy lokalnych. Odczyty i raport `spell_limit_review.json` zapisano przy OCR strony 5 podstawki. [Limit posiadanych zaklęć](ZASADY_ZRODLOWE.md#limit-posiadanych-zaklęć)
- Zestawiono planszę i instrukcję Grodu z interpretacjami społeczności. Porównano kolejność kart na przykładzie Magicznej Tablicy i Przesilenia oraz sprawdzono różne skutki przeniesień. Propozycje zasad dla przypadków bez potwierdzonego rozstrzygnięcia pozostają otwarte. [Weryfikacja rozbieżności](ZASADY_ZRODLOWE.md#weryfikacja-rozbieżności)

## 26 listopada 2026 — przerwa po przeglądzie zasad

- Na prośbę właściciela wstrzymano etap 4 po sprawdzeniu instrukcji i rozbieżności. Analiza przypisań, bank mechanik i edytor pozostają na liście do wznowienia. [Plan etapu 4](PLAN.md#4-katalog-mechanik-i-zasad)

## 26 listopada 2026 — bank mechanik i przypisań

- Zamknięto etap 4 w zakresie pierwszej wersji banku. Dodano 32 osobne definicje i wygenerowano 687 roboczych propozycji dla 331 kart i 145 pól. Raport obejmuje wszystkie 648 kart i 166 pól, wskazuje dwa puste opisy oraz zachowuje fragmenty do sprawdzenia. Sprawdzono także 117 połączeń i 10 przejść o dynamicznym źródle lub celu z materiałów etapu 3. [Plan etapu 4](PLAN.md#4-katalog-mechanik-i-zasad) · [Format i minimum prototypu](ROZGRYWKA.md#wspólne-mechaniki-i-interakcje)
- W Chromium na kopii sprawdzono wiele przypisań, propozycje, podmianę mechaniki, edycję i kolejność parametrów, usuwanie, konflikty, odświeżenie po korekcie opisu i widok pola przy 390 px. Odbudowa kopii obu katalogów zachowała plik przypisań bajt w bajt. Audyty uzgodniły 797 wpisów kart z 819 wycinkami oraz 166 pól z 288 połączeniami zwykłego ruchu. Sprawdzenie Godota zwróciło `BOOTSTRAP_READY`. Na porcie 8765 działa zaktualizowany edytor. [Obsługa banku](NARZEDZIA.md#bank-i-przypisania-mechanik)

## 26 listopada 2026 — automatyczny zapis przypisań

- Zapisano 199 przypisań dla 113 kart, w tym siedmiu postaci, oraz 84 pól. Uzupełniono między innymi parametry starć z metadanych, podstawowe dobieranie z właściwej talii, rzuty i wybrane skutki. W przypadku Ołtarza Ofiarnego zapisano rzut, a skutek wyniku 6 pozostawiono do sprawdzenia z powodu różnicy między katalogiem pola a opracowaniem tabeli. Pełny raport ma 687 propozycji. [Obsługa banku](NARZEDZIA.md#bank-i-przypisania-mechanik)
- Na kopii sprawdzono zachowanie zmienionego przypisania oraz pustej listy po usunięciu. Powtórny zapis pozostawił sumy plików kopii i głównego katalogu bez zmian. W Chromium sprawdzono obecność zapisanego mechanizmu na karcie i polu, w tym talię dodatku. Test Godota zwrócił `BOOTSTRAP_READY`.

## 26 listopada 2026 — przegląd kart i pól oraz edycja wariantów

- Opracowano przypisania do 647 kart i 166 pól. Charakter jest kartą pomocniczą. Regułę Wejścia do Labiryntu odtworzono z instrukcji. Bank ma 68 definicji. Usunięto generator przypisań, jego wzorce i warstwę propozycji. Audyt obejmuje 1605 akcji kart i 730 akcji pól wraz z wariantami. [Dane i otwarte przypadki](ROZGRYWKA.md#wspólne-mechaniki-i-interakcje)
- W Chromium sprawdzono oba kroki wymiany karty na złoto, selektor przeciwnika Arondighta i podtyp Wilkołaka. Na kopii zapisano i ponownie otwarto zmianę ilości w Grocie, dodatkowy zakres oraz akcję w drugim rzucie Komnaty Jaskini. Zmiana głęboko zagnieżdżonej wartości zachowała sąsiednie wyniki. Sprawdzono też dodawanie i zmianę nazwy wariantu w Magicznych Wrotach przy 390 px, odrzucenie nakładających się zakresów oraz konflikt równoczesnej edycji. Test Godota zakończył się komunikatem `BOOTSTRAP_READY`. [Obsługa banku](NARZEDZIA.md#bank-i-przypisania-mechanik)

## 26 listopada 2026 — odczyt niejasnych pól i dodatkowe efekty kart

- Lokalny Tesseract 5.3.4 z modelem pol.traineddata odczytał sześć pól po trzy razy. Użyto progów 150, 200 i 110 oraz odpowiednio PSM 6, 11 i 4. Dla Wieży rozszerzono wycinek o 220 pikseli w dół. Wyniki z sumami skanów i wejść zapisano w katalogu roboczym `mechanics/field_ocr/`. Uzupełniono opisy i przypisania pól. W Osadzie wynik 2 pozostaje do rozstrzygnięcia. [Rozgrywka](ROZGRYWKA.md#wspólne-mechaniki-i-interakcje)
- Dodano przyjmowanie misji, rozliczanie przewożonych przedmiotów przy utracie karty oraz tasowanie stosu. Uzupełniono m.in. skutki przegranych ataków dystansowych, koszt premii Najemnika, dodatkowe zdolności urzędów Grodu i konsekwencje niespłacenia kredytu. Audyt banku wykazał 71 definicji, 1659 akcji kart i 744 akcje pól, wliczając efekty wewnątrz wyborów i rzutów.

## 26 listopada 2026 — przebudowa edytora na komputer

- Usunięto ograniczenie szerokości i układ mobilny. Karty oraz plansze mają trzy panele: podgląd, dane i mechaniki, przewijane oddzielnie. Szerokości reguluje się przeciągnięciem separatorów lub klawiaturą; proporcje są zapamiętywane osobno dla kart i plansz. W edycji obrysu i tras mapa dostaje większą przestrzeń. [Obsługa paneli](NARZEDZIA.md#układ-edytora-na-komputerze)
- Mechaniki mają zwijane, numerowane wpisy ze skrótem parametrów i warunków. Dodano rozwijanie i zwijanie wszystkich poziomów oraz stale widoczny pasek dodawania i zapisu z informacją o niezapisanych zmianach. Formularze tekstu i przypisań pozostają niezależne.
- W lokalnym Chromium przez Playwright sprawdzono okna 1440×900, 1920×1080 i 2560×1440, zapis i ponowny odczyt parametru wewnątrz tabeli rzutu, zachowanie pozostałych wyników, dodawanie, podmianę typu, kolejność i odpinanie, zwijanie wszystkich poziomów oraz zmianę szerokości myszą, klawiaturą i po odświeżeniu. Sprawdzono zwykłą kartę, postać, arkusze, plansze, oba tryby edycji mapy i rewersy. Zmiany danych wykonywano wyłącznie na kopiach w `.cache/checks/desktop-editor/`.
- Brakujące biblioteki systemowe lokalnego Chromium rozpakowano tymczasowo w `/tmp/mm-browser-deps/`; nie zmieniano obrazu środowiska. Audyt potwierdził 71 definicji i dotychczasową liczbę przypisań, a `bash scripts/check-game.sh` zakończył kompilację, import i start komunikatem `BOOTSTRAP_READY`. Zaktualizowano procedurę sprawdzenia w skillu środowiska. Serwer na porcie 8765 uruchomiono ponownie z nowym modułem paneli. Dalsza ocena ergonomii pozostaje do pracy właściciela na jego monitorze.

## 26 listopada 2026 — edytor reguł i eksport danych dla gry

- Przebudowano bank 71 mechanik i zmigrowano przypisania, łącznie z akcjami wewnątrz rzutów i wyborów. Zapis zawiera identyfikatory, liczby, flagi, warunki oraz zależności parametrów. Niejednoznaczne fragmenty zachowano przy akcjach jako materiał do opracowania. Na Kuglarzu rozpisano możliwość odmowy, wybór kierunku i liczby wymian oraz bezwarunkowe odłożenie karty. [Format danych](ROZGRYWKA.md#wspólne-mechaniki-i-interakcje)
- Audyt objął 648 kart i 166 pól. W eksporcie wersji 1 znalazło się 145 kart i 83 pola. Porównano obecność każdego identyfikatora z listą braków w raporcie i sprawdzono identyczność danych po powtórnej migracji. Przy kolejnych pracach nad zawartością trzeba opracować pozostałe reguły i porównać ich działanie ze źródłami. [Polecenia](NARZEDZIA.md#bank-i-przypisania-mechanik)
- W Chromium na kopii zapisano nowy koszt jednego kierunku u Kuglarza, porównano drugi wariant i odłożenie karty, połączono dwa warunki i odczytano je po odświeżeniu. Sprawdzono ukrywanie liczby kart i czasu działania. Na wschodnim wejściu na Most zmieniono okres obowiązywania ruchu z obszaru na trzy tury i oznaczono szkic. API odrzuciło nieaktywny parametr, tekst zamiast warunku oraz konflikt zapisu. Kompilacja, import i uruchomienie Godota zakończyły się komunikatem `BOOTSTRAP_READY`. Na porcie 8765 sprawdzono odczyt nowej reguły Kuglarza.

## 27 listopada 2026 — wersje katalogu i ocena mechanik

- Przeniesiono 797 wpisów kart, pięć plansz i 2405 akcji do chronionej wersji początkowej SQLite. Porównano wszystkie rekordy i sumy grafik z katalogiem wyjściowym. Usunięto tekstowe notatki akcji i kod przenoszący korekty przy imporcie. Zapisano 1668 akcji do weryfikacji i 737 błędnych z powodu wykrytych braków w regułach. Zgodność mechanik z treścią kart i instrukcji wymaga dalszego przeglądu. [Format i obsługa](NARZEDZIA.md#wersje-katalogu-i-eksport-do-godota)
- Na kopii wykonano pełne importy kart i plansz. Audyt potwierdził 819 wycinków kart, 166 pól i 288 tras. Symulowana awaria audytu zachowała poprzednie wersje. Symulowana awaria zapisu drugiego pliku eksportu przywróciła dotychczasowe JSON-y. Sprawdzono też odfiltrowanie niekompletnych reguł i poprawny start edytora po usunięciu ostatniej wersji.
- W Chromium przy 1440×900 i 2560×1440 sprawdzono zmianę nazwy i obrazu karty, zapis zagnieżdżonego statusu, konflikt drugiego okna, przełączanie, kilka wersji głównych, blokadę usunięcia, usunięcie zwykłej wersji i eksport dwóch wersji na kopii zasobów Godota. Kompilacja, import i start Godota zakończyły się komunikatem `BOOTSTRAP_READY`. Edytor na porcie 8765 otwiera chronioną wersję początkową.

## 27 listopada 2026 — czytelność nawigacji i formularza mechanik

- Uporządkowano górny pasek oraz sekcje uruchomienia, warunków, parametrów i wariantów. Akcje pomocnicze w kartach, planszach, rewersach i wersjach korzystają ze wspólnych ikon z podpowiedziami. Przycisk odrzucania szkicu przywraca ostatni zapis mechanik, w tym warunki, statusy i kolejność akcji. [Obsługa edytora](NARZEDZIA.md#układ-edytora-na-komputerze)
- W Chromium sprawdzono górny pasek przy szerokościach 1180, 1440 i 2560 px, odstępy, strzałki kolejności, podpowiedzi myszą i klawiaturą oraz odrzucanie i zapis mechanik na kopii danych. Sprawdzono też przyciski grafik, obrysów, tras, ocen, rewersów i wersji. Godot zwrócił `BOOTSTRAP_READY`. Uruchomiono ponownie edytor na porcie 8765. Układ pozostaje do oceny na ekranie właściciela.

## 27 listopada 2026 — układ masowej podmiany rewersów

- Zastąpiono szeroką listę siatką awersów z osobnym przewijaniem. Panel grafiki pokazuje obok siebie obecny rewers i nowy plik, a przy mieszanym wyborze lub braku rewersów wyświetla stan zaznaczenia. Uporządkowano wybór pliku i przycisk zapisu. [Obsługa rewersów](NARZEDZIA.md#masowa-podmiana-rewersów)
- W Chromium sprawdzono szerokości 1180, 1440 i 2560 px, filtry, wybór klawiaturą, podgląd różnych rewersów oraz reakcję na uszkodzony plik. Na kopii zapisano rewersy dwóch z pięciu Upiorów i porównano wszystkie wcześniejsze wpisy. Godot zakończył test startu komunikatem `BOOTSTRAP_READY`. Widok jest dostępny na porcie 8765 do oceny na monitorze właściciela.

## 27 listopada 2026 — zawężanie według wspólnego rewersu

- Pierwsze zaznaczenie w zakładce „Rewersy” zawęża bieżące wyniki do wspólnej grafiki albo kart bez rewersu. Odznaczenie wszystkich kart zwalnia to zawężenie. [Obsługa rewersów](NARZEDZIA.md#masowa-podmiana-rewersów)
- W Chromium sprawdzono wybór klawiaturą, powrót do wyników po zmianie filtra i wyczyszczeniu wyboru, obie grupy oraz zapis dwóch zaznaczonych kart na kopii. Godot zwrócił `BOOTSTRAP_READY`.

## 27 listopada 2026 — rdzeń lokalnej rozgrywki bez kart

- Dodano stan dwóch graczy i wspólne etapy od przejęcia tury przez rzut, wybór pola i jego rozpatrzenie po przekazanie kolejki. Ekran Godota przyjmuje jawnie wskazany scenariusz JSON i wysyła sygnały rzutu i ruchu. Próbny cel korzysta z punktów postępu. Dobór kart i postaci pozostaje po stronie właściciela. [Scenariusz techniczny](ROZGRYWKA.md#uruchomienie-scenariusza-technicznego)
- W Godocie uruchomionym headless sprawdzono widok oczekiwania, komunikat po wskazaniu brakującego pliku i scenariusz zakończony po trzech turach. Sprawdzono również odrzucenie niedozwolonego kierunku, rozpatrzenie pola i sygnały. Po poprawce fokusu przycisków test scenariusza przeszedł bez błędów Godota. `bash scripts/check-game.sh` potwierdził kompilację, import i start. Integracja zawartości oraz reguł spotkań pozostaje otwarta. [Plan etapu 5](PLAN.md#5-pierwsza-grywalna-partia-lokalna)

## 27 listopada 2026 — talie, statystyki i efekty scenariusza

- Scenariusz przyjmuje jawne i prywatne talie, statystyki, efekty startowe i efekty początku tury. Pola, gracze i karty używają tych samych operacji zmiany statystyki, dobrania na rękę i próby z rzutem. Pola uzupełniają brakujące karty, a po rozpatrzeniu karta może trafić do jawnego ekwipunku. Ręka jest widoczna dla aktywnego gracza po przejęciu tury. Jej limit pochodzi z danych scenariusza. [Format scenariusza](ROZGRYWKA.md#uruchomienie-scenariusza-technicznego)
- `dotnet run --project tests/LocalMatchChecks` potwierdził między innymi dopełnienie pola, wyczerpanie talii, sukces, porażkę i remis, zachowanie starszego formatu oraz wybór karty do odrzucenia po zmniejszeniu limitu. W Godocie headless przeprowadzono trzy tury do wygranej, sprawdzono ukrycie kart przy przekazywaniu kolejki i odrzucenie pliku z niepełnym efektem. `bash scripts/check-game.sh` potwierdził kompilację, import i start. Próg limitu przy Magii 5, kolejność niezależnych kart o tym samym numerze i integracja zawartości pozostają otwarte. [Rozbieżności](ZASADY_ZRODLOWE.md#weryfikacja-rozbieżności) · [Plan etapu 5](PLAN.md#5-pierwsza-grywalna-partia-lokalna)

## 27 listopada 2026 — gotowość kodu prototypu lokalnego

- Dodano rozpatrywanie zagnieżdżonych wyborów z odmową, wymiany zasobów, przedziały rzutu, warunki wejścia na pole, spotkanie drugiego gracza i zwycięstwo uruchamiane efektem. Scenariusz można otworzyć w oknie gry albo z wiersza poleceń. Ekran wyniku pozwala zagrać ponownie. [Format scenariusza](ROZGRYWKA.md#uruchomienie-scenariusza-technicznego)
- Testy .NET sprawdziły między innymi, że odmowa wznawia pozostałe efekty, niespełniony warunek wymiany nie pobiera kosztu, karta z ekwipunku otwiera trasę, a spotkanie dwóch graczy zastępuje badanie pola. W Godocie headless sprawdzono wybór pliku, odzyskanie po błędzie, ukończenie partii, rewanż i start z wiersza poleceń. `bash scripts/check-game.sh` zakończył się komunikatem `BOOTSTRAP_READY`. Odbiór postaci i kart, rozstrzygnięcia źródłowe oraz partia na docelowych danych pozostają w etapie 5. [Plan etapu 5](PLAN.md#5-pierwsza-grywalna-partia-lokalna)

## 27 listopada 2026 — wybór wpisów podstawki do przeglądu

- Wskazano 26 pierwszych wpisów według kolejności katalogu i zakresu właściciela, w tym po dwa z dziewięciu podtypów Zdarzeń. Sprawdzono identyfikatory, nazwy i obecność grafik względem katalogu JSON i wersji 1 w edytorze. Praca objęła dobór i linki do istniejących rekordów. [Plan etapu 5](PLAN.md#5-pierwsza-grywalna-partia-lokalna)

## 27 listopada 2026 — korekta 26 kart podstawki w SQLite

- Porównano awersy 26 kart i obie strony Charakteru z archiwalnymi wynikami lokalnego Tesseracta 5.3.4 z polskim modelem `pol.traineddata` oraz z instrukcją podstawki. Sprawdzono sumy PDF-ów, grafik i dołączonych JSON-ów OCR. Przywrócono między innymi Miecz 5 Barbarzyńcy i cyfrę 1 w Burzy Siedmiu Słońc. Uporządkowano skład tekstu oraz poprawiono widoczne na wydruku powtórzenie „nie nie” u Barbarzyńcy i zapis „Wilkłakiem” na Arondight. Charakter otrzymał odsyłacz do §7.2 instrukcji.
- W jednej transakcji wersji 1 zapisano zmiany 26 rekordów, w tym przypisania 16 kart. Po zatwierdzeniu transakcji odczytano zapis bezpośrednio z bazy. Sprawdzono 26 statusów kart i 79 statusów akcji, także w tabelach i wyborach. Wszystkie mają ocenę „Do weryfikacji”. `PRAGMA integrity_check` zwróciła `ok`, audyt `python3 -m tools mechanics --version 1` przyjął zapis, a Chromium otworzyło 26 linków we właściwej wersji. API zwróciło odpowiadające im dane, grafiki, OCR i odnośniki do instrukcji. Kopia bazy sprzed korekty jest w `.cache/checks/card-source-review/versions-before.sqlite3`.
- Do rozstrzygnięcia pozostają między innymi rozliczenie wszystkich adresatów Daniny, zużywanie zapasu Drzewa Życia, dokładne momenty reakcji i rozbieżność dotycząca rzutu na Bagnach. [Braki przypisań i źródła](ZASADY_ZRODLOWE.md#otwarte-reguły-po-przeglądzie-26-kart-podstawki)

## 27 listopada 2026 — usunięcie odsyłaczy do instrukcji z kart

- Usunięto sekcję odsyłaczy przy kartach i jej trasę HTTP. Migracja oczyściła 41 rekordów w aktywnym SQLite. Porównano opisy, statusy, mechaniki, dane plansz i OCR kart przed zmianą i po niej. Na kopii dwóch wersji sprawdzono ponowne otwarcie bazy bez kolejnej zmiany rewizji.
- `python3 -m tools cards build` na osobnej bazie potwierdziło, że nowy import zachowuje opisy kart specjalnych. W Chromium otwarto Awanturnika i Rycerza, sprawdzono skan, OCR i odpowiedź 404 dawnego adresu instrukcji karty. Po restarcie edytor działa na porcie 8765, a `bash scripts/check-game.sh` zakończył się wynikiem `BOOTSTRAP_READY`. Instrukcje PDF są dostępne w dokumentacji. [Decyzja](DECYZJE.md#27-listopada-2026--instrukcje-kart-w-dokumentacji)

## 27 listopada 2026 — partia na 26 kartach testowych

- Zatwierdzono 26 kart w wersji 1 SQLite zgodnie z decyzją właściciela. Zapisano listę identyfikatorów oraz odsyłacze do kart. Oceny przypisań pozostają osobne. Dodano 13 wielokrotnego użytku definicji, warunek liczby kart w ekwipunku i trzy momenty reakcji. Zapisy Barbarzyńcy określają pola, warunek posiadania karty i przedziały rzutu. Burza dotyczy kręgu rozpatrującego, a limit przy Magii 5 wynosi dwa zaklęcia. [Lista kart](ROZGRYWKA.md#karty-testowe-podstawki) · [Instrukcje projektu](../AGENTS.md#reguły-gry-i-edytor)
- Edytor zapisuje scenariusz dla Dolnego Kręgu, Górnego Kręgu i Kamiennego Mostu. Z katalogu początkowego i aktywnego SQLite odtworzono identyczny plik scenariusza. Odczyt SQLite potwierdził oceny i integralność, a audyt zaakceptował 84 definicje.
- W Chromium zapisano na kopii bazy zmianę ochrony na Bagnach z 1–2 na 1. Po eksporcie z edytora test z tym samym rzutem 2 zachował przedmiot w wersji właściwej i pozwolił go stracić w wersji zmienionej. Testy sprawdziły również przejście partii do wyniku, walczącego i broniącego się Awanturnika, powtórny atak Barbarzyńcy, Hełm, Arondight, zamianę u Alchemika, Burzę, Daninę, Drzewo, Chochlika, Kamień, zmianę natury, próbę na Moście i anulowanie zaklęcia. Godot uruchomił trzy warianty, a test instalacji gry zakończył się komunikatem `BOOTSTRAP_READY`.
- Zwykłe przejścia między kręgami, pozostałe instrukcje pól i finał z Bestią pozostają w planie. Warianty korzystają z celu testowego. Niewybrane zaklęcie u Chochlika wraca na wierzch stosu zgodnie z przyjętym zachowaniem prototypu. [Plan etapu 5](PLAN.md#5-pierwsza-grywalna-partia-lokalna)

## 27 listopada 2026 — weryfikacja architektury mechanik i reakcji na utratę kart

- Uzupełniono `AGENTS.md` o pierwszeństwo składania reguł z dostępnych elementów, testowanie nowych elementów na danych niezależnych od kart oraz stosowanie zasad w prototypach. Sprawdzono różnicę między deklaratywnym bankiem a zakresem generatora partii.
- Dodano moment „Przed utratą karty”, warunek rodzaju straty i wspólną akcję anulowania. W wersji 1 SQLite przeniesiono na ten moment ochronę Barbarzyńcy i Kija i Sznura. Tabela reakcji obsługuje parametry liczby i ścian kości. Wspólne zdarzenie uruchamia się przy wyborze karty do odłożenia oraz przy wskazanej stracie w próbach upadku i strącenia.
- W syntetycznych testach sprawdzono 2k8, sukces, porażkę, zachowanie dalszych skutków pola, odróżnienie utraty przedmiotu od utraty przyjaciela i wejście bez żadnej straty. W Chromium zapisano zmieniony przedział Barbarzyńcy na kopii bazy i wyeksportowano scenariusz. Test gry z tym samym wynikiem 2 potwierdził inną decyzję. Porównano scenariusz z aktywnej bazy i z nowo utworzonej wersji początkowej. Godot zwrócił `BOOTSTRAP_READY`.
- Zakres partii pozostaje ograniczony do wykonywalnych przypisań testowych. Obsługa kolejnych kombinacji banku i pełny obieg tworzenia dodatku pozostają w planie. [Format banku i zakres partii](ROZGRYWKA.md#wspólne-mechaniki-i-interakcje)

## 27 listopada 2026 — pierwsza grywalna partia lokalna

- Menu otwiera trzy gotowe warianty. W partii obok akcji widać planszę, położenie obu graczy, pole celu i dostępne pola po rzucie. Odkryta karta ma podgląd awersu. Eksport scenariusza pobiera grafikę i współrzędne z wybranej wersji katalogu. Na kopii SQLite podmieniono awers i sprawdzono, że scenariusz wskazuje plik o nowej sumie kontrolnej.
- Testy .NET sprawdziły przypisania i dojście do Studni Wieczności zwykłym ruchem. Test uruchamiany w Godocie przeszedł akcjami interfejsu od menu do zwycięstwa w Dolnym Kręgu. Wykonano go headless oraz w oknach 960 × 540 i 1152 × 720. Sprawdzono obie tury, grafikę karty, rewanż i otwarcie pozostałych wariantów. Zrzuty planszy, karty i wyniku zapisano w `.cache/checks/stage5-final/`.
- Domknięto zakres uproszczonej partii dla dwóch osób. Zwykłe przejścia między kręgami, pełny finał z Bestią, pozostałe reguły pól i otwarte interpretacje są zapisane w etapie rozbudowy. [Uruchomienie partii](ROZGRYWKA.md#karty-testowe-podstawki) · [Plan rozbudowy](PLAN.md#8-rozbudowa-zawartości-i-mechanik)

## 27 listopada 2026 — nowa gra i Dolny Krąg

- Menu otwiera ustawienia dwóch graczy ludzkich, a podglądy obu postaci pokazują awers, opis, statystyki i pole MGR. Wybranie postaci drugiego gracza zamienia ich miejsca w kolejce. Sprawdzono w Godocie tryb headless i okno 960 × 540 od menu przez zamianę kart po rozpoczęcie na właściwych polach i pierwszy ruch. Zrzuty zapisano w `.cache/checks/lower-ring/`. `bash scripts/check-game.sh` zakończył się komunikatem `BOOTSTRAP_READY`. [Nowa gra](ROZGRYWKA.md#nowa-gra-w-dolnym-kręgu)
- Włączono reguły 14 pól Dolnego Kręgu. Eksport odcina przeprawę z Uroczyska, przeniesienie do Świątyni Nemed i pozostałe drogi poza krąg. Zakres sprawdzono testem `LOWER_RING_CHECKS_OK`, w tym dobieranie, walki, zmianę natury, dodatkowy ruch, przeniesienie, płatne leczenie, zakupy i odsprzedaż. Ustawienia Płatnerza zapisane w Chromium na kopii katalogu zmieniły cenę i zakończenie wyboru w teście silnika. Zgodne dane wyeksportowano z aktywnej bazy i z nowej wersji początkowej. Regresja scenariusza technicznego przeszła z wynikiem `STAGE5_CATALOG_CHECKS_OK`. [Eksport z edytora](NARZEDZIA.md#bank-i-przypisania-mechanik)
- W Osadzie wprowadzono ustaloną tabelę Czarownicy z 2007 r. oraz zaktualizowano opis w aktywnym SQLite, danych początkowych i eksporcie Godota. Test sprawdził wszystkie wyniki, obie decyzje przy stracie i premii, zapis widoczny w Chromium oraz zgodność sumy grafiki z archiwum. SQLite zwrócił `ok`. [Decyzja o korekcie](DECYZJE.md#27-listopada-2026--tabela-czarownicy-w-osadzie)
- Kolejny zakres etapu 5 to widok mapy. Pełny finał i pozostałe zasady poza bieżącym obiegiem pól pozostają w planie rozbudowy. [Plan etapu 5](PLAN.md#5-pierwsza-grywalna-partia-lokalna)

## 27 listopada 2026 — konfiguracja partii dla sześciu graczy

- Konfiguracja zaczyna się od dwóch pustych miejsc. Osobny ekran pokazuje osiem postaci, awersy i dane startowe. W oknie 960 × 540 sprawdzono podgląd, anulowanie, zajętą kartę, dodawanie i usuwanie miejsc, blokadę startu oraz przejście sześciu graczy do pierwszego ruchu. Test headless i test z oknem zwróciły `ROSTER_MENU_OK`. Zrzuty są w `.cache/checks/character-roster/`. [Układ interfejsu](OPRAWA.md#motyw-interfejsu-menu-i-okładki)
- Dodano Czarodzieja, Demona, Kapłana, Księcia, Trolla i Zdobywcę. Dane startowe i zdolności zapisano w wybranej wersji edytora, początkowym katalogu i eksporcie Godota. Surowe OCR i grafiki pozostały w archiwum. Test sprawdził wszystkie 28 składów po sześć postaci, rozdział kart startowych, pełną kolejkę, wybór celu na wspólnym polu i reakcje na zaklęcia. Syntetyczne próby objęły m.in. egzorcyzm, modlitwę, zakryte dobieranie, odzyskanie przedmiotu i skutki obu rodzajów walki. [Zdolności i zakres pól](ROZGRYWKA.md#postacie-dostępne-w-nowej-grze)
- Na kopii w Chromium zapisano osiem ścian kości w akcji przepędzenia. Eksport z edytora zmienił typ rzutu w próbie silnika, która zwróciła `EDITED_DISPLACEMENT_OK`. Katalog SQLite przeszedł kontrolę integralności. Eksport aktywnej wersji i nowej wersji początkowej daje identyczny scenariusz z 40 kartami. Test regresji poprzedniej partii technicznej zwrócił `STAGE5_CATALOG_CHECKS_OK`. [Plan etapu 5](PLAN.md#5-pierwsza-grywalna-partia-lokalna)

## 27 listopada 2026 — ustawienia wyświetlania

- Dodano ustawienia z menu i partii, domyślne okno bez ramek, przełączanie Alt+Enter oraz 15-sekundowe potwierdzenie trybu, monitora i rozmiaru. Zapisy obejmują zatwierdzony wybór, skalę HUD, VSync i limit FPS. Kontenery dopasowują układ do dostępnego obszaru, a plansza zachowuje proporcje i rozmiar niezależnie od skali HUD. [Ustawienia wyświetlania](OPRAWA.md#ustawienia-wyświetlania)
- Test w Godocie na X11 zwrócił `DISPLAY_CHECKS_OK` dla 13 rozmiarów, wszystkich skal, zmiany trybu w trakcie partii, cofnięcia, ponownego startu i błędnych danych. Przeciągnięcie w Openboksie zmieniło okno z 960 × 540 na 1160 × 700, a zamknięcie zapisało nowy rozmiar. Xorg z dwoma wirtualnymi monitorami potwierdził zmianę monitora, odłączenie i start na pozostałym ekranie. Weston ze skalą wyświetlacza 2 potwierdził tryby dostępne na Waylandzie. Godot MCP otworzył formularz w osobnym procesie i zapisał zrzut. Logi i zrzuty są w `.cache/checks/display/`.
- `bash scripts/check-game.sh` zwrócił `BOOTSTRAP_READY`. Testy silnika zwróciły `LOCAL_MATCH_CHECKS_OK`, `LOWER_RING_CHECKS_OK`, `ROSTER_CHECKS_OK` i `STAGE5_CATALOG_CHECKS_OK`. Zgodnie z ustaleniem właściciela dopisano kompilację i eksport dla Linuksa oraz Windowsa do reguł projektu. Kompilacje .NET dla `linux-x64` i `win-x64` przeszły. Do sprawdzenia pozostają eksport i uruchomienie na Windowsie, przełączanie VSync na obsługującym je sterowniku i fizyczne monitory o różnym DPI. [Platformy docelowe](SRODOWISKO.md#kompilacja-i-platformy-docelowe) · [Plan](PLAN.md#ustawienia-wyświetlania)

## 27 listopada 2026 — osobna scena opcji

- „Opcje” w menu i nad panelem partii otwierają scenę wypełniającą widok gry. Układ zakładek definiuje scena, a pierwsza zakładka „Wyświetlanie” pokazuje formularz. „Wróć” i Escape przywracają ten sam ekran wraz z fokusem. Okno potwierdzenia zmiany wyświetlania działa także po Alt+Enter poza opcjami. [Zmiana koncepcji](DECYZJE.md#27-listopada-2026--pełnoekranowa-scena-opcji)
- Godot MCP otworzył scenę kliknięciem w menu i zapisał zrzut w 1280 × 720. Test X11 objął widok w 13 rozmiarach i małe okno 640 × 480. Sprawdzono widoczność zakładki i przycisków, powrót do tej samej tury, zachowanie planszy przy zmianie skali oraz potwierdzenie i cofnięcie trybu. Próby zwróciły `DISPLAY_CHECKS_OK`. Zrzuty i logi są w `.cache/checks/options/`. [Układ i weryfikacja](OPRAWA.md#ustawienia-wyświetlania)

## 27 listopada 2026 — wyjście z gry

- Przycisk „Wyjdź z gry” pod „Opcjami” zamyka aplikację. Sprawdzono w Godocie na X11 zmianę okna z 960 × 540 na 1160 × 700, zapis nowego rozmiaru przy wyjściu oraz zakończenie procesu z kodem 0. Test zwrócił `MENU_EXIT_CHECK_OK`. [Menu główne](OPRAWA.md#motyw-interfejsu-menu-i-okładki)
- Końcowa próba sprawdziła kolejność przycisków w menu, układ opcji w 13 rozmiarach i przy 640 × 480, odczyt zapisu po restarcie oraz zamknięcie aplikacji po zmianie okna z 1280 × 720 na 1160 × 700. Godot zwrócił `DISPLAY_CHECKS_OK`, `MENU_EXIT_CHECK_OK` i `ROSTER_MENU_OK`, a `bash scripts/check-game.sh` potwierdził `BOOTSTRAP_READY`. Logi i zrzuty końcowej próby są w `.cache/checks/options/final-run/`. Próby systemowe opisane w planie pozostają otwarte. [Plan](PLAN.md#ustawienia-wyświetlania)

## 27 listopada 2026 — eksport gotowych kart, postaci i pól

- Zgodnie z decyzją właściciela zatwierdzono 74 przypisania na 26 wcześniej zatwierdzonych kartach. Porównanie aktywnej bazy i katalogu początkowego z poprzednimi danymi potwierdziło, że zmieniły się wyłącznie oceny tych przypisań. Sumy plików banku i obu scenariuszy są zgodne. [Decyzja](DECYZJE.md#27-listopada-2026--eksport-zatwierdzonego-katalogu)
- Przeniesiono pełny katalog do `asset_sources/katalog/`. W `game/assets/` pozostają grafiki obu scenariuszy, bieżący bank i eksport 26 zatwierdzonych kart z 10 powiązanymi rekordami grafik. Usunięto 802 pliki `.import`. Porównano sumy grafik z archiwum SQLite i potwierdzono obecność wszystkich ośmiu awersów postaci z „Nowej gry”. Godot zwrócił `BOOTSTRAP_READY` i `ROSTER_MENU_OK`. Próby .NET zwróciły `LOCAL_MATCH_CHECKS_OK`, `LOWER_RING_CHECKS_OK` i `STAGE5_CATALOG_CHECKS_OK`. [Rozmieszczenie zasobów](ZASOBY.md#katalogi-i-nazwy)
- W Chromium ze świeżą bazą sprawdzono brak przycisku „Partia testowa”, eksport gotowych kart, postaci, rewersów, pionków i pól, dostępne trasy oraz ponowny eksport po cofnięciu oceny karty. Zagnieżdżona niezatwierdzona akcja zatrzymuje zatwierdzenie elementu i eksport. Symulowany błąd zapisu przywrócił poprzednią paczkę. „Eksport nowej gry” zapisał scenariusz 40 kart. Aktywny katalog ma obecnie zero zatwierdzonych pól. [Obsługa edytora](NARZEDZIA.md#wersje-katalogu-i-eksport-do-godota)

## 27 listopada 2026 — usunięcie eksportu scenariuszy z edytora

- Usunięto „Eksport nowej gry” z interfejsu i serwera edytora. W Chromium na kopii katalogu „Eksportuj do Godota” zapisał 26 kart. Obie dawne trasy scenariuszy zwróciły 404, a sumy plików używanych przez grę są zgodne z wartościami sprzed zmiany. Przebudowa „Nowej gry” pozostaje w planie. [Decyzja](DECYZJE.md#27-listopada-2026--wycofanie-eksportu-scenariuszy-z-edytora)

## 27 listopada 2026 — plan refaktoryzacji architektury

- Zapisano checklistę 5A, wymagania silnika, eksportu i interfejsu oraz warunki odbioru. Docelowy ekran partii ma osobne zadanie 5B. [Plan](PLAN.md#5a-refaktoryzacja-architektury-gry-lokalnej) · [Decyzja](DECYZJE.md#27-listopada-2026--refaktoryzacja-przed-dalszym-rozwojem-gry)
- Odczytano zapisany eksport i obecny plik „Nowej gry”. Eksport plansz zawiera pustą listę, a scenariusz ma 14 pól. Porównanie statystyk plików zapisano do wykorzystania w audycie. [Punkt odniesienia](NARZEDZIA.md#eksport-w-refaktoryzacji)
- Prace ograniczyły się do dokumentacji. Pierwszy otwarty pakiet obejmuje audyt SQLite, eksportu, silnika, generatorów, interfejsu i testów bazowych. [Audyt](PLAN.md#5a1-audyt-i-zabezpieczenie-punktu-odniesienia)

## 27 listopada 2026 — audyt i punkt odniesienia 5A.1

- Zabezpieczono główną wersję 1 SQLite, rewizję 12, archiwum źródeł i sumy plików w `.cache/checks/5a1/`. `PRAGMA integrity_check` zwróciła `ok`. Porównano rekordy, przypisania oraz zawartość grafik z katalogiem początkowym i nową bazą zainicjalizowaną z tych danych. Odtworzono zwykły eksport i oba scenariusze w osobnych katalogach. Wynik to 26 zatwierdzonych kart, 10 powiązanych rekordów grafik i zero pól w zwykłej paczce. Scenariusz „Nowej gry” korzysta także z 14 niezatwierdzonych kart oraz 14 niezatwierdzonych pól. Inwentaryzacja wskazuje ich role, statusy, źródła i zależności. [Audyt danych](NARZEDZIA.md#punkt-odniesienia-5a1) · [Karty, wyposażenie i grafiki](NARZEDZIA.md#karty-wyposażenie-i-grafiki)
- Zmapowano edytor, walidację, transakcje SQLite, publikację, generatory, punkty wejścia Godota, silnik i zależności testów od starego ekranu. W Uroczysku wykryto błędną akcję rzutu bez tabeli w wariancie przeprawy. Karczma wskazuje niedostępne pole Świątyni Nemed, a Osada potrzebuje wyposażenia oczekującego na zatwierdzenie. Zapisano kroki wymagane przed publikacją oraz kwestie dostępności do rozstrzygnięcia. [Obieg publikacji](NARZEDZIA.md#obieg-zapisu-i-publikacji) · [Generatory i silnik](ROZGRYWKA.md#audyt-generatorów-5a1) · [Interfejs](OPRAWA.md#audyt-interfejsu-5a1)
- `python3 -m tools validate asset_sources/katalog/cards.json` sprawdziło 797 rekordów. `python3 -m tools mechanics --database .cache/checks/5a1/baseline.sqlite3 --version 1 --output .cache/checks/5a1/mechanics-review.json --runtime .cache/checks/5a1/mechanics-runtime.json` przyjęło 86 definicji. Wywołano walidatory `board_catalog` dla odtworzonego importu oraz geometrii i tras katalogu początkowego. Wynik `CATALOG_BOARDS_OK` obejmuje pięć plansz, 166 pól i 288 tras.
- `python3 -m tools browse --port 18766 --database .cache/checks/5a1/editor.sqlite3 --game-assets .cache/checks/5a1/browser-assets` i `node .cache/checks/5a1/browser.cjs` zwróciły `READY_EXPORT_BROWSER_OK` w Chromium. W kopii sprawdzono eksport przez przycisk, odmowę zatwierdzenia i eksportu przy błędnej akcji zagnieżdżonej, publikację dwóch pól z trasą i geometrią oraz wycofanie karty i jej grafiki z plikiem `.import`. Próba używa dotychczasowego skryptu z pominięciem wycofanego przycisku eksportu scenariusza. Pierwsze uruchomienia Chromium wymagały wskazania lokalnych bibliotek zależności. Niezależna próba `catalog_audit.py` wywołała błąd po podmianie pierwszego JSON-u i sprawdziła powrót poprzedniej treści oraz sum całej paczki.
- `dotnet run --project tests/LocalMatchChecks`, `dotnet run --project tests/LocalMatchChecks -- game/assets/scenarios/stage5_base.json` oraz `dotnet run --project tests/LocalMatchChecks -- --lower-ring game/assets/scenarios/dolny_krag.json` zwróciły odpowiednio `LOCAL_MATCH_CHECKS_OK`, `STAGE5_CATALOG_CHECKS_OK` oraz `LOWER_RING_CHECKS_OK` i `ROSTER_CHECKS_OK`. Próby regresji korzystają z syntetycznych danych albo scenariuszy. Zachować oczekiwane zachowania, a po wycofaniu scenariuszy z paczki przenieść zależne dane do testów lub wprowadzić w ich miejsce wejście z katalogu.
- `bash scripts/check-game.sh` potwierdził kompilację, import i `BOOTSTRAP_READY`. Oba pliki uruchomiono osobno przez `godot --headless --path .cache/checks/5a1/game --quit-after 5 -- --local-match ŚCIEŻKA.json`. Godot na X11 uruchomił `roster.gd` oraz `tests/DisplayChecks/display.gd` z `--check-sizes --allow-vsync-driver-limit`, `--check-reload` i `--check-exit`. Wyniki to `ROSTER_MENU_OK`, dwukrotnie `DISPLAY_CHECKS_OK` i `MENU_EXIT_CHECK_OK`. Zachowano logi wraz z rozbieżnościami pierwszych prób X11 i zrzuty z osobnej kopii gry. Sterownik llvmpipe zgłosił `VSYNC_DRIVER_LIMIT`. Próby Windowsa, fizycznych monitorów i Waylanda pozostają w dalszych sprawdzeniach. [Próby do dostosowania](OPRAWA.md#audyt-interfejsu-5a1)
- Zamknięto 5A.1. Następny krok to 5A.2 i zabezpieczenie zachowań powiązanych ze starym widokiem i generatorami. Rozstrzygnięcia publikacji treści i szczegółów adaptacji pozostają w planie. [Dalszy etap](PLAN.md#5a2-zabezpieczenie-logiki-i-usunięcie-starego-ekranu)

## 27 listopada 2026 — przegląd gotowości pól Dolnego Kręgu

- Porównano wszystkie 14 opisów i przypisań z archiwalnym OCR planszy podstawki z Tesseracta 5.3.4 z modelem `pol.traineddata`. Sprawdzono SHA-256 PDF-u, numer strony, metadane OCR, obrysy, punkty pionków i trasy. Odczytano też §11.3–11.4 instrukcji i dyskusje społeczności o Uroczysku i Studni Wieczności. [Rozbieżności źródłowe](ZASADY_ZRODLOWE.md#uroczysko-i-studnia-wieczności)
- Zatwierdzono 10 pól i 32 przypisane akcje w głównej wersji SQLite oraz katalogu początkowym. Porównanie potwierdziło wyłącznie zmiany ocen, a SQLite zwrócił `integrity_check = ok` w rewizji 13. Osobny eksport testowy dał jedną planszę, 10 pól i siedem tras. Zatwierdzenie pozostałych czterech pól zależy od rozstrzygnięcia reguł i dostępności opublikowanych elementów. [Gotowość pól](NARZEDZIA.md#gotowość-pól-dolnego-kręgu)
- `dotnet run --project tests/LocalMatchChecks -- --lower-ring game/assets/scenarios/dolny_krag.json` zwrócił `LOWER_RING_CHECKS_OK` i `ROSTER_CHECKS_OK`. Odtworzenie scenariusza po zmianie ocen dało te same dane i sumy grafik po uzgodnieniu ścieżek. `bash scripts/check-game.sh` zakończył się `BOOTSTRAP_READY`. Kopię bazy sprzed zapisu, eksport próbny i logi zachowano w `.cache/checks/lower-ring-review/`.

## 27 listopada 2026 — wyjścia z Dolnego Kręgu i oferta Płatnerza

- Zapisano tabelę przeprawy w Uroczysku z banku mechanik, zachowując wskazanie Lasu Błędnych Ogni i próg sukcesu z planszy. Partia Dolnego Kręgu wyłącza cały wariant przeprawy, także zagnieżdżony w tabeli, i wykonuje zwykłe dobieranie. W Karczmie wynik 6 trafia do silnika jako przeniesienie, a brak Świątyni Nemed w puli pól kończy jego rozpatrywanie bez zmiany pozycji. Wynik 5 nadal pozwala wybrać pole w kręgu. Przed włączeniem przeprawy pozostają interpretacja remisu, moment próby i wykluczenie dobierania. [Decyzja](DECYZJE.md#27-listopada-2026--wyjścia-z-dolnego-kręgu) · [Źródła](ZASADY_ZRODLOWE.md#uroczysko-i-studnia-wieczności)
- Porównano Miecz i Sztylet z archiwalnym OCR z Tesseracta 5.3.4 i modelem `pol.traineddata`. Sprawdzono sumy PDF-ów i grafik, rewersy, kopie oraz przypisanie jednego punktu Miecza podczas walki. W zapisanej przez API edytora kopii katalogu sprawdzono zatwierdzenie Miecza, Sztyletu, Uroczyska, Karczmy i Osady oraz próbny eksport 28 kart, 13 pól i 12 tras. Po walidacji zatwierdzenia zapisano w katalogu początkowym i głównej bazie w rewizji 14, a standardową paczkę opublikowano do Godota. [Gotowość pól](NARZEDZIA.md#gotowość-pól-dolnego-kręgu)
- Ponownie wygenerowano scenariusz Dolnego Kręgu. `dotnet run --project tests/LocalMatchChecks -- --lower-ring game/assets/scenarios/dolny_krag.json` sprawdza brak próby przeprawy przy wejściu, wyniki 5 i 6 w Karczmie, ceny Miecza i Sztyletu oraz ich premię w walce. Próby przed publikacją dały `LOWER_RING_CHECKS_OK`, `ROSTER_CHECKS_OK` i `STAGE5_CATALOG_CHECKS_OK`. `bash scripts/check-game.sh` dał `BOOTSTRAP_READY`. Logi i kopie zapisano w `.cache/checks/lower-ring-exits/`. Studnia Wieczności oczekuje na rozstrzygnięcie.

## 27 listopada 2026 — Studnia Wieczności i Relikwiarz

- W edytorze zapisano uzgodnioną korektę opisu oraz przypisania Studni dla dobrej, chaotycznej i złej natury. Zarchiwizowany odczyt tytułu, opisu i numeru Relikwiarza z Tesseracta 5.3.4, modelu `pol.traineddata`, potwierdził zgodność tekstu i numer V. Sprawdzono sumę źródłowego PDF-u oraz zgodność awersu z archiwum. Suma grafiki planszy przed zmianą i po niej jest identyczna. [Reguła i źródła](ZASADY_ZRODLOWE.md#uroczysko-i-studnia-wieczności) · [Decyzja](DECYZJE.md#27-listopada-2026--studnia-wieczności-i-relikwiarz)
- Zapisano ochronę właściciela w obu polach oraz zwycięstwo nad demonami z istniejących akcji i warunków banku. Silnik sprawdza naturę i aktualny ekwipunek przy rozpatrywaniu instrukcji pola, a przy spotkaniu pokonuje pasujące karty wrogów bez użycia kości. Próba syntetyczna z niezależnymi ID potwierdziła, że pozostałe efekty pola i zwykła walka zachowują działanie. Regresja Dolnego Kręgu sprawdziła uleczenie, sześć wyników rzutu, brak skutku u chaotycznej postaci, utratę Życia u złej z wyjątkiem właściciela Relikwiarza, ochronę w Czarcim Młynie oraz zwycięstwo nad demonem.
- API edytora zapisało i odczytało przypisania oraz statusy na kopii. Chromium pokazało skorygowany opis i trzy przypisania karty. Po sprawdzeniu opublikowano rewizję 15 katalogu głównego i zgodny katalog początkowy. Standardowy eksport zawiera wszystkie 14 pól i 14 tras oraz 29 zatwierdzonych kart. `dotnet run --project tests/LocalMatchChecks -- --lower-ring game/assets/scenarios/dolny_krag.json` i próba `stage5_base.json` przeszły. `bash scripts/check-game.sh` zwrócił `BOOTSTRAP_READY`. Kopię bazy, próbny eksport i logi zapisano w `.cache/checks/studnia/`. [Stan katalogu](NARZEDZIA.md#gotowość-pól-dolnego-kręgu)

## 27 listopada 2026 — wycofanie ekranu partii 5A.2

- Wydzielono odczyt scenariusza i model składu graczy z Bootstrap do kodu dostępnego dla testów .NET. Przed usunięciem widoku próby potwierdziły ścisły odczyt JSON, 28 składów sześciu graczy, pola MGR, ruch, widoczność rąk, decyzje, reakcje, wynik i odrębny stan ponownej partii. Zachowano modele zasad, planszy, kart i talii. [Silnik po 5A.2](ROZGRYWKA.md#silnik-i-konfiguracja-po-5a2)
- Na kopii wersji 1 SQLite odtworzono oba scenariusze w osobnym katalogu. Po sprawdzeniu identycznej treści grafik i uzgodnieniu ich ścieżek porównanie potwierdziło zgodność danych. Próby .NET zwróciły `LOCAL_MATCH_CHECKS_OK`, `LOWER_RING_CHECKS_OK`, `ROSTER_CHECKS_OK` i `STAGE5_CATALOG_CHECKS_OK` na odtworzonych scenariuszach i plikach z paczki gry. [Konwersje](NARZEDZIA.md#konwersje-zabezpieczone-w-5a2)
- Usunięto widok planszy, HUD, panel tury, wynik, sygnały widoku i wejścia do partii. Próba menu zwróciła `ROSTER_MENU_OK` w headless i na X11. Sprawdziła zwykły start, dawny argument `--local-match` dla obu scenariuszy, wybór postaci i blokadę startu przy pustym składzie oraz po obsadzeniu dwóch i sześciu miejsc. `bash scripts/check-game.sh` potwierdził kompilację, import i `BOOTSTRAP_READY`. `python3 scripts/check-mcp.py` potwierdził odczyt `bootstrap.tscn` z edytora. [Menu po zmianie](OPRAWA.md#menu-po-wycofaniu-ekranu-partii)
- Próba wyświetlania na X11 (Xvfb i Openbox) sprawdziła 13 rozmiarów okna, sześć wartości skali, opcje w oknie 640 × 480, zmianę trybu, zachowanie składu i powrót fokusu. Ponowny start z zapisanymi ustawieniami również zwrócił `DISPLAY_CHECKS_OK`, a wyjście z zapisem rozmiaru `MENU_EXIT_CHECK_OK`. LlvmPipe zgłosił `VSYNC_DRIVER_LIMIT`. Logi, bazę odniesienia, odtworzone scenariusze i zrzuty zapisano w `.cache/checks/5a2/`.
- Zamknięto 5A.2. Odczyt zatwierdzonej paczki, zastąpienie scenariusza używanego przez konfigurację i wycofanie produkcyjnych generatorów pozostają w 5A.3. [Następny etap](PLAN.md#5a3-katalog-silnik-i-inicjalizacja-bez-scenariusza)

## 27 listopada 2026 — inicjalizacja partii z katalogu 5A.3

- Włączono adaptację przypisań do zwykłego eksportu. „Nowa gra” i wejście silnika bez GUI odczytują jedną migawkę `match_catalog.json`. Usunięto produkcyjne generatory, ręczne listy i scenariusze z zasobów gry. Wersja 1 w rewizji 15 udostępnia 29 zatwierdzonych rekordów gry, 14 pól, 14 tras dwukierunkowych i dwie postacie. Stan zatwierdzeń pozostał bez zmian. [Publikacja](NARZEDZIA.md#publikacja-danych-partii-5a3) · [Decyzja](DECYZJE.md#27-listopada-2026--inicjalizacja-partii-ze-standardowego-eksportu)
- `CATALOG_EXPORT_CHECKS_OK` potwierdził na kopii bazy walidację zagnieżdżonych akcji, zapis po ponownym zatwierdzeniu, wycofanie wpisu i jego grafiki, diagnostykę niewykonywanej reakcji i przywrócenie plików przy wymuszonej awarii instalacji. Chromium uruchomiło standardowy eksport i pokazało diagnostykę. [Próba eksportu](../tests/check_catalog_export.py)
- `MATCH_CATALOG_CHECKS_OK` objął legalne tury na opublikowanych zasadach, wszystkie 14 pól, dobieranie i walkę, odrzucenie niedostępnego celu i niepoprawnego składu. Zmiana nagrody z dwóch na trzy sztuki złota zadziałała w kolejnej partii po eksporcie. Sprawdzono też trasy i reguły na niezależnych identyfikatorach. Regresje historycznych danych zwróciły `STAGE5_CATALOG_CHECKS_OK`, `LOWER_RING_CHECKS_OK` i `ROSTER_CHECKS_OK`. [Inicjalizacja i próby](ROZGRYWKA.md#inicjalizacja-z-katalogu-po-5a3)
- Godot zwrócił `BOOTSTRAP_READY` i `ROSTER_MENU_OK` w trybie headless. Na X11 sprawdzono menu, ustawienia, przywracanie fokusu i wyjście. Sterownik llvmpipe zgłosił ograniczenie VSync. Most MCP odczytał scenę startową z edytora. W osobnym PCK sprawdzono obecność migawki, dostępność grafik i usunięcie scenariuszy. Wyniki zachowano w `.cache/checks/5a3/`. Następny etap obejmuje sceny i nawigację. [Plan 5A.4](PLAN.md#5a4-sceny-konfiguracja-graczy-i-nawigacja)

## 27 listopada 2026 — sceny i konfiguracja graczy 5A.4

- Menu, konfigurację, wybór postaci i formularz opcji przeniesiono do scen. Bootstrap uruchamia nawigację. Wspólny Theme obejmuje ekrany, kafelek gracza, podgląd karty i modal potwierdzenia. Próba menu potwierdziła zachowanie składu, powrót fokusu, zwolnienie scen i jednokrotne reakcje po wielokrotnym otwarciu. [Sceny i komponenty](OPRAWA.md#interfejs-po-refaktoryzacji)
- Konfiguracja dostała stabilne ID, nazwy z walidacją Unicode i losowanie przy użyciu dostępności z tej samej migawki katalogu. Próby .NET potwierdziły inicjalizację silnika z zatwierdzonymi nazwami, ponowne losowanie, zwalnianie poprzedniego przypisania oraz regresje Dolnego Kręgu i danych etapu 5. Godot zwrócił `ROSTER_MENU_OK` w headless i na X11 na bieżącej paczce oraz w odrębnej kopii z [sześcioma postaciami testowymi](../tests/MenuChecks/fixtures/six_player_catalog.json). [Decyzje o nazwach i składzie](DECYZJE.md#27-listopada-2026--nazwy-i-zachowanie-konfiguracji-5a4)
- `bash scripts/check-game.sh` potwierdził kompilację bez ostrzeżeń, import i `BOOTSTRAP_READY`. Przez MCP zapisano uproszczoną scenę startową z obsługą cofania w edytorze. Po dostosowaniu próby do nowej hierarchii `python3 scripts/check-mcp.py` zwrócił `MCP_OK` z `backend=editor`.
- Próba X11 objęła 13 rozmiarów, sześć skal, minimum 640 × 480, Alt+Enter, limit FPS, odtwarzanie ustawień, blokadę kliknięć pod modalem, fokus, potwierdzenie i cofnięcie po 15 sekundach. Ponowny start zwrócił `DISPLAY_CHECKS_OK`, a zamknięcie z zapisem bieżącego rozmiaru `MENU_EXIT_CHECK_OK`. Godot na Xorg przeszedł przełączenie i odłączenie wirtualnego monitora. Natywny Wayland przeszedł próbę trybów w Westonie przy skali wyświetlacza 2. Oba przebiegi zwróciły `DISPLAY_CHECKS_OK`. LlvmPipe zgłosił `VSYNC_DRIVER_LIMIT`. Windows i fizyczne monitory o różnych DPI pozostają do sprawdzenia. [Weryfikacja opcji](OPRAWA.md#weryfikacja)
- Logi kompilacji, silnika, Xorg, Waylanda i MCP zapisano w `.cache/checks/5a4/complete/`, a zrzuty i wyniki końcowej próby X11 w `.cache/checks/5a4/ui-final/`. Kolejny krok to odbiór refaktoryzacji. [Plan 5A.5](PLAN.md#5a5-odbiór-dokumentacja-i-przekazanie)

## 27 listopada 2026 — odbiór i przekazanie 5A.5

- Porównano świeży eksport z wersji 1, rewizji 15 z paczką gry. Zgodne są rekordy i sumy grafik. Walidacje objęły 797 rekordów kart, pięć plansz, 166 pól, 288 tras i 86 definicji banku. Na kopii katalogu Chromium zapisało i opublikowało nagrodę zmienioną z dwóch na trzy sztuki złota. Regresje .NET wykonały tę nagrodę w następnej partii oraz sprawdziły dane Dolnego Kręgu i poprzedniego scenariusza. Próba eksportu przeszła również walidację, wycofanie wpisu i przywrócenie plików po awarii. [Próby i polecenia](ODBIOR_5A.md#próby-odbioru)
- Dodatkowa próba sześciu graczy wykryła wyjątek przy zamknięciu opcji przed odroczonym przewinięciem formularza. Po poprawce oba zestawy menu przeszły headless i na X11 bez błędów skryptów. Potwierdzono zrzuty w 640 × 480. Próby wyświetlania, zapisu przy wyjściu, dwóch wirtualnych monitorów i natywnego Waylanda przeszły. Most MCP potwierdził otwarcie dziewięciu scen w edytorze na hoście. [Interfejs](OPRAWA.md#interfejs-po-refaktoryzacji)
- W devcontainerze sprawdzono `BOOTSTRAP_READY` i `MCP_OK`. Skompilowano i wyeksportowano wydania Linux oraz Windows x86-64. Obie paczki zawierają migawkę i 63 sprawdzone odwołania do grafik. Wydanie linuksowe wystartowało w headless. Próby uruchomienia na Windowsie, sprzętowego VSync i fizycznych monitorów pozostają w planie. Logi i zrzuty zapisano w `.cache/checks/5a5/`. [Wyniki platformowe](ODBIOR_5A.md#próby-odbioru)
- Uzupełniono instrukcje projektu, skille środowiska i Godota, opis obiegu danych, katalog komponentów i dokumentację API. Zamknięto 5A.5 i spisano zakres przekazania oraz pliki zmiany. [Raport](ODBIOR_5A.md) · [Etap 5B](PLAN.md#5b-docelowy-ekran-rozgrywki-lokalnej)

## 27 listopada 2026 — publikacja ośmiu postaci podstawki

- Porównano przypisania sześciu postaci z poprzedniej demonstracji z aktywną wersją SQLite. Zatwierdzono je i zależności przez operacje edytora, sprawdzono ponowny odczyt i użyto standardowego eksportu. Wersja 1 w rewizji 35 oraz odtworzony katalog początkowy dały zgodne dane wykonawcze i sumy grafik. Eksport zawiera 39 kart i 14 pól z podstawki. [Publikacja](NARZEDZIA.md#publikacja-danych-partii-5a3)
- Próby publikacji sprawdziły wycofanie postaci i wycofanie Uroczej Diablicy wraz z diagnostyką zdolności Czarodzieja. Silnik zainicjalizował wszystkie 28 sześcioosobowych składów. Sprawdzono pola MGR, zaklęcia, wyposażenie, kolejkę i sześć wyników spotkania z Diablicą. [Pula i zakres zdolności](ROZGRYWKA.md#postacie-dostępne-w-nowej-grze)
- Próba Godota przeszła bez okna i w oknach 960 × 540 oraz 640 × 480 na wirtualnym X11. Sprawdzono podglądy ośmiu postaci, przewijanie listy, pojedyncze wyróżnienie po losowaniu i obsadzenie sześciu miejsc. Kompilacja, import, start i odczyt mostu MCP przeszły. Logi i zrzuty zapisano w `.cache/checks/postacie.61ydPu/`. Podłączenie ekranu partii pozostaje w etapie 5B. [Plan](PLAN.md#5b-docelowy-ekran-rozgrywki-lokalnej)

## 27 listopada 2026 — potwierdzenie pełnego ekranu

- Odtworzono komunikat cofnięcia na X11. Po żądaniu wejścia w pełny ekran Godot zwrócił już właściwy tryb, a klient miał jeszcze rozmiar 4320 × 1440 na pulpicie 5400 × 1800. Dodano oczekiwanie na zastosowanie zmiany, od którego zaczyna się 15 sekund na zapis. Natywny Wayland udostępnia pozycję „Pełny ekran”. Przy powrocie do okna gra czeka na jego tryb i pokazuje faktyczny rozmiar, jeśli kompozytor zmienił żądany. [Zachowanie trybów](OPRAWA.md#ustawienia-wyświetlania)
- Próby X11 sprawdziły wczesne potwierdzenie, odmowę trybu, Alt+Enter, anulowanie, ponowny start, 13 rozmiarów i odłączenie drugiego monitora. Próby natywnego Waylanda w Westonie w skali 2 i na sesji hosta sprawdziły wejście i powrót z pełnego ekranu. Weston potwierdził również anulowanie przed zakończeniem przejścia. [Próba przejść](../tests/DisplayChecks/display.gd)
- Kompilacja i standardowy start Godota oraz eksport Linux i Windows x86-64 przeszły. Wydanie linuksowe uruchomiono bez okna. Uruchomienie na Windowsie pozostaje otwarte. Logi i zrzuty zapisano w `.cache/checks/fullscreen/`. [Plan odbioru pełnego ekranu](PLAN.md#pełny-ekran-przed-akceptacją-refaktoryzacji)
- Ponowne zgłoszenie doprowadziło do sprawdzenia parametrów rzeczywistego procesu z edytora. Gra działała z `--wid`, a wykrywanie osadzenia na podstawie argumentów z API Godota zawiodło. Użyto `Engine.IsEmbeddedInEditor()` i wyświetlono instrukcję wyłączenia osadzenia na początku formularza. Próba z oknem nadrzędnym na X11 odtworzyła błąd przed zmianą i potwierdziła poprawkę, w tym zapis limitu FPS bez zmiany zapisanego trybu. Samodzielne okno na hoście z XWaylandem przeszło test pełnego ekranu 2560 × 1440 na HDMI-A-3, Alt+Enter i cofania. [Uruchamianie bez osadzenia](OPRAWA.md#ograniczenia-platform)
- Właściciel potwierdził działanie pełnego ekranu i zaakceptował publikację refaktoryzacji. Próba na natywnym Windowsie pozostaje otwarta. [Plan odbioru](PLAN.md#pełny-ekran-przed-akceptacją-refaktoryzacji)

## 27 listopada 2026 — przebudowa banku mechanik przed 5B

- Prześledzono historię od 71 definicji w `f567cfc` przez 86 przed zmianą. Siedem definicji zastąpiono kompozycjami i wspólnymi operacjami, dodano grupę czynności. Audyt obejmuje też stany czasowe, reakcje, handel, zapasy, premie, minigry i zależności plansz. [Inwentarz i uzasadnienia](BANK_MECHANIK.md)
- Przeniesiono przypisania SQLite i źródło katalogu. Porównano rzeczywiste przypisania wersji 1 z migracją danych sprzed zmiany. Ponowny eksport opublikował 39 kart i 14 pól. Próba kilku wersji potwierdziła zachowanie ocen, danych i rewizji przy powtórnym otwarciu.
- Dwie kompozycje na nowej karcie i polu przeszły zapis, ponowny odczyt, zwykły eksport i wykonanie w .NET. Sprawdzono formularz w Chromium, regresje etapu 5, Dolnego Kręgu, postaci i wycofywania rekordów. Kontrolę architektury dołączono do próby kompilacji i startu gry. Godot zwrócił `BOOTSTRAP_READY`, a most `MCP_OK`. [Procedura i ograniczenia](BANK_MECHANIK.md#odtworzenie-prób)

## 28 listopada 2026 — podział odpowiedzialności przed 5B

Punkt odniesienia to commit `812ccb7`, wersja katalogu 1 w rewizji 39. Zabezpieczono syntetyczny przebieg partii oraz cztery warianty publikacji przed edycją. Przegląd objął gameplay, odczyt katalogu i konfigurację, interfejs Godota i most, narzędzia CLI, import i walidację źródeł, edycję SQLite i kod przeglądarki.

- W silniku konstruktor łączył walidację z inicjalizacją stanu. `ContinueEffects()` łączyło iterację stosu z ustawianiem globalnych pól celu, dialogami i wykonaniem kilkudziesięciu typów. Zdolności w drugiej części `LocalMatch` korzystały z tych samych pól. Ekwipunek był dopisywany w sklepie, spotkaniu i rozliczeniu walki. Zmiany danych graczy przechodzą teraz przez `MatchPlayers`, a stan rąk, kart na planszy i walki ma odrębnych właścicieli.
- Stos i decyzje wydzielono do `EffectSequence`. Warunek, grupa, walka, rzut, zaklęcie i ekwipunek wykonują swoje operacje przez konkretne komponenty. Wybór zachowuje uczestnika i egzemplarz karty w ramce. Sprawdzono publiczne deklaracje `LocalMatch` względem punktu odniesienia. [Właściciele stanu i API](ROZGRYWKA.md#odpowiedzialności-komponentów-silnika)
- Dziedziczenie `MatchCatalog` po `MatchCards` mieszało składanie paczki, kartę, kompilację zagnieżdżeń i diagnostykę. Kompilatory planszy, kart, postaci, reakcji i efektów przyjmują teraz jawne wejścia. Z zapisów SQLite wydzielono przygotowanie i wymianę plików. Z serwera edytora wydzielono operacje rekordów i podglądy, a stan formularza masowej podmiany znalazł się w jego module. [Granice narzędzi](NARZEDZIA.md#podział-odpowiedzialności-w-edycji-i-publikacji)
- W Godocie wydzielono przejścia trybu okna z usługi preferencji. Nawigacja, sceny, Theme i komponenty prezentacji miały już własne granice. W przeglądarce `MechanicsPanel.addRow` pozostaje obszerny, ponieważ prowadzi wspólny cykl życia zagnieżdżonego wiersza. Jego ewentualny podział warto ocenić przy następnej zmianie formularza. Import kart pozostaje odrębnym pipeline’em z etapami rozpoznawania i wzbogacania rekordów. Usługi OCR i mostu pozostają przy istniejących punktach wejścia.

| Plik lub klasa | Przed | Po |
| --- | ---: | ---: |
| `LocalMatch` i plik zdolności | 1589 + 301 | 732 |
| `MatchSetup.cs` | 263 | 153 |
| `MatchRules.cs` | 299 | 118 |
| `match_cards.py` | 481 | 189 |
| `match_catalog.py` | 233 | 161 |
| `catalog_versions.py` | 405 | 257 |
| `card_viewer.py` | 554 | 261 |
| `card_view/app.js` | 714 | 554 |
| `DisplaySettingsService.cs` | 388 | 301 |

Pomiary obejmują linie w plikach. Przykładowe wydzielone elementy to `EffectSequence` (101), `MatchCombat` (255), `MatchSpells` (227), `match_effects.py` (298) i `catalog_publication.py` (155). Rozmiar kodu służy jako informacja o zakresie. Kryteria rozwoju zapisano w `AGENTS.md` oraz skillach Godota i środowiska.

| Próba | Wynik |
| --- | --- |
| Wydzielone komponenty | `MATCH_COMPONENT_CHECKS_OK` dla indeksu dostępnej opcji, zachowania uczestnika i karty przy wznowieniu, porządku i zakończenia stosu oraz warunku przedmiotu i zmiany kierunku trasy. |
| Regresje silnika | `LOCAL_MATCH_CHECKS_OK`, `INVENTORY_LOSS_RULES_OK`, `STAGE5_CATALOG_CHECKS_OK`, `LOWER_RING_CHECKS_OK`, `ROSTER_CHECKS_OK` i `MATCH_CATALOG_CHECKS_OK`. |
| Bank i publikacja | `MECHANIC_ARCHITECTURE_OK`, `COMPOSITION_CHECKS_OK` i `CATALOG_EXPORT_CHECKS_OK`. Wymuszona awaria nadal przywraca pliki i grafikę. Rozszerzono kontrolę produkcyjnych zależności o granicę silnika i nowy moduł publikacji. |
| Zgodność paczki | Cztery warianty migawki przed zmianą i po zmianie są identyczne bajt w bajt. Na kopii SQLite uzyskano `integrity_check = ok` i odtworzono bez różnic 214 plików paczki rewizji 39. Zawartość obejmuje 39 kart, 14 pól i 20 wpisów diagnostyki. |
| Walidacja narzędzi | Narzędzie `validate` przyjęło 797 rekordów. Polecenie `mechanics` wczytało 80 definicji. Przez serwer sprawdzono odczyt OCR, podgląd arkusza i podgląd pola. |
| Chromium | `EDITOR_GROUP_EXPORT_OK`. Edycja zagnieżdżonej grupy na kopii przeszła zapis, odświeżenie i publikację przyciskiem. Silnik uruchomił partię z tej paczki. Masowa podmiana rewersów przeszła próbę układu, filtrowania, klawiatury, odmowy uszkodzonego pliku i zapisu dwóch kart. |
| Godot i MCP | `BOOTSTRAP_READY` po kompilacji i imporcie przez `check-game.sh`. `MCP_OK` z `backend=editor`. Menu z paczką produkcyjną i testową pulą sześciu graczy zwróciło `ROSTER_MENU_OK` w headless i na X11. |
| Wyświetlanie | `DISPLAY_CHECKS_OK` dla 13 rozmiarów, odczytu ustawień i wartości domyślnych, pełnego ekranu na X11 i Waylandzie, osadzenia oraz odłączenia monitora na Xorg. `MENU_EXIT_CHECK_OK` przy zapisie rozmiaru. Obejrzano konfigurację sześciu graczy i modal przy 640 × 480. |
| Wydania | Kompilacja i eksport Linux oraz Windows x86-64. `MATCH_PACK_CHECKS_OK` dla obu PCK i 95 odwołań do grafik. Linux uruchomiony w headless zwrócił `BOOTSTRAP_READY`. |

Próby i zrzuty są w `.cache/checks/pre5b/`. LlvmPipe zgłosił `VSYNC_DRIVER_LIMIT`. Uruchomienie na natywnym Windowsie i próby fizycznych monitorów pozostają w dotychczasowej liście platformowej. Etap 5B oczekuje na osobne zadanie. [Checklista](PLAN.md#podział-odpowiedzialności-przed-5b) · [Próby platform](PLAN.md#ustawienia-wyświetlania)

## 28 listopada 2026 — trasy, sekwencje i tabele przed 5B

- Przeniesiono reguły wyników ruchu do wersjonowanych danych planszy i tras. Chromium zapisało drogę z niezależnym powrotem i jednokierunkowe przejście między obszarami. Silnik sprawdził zwykły eksport oraz wszystkie wyniki ruchu na 28 polach Krypty.
- Grupy i przeniesienia zapisują bezpośrednią listę działań. Bezpośrednie dziecko ma automatyczny kontekst. 15 zastanych niestandardowych momentów zachowano do weryfikacji. Próby kopii potwierdziły kolejność, oceny oraz zachowanie niestandardowych nazw w metadanych i odczyt po migracji.
- Zsynchronizowano kontrolę tabel kości w edytorze, kompilatorze i silniku. Chromium i API sprawdziły luki, granice, zmianę kości i szkice. Próba .NET rozstrzygnęła opublikowaną tabelę dwóch kości z zagnieżdżoną grupą. Schemat SQLite 6 zachował dane, a standardowy eksport rewizji 42 zawiera 39 kart i 14 pól.
- Kompilacja, import, start i odczyt MCP przeszły. Otwarte pozostają pokrycie silnika, pozostałe formularze, grupy przeciwników i oddzielenie decyzji od prezentacji. [Audyt, polecenia i wyniki](AUDYT_EDYTORA_PRZED_5B.md) · [Macierz](MACIERZ_BANKU_PRZED_5B.md)

## 28 listopada 2026 — semantyczne decyzje przed 5B

- Migracja SQLite do schematu 7 nadała wariantom stabilne identyfikatory i zachowała podpisy oraz oceny. Porównanie eksportów rewizji 42 i 43 potwierdziło równoważność reguł oraz zgodność kart, plansz, grafik i diagnostyki. Standardowy eksport opublikował 39 kart i 14 pól. Aktywny edytor odczytał dane po ponownym uruchomieniu serwera. [Migracja i publikacja](AUDYT_EDYTORA_PRZED_5B.md#decyzje-i-podpisy)
- Chromium zapisało zagnieżdżony wybór, dodało wariant w formularzu i opublikowało paczkę. Silnik odrzucił niedostępne ID, wykonał nagrodę i wrócił do wyboru ze stałymi identyfikatorami. Otrzymano `EDITOR_DECISIONS_OK` i `MATCH_DECISIONS_OK`. Dotychczasowe komunikaty przeszły regresje katalogu i historycznych scenariuszy. [API](ROZGRYWKA.md#api-dla-przyszłego-ekranu-partii)
- Przeszły próby eksportu, kompozycji, kontroli architektury, ruchu i tabel. Godot potwierdził kompilację, import i `BOOTSTRAP_READY`. MCP zwrócił `MCP_OK` z `backend=editor`. Kopie i logi sprawdzeń są w `.cache/checks/decisions-pre5b/`. Kolejne zadanie w planie to wersjonowane grupy przeciwników. [Plan przed 5B](PLAN.md#edytor-zawartości-i-wykonanie-mechanik-przed-5b)

## 28 listopada 2026 — wersjonowane grupy przeciwników

- Dodano dialog grup w edytorze i zapis członkostwa kart oraz przeciwników generowanych. SQLite przeszedł do schematu 8. Porównanie przed migracją i po niej potwierdziło zachowanie danych i rewizji we wszystkich istniejących wersjach. Aktywny edytor został ponownie uruchomiony. Standardowy eksport wersji 1 w rewizji 43 dał 39 kart i 14 pól, cztery JSON-y zgodne bajt w bajt oraz 20 dotychczasowych komunikatów informacyjnych. [Obsługa grup](NARZEDZIA.md#grupy-przeciwników)
- Chromium sprawdziło zapis, zmianę nazwy, konflikt, błędne odwołania, blokadę usunięcia używanej grupy, odświeżenie oraz publikację z wycofaną kartą. Próba objęła otwarcie klawiaturą i powrót fokusu przy 1180 px. Silnik wykonał premie z dwóch grup, zwykłą walkę z kartą spoza grupy i automatyczną wygraną z generowanym przeciwnikiem. [Próby grup](AUDYT_EDYTORA_PRZED_5B.md#grupy-przeciwników)
- Przeszły regresje eksportu, kompozycji, decyzji, tras, tabel, etapu 5 i Dolnego Kręgu. Godot zwrócił `BOOTSTRAP_READY` po kompilacji i imporcie. MCP odczytał scenę startową z `backend=editor`. Kopia bazy sprzed migracji i logi są w `.cache/checks/opponent-groups/`. Otwarte pozostają dalsze operacje i reakcje, walidacja pozostałych formularzy oraz macierz prób wykonania. [Plan](PLAN.md#edytor-zawartości-i-wykonanie-mechanik-przed-5b)

## 28 listopada 2026 — warunki pola i planszy

- Skompilowano i wykonano `field_empty` oraz `board_available` w zwykłych efektach. Pustkę sprawdza stan kart pozostających na polu podmiotu ramki. Dostępność planszy wynika z pól obecnych w migawce partii. Publikacja wskazuje przypisanie, którego warunek stanie się fałszywy po wycofaniu planszy. [Semantyka i polecenia](AUDYT_EDYTORA_PRZED_5B.md#warunki-pola-i-planszy)
- Chromium zapisało oba warunki, sprawdziło wyróżnienie nieuzupełnionego parametru, odmowę zapisu błędnych danych i blokadę publikacji. Zwykły eksport na kopii powiódł się przed i po wycofaniu ostatniego pola dodatkowej planszy. Silnik wykonał oba tryby łączenia warunków, wznowienie po decyzji i pominięcie czynności przy pozostawionej karcie. Otrzymano `EDITOR_FIELD_CONDITIONS_OK` i `MATCH_FIELD_CONDITIONS_OK`.
- Przeszły próby eksportu, architektury, kompozycji, tras, decyzji, grup przeciwników, etapu 5 i Dolnego Kręgu. Cztery migawki regresyjne były zgodne bajt w bajt z przebiegiem sprzed tej zmiany. Godot zwrócił `BOOTSTRAP_READY`, a MCP potwierdził `backend=editor`. Logi i paczki prób są w `.cache/checks/field-conditions.Ie5I7O/`. Dalsze operacje, reakcje i pełne pokrycie formularzy pozostają otwarte. [Plan](PLAN.md#edytor-zawartości-i-wykonanie-mechanik-przed-5b)

## 28 listopada 2026 — ponowny odbiór bieżącego katalogu przed 5B

- Standardowy eksport rewizji 43 do kopii odtworzył wszystkie 214 plików zasobów. Próby potwierdziły inicjalizację partii i wykonanie tur na paczce produkcyjnej oraz odczyt zmiany po eksporcie testowym. Powtórzono próbę zapisu i wykonania warunków pola i planszy. Przeszły `BOOTSTRAP_READY`, `ROSTER_MENU_OK` i `MCP_OK`. [Zakres i wyniki](AUDYT_EDYTORA_PRZED_5B.md#odbiór-bieżącego-katalogu)
- Pierwszy odbiór uznał paczkę Dolnego Kręgu za podstawę rozpoczęcia 5B. Późniejsza korekta właściciela ograniczyła przeniesienie do prac wykonawczych brakujących mechanik. Odbiór przed 5B pozostaje otwarty. [Decyzja](DECYZJE.md#28-listopada-2026--zakres-odbioru-przed-5b) · [Plan 5B](PLAN.md#5b-docelowy-ekran-rozgrywki-lokalnej)

## 28 listopada 2026 — ekran grup przeciwników

- Dodano zakładkę z listą grup, galerią awersów i panelem edycji. Wyszukiwanie i filtry zachowują zaznaczenie, a odwołania pokazują kartę lub pole i przypisanie używające grupy. [Decyzja](DECYZJE.md#28-listopada-2026--ekran-grup-w-nawigacji-edytora)
- Chromium sprawdziło trzy rozmiary okna, klawiaturę, wyszukiwanie, filtry, szkic, przejście do pola, zmianę nazwy, usuwanie i dwie publikacje. Silnik wykonał obie paczki, a osobna próba Rewersów zapisała podmianę dwóch kart na kopii. Zrzuty i logi zapisano w `.cache/checks/group-workspace-final.ibp5OP/`, a regresję Rewersów i eksportu w `.cache/checks/group-workspace.TDT5ce/`. [Odbiór](AUDYT_EDYTORA_PRZED_5B.md#ekran-grup-przeciwników)


## 28 listopada 2026 — ponowna weryfikacja po audycie 9aa2734

- Decyzje, odczyt reakcji i znaczniki stanu w silniku mają kontrakt semantyczny. Podpisy wariantów przeniesiono do osobnego zapisu wersji. Kontrola schematu 9 w roboczej bazie zwróciła integralność SQLite, rewizję 47 oraz 108 zachowanych podpisów. Porównanie z kopią sprzed zmiany potwierdziło zgodność kart, plansz, OCR, przypisań, ocen i warunków po wyłączeniu przeniesionej sekcji. [Decyzje i podpisy](AUDYT_EDYTORA_PRZED_5B.md#decyzje-i-podpisy)
- Dodano kopiowanie katalogu, wspólne dopasowanie grup w dalszych kontekstach walki oraz decyzje o odmowie z kontynuacją. Próby Chromium potwierdziły wykaz użyć grup przez karty, postacie i pola oraz niezależność kopii. Próby .NET wykonały wybór dodatkowego rzutu postaci oraz przyjęcie i odmowę zagnieżdżonej premii bojowej.
- Ujednolicono zakres liczb całkowitych obsługiwanych przez bank i formularz, dodano kontrolę zatwierdzenia i zależności kart stanu. Przejrzano 15 historycznych momentów uruchomienia na podstawie zapisanych źródeł. Dane tych przypisań zachowano, a ich wymagania wykonawcze i nierozstrzygnięty moment dotarcia opisano w audycie.
- Przeszły próby Chromium dla decyzji, warunków pola, tras i grup, regresje katalogu, publikacji, Dolnego Kręgu i kontroli architektury, kompilacja, import, start Godota i odczyt sceny przez MCP. Pełne pokrycie walidacji oraz macierz wykonywalnych kontekstów pozostają otwarte. [Wyniki i granice odbioru](AUDYT_EDYTORA_PRZED_5B.md#ponowna-kontrola-po-9aa2734)

## 28 listopada 2026 — odmowa, cele i zależności wykonania przed 5B

- Dodano odmowę zwycięstwa bez rzutu, filtrowanie wyniku rzutu zdolności i dalszą reakcję po odmowie. Próby edytora i .NET potwierdziły usunięcie wskazanego wroga, zachowanie zwykłego starcia po odmowie i wykonanie gałęzi przeciwnika generowanego. Regresja z podwójnym dopasowaniem pominięcia tej samej karty wykazała potrzebę wspólnej decyzji. [Kontynuacja odbioru](AUDYT_EDYTORA_PRZED_5B.md#kontynuacja-odbioru)
- Rozliczono pełną cenę zakupu i pozyskania przyjaciela oraz pełną nagrodę w zamian za kartę. Próby .NET sprawdziły minimalny stan złota, górną granicę nagrody, zagnieżdżoną wymianę w wariancie, zachowanie zasobów przed decyzją i wznowienie po odmowie. Zweryfikowano wskazanego adresata utraty tury i zachowanie wyboru celu zaklęcia w dwóch momentach. [Macierz banku](MACIERZ_BANKU_PRZED_5B.md)
- W panelu przypisania użyto tych samych kompilatorów co przy publikacji. Chromium sprawdziło komunikat o niewykonywalności szkicu, typ karty stanu, cykl, odebranie roli używanej karcie i blokadę usunięcia grupy wskazanej wyłącznie w pominięciu spotkania. Próba na kopii odrzuciła zapis filtra po zmianie typu celu oraz potwierdziła usunięcie kopii i ochronę wersji głównej. [Narzędzia](NARZEDZIA.md#grupy-przeciwników)
- Rozszerzono walidację plansz, prób zdolności i odwołań do talii. Próby publikacji odrzuciły nieznany obszar i wadliwy zapis trasy. Przeszedł zwykły eksport rewizji 47 na kopii i uruchomienie menu z tą paczką. Pełna macierz konfiguracji pozostaje otwarta. [Checklista](PLAN.md#edytor-zawartości-i-wykonanie-mechanik-przed-5b)
- Chromium przeszło przez kontrolki domyślne wszystkich 80 mechanik i 13 warunków. Zagnieżdżone alternatywy skompilowano do list testów z jedną wspólną gałęzią. Próba 14 poziomów po 30 warunków przeszła od zapisu do wykonania. Sprawdzono grupę i warunki po przegranej oraz przekazanie adresata zmian statystyk, leczenia i zaklęcia. Przeszły regresje publikacji i Dolnego Kręgu, start Godota, MCP i kompilacje Linuksa oraz Windowsa. [Dodatkowa weryfikacja](AUDYT_EDYTORA_PRZED_5B.md#dodatkowa-weryfikacja-po-wznowieniu)

## 28 listopada 2026 — zakończenie odbioru przed 5B

- Wspólną walidację geometrii rozszerzono na zapis, zatwierdzenie i publikację. Edytor sprawdza zmianę roli wyposażenia używanego przez sklep lub postać. Próby na kopii zachowały poprzednią paczkę po odrzuceniu niepoprawnych danych.
- Warunki premii bojowych i wariantów są zapisane w migawce i oceniane przed rzutem. Wybór celu zaklęcia uwzględnia moment przypisania i zachowuje kartę po odmowie. Stan na czas określony udostępnia swój identyfikator i wygasa u adresata. Potwierdzono te zachowania przez odczyt zapisu, publikację i wykonanie.
- Przeszły końcowe próby edytora, eksportu, silnika, kompozycji, etapu 5 i Dolnego Kręgu. Godot przeszedł kompilację, import, menu i regresję ustawień X11. Most MCP zwrócił scenę z edytora. Przeszły kompilacje dla obu platform docelowych. Zamknięto checklistę przygotowań, a prace nad brakującymi mechanikami mają pozycje w etapie 8. [Raport odbioru](AUDYT_EDYTORA_PRZED_5B.md#odbiór-końcowy-przed-5b)

## 28 listopada 2026 — ekran partii 5B i pierwsze próby odbioru

- Po potwierdzeniu odbioru przygotowań podłączono lokalną partię do konfiguracji, standardowej paczki i nawigacji. Plansza wykorzystuje opublikowany obrys i punkt pionka. Schemat SQLite 10 zachowuje kręgi, a próba Chromium zapisała zmianę i sprawdziła zgodność opublikowanej geometrii. Bieżąca paczka z kopii głównej wersji zawiera 39 kart i 14 pól. [Publikacja 5B](NARZEDZIA.md#dane-planszy-i-hud-u-w-etapie-5b)
- Dodano akcje i zdarzenia według perspektywy, kolejkę z ponowną walidacją, przejęcie kontroli i prezentację ruchu oraz walki. Testy silnika potwierdziły prywatność, utratę źródła planu, skuteczną wymianę i kontrę. Godot potwierdził realne kliknięcia pola, podążanie po zmianie planszy, przekazanie reakcji i wynik scenariusza próbnego.
- Kompilacja, import i start przeszły z `BOOTSTRAP_READY`, a MCP odczytał nową scenę z `backend=editor`. W X11 sprawdzono małe i duże okno, zwiększoną skalę UI, tryby pełnoekranowe oraz sześć miejsc. Etap pozostaje otwarty. Brakuje produkcyjnego przebiegu do finału, a dalsze kryteria odbioru wypisano w raporcie. [Odbiór 5B](ETAP_5B.md#wynik-odbioru)

## 28 listopada 2026 — dalszy odbiór ekranu partii 5B

- Oddzielono ręczne kadry od podążania i zachowano fokus zakładek plansz. Kopia opublikowana przez edytor potwierdziła oba kadry oraz relokację. Dziennik z ponad setką zdarzeń przewija się do starszych wpisów i zachowuje nawigację klawiaturą.
- Na wspólnym polu w oknie 640 × 480 sprawdzono osobny wybór sześciu pionków i znacznika stosu. Ograniczono rozmiar okna stosu do planszy. Wybranie dwunastej karty zachowało fokus i przewinięcie, a stos odrzucony pokazał trzynastą kartę.
- Próby okienkowe potwierdziły dwa kolejne wybory adresata w zagnieżdżonej grupie, walkę z dwoma przeciwnikami wraz z zachowaniem kontekstu i przekazanie reakcji. Ponowny start odczytał stan sześciu paneli, prędkość i skrót. Przeszły regresje silnika, eksport, uruchomienie Godota, odczyt scen przez MCP oraz kompilacja Windows.
- Produkcyjna rewizja 47 ma 14 pól i nie zawiera finału. Właściciel potwierdził kolejność prac. Próba zwykłej partii czeka na zależności etapu 8. Nadal otwarte są ikony statystyk, część prób ekwipunku i powiadomień oraz odbiór całego etapu. [Wyniki i logi](ETAP_5B.md#kontynuacja-odbioru) · [Decyzja](DECYZJE.md#28-listopada-2026--kolejność-prac-nad-finałem-partii)

## 28 listopada 2026 — ekwipunek, powiadomienia i kolejka 5B

- Utrwalono wybór egzemplarza karty po zmianie miejsca w ekwipunku. W oknie 640 × 480 i 1200 × 760 sprawdzono zakładki, Tab, Enter, przewijanie, zmianę rozmiaru, utratę zaznaczonej karty i zakryte karty przeciwnika. Klawiaturowy wybór legalnego celu przenosi fokus do potwierdzenia.
- Nad planszą wyświetlają się kolejne zdarzenia i treść oczekującej decyzji. Sprawdzono statystyki różnych adresatów, powiadomienia prywatne i publiczne oraz wyczyszczenie widoku przy zasłonie. Partia próbna potwierdziła prywatne anulowanie planu i ponowne zaplanowanie zaklęcia z wykonaniem w następnej turze.
- Przeszły test startu Godota, odczyt MCP, regresje eksportu i silnika oraz kompilacja `win-x64`. Zrzuty obejmują małe okno i szerszy układ z bocznym ekwipunkiem. Pozostają osobne ikony statystyk, dalszy odbiór planowania i próba produkcyjna do finału zależna od etapu 8. [Próby i status](ETAP_5B.md#ekwipunek-i-powiadomienia)

## 28 listopada 2026 — zmiana zakresu odbioru 5B

- Na polecenie właściciela przeniesiono próbę zwykłej partii do wyniku na koniec etapu 8. Checklista i raport 5B opisują próbę ekranu wyniku na danych syntetycznych. [Plan](PLAN.md#8-rozbudowa-zawartości-i-mechanik) · [Decyzja](DECYZJE.md#28-listopada-2026--przeniesienie-próby-zwykłej-partii-do-etapu-8)

## 28 listopada 2026 — planowanie zdolności spotkania w 5B

- Dodano prywatne plany opcjonalnych zdolności spotkania dostępne po zaznaczeniu własnej postaci. Zgodne spotkanie zużywa plan w miejscu zwykłej decyzji. Wcześniejsza opcja zachowuje pierwszeństwo. Próby silnika sprawdziły odfiltrowanie spotkania, odrzucenie powtórnego planu, wznowienie grupy po próbie zwycięstwa oraz anulowanie zaklęcia po objęciu celu statusem ochronnym. [Reguły i API](ROZGRYWKA.md#api-dla-przyszłego-ekranu-partii)
- Godot potwierdził odczyt zwykłej paczki oraz dodawanie i anulowanie klawiaturą w 640 × 480 i 1200 × 760. Sprawdzono przewinięcie do anulowania i powrót fokusu. Syntetyczny wynik przeszedł w X11 dla czterech prędkości. Przeszły regresje katalogu, architektury i silnika, kompilacja Windows, import i start Godota oraz odczyt MCP z edytora. [Próby i logi](ETAP_5B.md#planowanie-zdolności-postaci)
- Porównano ruch, dobór i walkę przy czterech prędkościach, sprawdzono jednoliniowy nagłówek doboru przy 640 × 480 i jednorazowe wykonanie starego potwierdzenia. Powtórzono próbę reakcji, sterowania, ponownego odczytu preferencji i trybów okna. [Wyniki](ETAP_5B.md#przekazanie-sterowanie-i-prezentacja)
- Odbiór planowania jest zakończony. W 5B pozostają ikony HUD-u i otwarte kryteria odbioru całego ekranu. [Checklista](PLAN.md#5b-docelowy-ekran-rozgrywki-lokalnej)

## 28 listopada 2026 — poprawki układu i zamknięcie prac 5B

- Odtworzono zwężanie zasłony przekazania i menu partii. Wspólny panel zachowuje teraz szerokość potrzebną do odczytania nazw i przycisków. Panel doboru dopasowuje się po ustaleniu wymiarów planszy. Opcje walki pokazują liczbę rzutów na początku podpisu, a boczne panele wykorzystują dodatkową szerokość dużego okna.
- Próby X11 sprawdziły nazwę 24-znakową i Enter przy 520 × 380, skład sześciu graczy i wynik próbny przy 640 × 480, reakcję oraz ekwipunek przy 1200 × 760 i zwykłą partię przy 1500 × 880. Przeszły także kompilacja, import, start i odczyt sceny z edytora. Za zgodą właściciela zamknięto prace 5B. [Plan](PLAN.md#5b-docelowy-ekran-rozgrywki-lokalnej)

## 28 listopada 2026 — etap 6, migawki, narzędzia DEV i trwałe zapisy

- Połączono etapy 6 i 7 według zaakceptowanego zakresu. Porównanie sekcji 8 z poprzednią wersją potwierdziło zgodność tekstu i checklisty. Rozpisano 6A–6E oraz zaktualizowano zasady równoległego rozwoju edytora, gry i DEV. [Plan](PLAN.md#6-stan-rozgrywki-tryb-deweloperski-oraz-zapis-i-wznawianie-partii) · [Decyzja](DECYZJE.md#28-listopada-2026--połączenie-trybu-deweloperskiego-i-trwałych-zapisów)
- Zastąpiono zamknięcia silnika typowanymi kontynuacjami. Wspólna migawka przechowuje stan generatora i właścicieli domeny, oczekujące decyzje, kolejki i referencje instancji. Sprawdzono odtworzenie walki, kontry, decyzji pola, losowania, planu, rozdania startowego i rozpatrywania pola przez postać poza turą. [Próby stanu](ETAP_6.md#próby-techniczne)
- Dodano migrację UUID, odczyt w edytorze i standardowy eksport. Sprawdzono ponowny odczyt, dwukrotny import, odrzucenie duplikatu i zachowanie UUID podczas edycji, zmiany statusu i publikacji. Chromium potwierdziło wyszukanie i skopiowanie UUID. Nowa paczka produkcyjna ma 39 kart i 14 pól. Porównanie bez metadanych UUID i zestawu planszy potwierdziło zgodność wcześniejszej opublikowanej zawartości.
- Dziennik przechowuje skompresowane migawki tylko w DEV. Próby zweryfikowały odrębne kroki rzutu, ruchu, doboru i zmiany statystyki, limit rozmiaru oraz zwalnianie historii. W opublikowanej partii zapisano po jednej migawce dla 572 wpisów. Oddzielny pomiar objął 360 tur, sześciu graczy i 2102 migawki. [Pomiar](ETAP_6.md#próby-techniczne)
- Przeszły regresje edytora, grup, publikacji, architektury, etapu 5, Dolnego Kręgu, konfiguracji i sterowania. Przeszły kompilacja, import i start Godota oraz kompilacja Windows. W 640 × 480 sprawdzono DEV, modal i zapis oczekującego rzutu, przywracanie z dziennika, skróty, wznowienie po restarcie mimo nowszego uszkodzonego pliku oraz zarządzanie zapisami. [Status podetapów i pozostałe kryteria](ETAP_6.md#status-techniczny-i-pozostałe-kryteria)
- Uzupełniono próby zapisu historycznego i ustawień automatycznego zapisu. Plik historyczny zachował poprzedni stan i wpisy do wskazanego rzutu. Gra zachowała bieżący stan i pozwoliła później cofnąć ten krok. Z ekranu opcji sprawdzono częstotliwość oraz retencję, a podczas opuszczania partii zapis i powrót do menu. Powtórzono regresje silnika, start i próby okna 640 × 480. [Wyniki prób](ETAP_6.md#próby-techniczne)
- Dodano próbę zapisu po zakończeniu partii. W oknie 640 × 480 sprawdzono anulowanie wyjścia, błąd zapisu, ponowną próbę, anulowanie i potwierdzenie nadpisania oraz wczytanie wyniku i wcześniejszego zapisu tej samej partii. Powtórzono regresję widoku wyniku. [Próby interfejsu](ETAP_6.md#próby-techniczne)
- Zwykły eksport kopii edytora dostarczył dwie plansze do próby X11. Przeniesiono postać między planszami bez rozpatrywania, następnie z rozpatrywaniem. Widoczna plansza i oba liczniki odzwierciedliły położenie postaci. [Próba ruchu DEV](ETAP_6.md#próby-techniczne)

## 29 listopada 2026 — reakcje na zaklęcia w historii i zapisach

- Dodano wpis dziennika po przepuszczeniu zaklęcia. Próba .NET z trzema uczestnikami odtworzyła kolejnego reagującego oraz stan przed skutkiem zaklęcia po ostatniej reakcji. Dalszy przebieg i dziennik były zgodne z rozgrywką bez przywracania. Aktualna publikacja dała 625 wpisów z 625 migawkami.
- Przy anulowaniu wyjścia z partii menu zachowuje poprzedni fokus. W oknie 640 × 480 sprawdzono jego powrót do akcji reagującego i formularz zapisu z przyciskami pod polem nazwy. Po zapisie i restarcie „Kontynuuj” otwiera już zweryfikowaną sesję bez powtórnego wczytania tego samego pliku. Końcowa próba X11 potwierdziła dokończenie reakcji i powrót do tury rzucającego.
- Przeszły regresje publikacji, banku, etapu 5 i Dolnego Kręgu, kompilacja Windows x64 oraz próby szybkiego i historycznego zapisu, pominięcia uszkodzonego pliku i zarządzania zapisami. Logi i zrzuty są w `.cache/checks/stage6/reaction/`. Nadal otwarte są kolejne kombinacje reakcji i planów, próby wyjścia w pozostałych fazach oraz odbiór właściciela. [Próby](ETAP_6.md#próby-techniczne) · [Plan](PLAN.md#6-stan-rozgrywki-tryb-deweloperski-oraz-zapis-i-wznawianie-partii)

## 29 listopada 2026 — cofanie zaplanowanej reakcji i potwierdzenie zapisu

- Odtworzono rozbieżność po cofnięciu do zagrania zaplanowanego zaklęcia. Migawka zachowuje teraz rozpoczęte wykonywanie planów otwarcia tury. Próba .NET potwierdziła tę samą kolejność zagrania, anulowania kolejnego planu i kontry, te same egzemplarze kart oraz prywatność wpisów. Zapis bez nowego pola pozostał czytelny. Odczyt i ponowny zapis potwierdziły zgodność wszystkich 625 migawek z próby aktualnej publikacji.
- Zrzut reakcji w 640 × 480 ujawnił potwierdzenie zapisu nachodzące na nagłówek. Przeniesiono je na dół planszy lub zasłony i powiązano jego czyszczenie z cofnięciem. Próby X11 w 640 × 480 i 1200 × 760 sprawdziły położenie, powrót do reakcji z dziennika i powtórzenie decyzji. Ponownie przeszły zapis podczas reakcji z wyjściem i wznowieniem po restarcie, szybki i historyczny zapis oraz zarządzanie zapisami.
- Przeszły zwykły eksport na kopii, kontrola architektury, regresje etapu 5 i Dolnego Kręgu, kompilacja, import, start Godota i odczyt sceny przez MCP. Logi i zrzuty są w `.cache/checks/stage6/plan-reaction/`. Pełna macierz etapu 6 i końcowy odbiór właściciela pozostają otwarte. [Próby](ETAP_6.md#próby-techniczne) · [Plan](PLAN.md#6-stan-rozgrywki-tryb-deweloperski-oraz-zapis-i-wznawianie-partii)

## 29 listopada 2026 — zamknięcie 6A

- Powiązano walidację oczekujących losowań z opisem operacji używanym przez wykonawcę. Odczyt sprawdza także referencje w aktywnym spotkaniu, reakcji i planach oraz talię zaklęć. Macierz porównała 2640 kroków partii, 651 odpowiedzi na decyzje i reakcje oraz 153 wystąpienia opublikowanych efektów. Próby uzupełniające pokryły wszystkie rodzaje decyzji, kości i doboru w rozpoczętej partii. Po restarcie .NET odtworzył kolejność kart po przetasowaniu oraz kolejne rzuty i skutki.
- Migracja zachowuje tożsamość grup w kopiach katalogu i rozróżnia niezależne grupy noszące ten sam klucz. Zweryfikowano wszystkie wersje w kopii, ponowny import kart i plansz, odczyt po migracji oraz wyszukiwanie i kopiowanie identyfikatorów w Chromium. Standardowy eksport przeniósł UUID do gry. Kopia równoważnej publikacji przyjęła zapis, a zmiana reguły i wycofanie karty spowodowały odmowę wczytania.
- Przeszły kontrola banku, zwykły eksport, regresje etapu 5 i Dolnego Kręgu, kompilacja Windows x64, start Godota i odczyt MCP. Partia z paczki opublikowanej w Chromium wznowiła oczekujący rzut po restarcie Godota w 640 × 480. Logi są w `.cache/checks/stage6/6a/`. Zamknięto wszystkie pozycje 6A. Dalsze podetapy i końcowy odbiór manualny etapu 6 pozostają w planie. [Wyniki techniczne](ETAP_6.md#wyniki-techniczne-6a) · [Checklista](PLAN.md#6-stan-rozgrywki-tryb-deweloperski-oraz-zapis-i-wznawianie-partii)

## 29 listopada 2026 — zamknięcie 6B

- Zmiany stanu i ekwipunku odświeżają dostępne trasy oraz odpowiedzi. Próby potwierdziły utratę premii od przedmiotu, odmowę edycji unieważniającej obowiązkową wymianę i zmianę dostępności kontry w trakcie reakcji. Po zapisie odtworzono dalszą reakcję i badanie pola poza turą.
- Porównano 763 skutki losowania standardowego i wskazanego w DEV. Osobno sprawdzono dobór z recyklingu po zapisie oraz wybór postaci i pierwszego gracza w Godocie. Próba z dwiema planszami z edytora potwierdziła przeniesienie w obu trybach.
- W X11 sprawdzono niezależność preferencji, otwarcie opcji klawiaturą, prywatność reakcji, kopiowanie UUID i restart oraz dodanie i usunięcie wybranej karty w ekwipunku. Skorygowano podgląd karty nachodzący na przyciski. Zweryfikowano interfejs w 640 × 480 i 1200 × 760 oraz modal przy ustawieniu skali HUD na 150% w małym oknie.
- Przeszły Chromium i zwykła publikacja na kopii, regresje katalogu i silnika, kompilacja Windows x64, start Godota i odczyt scen przez MCP. Zamknięto pozycje 6B. Dalsze podetapy i końcowy odbiór manualny etapu 6 pozostają w planie. [Wyniki techniczne](ETAP_6.md#wyniki-techniczne-6b) · [Checklista](PLAN.md#6-stan-rozgrywki-tryb-deweloperski-oraz-zapis-i-wznawianie-partii)

## 29 listopada 2026 — zamknięcie 6C

- Na świeżym eksporcie i osobnej paczce próbnej porównano 4093 wznowienia z przebiegiem bez cofania. Przy standardowych losowaniach porównano dodatkowe 625 migawek. Sprawdzono wspólny wpis zapłaty i nagrody, brak wpisu po odrzuconej edycji DEV, osobne granice relokacji oraz dalszy przebieg reakcji na zaklęcie.
- Próby Godota w 640 × 480 i 1200 × 760 potwierdziły cofanie czterech odrębnych kroków, wybór innej gałęzi, obsługę myszy i klawiatury oraz dostępność dziennika po wyłączeniu DEV. Zapisano historyczny dobór podczas dalszej gry i wczytano go z listy. Ponowne rozpatrzenie karty przyznało nagrodę raz i odtworzyło decyzję.
- Przeszły regresje katalogu, etapu 5 i Dolnego Kręgu, kontrola architektury, start Godota, odczyt przez MCP i kompilacja Windows x64. Zamknięto pozycje 6C. Podetapy 6D, 6E i końcowy odbiór manualny etapu 6 pozostają w planie. [Wyniki techniczne](ETAP_6.md#wyniki-techniczne-6c) · [Checklista](PLAN.md#6-stan-rozgrywki-tryb-deweloperski-oraz-zapis-i-wznawianie-partii)

## 29 listopada 2026 — zamknięcie 6D

- Udostępniono istniejące menu rozgrywki z modali kości i doboru. Zrzuty ujawniły przycięte potwierdzenie po dodaniu przycisku w stopce. Po przeniesieniu „Menu” do nagłówka zweryfikowano pełne przyciski w 640 × 480 i 1200 × 760. W dziesięciu stanach sprawdzono anulowanie, wyjście bez zapisu, wyjście z zapisem i kontynuację po restarcie. Osobno powtórzono zapis reakcji i partii zakończonej.
- Sprawdzono błędy wersji, sumy kontrolnej i publikacji, zachowanie poprzedniego pliku po nieudanym nadpisaniu oraz usunięcie pliku tymczasowego. F9 zachowało bieżącą sesję, gdy zapis uszkodzono po otwarciu potwierdzenia. Ponowiono próby rotacji, wyłączenia automatycznego zapisu i listy grupującej dwie partie o tej samej nazwie.
- Przeszły zwykły eksport na kopii, regresje katalogu i silnika, kontrola architektury, kompilacja Windows x64, import, start Godota oraz odczyt obu scen przez MCP. Zamknięto pozycje 6D. Podetap 6E i końcowy odbiór manualny właściciela pozostają otwarte. [Wyniki techniczne](ETAP_6.md#wyniki-techniczne-6d) · [Checklista](PLAN.md#6-stan-rozgrywki-tryb-deweloperski-oraz-zapis-i-wznawianie-partii)

## 29 listopada 2026 — zamknięcie 6E

- Porównano 5280 kroków odtworzenia, 4093 wznowienia od wpisów dziennika i 625 migawek przy standardowych losowaniach. Przeszły migracja i eksport kopii SQLite, próby Chromium, odczyt opublikowanej paczki przez grę, kontrola banku oraz regresje etapu 5 i Dolnego Kręgu. Poprawiono próby wyboru po odświeżeniu edytora, geometrię próbnego pola i oczekiwania testu ustawień. [Raport techniczny](ETAP_6.md#wyniki-techniczne-6e)
- Próby Godota sprawdziły wyjście i wznowienie w dziesięciu fazach oraz oddzielnie podczas reakcji i po wyniku. W oknach 640 × 480 i 1200 × 760 potwierdzono przewijanie dziennika i fokus. W małym oknie sprawdzono nazwę 24-znakową, blokadę kliknięcia pod modalem, skalę 150%, sześć miejsc i przewijanie ekwipunku. Przeszły kompilacje Linuksa i Windowsa, import, start Godota i odczyt sceny przez MCP.
- Zmierzono czas, alokacje, stertę i pamięć procesu dla 360 tur z historią wyłączoną, przed limitem oraz podczas wypierania. Zamknięto 6E i uzupełniono scenariusze, a końcowy odbiór manualny etapu 6 pozostaje do wykonania przez właściciela. [Pomiar](ETAP_6.md#pomiary-historii-dev) · [Scenariusze](ETAP_6.md#scenariusze-końcowego-odbioru-właściciela)
