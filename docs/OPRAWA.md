# Oprawa audiowizualna i interfejs

Pierwsza grywalna wersja ma prosty interfejs i miejsca do podpięcia audio. Docelową oprawę rozwijamy w etapie 10. [Plan prac](PLAN.md)

## Motyw interfejsu, menu i okładki

Pierwsza wersja interfejsu będzie prosta i czytelna. Przyciski, panele, okna i czcionki będą korzystać ze wspólnego motywu w Godocie. Układ i logikę ekranów oddzielimy od stylu, żeby później można było centralnie zmienić obramowania, tekstury i kolory.

Menu startowe otwiera ustawienia „Nowej gry”. Miejsca dla dwóch do sześciu graczy mają własne kafle z typem uczestnika, przydzieloną kartą i akcjami. Układ ma do trzech miejsc w rzędzie. Osobny ekran wyboru pokazuje listę postaci po lewej, a awers, statystyki i zdolności po prawej. Akcje powrotu, zatwierdzenia i rozpoczęcia pozostają przy dolnej krawędzi okna. [Przebieg startu](ROZGRYWKA.md#nowa-gra-w-dolnym-kręgu)

Docelowa oprawa menu, interfejsu gry oraz okładek gry i instrukcji będzie spójna z planszą. Jej elementy to ciemne tło, drewno i metalowe okucia.

W menu głównym wykorzystamy ilustracje z pudełka i instrukcji. Na etapie dopracowania oprawy rozszerzymy tło ilustracji po bokach za pomocą AI, zachowując postacie, główną kompozycję i proporcje oryginału. Narzędzie dobierzemy na tym etapie. Tytuł i przyciski będą osobnymi elementami interfejsu, żeby pozostały czytelne przy różnych proporcjach ekranu.

Przyciski „Nowa gra”, „Opcje” i „Wyjdź z gry” tworzą listę akcji menu głównego. „Wyjdź z gry” zapisuje bieżący rozmiar okna w trybie okienkowym i zamyka grę.

## Ustawienia wyświetlania

Przycisk „Opcje” w menu głównym i nad panelem partii otwiera osobną scenę, która wypełnia obszar gry. Górny pasek zawiera zakładki. Obecnie dostępna jest zakładka „Wyświetlanie”, a jej formularz znajduje się poniżej. „Wróć” lub Escape przywracają poprzedni widok i jego fokus. „Zastosuj” stosuje wybrane wartości. „Cofnij zmiany” odtwarza bieżące wartości w formularzu, a „Przywróć ustawienia domyślne” wypełnia go wartościami fabrycznymi. Zmiana trybu, monitora lub rozmiaru wymaga potwierdzenia w ciągu 15 sekund. Można ją natychmiast odwrócić. Alt+Enter przełącza między oknem a ostatnim trybem pełnoekranowym i korzysta z tego samego potwierdzenia.

| Tryb | Zachowanie |
| --- | --- |
| Okno | Okno z ramką, ręczną zmianą rozmiaru i listą rozmiarów obliczaną z obszaru roboczego wybranego monitora. Lista pokazuje także bieżący rozmiar. |
| Pełny ekran | Godot `ExclusiveFullscreen`. Wyświetla grę w bieżącej rozdzielczości monitora na sterownikach z odrębnym trybem ekskluzywnym. |
| Okno bez ramek | Godot `Fullscreen`. Zajmuje cały monitor w bieżącej rozdzielczości pulpitu. |

Domyślnie gra wybiera okno bez ramek na głównym monitorze, skalę 100%, VSync i limit 60 FPS. Limit FPS działa również przy włączonym VSync. Synchronizacja może dodatkowo ograniczyć liczbę klatek do odświeżania monitora, a dostępność zmiany VSync zależy od sterownika.

### Kod i zapis

- [DisplaySettingsService](../game/scripts/Display/DisplaySettingsService.cs) to autoload `DisplaySettings`. Udostępnia aktualną konfigurację, stosuje ją do głównego okna, zarządza podglądem i używa zegara monotonicznego do cofnięcia zmiany.
- [DisplayCapabilities](../game/scripts/Display/DisplayCapabilities.cs) wykrywa ekrany, wylicza rozmiary okna i waliduje ustawienia. [MonitorNames](../game/scripts/Display/MonitorNames.cs) pobiera identyfikatory i nazwy z Win32 albo RandR. Przy braku tych danych gra używa numeru monitora w interfejsie i, tam gdzie dostępna, pozycji na pulpicie jako identyfikatora awaryjnego.
- [DisplayPreferences](../game/scripts/Display/DisplayPreferences.cs) definiuje ustawienia i zapisuje zatwierdzone wartości w sekcji `[display]` pliku `user://settings.cfg`. Osobno zapamiętuje rozmiar okna i ostatni tryb pełnoekranowy. Zapis podmienia plik po przygotowaniu pełnej treści. Brak lub błąd odczytu przywraca wartości fabryczne. Nieprawidłowe pola przechodzą walidację.
- [Scena opcji](../game/scenes/options.tscn) ma wspólny nagłówek, przycisk powrotu i `TabContainer`. Kolejne kategorie można dodawać jako osobne zakładki. [DisplaySettingsMenu](../game/scripts/Display/DisplaySettingsMenu.cs) udostępnia formularz w zakładce „Wyświetlanie”. Grę i menu startowe zachowujemy w drzewie scen na czas pokazywania opcji. [DisplayConfirmation](../game/scripts/Display/DisplayConfirmation.cs) obsługuje potwierdzenie także po zmianie przez Alt+Enter poza opcjami.

### Układ i skalowanie

Rozmiar projektowy to 1920 × 1080. Układ dopasowuje się do widocznego obszaru. Buduj nowe widoki z anchorów i kontenerów. Zawijaj opisy, umieszczaj długą zawartość w przewijanych panelach, a przyciski potrzebne do wyjścia i zatwierdzenia trzymaj w widocznym obszarze. Kafelki zmieniają liczbę kolumn, a przy wąskich oknach plansza i panel mogą ułożyć się pionowo. Okna dialogowe są osadzone w głównym oknie, a długie formularze mają przewijaną zawartość.

Skala HUD (75–200% w krokach co 25 punktów procentowych) obejmuje typografię, kontrolki, podpowiedzi i dialogi. Przy małym oknie gra obniża skalę efektywną tak, by zachować nominalnie co najmniej 520 × 380 jednostek układu, i pokazuje używaną wartość. Prymitywy oznaczeń na planszy oraz jej obszar są wyrażane w pikselach niezależnie od skali HUD. Plansza i tekstury kart używają jednolitego współczynnika dopasowania obu osi. Do przyszłego przybliżania planszy należy użyć transformacji samego widoku planszy.

### Ograniczenia platform

Godot 4.7 używa aktualnego trybu wideo monitora w obu trybach pełnoekranowych. Wyboru sprzętowej rozdzielczości można dokonać w ustawieniach systemu. W grze lista rozmiarów jest dostępna w trybie okienkowym. Na natywnym Waylandzie kompozytor steruje położeniem, a wyłączny pełny ekran zachowuje się jak zwykły. Gra udostępnia tam okno i okno bez ramek, pokazuje bieżący monitor i oznacza go numerem. Pozycję, rozmiar obszaru klienta i sposób obsługi DPI dostarcza sterownik okien Godota. Przy uruchomieniu osadzonym w edytorze Godot kontroluje tryb oraz rozmiar okna. [Tryby i możliwości DisplayServer](https://docs.godotengine.org/en/latest/classes/class_displayserver.html) · [Sterownik Wayland w Godocie 4.7.2](https://github.com/godotengine/godot/blob/ed1daf0bf/platform/linuxbsd/wayland/display_server_wayland.cpp)

### Weryfikacja

[Test ustawień](../tests/DisplayChecks/display.gd) uruchamia rzeczywiste menu gry. Na X11 sprawdza trzy tryby, Alt+Enter, zmianę rozmiaru, potwierdzenie i cofnięcie, opcje VSync i FPS, przywrócenie ustawień domyślnych, skalę HUD oraz zachowanie rzutu w trakcie partii. Osobne uruchomienia sprawdzają odczyt ustawień i reakcję na błędną konfigurację. W Xorg sprawdzono zmianę między ekranami 1920 × 1080 i 1280 × 1024 oraz odłączenie drugiego ekranu w trakcie działania. Natywny Wayland sprawdzono w Westonie ze skalą wyświetlacza 2.

Próby na X11 objęły 13 rozmiarów okna od 1024 × 768 do 5120 × 1440. Zrzuty planszy i formularza z sześciu proporcji oraz podglądu karty, potwierdzenia i okna 640 × 480 zapisano w `.cache/checks/display/captures/`. Godot MCP uruchomił osobną kopię gry, otworzył formularz kliknięciem i zapisał `mcp_ustawienia.png`. Sterownik testowy X11 odmówił włączenia VSync. Sprawdzono odczyt tej odmowy, zapis preferencji i działanie limitu FPS. Uruchomienie na Windowsie oraz próby na fizycznych monitorach o różnych DPI pozostają do wykonania.

Po zmianie na osobną scenę test X11 potwierdził, że „Opcje” wypełniają obszar gry, zakładka znajduje się nad formularzem, a przyciski pozostają dostępne także w oknie 640 × 480. Powrót przyciskiem lub Escape odtwarza ten sam widok partii i fokus. Powtórzono próby 13 rozmiarów oraz potwierdzenia zmian. Godot MCP otworzył „Opcje” kliknięciem z menu. Zrzuty tej wersji znajdują się w `.cache/checks/options/captures/`.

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
