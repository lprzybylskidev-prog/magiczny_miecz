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
