# Oprawa audiowizualna i interfejs

Pierwsza grywalna wersja ma prosty interfejs i miejsca do podpięcia audio. Docelową oprawę rozwijamy w etapie 10. [Plan prac](PLAN.md)

## Motyw interfejsu, menu i okładki

Pierwsza wersja interfejsu będzie prosta i czytelna. Przyciski, panele, okna i czcionki będą korzystać ze wspólnego motywu w Godocie. Układ i logikę ekranów oddzielimy od stylu, żeby później można było centralnie zmienić obramowania, tekstury i kolory.

Docelowa oprawa menu, interfejsu gry oraz okładek gry i instrukcji będzie spójna z planszą. Jej elementy to ciemne tło, drewno i metalowe okucia.

W menu głównym wykorzystamy ilustracje z pudełka i instrukcji. Na etapie dopracowania oprawy rozszerzymy tło ilustracji po bokach za pomocą AI, zachowując postacie, główną kompozycję i proporcje oryginału. Narzędzie dobierzemy na tym etapie. Tytuł i przyciski będą osobnymi elementami interfejsu, żeby pozostały czytelne przy różnych proporcjach ekranu.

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
