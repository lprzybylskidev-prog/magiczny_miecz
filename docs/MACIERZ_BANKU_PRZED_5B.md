# Macierz audytu banku przed 5B

Macierz zestawia 80 definicji banku z miejscami, które rozpoznają ich identyfikatory przy kompilacji. Ścieżki wskazują punkt dalszej inspekcji. Wpis „częściowe” oznacza istniejący adapter z ograniczeniami lub bez pełnej próby zakresu. Wpis „brak ścieżki” oznacza brak rozpoznania operacji w kompilacji migawki. Próby konkretnych zachowań są opisane oddzielnie w [audycie i raporcie](AUDYT_EDYTORA_PRZED_5B.md).

Formularz udostępnia wspólne momenty wiersza głównego z `TRIGGERS`, dowolne dostępne warunki i opcję odmowy. Zagnieżdżenia pochodzą z tabeli rzutu, wyboru, bezpośredniej listy grupy i listy po dotarciu. Kompilatory sprawdzają część kombinacji w toku kompilacji. Ustalenie wykonywalności każdej kombinacji pozostaje otwarte. Automatyczna próba `MECHANIC_PARAMETER_BOUNDARIES_OK` sprawdza wartość domyślną i wartości niepoprawnego typu każdej definicji parametru i warunku, a dla liczb także obie granice. `MECHANIC_PARAMETER_DEPENDENCIES_OK` sprawdza wymagane pola i niedozwolone parametry po zmianie wartości sterującej. Przebieg grup obejmuje dodatkowy rzut postaci, oddzielny filtr wyniku rzutu, wybór wyposażenia, odmowę premii i reakcję na zagnieżdżoną stratę. [Aktualne dowody odbioru](AUDYT_EDYTORA_PRZED_5B.md#kontynuacja-odbioru)

| Mechanika | Parametry i wartości w banku | Ścieżki kompilacji | Ocena |
| --- | --- | --- | --- |
| `accept_quest` | `goal` defeat_enemy, defeat_character, deliver_gold<br>`amount` 1…2147483647 | — | brak ścieżki |
| `apply_status_card` | `card` unresolved + katalog cards | efekt, reakcja pola | częściowe |
| `avoid_combat` | `opponent` unresolved, any_enemy, demon, beast, non_demon, source_card, power_enemy, magic_enemy + katalog cards i grupy przeciwników | — | brak ścieżki |
| `bonus_stat` | `stat` health, power, magic<br>`delta` −2147483648…2147483647<br>filtr grupy dla premii bojowej | karta | częściowe |
| `cancel_card_loss` | — | efekt | częściowe |
| `card_pool` | `resource` unresolved, power, magic, health, gold, item, companion, spell<br>`amount` 1…2147483647 | karta | częściowe |
| `carry_capacity` | `extra` 0…2147483647 (zależny)<br>`unlimited` tak/nie | — | brak ścieżki |
| `change_roll` | `delta` −2147483648…2147483647 | karta | częściowe |
| `choose_action` | `repeat` tak/nie | karta, efekt | częściowe |
| `choose_combat_stat` | — | — | brak ścieżki |
| `choose_direction` | `who` unresolved, self, owner, caster, chosen, encountered, defeated, winner<br>`where` unresolved, next_move, next_fork | — | brak ścieżki |
| `choose_roll` | `count` 1…100<br>`choice` unresolved, highest, lowest, chosen | postać | częściowe |
| `combat` | `stat` power, magic<br>`opponent` unresolved, any_enemy, demon, beast, non_demon, source_card + katalog cards<br>`opponent_groups` opcjonalna lista grup generowanego przeciwnika<br>`strength` 0…2147483647 | karta, efekt | częściowe |
| `consume_card_pool` | `amount` 1…2147483647<br>`limit_to_initial` tak/nie | efekt | częściowe |
| `copy_stat` | `source` unresolved, own_magic, enemy_power, caster_power, caster_magic<br>`use` unresolved, replace_power, replace_magic, add_enemy_stat | — | brak ścieżki |
| `counter_spell` | — | karta | częściowe |
| `crossing` | `destination` unresolved, current_field, chosen_field, same_ring, own_start + katalog fields | efekt | częściowe |
| `discard_cards` | `resource` gold, item, companion, spell<br>`amount` 1…2147483647 (zależny)<br>`all_cards` tak/nie | efekt, reakcja pola | częściowe |
| `discard_source` | — | karta, efekt | częściowe |
| `displace_defeated` | `count` 1…100<br>`sides` 2…1000 | postać | częściowe |
| `draw_cards` | `deck` encounter, spell, local<br>`amount` 1…2147483647 | efekt | częściowe |
| `draw_select` | `deck` unresolved, encounter, spell, local, cave, crypt, equipment, chosen<br>`quantity` unresolved, extra_one, double, fixed<br>`keep` unresolved, discard_one, keep_one, discard_half<br>`count` 1…2147483647 (zależny) | karta | częściowe |
| `drop_cards` | `resource` gold, item, companion, spell<br>`amount` 1…2147483647 (zależny)<br>`all_cards` tak/nie<br>`card` unresolved + katalog cards (zależny) | efekt, reakcja pola | częściowe |
| `duel_card` | `defeats` lista symboli | — | brak ścieżki |
| `eliminate` | — | — | brak ścieżki |
| `end_movement` | `resume` unresolved, next_turn, retry_next_turn | — | brak ścieżki |
| `enemy_health` | `initial` 1…2147483647<br>`on_win` −2147483648…2147483647<br>`on_loss` −2147483648…2147483647 | — | brak ścieżki |
| `exchange_card` | `offer` unresolved, source_card, drawn_card, field_card, chosen_card + katalog cards<br>`receive` unresolved, source_card, drawn_card, field_card, chosen_card, next_card + katalog cards | — | brak ścieżki |
| `extra_move` | `amount` 1…2147483647 | efekt | częściowe |
| `extra_turn` | `turns` 1…2147483647 | — | brak ścieżki |
| `fill_card_slots` | `deck` encounter, spell, local<br>`total` 1…2147483647 | plansza | częściowe |
| `fixed_movement` | `steps` 1…2147483647<br>`duration` unresolved, this_combat, next_turn, while_owned, turns, in_area, next_movement<br>`turns` 1…2147483647 (zależny)<br>`target` self, chosen, all, board, region<br>`board` unresolved + katalog boards (zależny)<br>`area` unresolved + katalog areas (zależny)<br>`start` next, current (zależny) | — | brak ścieżki |
| `force_route` | `destination` unresolved, current_field, chosen_field, same_ring, own_start + katalog fields<br>`duration` unresolved, this_combat, next_turn, while_owned, turns<br>`turns` 1…2147483647 (zależny) | — | brak ścieżki |
| `gain_stat` | `stat` health, power, magic<br>`amount` 1…2147483647<br>`target` self, one, area, all | efekt | częściowe |
| `grant_resource` | `resource` gold, item, companion, spell<br>`amount` 1…2147483647<br>`target` self, one, area, all | postać, efekt | częściowe |
| `heal` | `amount` 1…2147483647<br>`target` self, one, area, all | efekt | częściowe |
| `ignore_encounter` | `subject` unresolved, field_rule, field_card, demons, meetings, strangers, leave_drawn_face_down + katalog cards<br>`newly_drawn` tak/nie | postać, efekt, migawka, reakcja pola | częściowe |
| `inspect_deck` | `deck` unresolved, encounter, spell, local, cave, crypt, equipment, chosen<br>`amount` 1…2147483647 | — | brak ścieżki |
| `lose_item_or_companion` | `resource` item_or_companion, item, companion, selected | efekt, reakcja pola | częściowe |
| `lose_stat` | `stat` health, power, magic, gold<br>`amount` 1…2147483647<br>`target` self, one, area, all | postać, efekt | częściowe |
| `modify_stat` | `stat` health, power, magic<br>`delta` −2147483648…2147483647<br>`turns` 1…2147483647<br>`target` self, one, area, all | — | brak ścieżki |
| `move` | `steps` 1…2147483647<br>`direction` chosen, forward, backward | — | brak ścieżki |
| `move_card` | `card` unresolved, source_card, drawn_card, field_card, chosen_card, face_up_event + katalog cards<br>`destination` unresolved, current_field, chosen_field, same_ring, discard_pile, same_ring_unoccupied + katalog fields | karta | częściowe |
| `no_effect` | — | efekt | częściowe |
| `pay_cost` | `resource` gold, item, companion, spell<br>`amount` 1…2147483647 | — | brak ścieżki |
| `place_card` | `destination` unresolved, current_field, chosen_field, same_ring + katalog fields | — | brak ścieżki |
| `prevent_effect` | `effect` unresolved, combat_health_loss, owner_health_loss, targeted_spell<br>`target` self, one, area, all | postać, efekt, reakcja pola | częściowe |
| `ranged_attack` | `strength` 1…2147483647<br>`distance` 1…2147483647<br>`targets` unresolved, character, character_or_enemy | — | brak ścieżki |
| `recruit_companion` | `health_cost` 1…2147483647 | karta, efekt | częściowe |
| `redirect_spell` | `target` unresolved, self, owner, caster, chosen, encountered, defeated, winner | — | brak ścieżki |
| `relocate` | `destination` unresolved, current_field, chosen_field, same_ring, own_start + katalog fields<br>`arrival` unspecified, encounter, scripted, end_turn, next_turn<br>`target` self, one, area, all | karta, efekt | częściowe |
| `repeat_attack` | `except_spoils` health, gold, item, any_reward, unrestricted | postać | częściowe |
| `repeat_combat` | `number` 1…2147483647<br>`reset` unresolved, restart_on_loss, continue_series | — | brak ścieżki |
| `replace_character` | `character` unresolved, source_card, drawn_card, field_card, chosen_card + katalog cards<br>`retain` unresolved, all, nothing | — | brak ścieżki |
| `reroll` | `attempts` 1…2147483647<br>`context` any, prayer | postać | częściowe |
| `restore_initial_health` | `target` self, one | karta, efekt | częściowe |
| `restrict_action` | `action` unresolved, own_companions, use_spells, use_shield, take_turn, player_encounter | efekt | częściowe |
| `roll_dice` | `count` 1…100<br>`sides` 2…1000<br>`adjustment` none, add_power, add_magic, subtract_power, subtract_magic<br>`unmatched` unresolved, no_effect, clamp<br>`context` any, prayer, stat_check | postać, efekt | częściowe |
| `run_actions` | `scope` once, inventory, item, companion, players, alignment, ring<br>`alignment` good, neutral, evil (zależny)<br>`ring` unresolved + katalog rings (zależny) | efekt | częściowe |
| `scale_stat` | `value` unresolved, power, magic, health, gold, movement_roll<br>`factor` 1…2147483647 | — | brak ścieżki |
| `select_card` | `pool` unresolved, available, spells, runes<br>`card` unresolved, source_card, drawn_card, field_card, chosen_card + katalog cards | postać | częściowe |
| `set_alignment` | `alignment` good, evil, neutral, chosen | efekt | częściowe |
| `set_roll` | `choice` unresolved, chosen_face, chosen_move | — | brak ścieżki |
| `set_status` | `status` unresolved, petrified, outlaw, imprisoned, released, possessed<br>`duration` unresolved, this_combat, next_turn, while_owned, turns<br>`target` self, one, area, all<br>`turns` 1…2147483647 (zależny) | karta stanu i efekt | Czas w turach i wszystkie cele. Kod stanu jest widoczny w stanie postaci. Pozostałe czasy działania w etapie 8. |
| `shift_form` | `role` unresolved, companion, enemy | — | brak ścieżki |
| `shop` | `item` unresolved, source_card, drawn_card, field_card, chosen_card + katalog cards<br>`price` 0…2147483647 | efekt | częściowe |
| `show_alignment` | `good` reverse, front | karta, migawka | częściowe |
| `shuffle_deck` | `deck` unresolved, encounter, spell, local, cave, crypt, equipment, chosen | — | brak ścieżki |
| `skip_turns` | `turns` 1…2147483647<br>`includes_current` tak/nie<br>`target` self, one, area, ring, all | efekt | Zweryfikowano wybór adresata i odmowę w opublikowanym rzucie oraz odrębność obszaru i kręgu w próbie syntetycznej. |
| `spell_reserve` | `minimum` 0…2147483647 | postać | częściowe |
| `steal_spell` | `amount` 1…2147483647 | postać | częściowe |
| `substitute_combatant` | `fighter` unresolved, source_card, drawn_card, field_card, chosen_card + katalog cards<br>`duration` unresolved, this_combat, next_turn, while_owned, turns<br>`turns` 1…2147483647 (zależny) | — | brak ścieżki |
| `swap_cards` | `cards` unresolved, encounters_in_region, unoccupied_encounters | — | brak ścieżki |
| `trade` | `offer` power, magic, health, gold, item, companion, spell, unresolved, source_card<br>`offer_amount` 1…2147483647<br>`receive` power, magic, health, gold, item, companion, spell, unresolved, equipment_item<br>`receive_amount` 1…2147483647<br>`quantity` once, player | karta, postać, efekt | Wymiana statystyk i oddanie jednej karty za statystykę sprawdzają pełny koszt i nagrodę. Pokrycie sekwencji po przekroczeniu granicy decyzji lub rzutu pozostaje otwarte. |
| `transfer` | `resource` unresolved, power, magic, health, gold, item, companion, spell, source_card<br>`amount` 1…2147483647<br>`source` unresolved, self, owner, caster, chosen, encountered, defeated, winner<br>`recipient` unresolved, self, owner, caster, chosen, encountered, defeated, winner | postać | częściowe |
| `unload_carrier` | `contents` overflow, carried<br>`destination` field, lost | — | brak ścieżki |
| `use_field` | `field` unresolved, current_field, chosen_field, same_ring + katalog fields | — | brak ścieżki |
| `wager` | `game` symbol<br>`resource` unresolved, power, magic, health, gold, item, companion, spell | — | brak ścieżki |
| `win_combat` | `opponent` unresolved, any_enemy, demon, beast, non_demon, source_card, power_enemy, magic_enemy + katalog cards i grupy przeciwników | karta, postać | Sprawdzono odmowę i przyjęcie bezpośredniej wygranej z karty, wynik rzutu zdolności oraz wygraną przeciw generowanemu wrogowi. Złożone warunki i konteksty spoza tych ścieżek pozostają otwarte. |
| `win_game` | `target` self, one, area, all | — | brak ścieżki |

## Warunki

| Warunek | Parametry | Zastany zakres |
| --- | --- | --- |
| `resource_min` | `resource` power, magic, health, gold, item, companion, spell<br>`amount` 0…2147483647 | Efekt ogólny dla parametrów postaci, sprzedaż i wybrane reakcje. Zasoby kart wymagają szerszej obsługi. |
| `stat_below` | `stat` power, magic, health, gold<br>`amount` 0…2147483647 | Efekt ogólny dla wskazanego parametru. |
| `combat_result` | `result` loss, win, draw | Skonfigurowane wzorce walki, przede wszystkim reakcja na utratę Życia. |
| `in_combat` | — | Specjalna ścieżka premii wyposażenia. |
| `owns_source` | — | Wzorce reguł wyposażenia i reakcji wejścia. |
| `field_empty` | — | Efekt ogólny. Sprawdza rzeczywiste karty na polu rozpatrywanej postaci przy wykonaniu. |
| `alignment` | `alignment` good, evil, neutral | Efekt ogólny i niektóre reakcje wejścia. |
| `enemy_stat` | `stat` power, magic | Specjalne ścieżki premii i reakcji po walce. |
| `at_field` | `field` unresolved + katalog fields | Wzorce premii, reakcji wejścia i utraty karty. Publikacja sprawdza dostępność części odwołań. |
| `board_available` | `board` unresolved + katalog boards | Efekt ogólny. Daje wynik fałszywy, gdy migawka partii nie zawiera pól wskazanej planszy. Publikacja zgłasza tę sytuację. |
| `inventory_min` | `amount` 1…2147483647 | Reakcje wejścia i utraty karty. |
| `card_loss_resource` | `resource` item_or_companion, item, companion | Reakcja przed utratą karty. |
| `area_changed` | — | Czynność po dotarciu po przeniesieniu. |
