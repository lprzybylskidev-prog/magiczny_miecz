from .board_routes import directed_routes
from .match_effects import ENCOUNTERS


class BoardCompiler:
    def __init__(self, boards, assignments, effects, report):
        self.boards = boards
        self.assignments = assignments
        self.effects = effects
        self.report = report

    def compile(self):
        spaces = {}
        for board in self.boards:
            width, height = board["size"]
            for record in board["fields"]:
                key = record["id"]
                x, y = record["pawn"]
                space = dict(id=key, name=record["name"], links=[], description=record["text"] or "",
                             area=record["area"], areaName=board["areas"][record["area"]], board=board["id"],
                             image=board["image"], pawn=dict(x=x / width, y=y / height),
                             polygon=[dict(x=x / width, y=y / height) for x, y in record["polygon"]],
                             previewRotation=record.get("source", {}).get("ocr_rotation", 0))
                if "uuid" in record:
                    space["uuid"] = record["uuid"]
                try:
                    space.update(self.compile_field_rules(record))
                except (KeyError, ValueError) as error:
                    self.report(key, "pole", str(error), blocking=True)
                spaces[key] = space

            movement = board.get("movement", {})
            for link in board["links"]:
                for start, end, direction, roll in directed_routes(link):
                    space = spaces[start]
                    space["links"].append(dict(destination=end, direction=direction, roll=roll, kind=link["kind"]))
                    if roll is not None:
                        if "stay_roll" in movement:
                            space["stayRoll"] = movement["stay_roll"]
                        if "choice_roll" in movement:
                            space["choiceRoll"] = movement["choice_roll"]
        return list(spaces.values())

    def compile_field_rules(self, record):
        actions = self.assignments.get(record["id"], [])
        if not actions:
            raise ValueError("Brak przypisania pola.")
        result = {}
        draws = [action for action in actions if action["mechanic_id"] == "fill_card_slots"]
        if draws:
            draw = draws[0]
            draw_index = actions.index(draw) + 1
            if (len(draws) != 1 or draw["trigger"] != "on_enter" or draw.get("optional") or draw.get("condition")
                    or "opponent" in draw or draw["parameters"]["deck"] != "encounter"):
                raise ValueError(f"Nieobsługiwane przypisanie {draw_index} (fill_card_slots).")
            result["draw"] = dict(deck=ENCOUNTERS, slots=draw["parameters"]["total"])
        instructions = [action for action in actions if action["mechanic_id"] != "fill_card_slots"]
        result["effects"] = self.effects.compile_actions(record, instructions, "on_enter")
        return result
