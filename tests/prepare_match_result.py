"""Build synthetic match UI scenarios in disposable copies of match_catalog.json."""
import json
import sys
from pathlib import Path


def prepare(source: Path, destination: Path, scenario: str | None = None) -> None:
    package = json.loads(source.read_text())
    setup = package["setup"]
    setup.pop("playerContest", None)
    setup["characterPool"] = [
        {key: value for key, value in character.items()
         if key in {"name", "startSpace", "alignment", "characterCard", "initialStats"}}
        for character in setup["characterPool"]
    ]
    challenge = []
    if scenario in {"reaction", "planned-reaction"}:
        setup.pop("handLimit", None)
        deck = next(deck for deck in setup["decks"] if deck["id"] == setup["spellDeck"])
        deck["shuffle"] = False
        deck["cards"] = list(dict.fromkeys(deck["cards"]))[:2]
        setup["characterPool"] = setup["characterPool"][:2]
        for player in setup["characterPool"]:
            player["startingSpells"] = 1
        for index, card in enumerate(setup["cards"]):
            if card["id"] in deck["cards"]:
                visible = {key: value for key, value in card.items()
                           if key in {"id", "image", "backImage", "category"}}
                setup["cards"][index] = dict(visible, name=f"Zaklęcie próby {card['id']}", handTiming="openingSpell",
                                             effects=[dict(type="changeStat", stat="gold", amount=1)])
        if scenario == "planned-reaction":
            deck["cards"] *= 2
            for player in setup["characterPool"]:
                player["startingSpells"] = 2
    elif scenario == "nested-targets":
        for player in setup["characterPool"]:
            player["initialStats"].update(gold=1, magic=2)
        challenge = [dict(type="group", scope="once", effects=[
            dict(type="playerTargets", target="one", effect=dict(type="changeStat", stat=stat, amount=amount))
            for stat, amount in (("gold", 2), ("magic", 3))
        ])]
    elif scenario == "inventory":
        challenge = [
            dict(type="changeStat", stat="gold", amount=2),
            dict(type="changeStat", stat="magic", amount=3),
            dict(type="inventoryLoss", resource="item"),
            dict(type="inventoryLoss", resource="item")
        ]
        prepare_inventory(setup)
    elif scenario is not None and scenario not in {"stack", "ability-plan", "autosave", "journal", "save-phases"}:
        combat_stat = "power" if scenario == "group-battle" else scenario
        opponent = next(card["id"] for card in setup["cards"] if card.get("remainUnlessWon"))
        if scenario != "group-battle":
            challenge = [dict(type="challenge", stat=combat_stat, target=1, isCombat=True, opponent=opponent)]
        for character in setup["characterPool"]:
            character["combatRollRule"] = dict(stat=combat_stat, count=2, choice="highest", optional=True)
    target = next(field for field in setup["spaces"] if field["name"] == "Bezdroża")
    for field in setup["spaces"]:
        field["links"] = [dict(destination=target["id"], direction="forward")]
        field.update(progressReward=1, isFinish=scenario is None, effects=challenge)
        field.pop("draw", None)
        if scenario == "autosave":
            field["fixedMovement"] = 1
    if scenario == "stack":
        prepare_stack(setup, target)
    elif scenario == "group-battle":
        prepare_group_battle(setup, target)
    elif scenario == "ability-plan":
        prepare_ability_plan(setup, target)
    elif scenario in {"journal", "save-phases"}:
        deck = next(deck for deck in setup["decks"] if not deck.get("isPrivate"))
        card = dict(id="test.journal.reward", name="Nagroda próby", resolutionOrder=1, effects=[
            dict(type="changeStat", stat="gold", amount=2),
            dict(type="choose", kind="optionalAction", source="test.journal.reward", optional=True, options=[dict(id="apply", effects=[
                dict(type="changeStat", stat="gold", amount=3)
            ])])
        ])
        setup["cards"].append(card)
        deck.update(cards=[card["id"]], shuffle=False)
        target["draw"] = dict(deck=deck["id"], slots=1)
        for character in setup["characterPool"]:
            character["initialStats"]["gold"] = 1
        if scenario == "save-phases":
            setup.pop("handLimit", None)
            spell_deck = next(deck for deck in setup["decks"] if deck.get("isPrivate"))
            spell = dict(id="test.save.restore", name="Zaklęcie próby zapisu", handTiming="restorePlayer",
                         effects=[dict(type="changeStat", stat="gold", amount=1)])
            setup["cards"].append(spell)
            spell_deck.update(cards=[spell["id"]] * 2, shuffle=False)
            for character in setup["characterPool"]:
                character["startingSpells"] = 1
    destination.write_text(json.dumps(package, ensure_ascii=False), encoding="utf-8")


def prepare_stack(setup: dict, target: dict) -> None:
    deck = next(deck for deck in setup["decks"] if not deck.get("isPrivate"))
    template = next(card for card in setup["cards"] if card["id"] in deck["cards"])
    cards = [
        dict(id=f"test.stack.{index}", name=f"Karta próby {index:02}", image=template["image"],
             description=f"Opis karty próby {index:02}.", remainOnField=index < 13)
        for index in range(1, 14)
    ]
    setup["cards"].extend(cards)
    deck.update(cards=[card["id"] for card in cards], shuffle=False)
    target.update(fixedMovement=1, stayRoll=1, links=[], draw=dict(deck=deck["id"], slots=len(cards)))
    for player in setup["characterPool"]:
        player["startSpace"] = target["id"]


def prepare_inventory(setup: dict) -> None:
    setup.pop("handLimit", None)
    spell_deck = next(deck for deck in setup["decks"] if deck.get("isPrivate"))
    template = next(card for card in setup["cards"] if card["id"] in spell_deck["cards"])
    spells = []
    for index in (1, 2):
        spell = dict(id=f"test.inventory.spell.{index}", name=f"Prywatna karta {index}", category="zaklecie",
                     image=template["image"], backImage=spell_deck["backImage"], handTiming="beforeRoll",
                     effects=[dict(type="changeStat", stat="power", amount=1)])
        spells.append(spell)
    spell_deck.update(shuffle=False, cards=[spell["id"] for spell in spells])
    equipment = next(card for card in setup["cards"] if card.get("category") == "wyposazenie")
    items = [dict(id=f"test.inventory.item.{index}", name=f"Wyposażenie próby {index:02}",
                  category="wyposazenie", image=equipment["image"], description=f"Opis wyposażenia {index:02}.",
                  collect=True, canSell=True) for index in range(1, 13)]
    setup["cards"].extend(items + spells)
    for player in setup["characterPool"]:
        player.update(initialCards=[item["id"] for item in items], startingSpells=1)


def prepare_group_battle(setup: dict, target: dict) -> None:
    deck = next(deck for deck in setup["decks"] if not deck.get("isPrivate"))
    template = next(card for card in setup["cards"] if card.get("remainUnlessWon"))
    cards = []
    for index in (1, 2):
        identifier = f"test.opponent.{index}"
        cards.append(dict(id=identifier, name=f"Przeciwnik próby {index}", image=template["image"],
                          remainUnlessWon=True, resolutionOrder=2,
                          effects=[dict(type="challenge", stat="power", target=1, isCombat=True, opponent=identifier)]))
    setup["cards"].extend(cards)
    deck.update(cards=[card["id"] for card in cards], shuffle=False)
    target.update(draw=dict(deck=deck["id"], slots=len(cards)))


def prepare_ability_plan(setup: dict, target: dict) -> None:
    deck = next(deck for deck in setup["decks"] if not deck.get("isPrivate"))
    card = dict(id="test.ability.meeting", name="Spotkanie próby", encounterKind="meetings", remainOnField=True,
                effects=[dict(type="changeStat", stat="gold", amount=-1)])
    setup["cards"].append(card)
    deck.update(cards=[card["id"]], shuffle=False)
    target.update(draw=dict(deck=deck["id"], slots=1))
    for character in setup["characterPool"]:
        character["initialStats"]["gold"] = 3
        character["encounterAbilities"] = [dict(subject="meetings", optional=True)]


if __name__ == "__main__":
    prepare(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3] if len(sys.argv) > 3 else None)
