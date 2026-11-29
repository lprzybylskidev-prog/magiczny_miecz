extends "roster.gd"


func _initialize() -> void:
	call_deferred("test_boards")


func test_boards() -> void:
	var scene := load("res://scenes/bootstrap.tscn").instantiate() as Control
	root.add_child(scene)
	await process_frame
	var setup: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://assets/match_catalog.json")).setup
	var addition: Dictionary = setup.boards.filter(func(board): return board.rings.is_empty())[0]
	var home: Dictionary = setup.boards.filter(func(board): return not board.rings.is_empty())[0]
	press(scene, "Nowa gra")
	for index in [0, 1]:
		press(scene, "Wybierz postać")
		press(scene, setup.characterPool[index].name)
		press(scene, "Zatwierdź postać")
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	await process_frame
	var tab_list := scene.find_child("BoardTabs", true, false)
	var rings := scene.find_child("RingList", true, false) as OptionButton
	expect(tab_list.get_child_count() == 2, "Published boards create two tabs")
	var first_tab: Button
	var extra_tab: Button
	for tab in tab_list.get_children():
		expect(tab.text.ends_with(" · 1"), "Each board counts its character")
		if tab.text.contains(home.name):
			first_tab = tab
		elif tab.text.contains(addition.name):
			extra_tab = tab
		if tab.text.begins_with("▶ "):
			expect(tab.button_pressed, "Automatic camera follows the active character's board")
	if "--dev-move" in OS.get_cmdline_user_args():
		await check_development_move(scene, setup, first_tab, extra_tab, home, addition)
		if errors == 0:
			print("MATCH_DEV_BOARD_MOVE_OK")
		quit(errors)
		return
	if extra_tab != null:
		extra_tab.pressed.emit()
		expect(not rings.visible, "Extra board has no ring controls")
		await create_timer(0.3).timeout
		await capture("additional_board")
	if first_tab != null:
		first_tab.pressed.emit()
		expect(rings.visible and rings.item_count == home.rings.size() + 1, "Main board displays only published rings")
		await capture("main_board_tab")
	if first_tab != null and extra_tab != null and DisplayServer.get_name() != "headless":
		await check_manual_views(scene, first_tab, extra_tab)
	press(scene, "Podążaj")
	if tab_list.get_children().any(func(tab): return tab.text.begins_with("▶ ") and tab.text.contains(addition.name)):
		press(scene, "Rzuć na ruch")
		press(scene, "Zakończ turę")
		press(scene, "Gotowy")
	press(scene, "Podążaj")
	press(scene, "Rzuć na ruch")
	var movement := children_of_type(scene, "Button").filter(
		func(control): return control.is_visible_in_tree() and control.text.begins_with("Idź ·"))
	expect(not movement.is_empty(), "Home board has a legal route")
	if not movement.is_empty():
		var target: String = movement[0].text
		movement[0].pressed.emit()
		press(scene, "Potwierdź · " + target)
		var on_addition := tab_list.get_children().any(func(tab):
			return tab.text.contains(addition.name) and tab.button_pressed and tab.text.ends_with(" · 2"))
		expect(on_addition, "Published relocation updates camera and player counts across boards")
		if on_addition and "--long-history" in OS.get_cmdline_user_args():
			await check_long_history(scene)
	if errors == 0:
		print("MATCH_MULTIPLE_BOARDS_OK")
	quit(errors)


func check_development_move(scene: Node, setup: Dictionary, first: Button, second: Button,
		home: Dictionary, addition: Dictionary) -> void:
	var dev := scene.find_child("Development", true, false) as Button
	dev.button_pressed = true
	var occupied: Array = setup.characterPool.slice(0, 2).map(func(player): return player.startSpace)
	var field: Dictionary = setup.spaces.filter(func(space):
		return space.board == home.id and space.id not in occupied)[0]
	var destination: Dictionary = setup.spaces.filter(func(space): return space.board == addition.id)[0]
	var board := scene.find_child("MatchBoard", true, false) as Control
	first.pressed.emit()
	await select_board_field(scene, board, home, field)
	press(scene, "Przenieś postać")
	await process_frame
	var dialog := scene.find_child("MoveDialog", true, false) as ConfirmationDialog
	var players := dialog.find_child("MovePlayer", true, false) as OptionButton
	var mode := dialog.find_child("MoveMode", true, false) as OptionButton
	var relocating: int = 0 if setup.characterPool[0].startSpace == destination.id else 1
	players.select(relocating)
	players.item_selected.emit(relocating)
	dialog.confirmed.emit()
	await process_frame
	await process_frame
	expect(first.text.ends_with(" · 2") and second.text.ends_with(" · 0"),
		"Moving without exploration changes boards without applying the home field effect")
	second.pressed.emit()
	await select_board_field(scene, board, addition, destination)
	press(scene, "Przenieś postać")
	await process_frame
	players.select(relocating)
	players.item_selected.emit(relocating)
	expect(not mode.is_item_disabled(1), "The selected player can explore the destination")
	mode.select(1)
	dialog.confirmed.emit()
	await process_frame
	await process_frame
	expect(second.button_pressed and second.text.ends_with(" · 1") and first.text.ends_with(" · 1"),
		"Moving with exploration displays the destination board and updates both counts")


func select_board_field(scene: Node, board: Control, data: Dictionary, field: Dictionary) -> void:
	press(scene, "Całość")
	await create_timer(0.65).timeout
	var bounds := board.get_global_rect()
	var aspect: float = float(data.width) / float(data.height) / 0.84
	var fitted := minf(bounds.size.x - 12, (bounds.size.y - 12) * aspect)
	var pawn := Vector2(field.pawn.x, field.pawn.y)
	var x: float = (pawn.x - 0.5) * (0.77 + 0.23 * pawn.y)
	var click := InputEventMouseButton.new()
	click.button_index = MOUSE_BUTTON_LEFT
	click.position = bounds.get_center() + Vector2(x * fitted, (pawn.y - 0.5) * fitted / aspect)
	click.pressed = true
	root.push_input(click, true)
	click = click.duplicate()
	click.pressed = false
	root.push_input(click, true)
	await process_frame


func read_board(board: Control) -> PackedByteArray:
	await create_timer(0.85).timeout
	await RenderingServer.frame_post_draw
	return root.get_texture().get_image().get_region(Rect2i(board.get_global_rect())).get_data()


func manual_view(scene: Node, board: Control, zoom_steps: int) -> PackedByteArray:
	press(scene, "Całość")
	var fitted := await read_board(board)
	for index in range(zoom_steps):
		scene.find_child("ZoomIn", true, false).pressed.emit()
	var zoomed := await read_board(board)
	expect(zoomed != fitted, "Manual zoom changes the rendered board")
	var origin := board.get_global_rect().get_center()
	var offset := Vector2(28, 17)
	for down in [true, false]:
		var drag := InputEventMouseButton.new()
		drag.button_index = MOUSE_BUTTON_RIGHT
		drag.position = origin if down else origin + offset
		drag.pressed = down
		root.push_input(drag, true)
		if down:
			var motion := InputEventMouseMotion.new()
			motion.position = origin + offset
			motion.relative = offset
			motion.button_mask = MOUSE_BUTTON_MASK_RIGHT
			root.push_input(motion, true)
	var leave := InputEventMouseMotion.new()
	leave.position = Vector2(2, 2)
	root.push_input(leave, true)
	var panned := await read_board(board)
	expect(panned != zoomed, "Mouse drag changes the center of the zoomed board")
	return panned


func check_manual_views(scene: Node, first: Button, second: Button) -> void:
	var board := scene.find_child("MatchBoard", true, false) as Control
	var main_view := await manual_view(scene, board, 2)
	second.grab_focus()
	send_key(KEY_ENTER)
	expect(second.button_pressed and second.has_focus(), "Board tab can be activated with Enter and keeps focus")
	var additional_view := await manual_view(scene, board, 3)
	press(scene, "Podążaj")
	var automatic := await read_board(board)
	expect(automatic != (main_view if first.button_pressed else additional_view),
		"Automatic follow changes the active player's camera")
	first.pressed.emit()
	expect(await read_board(board) == main_view, "Main board restores the exact manual center and zoom")
	await capture("restored_main_board")
	second.pressed.emit()
	expect(await read_board(board) == additional_view, "Extra board restores the exact manual center and zoom")
	await capture("restored_additional_board")


func check_long_history(scene: Node) -> void:
	var speed := scene.find_child("Speed", true, false) as OptionButton
	speed.select(3)
	speed.item_selected.emit(3)
	for index in range(38):
		press(scene, "Zakończ turę")
		press(scene, "Gotowy")
		press(scene, "Rzuć na ruch")
		await process_frame
	var rows := scene.find_child("History", true, false) as VBoxContainer
	var scroll := scene.find_child("HistoryScroll", true, false) as ScrollContainer
	expect(rows.get_child_count() == 101, "The initial history window contains 100 events and a pager")
	var newest := rows.get_child(0)
	var pager := button(scene, "Starsze zdarzenia")
	pager.grab_focus()
	if DisplayServer.get_name() != "headless":
		scroll.ensure_control_visible(pager)
		expect(scroll.scroll_vertical > 0, "The history scroll reaches the pager")
	send_key(KEY_ENTER)
	await process_frame
	var focus := root.gui_get_focus_owner()
	expect(rows.get_child_count() > 100 and rows.get_child(0) == newest, "Older events append without replacing recent rows")
	expect(focus is Button and focus.get_parent() == rows and focus.get_index() >= 100,
		"Focus advances to an older history link")
	if focus is Button and focus.get_parent() == rows:
		var text: String = focus.text
		await capture("older_history")
		send_key(KEY_ENTER)
		if text.contains("rozpoczyna turę") or text.contains("przechodzi na pole"):
			expect(has_label(scene, "Pole dodatkowej planszy w próbie 5B."), "History link selects a published field")
	if errors == 0:
		print("MATCH_LONG_HISTORY_OK")
