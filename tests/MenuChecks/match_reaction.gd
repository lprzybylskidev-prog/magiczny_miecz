extends "roster.gd"


func _initialize() -> void:
	call_deferred("test_reaction")


func test_reaction() -> void:
	var args := OS.get_cmdline_user_args()
	var planned := "--planned" in args or "--dev-preferences" in args
	if planned:
		var settings := ConfigFile.new()
		settings.load("user://settings.cfg")
		settings.set_value("match", "development", true)
		settings.set_value("match", "development_intercept", false)
		expect(settings.save("user://settings.cfg") == OK, "Record checkpoints for the planned reaction")
	var scene := load("res://scenes/bootstrap.tscn").instantiate() as Control
	root.add_child(scene)
	await process_frame
	if "--small" in OS.get_cmdline_user_args():
		DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
		DisplayServer.window_set_size(Vector2i(640, 480))
		await create_timer(0.35).timeout
		expect(root.size == Vector2i(640, 480), "Reaction save is exercised at the minimum window size")
	elif "--wide" in OS.get_cmdline_user_args():
		expect(root.size == Vector2i(1200, 760), "Planned reaction is exercised in a wider window")
	if "--dev-preferences-resume" in args:
		press(scene, "Kontynuuj")
		await process_frame
		await test_development_preferences_resume(scene)
		return
	if "--resume" in args:
		press(scene, "Kontynuuj")
		await process_frame
		expect(has_label(scene, "Reakcja na zaklęcie") and button(scene, "Przepuść zaklęcie").visible,
			"Restart restores the accepted reaction with the same legal action")
		await finish_reaction(scene, "MATCH_REACTION_RESTART_OK")
		return
	press(scene, "Nowa gra")
	press(scene, "Losowa postać", 0)
	press(scene, "Losowa postać", 1)
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	await process_frame
	if planned:
		await test_planned_reaction(scene)
		return
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		var titles := children_of_type(scene, "Label").filter(func(label): return label.text == "Dobrane karty")
		expect(titles.size() == 1 and titles[0].get_line_count() == 1,
			"The initial draw uses the board width after layout")
	var spells := children_of_type(scene, "Button").filter(
		func(control): return control.is_visible_in_tree() and control.text.begins_with("Zagraj · Zaklęcie próby"))
	expect(spells.size() == 1, "Current player can act with their own spell")
	if spells.size() != 1:
		quit(errors)
		return
	var played: String = spells[0].text
	spells[0].pressed.emit()
	press(scene, "Potwierdź · " + played)
	var board := scene.find_child("MatchBoard", true, false) as Control
	expect(not board.is_visible_in_tree() and button(scene, "Gotowy").has_focus(),
		"Off-turn reaction seals the previous player's view")
	var notice := board.get_node("Notice") as Label
	expect(notice.text.is_empty() and notice.tooltip_text.is_empty(), "The previous viewer's notice is cleared at handoff")
	expect(not has_label(scene, "Zaklęcie próby"), "Handoff seal hides private and public events until Ready")
	await capture("reaction_handoff")
	press(scene, "Gotowy")
	expect(has_label(scene, "Reakcja na zaklęcie"), "Reaction is presented to its controller")
	expect(not board.get_parent().is_queued_for_deletion(), "Match remains mounted during handoff")
	if "--save-exit" in OS.get_cmdline_user_args():
		await save_reaction_and_exit(scene)
		return
	await finish_reaction(scene, "MATCH_REACTION_UI_OK")


func test_planned_reaction(scene: Node) -> void:
	var screen := scene.find_child("MatchScreen", true, false)
	var speed := screen.get_node("%Speed") as OptionButton
	speed.select(3)
	speed.item_selected.emit(3)
	var caster := (screen.get_node("%Status") as Label).text.split(" · ")[1]
	press(scene, caster)
	var tabs := children_of_type(screen.get_node("%Players"), "TabBar") + children_of_type(screen.get_node("%Inventory"), "TabBar")
	expect(tabs.size() == 1, "One inventory is available for the caster")
	if tabs.size() != 1:
		quit(errors)
		return
	var hand := children_of_type(scene, "Button").filter(
		func(control): return control.is_visible_in_tree() and control.text.begins_with("Zaklęcie próby "))
	expect(hand.size() == 2, "Two spells are available to plan")
	if hand.size() != 2:
		quit(errors)
		return
	var names := [hand[0].text, hand[1].text]
	for name in names:
		press(scene, name)
		press(scene, name + " · Zagraj · początek własnej tury")
	press(scene, "Zamknij ekwipunek")
	for turn in range(2):
		press(scene, "Rzuć na ruch")
		press(scene, "Idź · Bezdroża")
		press(scene, "Potwierdź · Idź · Bezdroża")
		press(scene, "Zakończ turę")
		expect(has_label(scene, "Zapisano automatycznie"), "Automatic save is visible on the handoff overlay")
		press(scene, "Gotowy")
	press(scene, "Gotowy")
	var history := scene.find_child("History", true, false)
	expect(has_label(scene, "Reakcja na zaklęcie") and not cancellation_visible(history),
		"The recipient sees the pending reaction and the caster's cancelled plan stays private")
	if "--dev-preferences" in OS.get_cmdline_user_args():
		await test_development_preferences(scene, screen, history, caster)
		return
	var board := screen.get_node("%MatchBoard") as Control
	var toast := screen.get_node("%SaveToast") as Label
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		expect(toast.is_visible_in_tree() and toast.text == "Zapisano automatycznie" and
			board.get_global_rect().encloses(toast.get_global_rect()) and
			not (screen.get_node("%Notice") as Control).get_global_rect().intersects(toast.get_global_rect()),
			"The autosave confirmation fits on the board below the reaction prompt")
		await capture("planned_reaction_autosave_%d" % root.size.x)
	press(scene, "Przepuść zaklęcie")
	press(scene, "Gotowy")
	expect(cancellation_visible(history), "The caster sees the cancellation after receiving control")
	var played := history.get_children().filter(func(row): return (row is Button and
		row.text.begins_with("↶") and row.text.contains("zagrywa " + names[0])))
	expect(played.size() == 1, "The played spell has its own checkpoint")
	if played.size() == 1:
		var pointer := InputEventMouseButton.new()
		pointer.button_index = MOUSE_BUTTON_RIGHT
		pointer.pressed = true
		played[0].gui_input.emit(pointer)
		var menu := scene.find_child("HistoryMenu", true, false) as PopupMenu
		expect(menu.visible, "Right click opens actions for the spell checkpoint")
		menu.hide()
		menu.id_pressed.emit(0)
		await process_frame
		press(scene, "Gotowy")
		expect(has_label(scene, "Reakcja na zaklęcie") and not cancellation_visible(history),
			"Rewind restores the reaction with the same private cancellation")
		expect(not toast.is_visible_in_tree(), "Rewind clears the previous save confirmation")
		await capture("planned_reaction_rewind_%d" % root.size.x)
		press(scene, "Przepuść zaklęcie")
		press(scene, "Gotowy")
		expect(cancellation_visible(history), "The same plan is cancelled at the restored opening")
	if errors == 0:
		print("MATCH_PLANNED_REACTION_REWIND_OK")
	quit(errors)


func cancellation_visible(history: Node) -> bool:
	return history.get_children().any(func(row): return (row is Button and
		row.text.contains("anulowano plan") and row.text.contains("moment wykonania minął")))


func test_development_preferences(scene: Node, screen: Node, history: Node, caster: String) -> void:
	var dev := screen.get_node("%Development") as Button
	var options := screen.get_node("%DevelopmentOptions") as MenuButton
	var menu := options.get_popup()
	expect(dev.button_pressed and has_label(scene, "TRYB DEV"), "DEV is indicated during the reaction")
	press(scene, caster)
	expect(button(scene, "Zakryta karta").visible, "The caster's remaining spell starts hidden")
	options.grab_focus()
	send_key(KEY_ENTER)
	await process_frame
	expect(menu.visible, "The focused DEV options can be opened with the keyboard")
	menu.hide()
	menu.id_pressed.emit(0)
	await process_frame
	expect(cancellation_visible(history), "Reveal shows the private cancellation to the responder")
	expect(children_of_type(scene, "Button").any(func(control):
		return control.is_visible_in_tree() and control.text.begins_with("Zaklęcie próby ")),
		"Reveal shows the caster's remaining spell")
	expect(button(scene, "Przepuść zaklęcie").visible and not menu.is_item_checked(1) and not menu.is_item_checked(2),
		"Reveal preserves the responder and the independent preferences")
	await capture("dev_reaction_revealed_%d" % root.size.x)
	dev.button_pressed = false
	await process_frame
	expect(not cancellation_visible(history) and button(scene, "Zakryta karta").visible and
		not has_label(scene, "TRYB DEV"), "Turning DEV off immediately restores the normal perspective")
	dev.button_pressed = true
	menu.id_pressed.emit(0)
	menu.id_pressed.emit(1)
	menu.id_pressed.emit(2)
	await process_frame
	expect(not menu.is_item_checked(0) and menu.is_item_checked(1) and menu.is_item_checked(2) and
		not cancellation_visible(history), "Handoff and interception can remain on without revealing private information")
	await save_reaction_and_exit(scene)


func test_development_preferences_resume(scene: Node) -> void:
	var screen := scene.find_child("MatchScreen", true, false)
	var menu := (screen.get_node("%DevelopmentOptions") as MenuButton).get_popup()
	expect(has_label(scene, "TRYB DEV") and not menu.is_item_checked(0) and menu.is_item_checked(1) and
		menu.is_item_checked(2), "All DEV preferences survive restarting the game")
	expect(button(scene, "Przepuść zaklęcie").visible and not cancellation_visible(screen.get_node("%History")),
		"The restored responder still has the ordinary private perspective")
	press(scene, "Przepuść zaklęcie")
	var board := screen.get_node("%MatchBoard") as Control
	expect(board.is_visible_in_tree() and has_label(scene, "Przed ruchem"),
		"Skipping the cover returns directly to the caster on the ordinary turn")
	press(scene, "Rzuć na ruch")
	var roll := screen.get_node("%RollDialog") as ConfirmationDialog
	expect(roll.visible, "Interception survives the restart independently of the cover")
	if errors == 0:
		print("MATCH_DEV_PREFERENCES_RESTART_OK")
	quit(errors)


func save_reaction_and_exit(scene: Node) -> void:
	var pass_action := button(scene, "Przepuść zaklęcie")
	pass_action.grab_focus()
	press(scene, "Menu")
	press(scene, "Opuść rozgrywkę")
	press(scene, "Anuluj")
	press(scene, "Wróć do gry")
	expect(has_label(scene, "Reakcja na zaklęcie") and pass_action.has_focus(),
		"Canceling exit restores focus to the reacting player's action")
	press(scene, "Menu")
	press(scene, "Opuść rozgrywkę")
	press(scene, "Zapisz i wyjdź")
	await process_frame
	var save := scene.find_child("SaveDialog", true, false) as ConfirmationDialog
	expect(save.visible, "The save form is available during an off-turn reaction")
	var title := save.find_child("SaveName", true, false) as LineEdit
	title.text = "Zapis podczas reakcji"
	if DisplayServer.get_name() != "headless":
		expect(title.get_global_rect().end.y <= save.get_ok_button().get_global_rect().position.y,
			"The save action stays below the name field")
	await capture("reaction_save_exit")
	save.confirmed.emit()
	await process_frame
	expect(button(scene, "Nowa gra").has_focus() and not button(scene, "Kontynuuj").disabled,
		"Saving the reaction returns to the main menu with an available continuation")
	if errors == 0:
		print("MATCH_REACTION_SAVE_EXIT_OK")
	quit(errors)


func finish_reaction(scene: Node, marker: String) -> void:
	var board := scene.find_child("MatchBoard", true, false) as Control
	press(scene, "Przepuść zaklęcie")
	expect(not board.is_visible_in_tree(), "Returning to the active player asks for Ready again")
	press(scene, "Gotowy")
	expect(board.is_visible_in_tree() and has_label(scene, "Przed ruchem"), "Original turn resumes")
	var history := scene.find_child("History", true, false)
	expect(children_of_type(history, "Button").any(func(row): return row.text.contains("przepuszcza zaklęcie")),
		"The reaction is visible in the ordinary journal")
	if errors == 0:
		print(marker)
	quit(errors)
