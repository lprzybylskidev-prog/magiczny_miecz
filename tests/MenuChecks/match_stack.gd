extends "roster.gd"


func _initialize() -> void:
	call_deferred("test_stack")


func click_at(position: Vector2) -> void:
	for pressed in [true, false]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.position = position
		click.pressed = pressed
		root.push_input(click, true)


func test_stack() -> void:
	var scene := load("res://scenes/bootstrap.tscn").instantiate() as Control
	root.add_child(scene)
	await create_timer(0.25).timeout
	expect(root.mode == Window.MODE_WINDOWED and root.size == Vector2i(640, 480),
		"The test profile opens a 640 × 480 window")
	press(scene, "Nowa gra")
	for index in range(4):
		press(scene, "+ Dodaj gracza")
	for index in range(6):
		press(scene, "Losowa postać", index)
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	var speed := scene.find_child("Speed", true, false) as OptionButton
	speed.select(3)
	speed.item_selected.emit(3)
	press(scene, "Rzuć na ruch")
	press(scene, "Idź · Bezdroża")
	press(scene, "Potwierdź · Idź · Bezdroża")
	expect(has_label(scene, "Koniec tury"), "All drawn cards were resolved")
	var board := scene.find_child("MatchBoard", true, false) as Control
	var players := scene.find_child("Players", true, false)
	var names := children_of_type(players, "Button").map(func(player): return player.text)
	var setup: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://assets/match_catalog.json")).setup
	var space: Dictionary = setup.spaces.filter(func(field): return field.name == "Bezdroża")[0]
	var definition: Dictionary = setup.boards.filter(func(entry): return entry.id == space.board)[0]
	press(scene, "Całość")
	for index in range(names.size()):
		await RenderingServer.frame_post_draw
		var geometry := board_geometry(board, definition, space)
		var width: float = geometry.width
		var position: Vector2 = geometry.center + Vector2((index % 3 - 1) * (width + 5),
			floorf(index / 3.0) * (width * 1.16 + 5))
		click_at(position)
		expect(has_label(scene, names[index] + " ·"), "Pawn at shared field is individually selectable: " + names[index])
	await RenderingServer.frame_post_draw
	await capture("six_pawns_shared_field")
	var geometry := board_geometry(board, definition, space)
	click_at(geometry.center - Vector2(0, 14 + geometry.width * 0.58))
	await RenderingServer.frame_post_draw
	var close := button(scene, "Zamknij stos")
	expect(close.has_focus(), "Opening the stack places focus on its close button")
	expect(board.get_global_rect().grow(1).encloses(close.get_global_rect()), "The stack close button fits the board")
	var last := button(scene, "Karta próby 12")
	var scroll := last.get_parent().get_parent() as ScrollContainer
	if scroll != null:
		for index in range(12):
			send_key(KEY_TAB)
			await process_frame
		await RenderingServer.frame_post_draw
		var offset := scroll.scroll_vertical
		expect(last.has_focus() and offset > 0, "Tab scrolls the stack to its twelfth public card")
		expect(board.get_global_rect().grow(1).encloses(last.get_global_rect()), "The last card can be brought into the board viewport")
		expect(scroll.get_global_rect().grow(1).encloses(last.get_global_rect()), "The last card is visible in the stack viewport")
		send_key(KEY_ENTER)
		expect(has_label(scene, "Opis karty próby 12."), "Stack selection shows the correct card")
		expect(last.has_focus() and scroll.scroll_vertical == offset, "Selection preserves stack focus and scroll")
		await capture("last_card_in_long_stack")
		press(scene, "Zamknij stos")
		expect(board.has_focus(), "Closing the stack restores board focus")
	press(scene, "Odrzucone · 1")
	expect(has_label(scene, "Karta próby 13"), "The discard pile shows the discarded card")
	if errors == 0:
		print("MATCH_SHARED_FIELD_STACK_OK")
	quit(errors)


func board_geometry(board: Control, definition: Dictionary, field: Dictionary) -> Dictionary:
	var bounds := board.get_global_rect()
	var aspect: float = float(definition.width) / float(definition.height) / 0.84
	var fitted := minf(bounds.size.x - 12, (bounds.size.y - 12) * aspect)
	var pawn := Vector2(field.pawn.x, field.pawn.y)
	var x := (pawn.x - 0.5) * (0.77 + 0.23 * pawn.y)
	return {"center": bounds.get_center() + Vector2(x * fitted, (pawn.y - 0.5) * fitted / aspect),
		"width": clampf(fitted * 0.045, 16, 58)}
