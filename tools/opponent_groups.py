"""Versioned opponent groups and references in assignment trees."""

import re

from .assignment_tree import walk_actions
from .card_fields import ENCOUNTERS, ENEMIES


GROUP_PREFIX = "group_"
GROUP_ID = re.compile(r"group_[a-z0-9_]{1,64}")
PRINTED_KINDS = {"wrog": "enemies", "wrog_demon": "demons", "wrog_bestia": "beasts",
                 "demon": "demons", "beast": "beasts"}
OPPONENT_FILTERS = {
    "any_enemy": "Dowolny wróg", "wrog": "Wróg zwykły", "wrog_demon": "Demon",
    "wrog_bestia": "Bestia", "non_demon": "Wróg poza Demonem",
    "power_enemy": "Wróg walczący na Miecz", "magic_enemy": "Wróg walczący na Magię",
}


def runtime_selector(value):
    return PRINTED_KINDS.get(value, value)


def is_enemy_card(card):
    return card.get("face") == "awers" and card.get("type") in ENCOUNTERS and card.get("subtype") in ENEMIES


def enemy_cards(cards):
    return {card["id"]: card for card in cards if is_enemy_card(card)}


def validate_groups(groups, cards):
    if not isinstance(groups, dict) or len(groups) > 100:
        raise ValueError("Podaj do 100 grup przeciwników.")
    enemies = enemy_cards(cards)
    card_ids = {card["id"] for card in cards}
    for identifier, group in groups.items():
        if not isinstance(identifier, str) or not GROUP_ID.fullmatch(identifier) or identifier in card_ids:
            raise ValueError(f"Nieprawidłowy identyfikator grupy: {identifier}.")
        if (not isinstance(group, dict) or (group.keys() - {"name", "cards", "uuid"} or not {"name", "cards"} <= group.keys()) or
                not isinstance(group["name"], str) or not group["name"].strip() or len(group["name"]) > 120):
            raise ValueError(f"Grupa {identifier} wymaga nazwy do 120 znaków i listy kart.")
        members = group["cards"]
        if not isinstance(members, list):
            raise ValueError(f"Grupa {identifier} wymaga listy kart.")
        for card in members:
            if not isinstance(card, str) or card not in enemies:
                raise ValueError(f"Grupa {group['name']} · karta {card} nie jest dostępnym wrogiem.")
        if len(set(members)) != len(members):
            raise ValueError(f"Grupa {identifier} zawiera powtórzone karty.")


def group_references(assignments):
    for records in assignments.values():
        for record, actions in records.items():
            for index, action in enumerate(walk_actions(actions), 1):
                params = action["parameters"]
                memberships = params.get("opponent_groups")
                references = [action.get("opponent"), params.get("opponent")]
                if action["mechanic_id"] == "ignore_encounter":
                    references.append(params.get("subject"))
                if isinstance(memberships, list):
                    references.extend(memberships)
                for reference in dict.fromkeys(value for value in references
                                               if isinstance(value, str) and value.startswith(GROUP_PREFIX)):
                    yield reference, record, f"{index} ({action['mechanic_id']})"


def card_filter_references(assignments, card_ids):
    for records in assignments.values():
        for record, actions in records.items():
            for index, action in enumerate(walk_actions(actions), 1):
                filters = [action.get("opponent")]
                if action["mechanic_id"] in {"avoid_combat", "win_combat"}:
                    filters.append(action["parameters"]["opponent"])
                for card in dict.fromkeys(value for value in filters if value in card_ids):
                    yield card, record, f"{index} ({action['mechanic_id']})"
