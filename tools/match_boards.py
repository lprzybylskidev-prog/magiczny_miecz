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
                             image=board["image"], pawn=dict(x=x / width, y=y / height))
                actions = self.assignments.get(key, [])
                draws = [action for action in actions if action["mechanic_id"] == "fill_card_slots"]
                try:
                    if draws:
                        draw = draws[0]
                        draw_index = actions.index(draw) + 1
                        if len(draws) != 1 or draw["trigger"] != "on_enter" or draw.get("optional") or draw.get("condition") \
                                or draw["parameters"]["deck"] != "encounter":
                            raise ValueError(f"Nieobsługiwane przypisanie {draw_index} (fill_card_slots).")
                        space["draw"] = dict(deck=ENCOUNTERS, slots=draw["parameters"]["total"])
                    instructions = [action for action in actions if action["mechanic_id"] != "fill_card_slots"]
                    space["effects"] = self.effects.compile_actions(record, instructions, "on_enter")
                    if not actions:
                        raise ValueError("Brak przypisania pola.")
                except (KeyError, ValueError) as error:
                    self.report(key, "pole", str(error), blocking=True)
                spaces[key] = space

            for link in board["links"]:
                start, end = link["start"], link["end"]
                direction = link.get("direction")
                roll = link.get("roll")
                kind = link["kind"]
                if (kind not in {"path", "wrap"} or start not in spaces or end not in spaces
                        or roll is not None and (roll not in range(1, 5) or direction is None)
                        or kind == "wrap" and roll is None):
                    self.report(start, f"trasa → {end}", "Niespójna lub nieobsługiwana trasa.", blocking=True)
                    continue
                spaces[start]["links"].append(dict(destination=end, direction=direction or "forward", roll=roll, kind=kind))
                if link["two_way"]:
                    reverse = {"north": "south", "south": "north", "east": "west", "west": "east"}.get(direction)
                    reverse_roll = (roll + 1) % 4 + 1 if roll is not None else None
                    spaces[end]["links"].append(dict(destination=start, direction=reverse or "backward",
                                                     roll=reverse_roll, kind=kind))
        return list(spaces.values())
