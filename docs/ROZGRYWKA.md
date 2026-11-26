# Rozgrywka i mechaniki

Obowiązujące ustalenia o trybach gry, zasadach silnika i funkcjach dostępnych graczom.

## Zakres pierwszej wersji i kolejność trybów

Pierwsza grywalna wersja to partia dla dwóch osób przy jednym komputerze (hot-seat), na planszy bazowej, z dwiema klasami postaci i kilkoma działającymi kartami. Zakres prototypu obejmuje przebieg od rozpoczęcia partii do wyniku. Po rozbudowie gry lokalnej i oprawy dojdą kolejno boty, tryb przez internet i integracja ze Steamem. [Plan prac](PLAN.md)

## Wspólne mechaniki i interakcje

Przeanalizujemy instrukcje oraz wszystkie opisy kart, zdolności postaci i pól plansz. Dla każdego przypadku zapiszemy, kiedy efekt się uruchamia, jaki ma warunek, kogo dotyczy i co robi. Z tych przypadków zbudujemy katalog wspólnych mechanik i zasad ich współdziałania.

Karty, pola i postacie będą odwoływać się w danych do tych samych efektów silnika. Karta i pole mogą użyć efektu `move` z parametrem `steps: 2`. Różni je moment uruchomienia, a zmiana liczby kroków to zmiana parametru. Opis dla gracza zostaje w katalogu obok danych, które wykonuje silnik.

Reguły współdziałania ustalimy raz i sprawdzimy na konkretnych przykładach. Dla ruchu wymuszonego trzeba ustalić, czy uruchamia efekt pola docelowego, w jakiej kolejności rozpatrujemy oba efekty i co zrobić, gdy dwa pola odsyłają gracza do siebie. Przypadki, których instrukcja jednoznacznie nie rozstrzyga, omówimy osobno przed zapisaniem reguły.

## Fanowskie rozszerzenia

Rozszerzenie będzie mogło dodawać karty, postacie i plansze jako paczkę plików JSON i grafik. Autor moda będzie składać ich zachowanie z dostępnych efektów, warunków i wyborów. Zachowania wykraczające poza ten zestaw mogą wymagać rozszerzenia silnika.

Możliwość tworzenia przez graczy własnych efektów rozważymy na końcu, po uruchomieniu podstawowego systemu modów. Najpierw sprawdzimy konkretne przypadki, których nie da się wygodnie opisać gotowymi elementami. Jedna z opcji to zapisanie kombinacji istniejących efektów pod własną nazwą i używanie jej na wielu kartach. Zakres tej funkcji pozostaje do ustalenia.

## Tryb deweloperski

Po wpisaniu kodu gracz może otworzyć panel deweloperski. Panel umożliwia:

- Ustawienie wyniku następnego rzutu i kolejności kart dobranych przy najbliższym rozpatrzeniu pola. Silnik rozpatruje ustawiony wynik i wskazane karty według zwykłych reguł gry.
- Wybranie dowolnej postaci i zmianę jej złota, Życia, Miecza, Magii oraz ekwipunku.
- Przeniesienie dowolnej postaci na wybrane pole, także na planszy dodatku. Dostępne są dwie akcje, „Przenieś” do przygotowania scenariusza oraz „Przenieś i rozpatrz pole” do natychmiastowego sprawdzenia jego efektu.
- Zapisanie punktu kontrolnego i przywrócenie go, żeby powtórzyć tę samą sytuację z innym rzutem, kartą lub wyborem.
- Podgląd dziennika rozpatrywania efektów. Dziennik pokazuje źródło efektu, sprawdzone warunki i zmiany stanu gry. Służy do testowania interakcji między kartami, polami, postaciami i efektami fanowskich rozszerzeń.

## Zapisy, historia partii i osiągnięcia

- Menu umożliwia kontynuowanie ostatniej partii oraz wybranie wcześniejszego zapisu z listy i wznowienie go.
- Historia partii zapisuje wynik, liczbę graczy, użyte postacie i ich przebieg w rozgrywce. Ranking graczy przewidujemy na etap gry przez internet.
- Postacie i dodatki są dostępne od początku. Progresja polega na zdobywaniu osiągnięć, np. za pierwsze zwycięstwo daną postacią lub ukończenie partii z określonym dodatkiem.

## Gracze komputerowi

Silnik przekazuje graczowi komputerowemu listę legalnych akcji i stan gry dostępny dla tej postaci. Bot wybiera akcję, a silnik ją wykonuje według wspólnych reguł. Ukryte informacje, takie jak karty innych graczy, pozostają poza stanem dostępnym dla bota. Strategię wyboru akcji można podmieniać niezależnie od reguł gry.

1. Zaczniemy od klasycznego bota, który ocenia legalne akcje według ryzyka, stanu postaci i szansy na postęp. Karty i pola z fanowskich rozszerzeń ocenia przez wspólne efekty silnika. W trybie deweloperskim zobaczymy, co wpłynęło na jego wybór.
2. Jeśli ocena pojedynczej akcji okaże się zbyt krótkowzroczna, sprawdzimy symulowanie kilku tur z różnymi wariantami. Symulacje przydadzą się też do sprawdzania interakcji mechanik.
3. Gdy silnik będzie mógł szybko rozgrywać partie bez grafiki, rozważymy lokalny trening małego modelu oceniającego legalne akcje. Klasyczny bot może być przeciwnikiem treningowym i punktem odniesienia. Porównamy jakość decyzji, czas ruchu oraz zachowanie po włączeniu fanowskich rozszerzeń.
