extends "roster.gd"


func _initialize() -> void:
	call_deferred("test_match")


func assert_visible_in_window(control: Control, caption: String) -> void:
	if DisplayServer.get_name() != "headless":
		expect(root.get_visible_rect().grow(2).encloses(control.get_global_rect()), caption)


func assert_overlay_layout(scene: Node, action: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	var panel := scene.find_child("OverlayPanel", true, false) as PanelContainer
	var action_button := button(panel, action)
	var font := action_button.get_theme_font("font")
	var font_size := action_button.get_theme_font_size("font_size")
	var text_width := font.get_string_size(action, HORIZONTAL_ALIGNMENT_LEFT, -1, font_size).x
	assert_visible_in_window(panel, "Match overlay fits inside the window")
	expect(panel.size.x >= 300 and action_button.size.x > text_width, "Overlay leaves room for its title and action")


func click_field(board: Control, data: Dictionary, space: Dictionary, double_click: bool) -> void:
	var bounds := board.get_global_rect()
	var aspect: float = float(data.width) / float(data.height) / 0.84
	var fitted := minf(bounds.size.x - 12, (bounds.size.y - 12) * aspect)
	var pawn := Vector2(space.pawn.x, space.pawn.y)
	var x: float = (pawn.x - 0.5) * (0.77 + 0.23 * pawn.y)
	var target := bounds.get_center() + Vector2(x * fitted, (pawn.y - 0.5) * fitted / aspect)
	for down in [true, false]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.position = target
		click.global_position = target
		click.pressed = down
		click.double_click = down and double_click
		root.push_input(click, true)


func test_match() -> void:
	var small := "--small" in OS.get_cmdline_user_args()
	var finish := "--finish" in OS.get_cmdline_user_args()
	var battle := "--battle" in OS.get_cmdline_user_args()
	var group_battle := "--group-battle" in OS.get_cmdline_user_args()
	var six := "--match-six" in OS.get_cmdline_user_args()
	var long_overlay := "--long-overlay" in OS.get_cmdline_user_args()
	var suffix := ("_six" if six else "_small") if small else ("_wide" if "--wide" in OS.get_cmdline_user_args() else "")
	if finish:
		suffix = "_result"
	elif battle:
		suffix = "_battle"
	var scene := load("res://scenes/bootstrap.tscn").instantiate() as Control
	root.add_child(scene)
	await process_frame
	var is_fullscreen := "--fullscreen" in OS.get_cmdline_user_args()
	var is_borderless := "--borderless" in OS.get_cmdline_user_args()
	if DisplayServer.get_name() != "headless" and not is_fullscreen and not is_borderless:
		root.size = Vector2i(640, 480) if small else (Vector2i(1500, 880) if "--wide" in OS.get_cmdline_user_args() else Vector2i(1200, 760))
		if long_overlay:
			root.size = Vector2i(520, 380)
	await process_frame
	if is_fullscreen or is_borderless:
		await create_timer(0.4).timeout
		expect(root.mode == (Window.MODE_EXCLUSIVE_FULLSCREEN if is_fullscreen else Window.MODE_FULLSCREEN),
			"Match starts in the configured fullscreen mode")
		suffix = "_fullscreen" if is_fullscreen else "_borderless"
	press(scene, "Nowa gra")
	if long_overlay:
		rename_player(scene, 0, "W".repeat(24))
		rename_player(scene, 1, "Ż".repeat(24))
	if six:
		for index in range(4):
			press(scene, "+ Dodaj gracza")
	for index in range(6 if six else 2):
		press(scene, "Losowa postać", index)
	var choices := scene.find_children("Colour", "OptionButton", true, false)
	expect(choices.size() == (6 if six else 2), "Each player has a colour control")
	if choices.size() >= 2:
		expect(choices[0].selected != choices[1].selected, "Default colours are unique")
		expect(choices[0].is_item_disabled(choices[1].selected), "Other player's colour is disabled")
	press(scene, "Rozpocznij grę")
	var board := scene.find_child("MatchBoard", true, false) as Control
	if board == null:
		expect(false, "Start opens match scene")
		quit(errors)
		return
	expect(not board.is_visible_in_tree() and button(scene, "Gotowy").has_focus(), "Handoff hides board and focuses Ready")
	await process_frame
	assert_overlay_layout(scene, "Gotowy")
	await capture("handoff" + suffix)
	if long_overlay:
		expect(button(scene, "Gotowy").has_focus(), "Handoff with long names keeps its focus")
		send_key(KEY_ENTER)
		expect(board.is_visible_in_tree(), "Ready button remains accessible with long names")
		if errors == 0:
			print("MATCH_LONG_OVERLAY_OK")
		quit(errors)
		return
	press(scene, "Gotowy")
	await process_frame
	expect(board.is_visible_in_tree(), "Board appears after handoff")
	expect(has_label(scene, "Runda 1"), "Engine round in status")
	for arg in OS.get_cmdline_user_args():
		if arg.begins_with("--speed="):
			var speed := scene.find_child("Speed", true, false) as OptionButton
			speed.select(int(arg.get_slice("=", 1)))
			speed.item_selected.emit(speed.selected)
	var history := scene.find_child("HistoryScroll", true, false) as ScrollContainer
	var history_open := history.visible
	press(scene, "Dziennik")
	expect(history.visible != history_open, "History panel can be folded")
	var preferences := ConfigFile.new()
	expect(preferences.load("user://settings.cfg") == OK and preferences.get_value("match", "History") == history.visible,
		"Folded state is saved to the user profile")
	press(scene, "Dziennik")
	press(scene, "Gracz 1")
	expect(has_label(scene, "Gracz 1 ·") and button(scene, "Zamknij ekwipunek").is_visible_in_tree(),
		"Character selection opens the inventory and details")
	press(scene, "Zamknij ekwipunek")
	press(scene, "Całość")
	await create_timer(0.5).timeout
	await capture("board" + suffix)
	assert_visible_in_window(button(scene, "Menu"), "Menu in window")
	if DisplayServer.get_name() != "headless":
		expect(board.size.x > 80 and board.size.y > 80, "Board retains usable space")
	# Board projection uses the published point after camera fit. The pointer goes through normal GUI dispatch.
	var setup: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://assets/match_catalog.json")).setup
	var space: Dictionary = setup.spaces.filter(func(field): return field.name == "Bezdroża")[0]
	if DisplayServer.get_name() != "headless":
		click_field(board, setup.boards[0], space, true)
		await process_frame
		expect(has_label(scene, space.description), "Hit test at the projected point displays the published description")
		expect(has_label(scene, "Przed ruchem"), "Double-clicking an illegal destination cannot move")
		await capture("field_details" + suffix)
	press(scene, "Rzuć na ruch")
	await process_frame
	expect(has_label(scene, "Wybór pola"), "Roll exposes destinations")
	var destinations := children_of_type(scene, "Button").filter(
		func(control): return control.is_visible_in_tree() and control.text.begins_with("Idź ·"))
	expect(destinations.size() > 0, "Movement actions appear")
	if "--double" in OS.get_cmdline_user_args() and DisplayServer.get_name() != "headless":
		click_field(board, setup.boards[0], space, true)
		expect(not has_label(scene, "Wybór pola"), "Double click executes a legal board move")
	elif destinations.size() > 0:
		destinations[0].grab_focus()
		send_key(KEY_ENTER)
		expect(has_label(scene, "Wybór pola"), "Target preview keeps current rule state")
		var confirmation := children_of_type(scene, "Button").filter(
			func(control): return control.is_visible_in_tree() and control.text.begins_with("Potwierdź · Idź"))
		expect(confirmation.size() == 1, "Target requests confirmation")
		if confirmation.size() == 1:
			expect(confirmation[0].has_focus(), "Keyboard selection focuses the confirmation action")
			var again: Button = children_of_type(scene, "Button").filter(
				func(control): return control.is_visible_in_tree() and control.text == destinations[0].text)[0]
			again.grab_focus()
			send_key(KEY_ENTER)
			expect(has_label(scene, "Wybór pola"), "Repeating target selection cannot send a decision")
			confirmation = children_of_type(scene, "Button").filter(
				func(control): return control.is_visible_in_tree() and control.text.begins_with("Potwierdź · Idź"))
			expect(confirmation.size() == 1, "Explicit confirmation survives repeated selection")
			if confirmation.size() == 1:
				var submitted: Button = confirmation[0]
				send_key(KEY_ENTER)
				var journal := scene.find_child("History", true, false)
				var moves := children_of_type(journal, "Button").filter(
					func(control): return control.text.contains("przechodzi na pole")).size()
				submitted.pressed.emit()
				expect((finish or moves == 1) and children_of_type(journal, "Button").filter(
					func(control): return control.text.contains("przechodzi na pole")).size() == moves,
					"A second signal from the previous confirmation cannot repeat the move")
			expect(not has_label(scene, "Wybór pola"), "Confirmation executes a single move")
	if "--nested-targets" in OS.get_cmdline_user_args():
		await check_nested_targets(scene)
		quit(errors)
		return
	if "--compare-playback" in OS.get_cmdline_user_args():
		await compare_playback(scene, board)
		quit(errors)
		return
	if battle:
		expect(has_label(scene, "wybierz sposób walki"), "Combat waits for a decision from the engine")
		if group_battle:
			var speed := scene.find_child("Speed", true, false) as OptionButton
			speed.select(0)
			speed.item_selected.emit(0)
		await create_timer(1.55).timeout
		var stat := Array(OS.get_cmdline_user_args()).filter(func(arg): return arg.begins_with("--combat-stat="))
		var combat_suffix: String = "_group" if group_battle else ("_" + stat[0].get_slice("=", 1) if not stat.is_empty() else "")
		await capture("combat_decision" + combat_suffix)
		press(scene, "Rzut ×1 · Bez broni")
		if DisplayServer.get_name() != "headless":
			await create_timer(0.25).timeout
			expect(has_label(scene, "Wygrana") and has_label(scene, "Kości"), "Battle presentation shows result and dice")
			if group_battle:
				var result := children_of_type(board, "Label").filter(func(label):
					return label.is_visible_in_tree() and label.text == "Wygrana")
				expect(result.size() == 1, "One result is shown for the whole group")
				if result.size() == 1:
					var content: Node = result[0].get_parent()
					expect(content.get_child(1).get_child_count() == 3, "Battle shows the character and two opponents")
					expect(has_label(content, "/ 2"), "Battle shows the combined strength of both opponents")
			await capture("combat_result" + combat_suffix)
		if group_battle and DisplayServer.get_name() != "headless":
			await create_timer(1.5).timeout
			expect(has_label(scene, space.description), "The previous field context remains after battle playback")
		expect(has_label(scene, "Koniec tury"), "Combat advances to the next phase after the choice")
		if errors == 0:
			print("MATCH_COMBAT_UI_OK")
		quit(errors)
		return
	if finish:
		await process_frame
		expect(has_label(scene, "wygrywa") and has_label(scene, "Rundy 1"), "Finish is shown from engine outcome")
		assert_overlay_layout(scene, "Menu główne")
		await capture("match_result_double" if "--double" in OS.get_cmdline_user_args() else "match_result")
		press(scene, "Menu główne")
		await process_frame
		expect(button(scene, "Nowa gra").has_focus(), "Returning from result focuses main menu")
		if errors == 0:
			print("MATCH_RESULT_UI_OK")
		quit(errors)
		return
	await capture("after_move" + suffix)
	press(scene, "Menu")
	expect(not board.is_visible_in_tree() and button(scene, "Wróć do gry").has_focus(), "Menu blocks board and has focus")
	await process_frame
	assert_overlay_layout(scene, "Opuść rozgrywkę")
	await capture("match_menu" + suffix)
	press(scene, "Wróć do gry")
	expect(board.is_visible_in_tree(), "Continue restores match")
	press(scene, "Menu")
	press(scene, "Opuść rozgrywkę")
	await process_frame
	var dialog := scene.find_child("ConfirmLeave", true, false) as ConfirmationDialog
	expect(dialog != null and dialog.visible, "Exit confirmation shown")
	if dialog != null and dialog.visible:
		await capture("confirm" + suffix)
		dialog.confirmed.emit()
	await process_frame
	expect(button(scene, "Nowa gra").has_focus(), "Leaving match restores main-menu focus")
	expect(not is_instance_valid(board), "Match scene was freed")
	if errors == 0:
		print("LOCAL_MATCH_UI_OK")
	quit(errors)


func compare_playback(scene: Node, board: Control) -> void:
	var speed := scene.find_child("Speed", true, false) as OptionButton
	var match_scene := board.owner
	var actions := match_scene.get_node("%Actions")
	var instant := speed.selected == 3
	expect(has_label(actions, "wybierz sposób walki"), "The combat decision is available at every speed")
	if instant:
		expect(not has_label(board, "Dobrane karty"), "Instant play skips the card animation")
	else:
		expect(await wait_for_board_label(board, "Dobrane karty"), "Draw animation follows the movement")
		await create_timer(0.18 / pow(2, speed.selected)).timeout
		var title := children_of_type(board, "Label").filter(func(label):
			return label.text == "Dobrane karty")
		expect(title.size() == 1 and title[0].get_line_count() == 1, "The draw caption fits on one line")
		await capture("dobor")
	expect(button(actions, "Rzut ×1 · Bez broni").text.begins_with("Rzut ×1") and
		children_of_type(actions, "Button").any(func(control): return control.text.begins_with("Rzut ×2")),
		"Combat options show the distinct roll counts before the equipment name")
	press(actions, "Rzut ×1 · Bez broni")
	expect(has_label(scene, "Koniec tury"), "Combat completes the turn regardless of playback")
	if instant:
		expect(not has_label(board, "Kości"), "Instant play skips dice animation")
	else:
		expect(await wait_for_board_label(board, "Kości"), "Resolved combat shows its dice")
		await create_timer(0.18 / pow(2, speed.selected)).timeout
		await capture("walka")

	var history := match_scene.get_node("%History")
	var entries := []
	for row in history.get_children():
		for expected in ["starcie · Wygrana", "dobiera Przeciwnik próby", "przechodzi na pole"]:
			if row.text.contains(expected):
				entries.append(expected)
	expect(entries == ["starcie · Wygrana", "dobiera Przeciwnik próby", "przechodzi na pole"],
		"The journal preserves a single draw and battle after movement at every speed")
	if errors == 0:
		print("MATCH_PLAYBACK_ORDER_OK")


func wait_for_board_label(board: Control, text: String) -> bool:
	for attempt in range(65):
		if has_label(board, text):
			return true
		await create_timer(0.075).timeout
	return false


func check_nested_targets(scene: Node) -> void:
	var match_screen := scene.find_child("MatchScreen", true, false)
	var actions := match_screen.get_node("%Actions")
	var players := match_screen.get_node("%Players")
	var details := match_screen.get_node("%Details")
	var notice := match_screen.get_node("%Notice") as Label
	var prompt := "Wybierz postać, którą obejmie skutek"
	expect(has_label(actions, prompt), "The first nested effect opens a player decision")
	press(players, "Gracz 1")
	expect(has_label(details, "Złoto 1"), "Previewing the first target leaves its gold unchanged")
	press(actions, "Potwierdź · Gracz 1")
	expect(has_label(actions, prompt) and has_label(details, "Złoto 3"), "The first target gains gold and the next decision opens")
	expect((await wait_for_notice(notice, "Gracz 1 · Złoto +2")).contains(prompt),
		"The first notice names the recipient and preserves the new decision")
	expect(children_of_type(actions, "Button").all(func(control): return not control.text.begins_with("Potwierdź ·")),
		"A new decision drops the preceding target confirmation")
	press(players, "Gracz 2")
	expect(has_label(details, "Magia 2"), "Previewing the second target leaves its magic unchanged")
	await capture("second_nested_target")
	press(actions, "Potwierdź · Gracz 2")
	expect(has_label(scene, "Koniec tury") and has_label(details, "Magia 5") and has_label(details, "Złoto 1"),
		"The second target gains magic and the original field encounter finishes")
	expect((await wait_for_notice(notice, "Gracz 2 · Magia +3")) == "Gracz 2 · Magia +3",
		"The second notice names the other recipient and clears the resolved decision")
	press(players, "Gracz 1")
	expect(has_label(details, "Złoto 3") and has_label(details, "Magia 2"), "The second effect leaves the first target unchanged")
	if errors == 0:
		print("MATCH_NESTED_TARGETS_OK")
