"""Children of an assignment, in execution order within each list."""

from uuid import NAMESPACE_URL, uuid5


def action_lists(action):
    if "actions" in action:
        yield action["actions"]
    for branch in action.get("branches", []):
        yield branch["actions"]


def walk_actions(actions):
    for action in actions:
        yield action
        for children in action_lists(action):
            yield from walk_actions(children)


def migrate_linear_groups(assignments):
    """Keep custom captions as source metadata when flattening an old sequence."""
    changed = False
    for records in assignments.values():
        for actions in records.values():
            for action in walk_actions(actions):
                if action["mechanic_id"] not in {"run_actions", "relocate"} or "branches" not in action:
                    continue
                branches = action.pop("branches")
                action["actions"] = [child for branch in branches for child in branch["actions"]]
                default = "Czynności" if action["mechanic_id"] == "run_actions" else "Po przeniesieniu"
                if any(branch["label"] != default for branch in branches):
                    action["legacy_group_labels"] = [
                        dict(label=branch["label"], count=len(branch["actions"])) for branch in branches
                    ]
                changed = True
    return changed


def migrate_choice_branches(assignments):
    """Give old choices stable IDs shared by copies of the same source data."""
    changed = False
    for scope, records in assignments.items():
        for record, actions in records.items():
            for index, action in enumerate(walk_actions(actions)):
                if action["mechanic_id"] != "choose_action":
                    continue
                for position, branch in enumerate(action.get("branches", [])):
                    if "label" not in branch:
                        continue
                    key = f"magiczny_miecz/{scope}/{record}/{index}/{position}"
                    branch["id"] = uuid5(NAMESPACE_URL, key).hex
                    branch["presentation"] = {"caption": branch.pop("label")}
                    changed = True
    return changed


def extract_choice_captions(assignments):
    captions = {}
    for records in assignments.values():
        for record, actions in records.items():
            for action in walk_actions(actions):
                if action["mechanic_id"] != "choose_action":
                    continue
                for branch in action.get("branches", []):
                    if (presentation := branch.pop("presentation", None)) is not None:
                        captions.setdefault(record, {})[branch["id"]] = presentation["caption"]
    return captions
