# Etap 6 — stan rozgrywki, tryb deweloperski oraz zapis i wznawianie partii

[Checklista](PLAN.md#6-stan-rozgrywki-tryb-deweloperski-oraz-zapis-i-wznawianie-partii) · [Zasady projektu](../AGENTS.md#wspólny-rozwój-edytora-gry-i-trybu-deweloperskiego)

## Punkt wyjścia

Przy zmianie funkcji wspólnie sprawdzamy edycję i publikację danych, wykonanie i prezentację w grze, kontrolę DEV oraz odtworzenie rozpoczętej mechaniki. Obowiązującym źródłem zawartości pozostaje wersjonowany katalog edytora. [Publikacja](NARZEDZIA.md#publikacja-danych-partii-5a3)

- `LocalMatch` koordynuje turę, fazę, ruch, przekazanie kontroli i kontynuacje. `MatchPlayers` przechowuje stan postaci, wyposażenie, aktywacje i statusy. `FieldEncounters` ma karty na polach, kolejkę spotkania i zbiór właśnie dobranych kart. `MatchSpells` ma ręce, stan reakcji i obrony. `MatchDeck`, `MatchPlans`, `MatchCombat`, `MatchDice` i `MatchEvents` przechowują odpowiednio stosy, plany, ostatnie rozstrzygnięcia oraz dziennik. [Podział odpowiedzialności](ROZGRYWKA.md#odpowiedzialności-komponentów-silnika)
- Przed 6A `EffectSequence` przechowywał delegat zakończenia obok stosu ramek i oczekującego wyboru. W `LocalMatch` osobny delegat odkładał instrukcję pola do rozpatrzenia kart. Efekty wykonawcze mogą odwoływać się do konkretnego egzemplarza karty użytego w zaklęciu, na polu lub w walce.
- `LocalMatchCatalog` losuje pierwszego gracza. `NewGameDraft` losuje wśród dostępnych postaci w konfiguracji. `MatchDeck` tasuje przy starcie i recyklingu, a następnie dobiera z kolejki. `MatchSpells` losuje zaklęcie z ręki drugiej postaci. `MatchDice` dostarcza wyniki dla ruchu, walki, obrony, prób postaci i tabel. Przed 6A losowania korzystały z generatora platformy.
- `MatchEvents` emituje zdarzenia semantyczne. Niektóre powstają przed instalacją następnej fazy lub ramki. Samo przechwycenie stanu podczas wywołania `Add` pozostawiłoby utraconą resztę operacji. `LocalMatchSession` nadzoruje perspektywę i automatyczne kroki, a widoki prezentują dziennik, modal decyzji, zasłonę i animacje. [Sceny i komponenty](OPRAWA.md#katalog-komponentów)
- SQLite przechowuje wersje kart, plansz, przypisań, grup i podpisów. Bank definicji jest ładowany z danych narzędzi. Publikacja filtruje zawartość według ocen i kompiluje parametry oraz powiązania oparte na istniejących ID.
- Instrukcje podstawki, Jaskini, Grodu, Labiryntu Magów i Krypty Upiorów oraz tabele są opisane z odwołaniami do stron i wyników lokalnego OCR. Plan zachowuje przygotowanie talii, dobór do wymaganej liczby, kolejność spotkań, osobne próby kości, warunki wejścia i reakcje. Rozbudowa zasad zawartości jest przedmiotem etapu 8. [Instrukcje i opracowanie zasad](ZASADY_ZRODLOWE.md)

## 6A — wspólny stan i tożsamość zawartości

1. Zastąpić przechowywane delegaty typowanymi kontynuacjami, zachowując kolejność zakończenia spotkania, badania pola i dotarcia. Nawias wywołań z bieżącej akcji rozbić tam, gdzie potrzebny jest trwały punkt wznowienia.
2. Dodać jawny model stanu właścicieli. Utrwalać identyfikatory definicji oraz osobno identyfikatory żywych instancji. Podczas odtwarzania załadować obiekty raz i ponownie połączyć ich referencje w rękach, polach, planach, decyzjach i efektach. Przechować dynamikę efektów i odwołania do katalogowych definicji oraz stan postaci, ruchu, kolejek, progresu, walki, reakcji, planowania, sterowania i dziennika. Zweryfikować zależności przed udostępnieniem nowego silnika.
3. Ustalić deterministyczne źródło losowości partii z zapisywalnym stanem. Zachować osobny adapter kontrolowanych prób. Przejść tę samą sekwencję po restarcie, porównać kolejność talii, wartości kolejnych kości oraz efekty.
4. Nadać UUID samodzielnym definicjom zarządzanym przez edytor, z zachowaniem kluczy powiązań. Uwzględnić karty, postacie, piony, plansze, pola, mechaniki, warunki, grupy i pozostałe samodzielnie zarządzane definicje. Zweryfikować dziedziczenie tożsamości pomiędzy wersjami i przy imporcie aktualizacji, a także unikalność nowych definicji. Dodać wyszukiwanie i skok do definicji, kopiowanie, migrację i przeniesienie w zwykłej paczce.
5. Wersjonować stan i powiązać go ze zgodną publikacją oraz ustawieniami rozgrywki. Przetestować edycję, zmianę oceny, ponowny import, kopiowanie wersji, ponowną migrację, wycofanie i zmianę opublikowanej definicji.

## 6B — kontekstowy tryb deweloperski

1. Dodać przełącznik obok menu partii, wskaźnik „TRYB DEV” i trzy niezależne preferencje. Rozszerzyć szczegóły o wyświetlenie i kopiowanie UUID. Osobno sprawdzić restore i restart, adresata decyzji oraz przywrócenie normalnej perspektywy po wyłączeniu ujawniania.
2. Przed każdą operacją losową przekazać jej semantyczny opis i wyniki legalne w danym momencie. Przechować decyzję wraz z ramką, wznowić przez wykonawcę operacji i zaoferować „Losuj normalnie”. Pogrupować rzeczywiste operacje wielokościowe i wielokartowe. Kartę wskazywać we właściwym źródle z zachowaniem liczności i kolejności. Sprawdzić wybór konkretnej karty oraz zgodność skutków naturalnego i wymuszonego wyniku.
3. Dodać walidowane intencje dla postaci, stanów, wyposażenia, zaklęć, pola i przeniesienia do właścicieli stanu. Zweryfikować zależności od przedmiotu po jego usunięciu, zmianę aktualnie legalnych opcji, edycję w trakcie decyzji i przemieszczenie między planszami. Wykorzystać istniejące panele, modale i katalog wyboru kart. Każdą zmianę stanu odnotować w istniejącym dzienniku.

## 6C — dziennik i cofanie

Związać semantyczny krok z zapisywalną kontynuacją w chwili publikacji wpisu. Powiązać migawkę z pozycją we wspólnym dzienniku. Historia DEV korzysta z konfiguracji technicznej z domyślnym budżetem 128 MB. Sprawdzić pomijanie nadmiarowej migawki, usuwanie najstarszych, zwalnianie po dezaktywacji, dostępność zwykłych wpisów i brak kosztu migawek przy wyłączonej funkcji. Prawy przycisk otwiera przywrócenie lub zapis historyczny. Wznowienie usuwa nowsze zdarzenia i migawki, odświeża perspektywę i resetuje przejściowy stan prezentacji. Porównać migawki przy rzucie, ruchu, doborze i zmianie statystyki w jednej sekwencji oraz rozegrać dalsze kroki na dwa sposoby.

## 6D — trwałe zapisy

Przedstawić metadane bez odtwarzania silnika. Wspólny format przechowuje stan i dziennik do punktu zapisu. Tożsamość partii zachowuje się po wczytaniu. Zapis instalować atomowo, a przy błędzie zachować poprzedni plik. Przed podmianą działającej sesji sprawdzić wersje, dane oraz kompletność i przygotować nowy stan. Dodać nowy i nadpisywany zapis ręczny, nazwany zapis historyczny, szybki zapis i potwierdzane szybkie wczytanie w centralnym systemie klawiszy. Domyślnie automatyczny zapis następuje po turze z rotacją pięciu zapisów na partię. Dodać preferencje częstotliwości i retencji, obsługę błędów, zapis przy wyjściu oraz grupowaną listę z zarządzaniem i opcją „Kontynuuj”. Sprawdzić restart, zakończone partie oraz wybór najnowszego poprawnego zapisu mimo nowszych błędnych plików.

## 6E — weryfikacja i przygotowanie odbioru

- Próby .NET mają porównać stan i dalsze wykonanie przed i po odtworzeniu w trakcie walki, sekwencji warunków, reakcji poza turą, wyboru celu i oczekującego losowania. Każda próba zaczyna się od zwykłego wejścia silnika.
- Próby edytora i publikacji obejmą wszystkie wersje danych, migrację bez zmian treści i powiązań, ponowny odczyt w przeglądarce oraz odczyt UUID z zwykłego eksportu w grze.
- Próby Godota obejmą modal, fokus, skróty, listę zapisów, zasłonę, perspektywę, zachowanie po błędach i ponowne uruchomienie z tym samym profilem. Sprawdzić małe okno, długie nazwy, przewijanie i blokadę interakcji pod modalem.
- Porównać koszt tworzenia i odtworzenia oraz pamięć z historią przed limitem, po przekroczeniu limitu i po wyłączeniu. Próba obciążeniowa ma uwzględniać większą liczbę uczestników, kart i długi przebieg. Rozdzielić rozmiar danych od zmierzonej pamięci procesu i raportowanych alokacji.
- Uruchomić istniejące regresje edytora, publikacji, banku, silnika, widoku partii, ustawień i sterowania. Kierować się [skillem środowiska](../.agents/skills/magiczny-miecz-environment/SKILL.md) i [skillem Godota](../.agents/skills/magiczny-miecz-godot/SKILL.md).
- Udokumentować wyniki i otwarte problemy oraz przygotować scenariusze ręcznego odbioru. Odbiór i jego dokumentacja należą do właściciela.

## Stan implementacji

### Migawka i publikacja

`MatchSnapshot` zapisuje stan domenowy w wersjonowanym JSON-ie. Zawiera skład, pierwszego gracza, koordynator tury, efekty, decyzje, plany, stan właścicieli oraz generator SplitMix64. Żywe instancje dobranych kart mają osobną tabelę z kluczem instancji. Ekwipunek, stosy, ręce, plany i efekty odzyskują właściwe referencje. Konfiguracja i opisy definicji pochodzą z publikacji. Rozpoczęte efekty zachowują parametry potrzebne do wznowienia. Kolory, oglądający gracz i czas partii należą do trwałego zapisu sesji. Odtwarzanie buduje nowy silnik i przyłącza stan właścicieli z pominięciem zwykłej inicjalizacji talii i rozdania startowego. [Kod formatu](../game/scripts/Gameplay/MatchSnapshot.cs) · [Próba odtworzenia](../tests/LocalMatchChecks/SnapshotChecks.cs)

Skrót SHA-256 powstaje z wersji formatu paczki, `setup`, podpisów wariantów i UUID definicji. Uwzględnia kolejność elementów tablic i pomija kolejność kluczy obiektów oraz techniczną rewizję eksportu. Ścieżki publikowanych grafik odzwierciedlają zmianę zasobu w standardowym eksporcie. Test zmienił parametr pola i potwierdził odrzucenie zapisu. Oddzielna zmiana samej rewizji przeszła odczyt.

SQLite w schemacie 11 przypisuje tożsamość definicjom kart, rewersów, pionów, plansz i pól. Rejestr zachowuje mapowanie kluczy źródłowych także po wymianie importu. Grupa dostaje UUID przy zapisie, a kopia wersji zachowuje tożsamości. Bank mechanik i warunków nadaje deterministyczne UUID od kluczy definicji. Dla już przypisanego UUID migracja zachowuje wartość. Wyszukiwarka edytora działa w wybranej wersji. Na kopii głównej wersji porównano publikację po usunięciu samych nowych metadanych i uzyskano zgodność wcześniejszej zawartości. [Utrzymanie tożsamości](NARZEDZIA.md#tożsamość-definicji)

Przy odczycie silnik sprawdza powiązanie oczekujących kości i doboru z następną ramką albo reakcją na zaklęcie. Używa tych samych danych operacji co przy jej wykonywaniu. Sprawdza również m.in. kolejkę aktywnego spotkania, właścicieli decyzji, źródło planu, cel zaklęcia, prywatne ręce i zgodność talii zaklęć z publikacją.

### Wyniki techniczne 6A

| Kryterium | Wynik |
| --- | --- |
| Ramki i typowane kontynuacje | Zapis i ponowny odczyt zachowały wszystkie 153 wystąpienia efektów w aktualnej publikacji, w tym gałęzie i zagnieżdżenia. W 12 przebiegach porównano 2640 kroków oraz 651 odpowiedzi na decyzje i reakcje w zwykłej partii i po wczytaniu. Uzupełniające kompozycje objęły wszystkie rodzaje decyzji oraz wszystkie operacje kości i doboru wykonywane po rozpoczęciu partii. Każdy typ jest wymagany przez próbę `--snapshot-matrix game/assets/match_catalog.json`. |
| Stan właścicieli i referencje | Próby porównały skutki, adresatów, pozostałe efekty, kolejność wpisów i stan egzemplarzy m.in. po reakcji, walce grupowej, przeniesieniu, odrzuceniu wyposażenia i wyborze zaklęcia. Zmiana typu lub parametrów żądania, niespójna kolejka, błędny adresat, obca talia i niepoprawna instancja powodują odrzucenie migawki przed wznowieniem. |
| Losowość po restarcie | `--snapshot-process KATALOG record` zapisuje stan przed recyklingiem zaklęć. `--snapshot-process KATALOG resume` w drugim procesie odtwarza kolejność, wyniki kości, statystyki i dziennik aż do identycznej migawki końcowej. |
| Wersjonowanie i publikacja | `--snapshot-publication KATALOG_EKSPORTÓW` wczytało zapis w ponownej publikacji oraz w kopii wersji o tej samej zawartości. Publikacje po edycji reguły i wycofaniu karty odrzuciły ten zapis. Partia rozpoczęta na wcześniejszej paczce wykonała oczekujący rzut. |
| Trwałość UUID | Na kopiach SQLite porównano wszystkie rekordy wersji, oceny, powiązania, przypisania i OCR przed i po migracji oraz po ponownym otwarciu. Dwukrotny import kart i plansz zachował UUID rekordów istniejących. Zweryfikowano duplikaty UUID, zmianę nazwy i oceny, wycofanie z publikacji, kopiowanie oraz odrębność dwóch niezależnych grup o tym samym kluczu. |
| Edytor i gra | Chromium przeszło po wynikach UUID, skopiowało identyfikatory i użyło „Eksportuj do Godota” na kopii katalogu. Porównano wszystkie UUID opublikowanych definicji z paczką. Godot uruchomił partię z tej paczki i odtworzył oczekujący rzut po restarcie procesu. |

Logi z prób 6A są w `.cache/checks/stage6/6a/`. [Wykonanie prób](../tests/LocalMatchChecks/SnapshotMatrixChecks.cs) · [Eksport i migracja](../tests/check_catalog_export.py) · [Chromium](../tests/check_catalog_identity.cjs)

### Narzędzia i historia DEV

Przyciski DEV i „Opcje DEV” działają w istniejącym nagłówku partii. `user://settings.cfg` przechowuje aktywację, przechwytywanie, jawność i pomijanie zasłony w sekcji `[match]`. Sesja pozostawia decyzje właściwemu graczowi i oznacza partię po użyciu DEV. Dolny panel szczegółów pokazuje UUID postaci, pionka, karty lub pola. Modale losowości przyjmują pojedyncze i wielokrotne wyniki kości, kolejność dostępnych kart lub standardowy wynik. Przy włączonym przechwytywaniu DEV można wybrać wynik losowania postaci, pierwszego gracza i rozdania startowego. Przygotowanie składu odbywa się jeszcze przed rozpoczęciem partii. Po jej rozpoczęciu wybór pierwszego gracza i rozdanie mają normalne, zapisywalne kontynuacje. Dobór uruchamiany przez pole, efekt dobrania zaklęcia, kradzież zaklęcia i uzupełnianie rezerwy w trakcie partii korzystają z ich zwykłych źródeł. Silnik tasuje całą talię, a okno DEV pozwala wskazać karty w momencie doboru. Kontekst zawiera adresata i dostępne źródło, a zapis obejmuje operację oczekującą na wynik.

Panel graczy udostępnia statystyki, charakter i stany z aktualnie załadowanych definicji. Ekwipunek i pole pozwalają pobrać kartę ze źródła, utworzyć kopię i usunąć zaznaczony egzemplarz. Silnik sprawdza pojemność ręki, ograniczenie towarzyszy i związki z oczekującą decyzją. Przeniesienie bez badania może dotyczyć także gracza poza turą, jeśli jego pozycja nie należy wtedy do rozpatrywanego spotkania. Badanie po przeniesieniu używa normalnej ścieżki pola. Jeśli postać jest poza swoją turą, silnik zachowuje wcześniejszą turę i przywraca ją po rozpatrzeniu pola. Migawka podczas takiej decyzji obejmuje obie części stanu. Silnik dopuszcza edycję niezwiązanego ekwipunku i pól podczas reakcji na zaklęcie.

Edycja przelicza trasy oczekujące po rzucie. Odebranie wyposażenia usuwa związany z nim bonus i dostęp do przejścia wymagającego tego przedmiotu. Zmiana charakteru, statystyk lub stanu odświeża legalne odpowiedzi. Silnik odrzuca edycję, która odebrałaby wszystkie odpowiedzi wymaganej decyzji. Podczas reakcji zmiana ograniczenia użycia zaklęć aktualizuje możliwość kontry i zachowuje dotychczasowego adresata. Po przywróceniu stanu obowiązuje bieżące ustawienie przechwytywania.

Rejestrowane granice mają oznaczenie strzałką w zwykłym dzienniku. Zapłata i nagroda niepodzielnej wymiany mają wspólny wpis z czytelnymi zmianami składowymi. Ruch, rzut, dobranie i zmiana statystyki w odrębnej ramce zachowują własne momenty. Podobnie działają przekazanie tury, anulowanie planu i wykonanie jego zapisanej kontynuacji. Prawy przycisk otwiera cofnięcie lub zapis historyczny. `MatchHistory` kompresuje migawkę bez dziennika, przechowuje pozycję w jednej historii i dołącza jej prefiks przy cofnięciu lub tworzeniu zapisu. Budżet określa `[match_history]` i `budget_mib` w [pliku technicznym](../game/technical.cfg). Domyślnie jest to 128 MiB, zakres poprawnych wartości wynosi 1–4096 MiB, a brak lub błędna wartość przywraca ustawienie domyślne. Przy eksporcie PCK plik techniczny można dołączyć filtrem zasobów. Rozliczanie obejmuje długość skompresowanej tablicy oraz szacunek kosztu wpisu, węzła i wyrównania. Przekroczenie usuwa najstarsze migawki, a pojedynczy zbyt duży wpis jest pomijany. Dezaktywacja czyści bufor. [Kod historii](../game/scripts/Presentation/MatchHistory.cs)

Migawka zapamiętuje rozpoczęte wykonywanie planów otwarcia tury. Jeżeli zaplanowane zaklęcie oddaje kontrolę reagującemu, przywrócenie wpisu zagrania kończy rozliczanie planów otwarcia przed reakcją. Anulowanie kolejnego planu zachowuje miejsce w dzienniku i prywatność. Przy odczycie starszej migawki bez nowego pola silnik przyjmuje, że wykonywanie planów jeszcze się nie rozpoczęło.

### Trwałe zapisy

W `user://saves` każdy plik `*.mmsave` ma nagłówek z wersją kontenera, długością metadanych, metadanymi JSON oraz migawką. Nagłówek obejmuje m.in. tożsamość i nazwę partii, uczestników i postacie, datę, czas, rundę, dodatki, obraz aktualnej planszy, typ zapisu, znacznik DEV, kolory oraz kontrolną sumę stanu. Lista czyta nagłówki. „Kontynuuj” sprawdza kandydatów od najnowszego, a po błędzie sprawdza kolejnego. Przed wczytaniem nowy silnik przechodzi odczyt i walidację. Zapis używa pliku tymczasowego w katalogu docelowym, sprawdzonego zapisu na dysk i atomowej podmiany nazwy. [Przechowywanie](../game/scripts/Presentation/MatchSaveStore.cs) · [Nawigacja](../game/scripts/UI/MenuNavigation.cs)

Menu partii obsługuje nowy zapis, potwierdzane nadpisanie i zapis przed opuszczeniem. Zakładka „Sterowanie” zawiera konfigurowalne F5 i F9. „Rozgrywka” udostępnia przełącznik automatycznego zapisu, częstotliwość i retencję. Domyślne wartości to każda zakończona tura i pięć plików na partię. Wczytanie standardowe lub szybkie zachowuje tożsamość partii i odtwarza zwykły dziennik. Historia migawek DEV rozpoczyna się od stanu wczytanej partii.

Przy wyborze „Kontynuuj” menu otwiera przygotowaną sesję z pierwszego poprawnego zapisu. Menu rozgrywki jest dostępne także z zasłony przekazania i nagłówków modali kości i doboru. Otworzenie go w trakcie losowania wstrzymuje decyzję. Po powrocie do gry modal otwiera się ponownie. Po zapisie i restarcie gra wznawia operację u tego samego gracza. Anulowanie wyjścia przywraca poprzedni fokus po zamknięciu menu rozgrywki.

Potwierdzenie zwykłego, szybkiego i automatycznego zapisu wyświetla się na dole planszy lub zasłony. Cofnięcie usuwa potwierdzenie wyświetlone w poprzednim przebiegu. [Układ ekranu partii](OPRAWA.md#ekran-partii-lokalnej-w-5b)

## Status techniczny i pozostałe kryteria

| Podetap | Status i pozostałe kryteria |
| --- | --- |
| 6A | Zakończono. [Wyniki techniczne 6A](#wyniki-techniczne-6a) |
| 6B | Zakończono. [Wyniki techniczne 6B](#wyniki-techniczne-6b) |
| 6C | Zakończono. [Wyniki techniczne 6C](#wyniki-techniczne-6c) |
| 6D | Zakończono. [Wyniki techniczne 6D](#wyniki-techniczne-6d) |
| 6E | Zakończono. [Wyniki techniczne 6E](#wyniki-techniczne-6e) |

[Końcowy odbiór manualny właściciela](#scenariusze-końcowego-odbioru-właściciela) pozostaje otwarty.

## Próby techniczne

### Wyniki techniczne 6E

| Kryterium | Próba i wynik |
| --- | --- |
| Odtworzenie rozgrywki | Macierz z wejścia `CreateMatch` porównała 5280 kroków i 675 odpowiedzi na decyzje lub reakcje na zwykłym eksporcie i osobnej kompozycji `journal`. Sprawdziła 4093 wznowienia od wpisu i 1303 porównania wyniku zwykłego z wybranym w DEV. Sprawdzono walkę, zagnieżdżony wybór z warunkami spełnionym i niespełnionym, reakcję poza turą, wybór celu oraz oczekujące kości i dobór. Osobna próba standardowych losowań odtworzyła 625 wpisów. W dwóch procesach potwierdzono tę samą kolejność kart po recyklingu, dalsze rzuty, skutki i dziennik. |
| Migracja i droga z edytora do gry | Próba eksportu objęła wszystkie wersje kopii SQLite, migrację 10 → 11, porównanie treści i odwołań po ponownym otwarciu, powtórzony import oraz wycofanie rekordu. Chromium odczytało i kopiowało UUID, potwierdziło zachowanie identyfikatora po zmianie nazwy grupy w kopii wersji i wykonało zwykłą publikację. Silnik wczytał jej paczkę, a Godot odczytał i skopiował UUID pionka oraz wznowił z niej zapis oczekujących kości. |
| Regresje edytora i silnika | Przeszły publikacja planszy, trasy, decyzje, warunki pól, grupy przeciwników i wykonanie odpowiadających im paczek. Przeszły kontrola architektury i dwie kompozycje banku, katalog testowy etapu 5, Dolny Krąg, skład, sterowanie oraz próby zgodności i błędów zapisu. |
| Regresje interfejsu | Sprawdzono wyjście i wznowienie w dziesięciu fazach, menu i listę zapisów, F5 i F9, rotację, zarządzanie plikami, zasłonę, prywatność i preferencje. Lista odrzuciła zapis z niezgodnej publikacji. Modal kości zablokował kliknięcie przycisku opcji DEV i zachował fokus. Po zamknięciu modala ten sam klik otworzył opcje. W 640 × 480 nazwa 24-znakowa była czytelna w modalu, a pełne przyciski mieściły się w oknie. Sprawdzono sześć miejsc, przewijanie ekwipunku klawiaturą, dobór karty przy skali 150%, przeniesienie między dwiema planszami oraz przewijanie do wpisu i fokus po cofnięciu w 640 × 480 i 1200 × 760. Przeszła próba ustawień wyświetlania i odczytu po restarcie. |
| Kompilacja i start | Przeszły kompilacje `linux-x64` i `win-x64`, import i start Godota z `BOOTSTRAP_READY`. MCP odczytał scenę startową z `backend=editor`. Okno testowe X11 korzystało z renderowania programowego, a próba ustawień zgłosiła `VSYNC_DRIVER_LIMIT`. |

Regresja grup czeka teraz na wczytanie mechanik przed rozwinięciem formularza. Test warunków pola podaje geometrię syntetycznej drugiej planszy, wymaganą przy ładowaniu. Próba ustawień uwzględnia akcje zapisu w menu, trzy zakładki opcji i możliwość rozpoczęcia gry po uzupełnieniu składu.

Logi i zrzuty zapisano w `.cache/checks/stage6/6e/`. [Macierz stanu](../tests/LocalMatchChecks/SnapshotMatrixChecks.cs) · [Regresja eksportu](../tests/check_catalog_export.py) · [Próby okna i zapisu](../tests/MenuChecks/match_saves.gd) · [Ustawienia wyświetlania](../tests/DisplayChecks/display.gd)

#### Pomiary historii DEV

`dotnet run --configuration Release --project tests/LocalMatchChecks -- --measure-history` porównuje trzy przebiegi z tym samym składem i ziarnem generatora po rozgrzewce. Sześciu graczy rozgrywa 360 tur. Talia ma 600 egzemplarzy Zdarzeń i 192 egzemplarze Zaklęć, z czego gracze dostają po 24 zaklęcia na starcie. Każdy przebieg daje 2102 kroki i ten sam stan końcowy wraz z dziennikiem. Próg obniżono do 1 MiB w próbie przekroczenia limitu, aby porównać taki sam przebieg z limitem domyślnym 128 MiB.

| Tryb | Zachowane migawki | Rozmiar rozliczony | Czas i alokacje przebiegu | Odtworzenie 16 stanów | Sterta po GC przed → po → po wyczyszczeniu | Pamięć rezydentna procesu przed → po → po wyczyszczeniu |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Historia wyłączona | 0 / 2102 | 0 B | 5,1 ms · 3,5 MiB | — | 6,84 → 7,15 → 7,15 MiB | 97,23 → 97,32 → 97,33 MiB |
| Historia, limit 128 MiB | 2102 / 2102 | 8 198 548 B | 1146,0 ms · 210,6 MiB | 214,9 ms · 60,3 MiB | 7,33 → 15,92 → 9,15 MiB | 97,33 → 107,48 → 108,71 MiB |
| Historia, wyparcie przy 1 MiB | 268 / 2102 | 1 044 762 B | 798,0 ms · 211,0 MiB | 172,2 ms · 58,9 MiB | 10,39 → 12,21 → 11,22 MiB | 110,58 → 111,02 → 106,86 MiB |

Rozliczony rozmiar obejmuje skompresowane dane i szacowany koszt wpisu. Alokacje to suma przydziałów wątku w danej operacji. Pamięć rezydentna obejmuje cały proces i zależy od ponownego użycia pamięci przez .NET, więc może rosnąć także po zwolnieniu bufora. Po wyłączeniu historii rozliczony bufor ma 0 B. Próba z limitem 1 B potwierdza pominięcie pojedynczej zbyt dużej migawki. Surowe wyniki są w `.cache/checks/stage6/6e/performance.log`. [Pomiar](../tests/LocalMatchChecks/SnapshotChecks.cs) · [Bufor historii](../game/scripts/Presentation/MatchHistory.cs)

### Wyniki techniczne 6B

| Zakres | Sprawdzenie |
| --- | --- |
| Przełączanie i prywatność | Godot pokazał „TRYB DEV” i pozwolił otworzyć opcje klawiaturą. W trakcie reakcji sprawdzono ujawnienie cudzej ręki i prywatnego dziennika, ich ponowne ukrycie po wyłączeniu DEV, niezależne pomijanie zasłony i przechwytywanie. Po zapisie i restarcie pozostały właściwe preferencje i ten sam reagujący gracz. |
| Losowanie | Wybrano postać i pierwszego gracza w Godocie. Macierz na aktualnej publikacji porównała 763 skutki standardowych oraz ręcznie wybranych wyników, w tym wszystkich rodzajów kości, dobierania i kradzieży. Porównanie uwzględnia możliwość zachowania pozycji generatora po ręcznym wyborze. Osobna próba porównała dobór dwóch zaklęć z recyklingu i odtworzyła dalszy przebieg w nowym procesie. |
| Edycja i wznowienie | Próby silnika sprawdziły utratę premii od przedmiotu, przeliczenie trasy, atomową odmowę niedozwolonej edycji obowiązkowej decyzji i włączenie oraz wyłączenie kontry zmianą stanu gracza. Porównano dalszą reakcję i badanie pola poza turą po wczytaniu. Godot sprawdził pobranie karty i utworzenie kopii w ekwipunku, usunięcie wybranego egzemplarza oraz ruch z rozpatrywaniem i bez rozpatrywania między dwiema planszami. |
| Publikacja i interfejs | Chromium potwierdziło wyszukiwanie i kopiowanie UUID oraz standardową publikację na kopii bazy. W Godocie skopiowano UUID pionka i sprawdzono oba tryby przeniesienia na paczce opublikowanej przez usługi edytora. Sprawdzono widoki w X11 w 640 × 480 oraz 1200 × 760, w tym modale przy ustawieniu skali HUD na 150% w małym oknie. |
| Regresje | Przeszły kontrola architektury, regresje katalogu, etapu 5 i Dolnego Kręgu, kompilacja Windows x64, kompilacja, import i start Godota oraz odczyt obu zmienionych scen przez MCP. |

Logi i zrzuty są w `.cache/checks/stage6/6b/`. [Macierz silnika](../tests/LocalMatchChecks/SnapshotMatrixChecks.cs) · [Próba ustawień i reakcji](../tests/MenuChecks/match_reaction.gd) · [Próby kart i startu](../tests/MenuChecks/match_saves.gd)

### Wyniki techniczne 6C

| Zakres | Sprawdzenie |
| --- | --- |
| Publikacja i macierz | Standardowy eksport kopii katalogu dostarczył 39 kart i 14 pól. `--snapshot-matrix` porównało stan i dziennik po wznowieniu 2053 wpisów na tej paczce oraz 2040 na osobnej kompozycji przygotowanej przez `tests/prepare_match_result.py` w wariancie `journal`. Próba `--catalog` sprawdziła odczyt, ponowny zapis i wznowienie 625 wpisów przy standardowych losowaniach. |
| Granice operacji | Zapłata i nagroda wymiany miały wspólną migawkę, która zachowała obie zmiany. Odrzucona edycja DEV pozostawiła dziennik i stan bez zmian. Sprawdzono zapis zmian postaci i egzemplarzy kart, osobne wpisy zabrania karty, relokacji i nagrody po dotarciu oraz wznowienie zaplanowanego zaklęcia, anulowania kolejnego planu, przepuszczenia i kontry. |
| Bufor | Sprawdzono pominięcie pojedynczej migawki przekraczającej limit, wyparcie najstarszych wpisów według rozmiaru oraz zwolnienie bufora. Po wyłączeniu DEV i po ponownym włączeniu Godot nadal pokazywał wcześniejsze wpisy dziennika bez strzałek cofania. |
| Cofanie w Godocie | `match_saves.gd -- --journal` przeszło w trybie headless oraz w X11 przy 640 × 480 i 1200 × 760. Prawy przycisk i Shift+F10 otwierały akcje migawki. Cofnięcie przywracało planszę i wybór, usuwało późniejsze wpisy oraz umożliwiało rozegranie innej gałęzi. Próba zaplanowanej reakcji potwierdziła właściwego reagującego, prywatność anulowanego planu oraz wyczyszczenie starego potwierdzenia zapisu. |
| Zapis historyczny | Zapis rzutu zachował prefiks dziennika i osiem sztuk złota, gdy bieżący stan miał dziewięć. Osobno zapisano dobór po rozegraniu późniejszej decyzji i wczytano go z listy. Gra przywróciła kartę przed rozpatrzeniem spotkania, przyznała pierwszą nagrodę raz i ponownie udostępniła opcjonalny wybór. |
| Regresje | Przeszły eksport, kontrola architektury, próby etapu 5 i Dolnego Kręgu, kompilacja Windows x64, import i start Godota, odczyt sceny przez MCP oraz wznowienie oczekującego rzutu po restarcie. |

Logi i zrzuty są w `.cache/checks/stage6/6c/`. [Macierz](../tests/LocalMatchChecks/SnapshotMatrixChecks.cs) · [Próby stanu i atomowości](../tests/LocalMatchChecks/SnapshotChecks.cs) · [Cofanie i zapis w Godocie](../tests/MenuChecks/match_saves.gd)

### Wyniki techniczne 6D

| Zakres | Sprawdzenie |
| --- | --- |
| Wyjście i restart | Dziesięć par procesów Godota sprawdziło anulowanie wyjścia, zapis przy wyjściu, wyjście bez zapisu i kontynuację po restarcie. Próby objęły wybór pierwszego gracza, zasłonę przekazania, początek tury, oczekujące kości, wybór pola, badanie pola, oczekujący dobór karty, spotkanie, decyzję efektu i koniec tury. Oddzielne próby potwierdziły wznowienie reakcji u właściwego gracza oraz zapis i wczytanie wyniku. |
| Menu i skróty | Sprawdzono zakres przycisków modali kości i doboru w X11 przy 640 × 480 i 1200 × 760. Próba na nowym eksporcie potwierdziła ręczny, szybki i historyczny zapis oraz anulowanie F9. Uszkodzenie szybkiego zapisu już po otwarciu potwierdzenia wywołało komunikat i zachowało sesję. Po naprawieniu pliku ponowne F9 wznowiło stan. Po restarcie „Kontynuuj” pominęło celowo uszkodzony najnowszy plik. |
| Format i błędy | Próby .NET odrzuciły nieznaną wersję kontenera, nieznaną wersję stanu i zmieniony ładunek. Nieudane nadpisanie zachowało poprzedni plik bajt w bajt. Odrzucony zapis z nadmiernym nagłówkiem usunął plik tymczasowy. Równoważna publikacja przyjęła zapis, a zmieniona odmówiła. W Godocie lista pokazała metadane niezgodnego zapisu i zablokowała wczytanie. |
| Rotacja i zarządzanie | Domyślny limit pięciu zapisów sprawdzono w magazynie, a domyślną wartość, zmianę częstotliwości i limitu oraz wyłączenie zapisu przez ekran opcji. Rotacja zachowała zapisy drugiej partii oraz ręczny i szybki zapis. Interfejs rozdzielił dwie partie noszące tę samą nazwę. Przeszły zmiana nazwy, potwierdzane usunięcie i potwierdzane nadpisanie. |
| Regresje | Przeszły zwykła publikacja na kopii, regresje katalogu, etapu 5 i Dolnego Kręgu, kontrola architektury, kompilacja Windows x64, import i start Godota oraz odczyt obu modali z edytora przez MCP. |

Próby faz uruchamia `tests/MenuChecks/match_saves.gd` z parami `-- --exit-FAZA` i `-- --resume-FAZA`. Do każdej pary używa się osobnego profilu i tej samej paczki. Wariant `save-phases` skryptu `tests/prepare_match_result.py` tworzy paczkę próbną, w której ruch, badanie pola i rozpatrzenie karty są osobno dostępne. Logi i zrzuty są w `.cache/checks/stage6/6d/`. [Próby Godota](../tests/MenuChecks/match_saves.gd) · [Próby formatu](../tests/LocalMatchChecks/SnapshotChecks.cs)

### Próby wspólne etapu 6

- `dotnet run --project tests/LocalMatchChecks` obejmuje stan decyzji pola, współdzieloną walkę z dwiema kartami, kontrę poza turą, prywatność, plan po odtworzeniu instancji, niekompletny zapis, zmianę publikacji, odtworzenie oczekującego rzutu i doboru kart, edycję stanu oraz cofnięcie do odrębnych kroków. Oczekiwane znaczniki to `MATCH_SNAPSHOT_CHECKS_OK` i `LOCAL_MATCH_CHECKS_OK`. Regresje etapu 5, Dolnego Kręgu i zwykłej paczki korzystają z tych samych klas. [Próby](../tests/LocalMatchChecks/SnapshotChecks.cs)
- [Pomiary historii DEV](#pomiary-historii-dev) porównują przebieg bez historii, z domyślnym limitem oraz z wyparciem po przekroczeniu budżetu. Osobna próba z limitem 128 KiB sprawdza wyparcie najstarszych migawek, a limit 1 B sprawdza pominięcie zbyt dużego stanu.
- `tests/check_catalog_export.py` sprawdza kopię katalogu i publikację. `tests/check_mechanic_architecture.py` sprawdza migracje, edycję, zwykły eksport i regresję kompozycji. `tests/check_catalog_identity.cjs` w Chromium sprawdza unikalność UUID, wyszukiwanie postaci, pionka, planszy, pola i definicji banku, przejście do wyniku i kopiowanie.
- `tests/MenuChecks/match_saves.gd` uruchamia ekran zwykłej partii. Sprawdza przełącznik DEV i UUID, edycję złota, modal kości, zapis oczekującego rzutu, cofnięcie przez prawy przycisk dziennika i F5/F9. Zapis historyczny zawiera stan z ośmioma sztukami złota i dziennik kończący się na wybranym rzucie. W trakcie zapisu postać wciąż ma dziewięć sztuk złota. Oddzielny start z `-- --resume` w tym samym profilu sprawdza „Kontynuuj”, pominięcie uszkodzonego najnowszego pliku i odtworzenie modala. Przebieg `-- --manage` w tym samym profilu sprawdza zmianę nazwy i usunięcie. `-- --startup` w czystym profilu sprawdza wybór pierwszego gracza i przechwytywanie losowania postaci. Próba `-- --auto` potwierdza domyślną częstotliwość i retencję, zmianę obu wartości w opcjach, zachowanie szybkiego zapisu podczas rotacji i powrót do menu po zapisie przy wyjściu. Próba `-- --finished` sprawdza zapis i nadpisanie na ekranie wyniku, błąd przy wyjściu, wczytanie wyniku i wcześniejszej tury. Korzysta z pomocniczej paczki z `tests/prepare_match_result.py` bez trzeciego argumentu. Ścieżki zapisu, restartu, zarządzania, wyniku i przechwytywania na starcie przeszły w X11 przy 640 × 480. Rozmiar modali sprawdzono przez pozycję przycisków oraz zrzut. W tej konfiguracji sterownik zgłasza ograniczenie VSync. [Próba UI](../tests/MenuChecks/match_saves.gd)

- Dwukierunkowy ruch DEV między planszami sprawdzono w X11 przez `tests/MenuChecks/match_boards.gd -- --dev-move` na kopii z `tests/prepare_match_boards.py`. Pierwsze przeniesienie pozostawiło postać na polu z efektem przenoszącym, drugie rozpatrzyło pole drugiej planszy. Sprawdzono także aktywną zakładkę i liczniki postaci.

- Próba .NET z trzema graczami sprawdza odtworzenie przepuszczenia zaklęcia przy kolejnej reakcji i przed wykonaniem skutku po ostatniej reakcji. Porównuje stan i dziennik po powtórzeniu decyzji. Przebieg aktualnej paczki zarejestrował 625 wpisów i 625 migawek. [Próba silnika](../tests/LocalMatchChecks/SnapshotChecks.cs)
- Próba `tests/MenuChecks/match_reaction.gd` używa kopii z `tests/prepare_match_result.py` i wariantem `reaction`. Pierwszy proces z `-- --save-exit` sprawdza anulowanie wyjścia, powrót fokusu i zapis podczas reakcji. Drugi proces z `-- --resume` w tym samym profilu sprawdza „Kontynuuj”, akcję reagującego, zasłonę przy powrocie do rzucającego i wpis w dzienniku. W X11 oba przebiegi można wykonać z `--small`. [Próba Godota](../tests/MenuChecks/match_reaction.gd)

- Próba .NET wznawia plan zaklęcia, jego zagranie, anulowanie kolejnej akcji i planowaną kontrę. Porównuje stan po wznowieniu, kolejność wpisów i egzemplarze zużytych kart. Obejmuje starszy zapis bez nowego pola stanu. Wariant `planned-reaction` paczki próbnej i `match_reaction.gd -- --planned` sprawdzają w czystym profilu cofnięcie z menu dziennika, prywatność anulowanego planu oraz potwierdzenie zapisu na zasłonie i planszy. Przebiegi X11 w 640 × 480 i 1200 × 760 zwróciły `MATCH_PLANNED_REACTION_REWIND_OK`. Logi i zrzuty są w `.cache/checks/stage6/plan-reaction/`.

## Scenariusze końcowego odbioru właściciela

Użyj kopii katalogu i osobnego profilu gry. Opublikuj wybraną wersję przyciskiem „Eksportuj do Godota”. Do prób między planszami przygotuj paczkę z co najmniej dwiema planszami. Używaj tego samego profilu i paczki przy starcie i wznowieniu. W każdym scenariuszu zapisz wersję publikacji, rozmiar okna i wynik sprawdzenia.

1. W otwartej partii włącz i wyłącz DEV. Sprawdź oddzielnie jawność, zasłonę, decyzję innej osoby i powrót do prywatności. Zrestartuj grę i sprawdź preferencje.
2. Skopiuj UUID postaci, pionka, karty i pola, wyszukaj je w tej samej wersji edytora i przejdź do definicji. Zmień nazwę lub ocenę, zapisz, ponownie opublikuj i sprawdź tożsamość.
3. Rozpatrz pole, walkę i reakcję na zaklęcie z kontrolą kości. Wybierz kilka wyników i kilka kart w kolejności. Porównaj wykonanie z wynikiem standardowym.
4. Zmień zasoby, charakter i aktywny stan. Przenieś pionki w obrębie i między planszami. Rozpatrz pole po przeniesieniu. Dodaj kartę z talii i kopię do ekwipunku i na puste pole, następnie usuń wskazane egzemplarze.
5. W jednej sekwencji cofnij niezależnie rzut, ruch, dobór i zmianę statystyki. Zagraj od wybranego stanu inaczej. Zapisz historyczny wpis podczas dalszej gry i sprawdź, że bieżąca partia biegnie bez zmiany.
6. W trakcie decyzji, reakcji i losowania utwórz ręczny i szybki zapis. Sprawdź odmowę oraz akceptację nadpisania, potwierdzenie F9, rotację, opuszczenie z zapisem i bez zapisu oraz wznowienie po restarcie.
7. Wybierz wcześniejszy zapis z listy, zmień nazwę i usuń po potwierdzeniu. Sprawdź „Kontynuuj” po uszkodzeniu najnowszego pliku oraz odmowę wczytania po zmianie publikacji.
8. Powtórz zapis i cofanie w 640 × 480 oraz 1200 × 760, z nazwą gracza o długości 24 znaków i skalą HUD 150%. Przewiń do wpisu dziennika i otwórz akcje przez Shift+F10. Kliknij opcje DEV pod otwartym modalem kości. Oczekuj, że modal zachowa fokus, a przycisk zadziała po jego zamknięciu. Sprawdź, czy klawiatura dociera do wszystkich akcji i czy po anulowaniu fokus wraca do właściwej kontrolki.
