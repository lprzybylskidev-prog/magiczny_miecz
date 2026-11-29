# Oprawa audiowizualna i interfejs

Pierwsza grywalna wersja ma prosty interfejs i miejsca do podpięcia audio. Docelową oprawę rozwijamy w etapie 10. [Plan prac](PLAN.md)

## Motyw interfejsu, menu i okładki

Pierwsza wersja interfejsu będzie prosta i czytelna. Przyciski, panele, okna i czcionki będą korzystać ze wspólnego motywu w Godocie. Układ i logikę ekranów oddzielimy od stylu, żeby później można było centralnie zmienić obramowania, tekstury i kolory.

Menu startowe otwiera ustawienia „Nowej gry”. Miejsca dla dwóch do sześciu graczy mają własne kafle z typem uczestnika, przydzieloną kartą i akcjami. Układ ma do trzech miejsc w rzędzie. Osobny ekran wyboru pokazuje listę postaci po lewej, a awers, statystyki i zdolności po prawej. Akcje powrotu, zatwierdzenia i rozpoczęcia pozostają przy dolnej krawędzi okna. [Przebieg startu](ROZGRYWKA.md#nowa-gra-w-dolnym-kręgu)

Docelowa oprawa menu, interfejsu gry oraz okładek gry i instrukcji będzie spójna z planszą. Jej elementy to ciemne tło, drewno i metalowe okucia.

W menu głównym wykorzystamy ilustracje z pudełka i instrukcji. Na etapie dopracowania oprawy rozszerzymy tło ilustracji po bokach za pomocą AI, zachowując postacie, główną kompozycję i proporcje oryginału. Narzędzie dobierzemy na tym etapie. Tytuł i przyciski będą osobnymi elementami interfejsu, żeby pozostały czytelne przy różnych proporcjach ekranu.

Przyciski „Nowa gra”, „Kontynuuj”, „Wczytaj grę”, „Opcje” i „Wyjdź z gry” tworzą listę akcji menu głównego. Lista zapisów korzysta ze wspólnej ramki, przewija grupy partii i pokazuje zgodność publikacji. [Przebieg zapisu](ETAP_6.md#trwałe-zapisy) „Wyjdź z gry” zapisuje bieżący rozmiar okna w trybie okienkowym i zamyka grę.

## Ustawienia wyświetlania

`DisplaySettingsService` koordynuje preferencje, podgląd potwierdzenia i zapis. `WindowModeTransition` wysyła żądania do natywnego okna i śledzi ich asynchroniczne zastosowanie na X11 i Waylandzie. `DisplayConfirmation` obsługuje modal. Przy zmianach odczytu trybu lub rozmiaru wykonaj próby potwierdzania i cofania osobno dla obu sterowników.


Przycisk „Opcje” w menu głównym i konfiguracji graczy otwiera osobną scenę, która wypełnia obszar gry. Górny pasek zawiera zakładki. Obecnie dostępna jest zakładka „Wyświetlanie”, a jej formularz znajduje się poniżej. „Wróć” lub Escape przywracają poprzedni widok i jego fokus. „Zastosuj” stosuje wybrane wartości. „Cofnij zmiany” odtwarza bieżące wartości w formularzu, a „Przywróć ustawienia domyślne” wypełnia go wartościami fabrycznymi. Po zmianie trybu, monitora lub rozmiaru gra czeka do pięciu sekund na zastosowanie ustawień przez system. Dopiero po zastosowaniu można je zapisać i zaczyna się 15-sekundowe odliczanie do cofnięcia. Alt+Enter przełącza między oknem a ostatnim trybem pełnoekranowym i korzysta z tego samego potwierdzenia.

| Tryb | Zachowanie |
| --- | --- |
| Okno | Okno z ramką, ręczną zmianą rozmiaru i listą rozmiarów obliczaną z obszaru roboczego wybranego monitora. Lista pokazuje także bieżący rozmiar. |
| Pełny ekran | Godot `ExclusiveFullscreen` na X11 i Windowsie. Na natywnym Waylandzie ta opcja używa trybu `Fullscreen` kompozytora. |
| Okno bez ramek | Godot `Fullscreen`. Zajmuje cały monitor w bieżącej rozdzielczości pulpitu. Osobna pozycja jest dostępna na sterownikach z odrębnym trybem ekskluzywnym. |

Domyślnie gra wybiera okno bez ramek na głównym monitorze, skalę 100%, VSync i limit 60 FPS. Limit FPS działa również przy włączonym VSync. Synchronizacja może dodatkowo ograniczyć liczbę klatek do odświeżania monitora, a dostępność zmiany VSync zależy od sterownika.

### Kod i zapis

- [DisplaySettingsService](../game/scripts/Display/DisplaySettingsService.cs) to autoload `DisplaySettings`. Udostępnia aktualną konfigurację, stosuje ją do głównego okna, zarządza podglądem i używa zegara monotonicznego do cofnięcia zmiany.
- [DisplayCapabilities](../game/scripts/Display/DisplayCapabilities.cs) wykrywa ekrany, wylicza rozmiary okna i waliduje ustawienia. [MonitorNames](../game/scripts/Display/MonitorNames.cs) pobiera identyfikatory i nazwy z Win32 albo RandR. Przy braku tych danych gra używa numeru monitora w interfejsie i, tam gdzie dostępna, pozycji na pulpicie jako identyfikatora awaryjnego.
- [DisplayPreferences](../game/scripts/Display/DisplayPreferences.cs) definiuje ustawienia i zapisuje zatwierdzone wartości w sekcji `[display]` pliku `user://settings.cfg`. Osobno zapamiętuje rozmiar okna i ostatni tryb pełnoekranowy. Zapis podmienia plik po przygotowaniu pełnej treści. Brak lub błąd odczytu przywraca wartości fabryczne. Nieprawidłowe pola przechodzą walidację.
- [Scena opcji](../game/scenes/options.tscn) ma wspólny nagłówek, przycisk powrotu i `TabContainer`. Kolejne kategorie można dodawać jako osobne zakładki. [Scena formularza](../game/scenes/ui/display_options.tscn) zawiera kontrolki zakładki „Wyświetlanie”. Podczas pokazywania opcji menu lub konfiguracja graczy pozostają w drzewie scen. [DisplaySettingsMenu](../game/scripts/Display/DisplaySettingsMenu.cs) wypełnia listy wartości, a [DisplayConfirmation](../game/scripts/Display/DisplayConfirmation.cs) obsługuje potwierdzenie także po zmianie przez Alt+Enter poza opcjami.

### Układ i skalowanie

Rozmiar projektowy to 1920 × 1080. Układ dopasowuje się do widocznego obszaru. Buduj nowe widoki z anchorów i kontenerów. Zawijaj opisy, umieszczaj długą zawartość w przewijanych panelach, a przyciski potrzebne do wyjścia i zatwierdzenia trzymaj w widocznym obszarze. Kafelki graczy zmieniają liczbę kolumn. Okna dialogowe są osadzone w głównym oknie, a długie formularze mają przewijaną zawartość.

Skala HUD (75–200% w krokach co 25 punktów procentowych) obejmuje typografię, kontrolki, podpowiedzi i dialogi. Przy małym oknie gra obniża skalę efektywną tak, by zachować nominalnie co najmniej 520 × 380 jednostek układu, i pokazuje używaną wartość. Tekstury podglądu postaci zachowują proporcje.

### Ograniczenia platform

Godot 4.7 używa aktualnego trybu wideo monitora w obu trybach pełnoekranowych. Wyboru sprzętowej rozdzielczości można dokonać w ustawieniach systemu. W grze lista rozmiarów jest dostępna w trybie okienkowym. Na natywnym Waylandzie gra udostępnia „Okno” i „Pełny ekran”, a ekran i położenie wybiera kompozytor. Kompozytor może też dostosować rozmiar okna. Wtedy potwierdzenie pokazuje rzeczywisty rozmiar i zapisuje go po zatwierdzeniu. [Tryby i możliwości DisplayServer](https://docs.godotengine.org/en/4.7/classes/class_displayserver.html#enum-displayserver-windowmode) · [Sterownik Wayland w Godocie 4.7.2](https://github.com/godotengine/godot/blob/ed1daf0bf/platform/linuxbsd/wayland/display_server_wayland.cpp)

Podczas osadzenia, również w pływającym oknie edytora, tryb, rozmiar i położenie kontroluje Godot. Gra odczytuje stan osadzenia z API silnika i wyłącza odpowiednie kontrolki i Alt+Enter. Aby sprawdzić pełny ekran, w Godocie wybierz **Game**, wyłącz **Embed Game on Next Play** z menu po prawej stronie paska i uruchom grę ponownie. [Osadzanie gry w Godocie 4.7](https://docs.godotengine.org/en/4.7/tutorials/editor/game_embedding.html)

### Weryfikacja

[Test ustawień](../tests/DisplayChecks/display.gd) uruchamia rzeczywiste menu gry. Na X11 sprawdza trzy tryby, Alt+Enter, zmianę rozmiaru, potwierdzenie i cofnięcie, opcje VSync i FPS, przywrócenie ustawień domyślnych, skalę HUD oraz zachowanie wybranych postaci, blokady startu i fokusu konfiguracji. Osobne uruchomienia sprawdzają odczyt ustawień i reakcję na błędną konfigurację. W Xorg sprawdzono zmianę między ekranami 1920 × 1080 i 1280 × 1024 oraz odłączenie drugiego ekranu w trakcie działania. Natywny Wayland sprawdzono w Westonie ze skalą wyświetlacza 2.

Próby na X11 objęły 13 rozmiarów okna od 1024 × 768 do 5120 × 1440. Archiwalne zrzuty planszy i formularza z sześciu proporcji oraz podglądu karty, potwierdzenia i okna 640 × 480 zapisano w `.cache/checks/display/captures/`. Godot MCP uruchomił osobną kopię gry, otworzył formularz kliknięciem i zapisał `mcp_ustawienia.png`. Sterownik testowy X11 odmówił włączenia VSync. Sprawdzono odczyt tej odmowy, zapis preferencji i działanie limitu FPS. Uruchomienie na Windowsie oraz próby na fizycznych monitorach o różnych DPI pozostają do wykonania.

Po zmianie na osobną scenę test X11 potwierdził, że „Opcje” wypełniają obszar gry, zakładka znajduje się nad formularzem, a przyciski pozostają dostępne także w oknie 640 × 480. W prototypie powrót przyciskiem lub Escape odtwarzał widok partii i fokus. Powtórzono próby 13 rozmiarów oraz potwierdzenia zmian. Godot MCP otworzył „Opcje” kliknięciem z menu. Zrzuty tej wersji znajdują się w `.cache/checks/options/captures/`.


W 5A.4 powtórzono próby na Godocie 4.7.2 .NET w osobnej kopii. Xvfb z Openboksem sprawdził 13 rozmiarów okna, sześć skal, obsługę klawiatury i powrót fokusu po zamknięciu modala. Zrzuty obejmują menu, konfigurację, wybór postaci, opcje i modal, w tym minimalne okno 640 × 480. W oddzielnej kopii z sześcioma postaciami sprawdzono długą nazwę i brak grafiki. Xorg z dwoma wirtualnymi monitorami potwierdził przełączanie i zmianę dostępności po odłączeniu monitora. Weston potwierdził tryby i Alt+Enter na natywnym Waylandzie. LlvmPipe nie pozwolił potwierdzić włączenia VSync. [Próby i logi](DZIENNIK.md#27-listopada-2026--sceny-i-konfiguracja-graczy-5a4)

## Interfejs po refaktoryzacji

Menu, konfiguracja, wybór postaci i opcje używają scen i wspólnego Theme. Przycisk „Rozpocznij grę” jest nieaktywny do czasu wdrożenia ekranu partii w 5B. [Plan interfejsu](PLAN.md#5a4-sceny-konfiguracja-graczy-i-nawigacja)

### Audyt interfejsu 5A.1

Stan przed usunięciem prototypu.

| Część | Zachowanie i zależności |
| --- | --- |
| `bootstrap.tscn`, `Bootstrap.cs`, `Bootstrap.NewGame.cs` | Scena startowa uruchamia C# budujący menu, konfigurację, wybór postaci i stary ekran partii. Szkic konfiguracji przechowuje pozycje i wybory od 2 do 6 graczy oraz wyznacza dostępność postaci. Przyciski przywracają fokus po powrocie. „Wyjdź z gry” zapisuje geometrię przez usługę i kończy aplikację. |
| `options.tscn` i `UI/OptionsScreen.cs` | Scena określa układ, zakładkę i przycisk „Wróć”. `DisplaySettingsMenu` wypełnia formularz programowo. Opcje zakrywają menu lub partię, a zamknięcie i Escape przywracają poprzedni ekran oraz fokus. |
| `Display/` | Autoload `DisplaySettingsService` uruchamia konfigurację, obsługuje Alt+Enter, zapis i podgląd ze zwrotem poprzednich wartości. `DisplayPreferences` formalizuje preferencje i zapis w `user://settings.cfg`, `DisplayCapabilities` ustala rozmiar i dostępność trybów, `MonitorNames` pobiera tożsamości przez X11 albo Win32. `DisplayConfirmation` obsługuje wspólny modal potwierdzenia, również poza opcjami. |
| `MatchBoard.cs` i widok partii | Używają stanu i współrzędnych silnika. `Bootstrap` pobiera tekstury z zasobów wskazanych przez scenariusz. Stary widok rysuje własne znaczniki pionków i renderuje akcje właściwe aktualnej fazie. [Mapa punktów wejścia](ROZGRYWKA.md#mapa-punktów-wejścia-silnika-5a1) |

**Próby do dostosowania.** `tests/DisplayChecks/display.gd` w głównym przebiegu uruchamia partię, naciska przyciski tury i bada `MatchBoard`, stan ruchu oraz powrót z opcji w jego trakcie. Po usunięciu ekranu przypadki układu, skalowania, opcji, fokusu i zmiany trybu należy sprawdzić na zachowanym menu lub konfiguracji. Główna próba ma nadal obejmować układ przy tych samych rozmiarach i skalach. Podpróby startu, wyjścia, monitorów i Waylanda mają osobne wejścia. Dotychczasowa próba `roster.gd` ma zachować kroki wyboru, anulowania, oznaczeń zajętości, dodawania i usuwania, a po uzupełnieniu składu ma potwierdzać blokadę startu. Faktyczne MGR i pierwszy ruch pozostają w teście silnika. Archiwalne próby przycisków „Partia testowa”, `MatchBoard`, HUD-u, wyniku i rewanżu są związane z historycznym interfejsem.

Przebieg na Godocie 4.7.2 w osobnej kopii gry na X11 (Xvfb, Openbox) zwrócił `ROSTER_MENU_OK` i dwa wyniki `DISPLAY_CHECKS_OK` dla 13 rozmiarów, pełnego przebiegu i ponownego wczytania zapisu. Podczas próby sterownik Mesa llvmpipe zgłosił `VSYNC_DRIVER_LIMIT`. Próba pełna bez działającego menedżera okien zgłaszała różnice w trybach okna i potwierdzeniu. Przebieg powtórzono po wskazaniu konfiguracji i motywu Openboksa. [Dziennik wyników](DZIENNIK.md#27-listopada-2026--audyt-i-punkt-odniesienia-5a1)

### Menu po wycofaniu ekranu partii

„Nowa gra” odczytuje zatwierdzoną pulę postaci z paczki katalogu. W aktualnej wersji wybór ogranicza się do Awanturnika i Barbarzyńcy. [Przygotowanie partii](ROZGRYWKA.md#nowa-gra-w-dolnym-kręgu)

Godot uruchamia menu główne z trzema przyciskami „Nowa gra”, „Opcje” i „Wyjdź z gry”. Dawny argument `--local-match` prowadzi do zwykłego startu aplikacji. Przy pełnym składzie konfiguracja pokazuje nieaktywny przycisk „Rozpocznij grę” i informację o pracach nad ekranem rozgrywki. Próba menu sprawdza podgląd, anulowanie, przydzielanie i usuwanie postaci oraz blokadę rozpoczęcia. Próba ustawień sprawdza zmianę trybu, skalę, rozmiar i powrót do zachowanej konfiguracji. [Próba menu](../tests/MenuChecks/roster.gd) · [Próba ustawień](../tests/DisplayChecks/display.gd)

### Sceny i nawigacja

[Bootstrap](../game/scripts/Bootstrap.cs) uruchamia [nawigację](../game/scripts/UI/MenuNavigation.cs), która otwiera [menu główne](../game/scenes/main_menu.tscn), [nową grę](../game/scenes/new_game.tscn), [wybór postaci](../game/scenes/character_picker.tscn) i [opcje](../game/scenes/options.tscn). Sceny definiują układ i kontrolki. Kod instancjonuje kafelki zgodnie ze składem i tworzy po jednym przycisku listy na każdą postać w katalogu. Ekrany zgłaszają intencje, a nawigacja pokazuje kolejny ekran, ukrywa poprzedni i zapamiętuje jego fokus.

„Wróć” i Escape zamykają bieżący ekran, zwalniają jego scenę i przywracają fokus. Wybór postaci zachowuje konfigurację w tle. Powrót do menu zwalnia widok konfiguracji i zachowuje dane składu w pamięci. Kolejne wejście odczytuje paczkę. Jeśli jej treść się zmieniła, nowy skład korzysta z aktualnych danych. „Wyjdź z gry” zapisuje bieżący rozmiar okna.

### Nazwy i wybór postaci

Nazwa ustawiona na kafelku jest zatwierdzana po Enterze lub po opuszczeniu pola. Model obcina skrajne białe znaki i stosuje normalizację Unicode NFC. Limit 24 znaków liczy widoczne znaki, w tym złożone emoji. Porównanie nazw ignoruje wielkość liter, zachowując różnicę między literami z diakrytyką i bez niej. W razie błędu wyświetla się komunikat, a dane składu zachowują ostatnią zatwierdzoną nazwę. Nowe miejsce dostaje najniższy wolny numer w nazwie „Gracz N”. Identyfikator miejsca pozostaje stały podczas zmiany nazwy i usuwania sąsiada.

„Losowa postać” na kafelku od razu przypisuje wynik. Na ekranie wyboru losowanie zmienia podgląd i wymaga zatwierdzenia. Anulowanie zachowuje poprzednie przypisanie. Losowanie pomija postacie innych graczy oraz bieżący wybór, gdy istnieje alternatywa. Gdy jedyną dostępną postacią jest bieżąca, można ją zachować. Zajętą kartę można obejrzeć wraz z nazwą gracza, który ją wybrał. [Model konfiguracji](ROZGRYWKA.md#nowa-gra-w-dolnym-kręgu)

### Theme i responsywność

Wspólny [Theme](../game/ui/menu_theme.tres) jest ustawiony dla projektu. Zawiera typografię, odstępy i paletę dla przycisków, etykiet, pól tekstowych, list, paneli, zakładek, pasków przewijania i okien dialogowych. Warianty obejmują m.in. `PrimaryButton`, `CancelButton`, `DangerButton`, `ScreenTitle`, `SectionTitle`, `MutedText`, `ErrorText`, `RaisedPanel` i warianty ramek kart. Fokus, wskazanie myszą, naciśnięcie i blokada kontrolek mają osobne stany.

[ScreenFrame](../game/scripts/UI/ScreenFrame.cs) ogranicza szerokość głównych formularzy do 1200 jednostek układu, a Theme nadaje wspólne marginesy. Kafelki przechodzą między jedną, dwiema i trzema kolumnami. Zawartość listy, kart i formularza przewija się niezależnie od przycisków zatwierdzania i powrotu. [Tryby, monitory i skalowanie](#ustawienia-wyświetlania)

Przy odbiorze powtórzono próby w oknie oraz w headless na obu pulach postaci. W szybkim powrocie z opcji formularz sprawdza ważność kontrolki przed odroczonym przewinięciem. [Wyniki 5A.5](ODBIOR_5A.md#próby-odbioru)

### Katalog komponentów

| Komponent | Użycie |
| --- | --- |
| [Kafelek gracza](../game/scenes/ui/player_tile.tscn) | `PlayerTile` przyjmuje nazwę, dane miniatury i dostępność akcji. Zgłasza zmianę nazwy, wybór, losowanie i usunięcie. |
| [Podgląd karty](../game/scenes/ui/card_preview.tscn) | `CardPreview.SetImage` przyjmuje ścieżkę PNG lub JPG z katalogu. Zachowuje proporcje i pokazuje „Brak grafiki”, gdy pliku brakuje. Kafelek używa wariantu `PortraitPanel`. |
| [Modal potwierdzenia](../game/scenes/ui/confirmation_modal.tscn) | `ConfirmationModal.Present` przyjmuje tytuł, tekst i etykiety przycisków. Modal blokuje interakcje pod oknem, zaczyna z fokusem na anulowaniu i odtwarza go przez `Dismiss`. Potwierdzenie wyświetlania aktualizuje odliczanie na podstawie zdarzeń usługi. |
| [Rama ekranu](../game/scripts/UI/ScreenFrame.cs) | Wspólny kontener używany przez konfigurację, wybór postaci i opcje. Ogranicza szerokość zawartości wraz ze zmianą rozmiaru okna. |
| [Formularz wyświetlania](../game/scenes/ui/display_options.tscn) | `DisplaySettingsMenu.Open` odczytuje obowiązujące ustawienia. Formularz przekazuje zmiany do usługi wyświetlania i wypisuje się z jej zdarzeń po zamknięciu. |

Przed dodaniem sceny sprawdź powyższe komponenty i warianty Theme. W edytorze sprawdź hierarchię sceny, a w uruchomionej grze przejścia, fokus, układ i przewijanie przy najmniejszym oknie. Polecenia uruchamiania prób są w skillu Godota. [Próby menu i wyświetlania](../.agents/skills/magiczny-miecz-godot/SKILL.md#sprawdzenie-menu-i-składu)

## Rzut planszy, rama i pionki

Planszę pokażemy w 2D pod łagodnym kątem, w drewnianej ramie z metalowymi okuciami. Rama podąża za rzutem planszy i wyznacza granicę powierzchni, na której widać pogodę i oznaczenia zdarzeń. Tłem będzie animowane nocne niebo z powoli przesuwającymi się cienkimi chmurami i delikatnie migoczącymi gwiazdami.

Pionki będą wyglądać jak kartoniki stojące na podstawkach. Wykorzystamy dostępne grafiki pionków, a widoczna podstawka i krótki cień podkreślą ich położenie na planszy. Kartoniki będą lekko zwrócone do gracza, żeby postacie dało się łatwo rozpoznać.

Grafikę planszy, klikalne obrysy pól i punkty ustawienia pionków rzutujemy razem. Pionki bliżej gracza zasłaniają te stojące dalej. Gdy kilka postaci znajdzie się na jednym polu, lekko rozsuniemy ich podstawki. Pełny opis pola otwiera się w płaskim, czytelnym panelu.

Na próbie sprawdzimy czytelność ścieżek ruchu, możliwość kliknięcia pola za pionkiem oraz rozmieszczenie kilku pionków na jednym polu.

## Wygląd kart i filtr postarzający

Karty mają wyglądać jak elementy długo używanego egzemplarza gry. Delikatna faktura papieru, przygaszone kolory i lekkie przetarcia krawędzi pomogą wizualnie połączyć odnowione rewersy ze starszymi skanami.

Postarzenie będzie odwracalną warstwą w Godocie. Zachowujemy źródłowe grafiki. Awersy i rewersy dostaną osobne ustawienia. Na awersach priorytetem jest czytelność drobnego tekstu. Rewersy można postarzyć mocniej, zachowując identyczny wygląd wszystkich kart korzystających z tego samego rewersu w obrębie talii. Ślady zużycia nie mogą zdradzać tożsamości zakrytej karty.

Przed zastosowaniem filtra do całego zestawu porównamy grafikę źródłową, delikatne postarzenie i mocniejszy wariant. Próbę wykonamy na odnowionym rewersie, mocno zużytym skanie i awersie z drobnym tekstem. Ocenimy je w docelowym rozmiarze wyświetlania w grze.

## Aktywne zdarzenia i dekoracyjna pogoda

Gdy silnik uruchamia zdarzenie wpływające na zasady, plansza pokazuje jego zasięg. Oznaczenie może obejmować pojedyncze pole, kilka pól, cały krąg lub całą planszę. Krótka animacja sygnalizuje początek zdarzenia. Nazwa, zasięg i czas trwania pozostają widoczne przez cały okres jego działania.

Od czasu do czasu na planszy pojawią się dekoracyjne efekty pogody, np. lekki deszcz, mgła przy krawędzi planszy albo przesuwający się cień chmur. Pogoda dekoracyjna służy budowaniu atmosfery. Zdarzenia wpływające na zasady zawsze mają własną nazwę i widoczne oznaczenie obszaru, także wtedy, gdy używają podobnej animacji.

Efekty mają zachować czytelność ścieżek ruchu i pionków oraz umożliwiać klikanie pól. W pierwszej próbie sprawdzimy jedno zdarzenie obejmujące krąg i jeden dekoracyjny efekt pogody.

## Muzyka i efekty dźwiękowe

Obsługę audio uwzględnimy od początku prac nad grą, a nagrania przygotujemy na końcu. Muzyka prawdopodobnie powstanie w Suno. Do efektów dźwiękowych dobierzemy lokalny model.

Gra zgłasza zdarzenia, takie jak rzut kością, dobranie karty, ruch pionka i wejście na planszę. Warstwa audio odczytuje z konfiguracji pule nagrań dla zdarzeń i plansz. Pusta pula oznacza ciszę. Dodanie audio sprowadza się do dodania plików i przypisania ich w konfiguracji.

Dla każdego zdarzenia można zdefiniować kilka wariantów dźwięku, a dla każdej planszy kilka utworów. Przy zdarzeniu odtwarzamy losowy wariant. Utwór losujemy po zakończeniu poprzedniego lub przy zmianie planszy. Audio ma własne losowanie, niezależne od wyników rzutów i kolejności kart.

## Ekran partii lokalnej w 5B

**Rozpocznij grę** jest dostępne po obsadzeniu miejsc w konfiguracji. Każde miejsce ma wyłączny kolor. Nawigacja otwiera scenę `local_match.tscn`, która korzysta ze wspólnego Theme, CardPreview i ConfirmationModal. Zasłona **Gotowy** przejmuje fokus i poprzedza odczyt perspektywy kolejnego uczestnika. Potwierdzone opuszczenie partii i wynik prowadzą do menu głównego.

| Komponent | Odpowiedzialność |
| --- | --- |
| [Plansza](../game/scripts/UI/Match/MatchBoard.cs) | Stałe nachylenie, wspólne odwzorowanie grafiki i obrysów, kamera zapamiętywana osobno dla każdej planszy, pionki i stosy. Wybór celu korzysta z akcji silnika. |
| [Ekran](../game/scripts/UI/Match/MatchScreen.cs) | Wiązanie węzłów sceny, zaznaczenie, kontekst ekwipunku, przekazanie kontroli, menu i wynik. |
| [Panele](../game/scripts/UI/Match/MatchSidePanels.cs) | Listy graczy i kart, dziennik, talie oraz opis i wywołanie intencji. |
| [Powiadomienia](../game/scripts/UI/Match/MatchNotices.cs) | Przewija widoczne zdarzenia w kolejności i utrzymuje opis oczekującej decyzji nad planszą. |
| [Szczegóły](../game/scripts/UI/Match/MatchDetailsPanel.cs) | Wyświetla dane zaznaczonego pola, postaci, karty lub talii. Ponowne odwzorowanie kadru pola korzysta z geometrii planszy. |
| [Podgląd](../game/scripts/UI/CardPreview.cs) | Obrazy kart i rewersów oraz obracane podglądy wycinków planszy. |
| [Prezentacja zdarzeń](../game/scripts/UI/Match/MatchPlayback.cs) | Kolejność wyświetlenia kości, kart i starć, czas prezentacji, grafiki uczestników i decyzje bojowe. |
| [Sterowanie](../game/scripts/UI/Match/ControlsOptions.cs) | Zakładka **Sterowanie**, InputMap i ustawienia czułości. Sekcja `match` we wspólnym pliku `settings.cfg` zapisuje skróty, ustawienia kamery, prędkość oraz zwinięcie paneli. |

Skróty domyślne obejmują Home, spację, F, strzałki, plus i minus oraz cyfry kręgów. Kółko przybliża przy kursorze, prawy przycisk przeciąga, środkowy centruje pole. Ręczna zmiana widoku wstrzymuje podążanie. Przycisk **Podążaj** przywraca kamerę i kontekst szczegółów. W trybie lokalnym kolejne przekazanie kasuje poprzednie zaznaczenie, otwarty stos, ekwipunek, podgląd i kolejkę wyświetlanych zdarzeń. [Plan i próby](ETAP_5B.md)

Każda zakładka przywraca ręczne położenie i przybliżenie swojej planszy. Podążanie zmienia bieżący kadr kamery. Wspólne pole mieści do trzech pionków w rzędzie, a znacznik stosu jest nad nimi. Otwarcie stosu ustawia fokus na przycisku zamknięcia. Lista dopasowuje wysokość do planszy, a wybór karty zachowuje fokus i przewinięcie, dopóki zawartość stosu jest ta sama. Dziennik dopisuje starsze wpisy pod bieżącymi i kieruje fokus na pierwsze dostępne odwołanie z nowej partii wpisów. [Próby w oknie](ETAP_5B.md#kontynuacja-odbioru)

Ekwipunek rozwija się przy graczu w wąskim oknie i przechodzi do osobnej kolumny w szerszym układzie. Strzałki zmieniają kategorię po ustawieniu fokusu na zakładkach, a Tab przewija listę do kolejnej karty. Przebudowa listy odszukuje zaznaczony egzemplarz odkrytej karty, także po zmianie jego miejsca. Po utracie tej karty fokus wraca do zakładek, a panel szczegółów pokazuje postać. Zamknięcie ekwipunku przywraca fokus do gracza.

Powiadomienia informacyjne znikają kolejno. Zmiana prędkości wpływa na czas ich wyświetlania. Tryb natychmiastowy zachowuje czas na przeczytanie komunikatu. Opis decyzji pozostaje widoczny do rozstrzygnięcia. Przekazanie kontroli czyści komunikaty poprzedniej perspektywy. [Próby w oknie](ETAP_5B.md#ekwipunek-i-powiadomienia)

Potwierdzenie zapisu korzysta z wariantu `MatchNotice` i pojawia się przy dolnej krawędzi planszy lub zasłony. Cofnięcie stanu czyści potwierdzenie z poprzedniego przebiegu. [Próby zapisu i cofania](ETAP_6.md#próby-techniczne)

Po zaznaczeniu własnej postaci panel **Akcje** pokazuje dostępne plany jej opcjonalnych zdolności spotkania. Podpowiedź podaje źródło, rodzaj spotkania i moment wykonania. Dodanie planu klawiaturą przenosi fokus do przycisku anulowania w panelu **Zaplanowane**. Przy zwiniętej kolejce fokus pozostaje w panelu akcji. [Próby 5B](ETAP_5B.md#planowanie-zdolności-postaci)
