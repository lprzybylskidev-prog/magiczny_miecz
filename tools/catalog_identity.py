"""Stable definition identifiers shared by catalog versions and publications."""

from uuid import UUID, uuid4, uuid5


_NAMESPACE = UUID("7fa9d51b-e1cb-4890-823d-bdc6ef174493")


def source_uuid(kind: str, identifier: str) -> str:
    return str(uuid5(_NAMESPACE, f"{kind}/{identifier}"))


def require_uuid(value) -> str:
    if not isinstance(value, str):
        raise ValueError("Identyfikator UUID musi być tekstem.")
    try:
        identifier = UUID(value)
    except ValueError as error:
        raise ValueError(f"Nieprawidłowy UUID {value}.") from error
    if str(identifier) != value or identifier.int == 0:
        raise ValueError(f"Nieprawidłowy UUID {value}.")
    return value


def source_records(snapshot):
    for card in snapshot["cards"]:
        yield "card", card["id"], card
    for board in snapshot["boards"]:
        yield "board", board["id"], board
        for field in board["fields"]:
            yield "field", field["id"], field


def register_sources(connection, snapshot, *, existing_only=False):
    for kind, identifier, record in source_records(snapshot):
        supplied = require_uuid(record["uuid"]) if "uuid" in record else None
        if existing_only and supplied is None:
            continue
        row = connection.execute("SELECT uuid FROM definition_ids WHERE kind=? AND source_id=?",
                                 (kind, identifier)).fetchone()
        if row:
            value = row["uuid"]
            if supplied is not None and supplied != value:
                raise ValueError(f"{identifier} · UUID jest inny niż zapisany dla tej definicji.")
        else:
            value = supplied or source_uuid(kind, identifier)
            if connection.execute("SELECT 1 FROM definition_ids WHERE uuid=?", (value,)).fetchone():
                raise ValueError(f"{identifier} · UUID jest już przypisany innej definicji.")
            connection.execute("INSERT INTO definition_ids VALUES (?, ?, ?)", (kind, identifier, value))
        record["uuid"] = value


def assign_group_ids(groups, previous, *, migration_origin=None):
    for identifier, group in groups.items():
        value = previous.get(identifier, {}).get("uuid")
        supplied = require_uuid(group["uuid"]) if "uuid" in group else None
        if migration_origin is not None:
            group["uuid"] = supplied or value or source_uuid("group", f"{migration_origin}/{identifier}")
        elif supplied is not None and supplied != value:
            raise ValueError(f"{identifier} · UUID grupy nadaje edytor.")
        else:
            group["uuid"] = value or str(uuid4())


def definition_index(snapshot, bank=None):
    found = {}

    def add(value, kind, identifier, name, **related):
        value = require_uuid(value)
        if value in found:
            raise ValueError(f"{identifier} · UUID jest już przypisany innej definicji.")
        found[value] = dict(uuid=value, kind=kind, id=identifier, name=name, **related)

    for kind, identifier, record in source_records(snapshot):
        add(record["uuid"], kind, identifier, record.get("name") or identifier)
    for identifier, group in snapshot.get("opponent_groups", {}).items():
        add(group["uuid"], "group", identifier, group["name"])
    if bank:
        for kind, records in (("mechanic", bank.definitions), ("condition", bank.conditions)):
            for identifier, record in records.items():
                add(record["uuid"], kind, identifier, record["name"])
    return found
