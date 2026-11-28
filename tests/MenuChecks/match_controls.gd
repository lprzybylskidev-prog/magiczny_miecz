extends "roster.gd"


func _initialize() -> void:
	call_deferred("test_controls")


func input_key(code: Key) -> void:
	for down in [true, false]:
		var input := InputEventKey.new()
		input.keycode = code
		input.physical_keycode = code
		input.pressed = down
		root.push_input(input)


func binding(scene: Node, prefix: String) -> Button:
	return children_of_type(scene, "Button").filter(
		func(control): return control.is_visible_in_tree() and control.text.begins_with(prefix))[0]


func test_controls() -> void:
	var scene := load("res://scenes/bootstrap.tscn").instantiate() as Control
	root.add_child(scene)
	await process_frame
	var args := OS.get_cmdline_user_args()
	if "--write-prefs" in args or "--read-prefs" in args:
		await test_match_preferences(scene, "--write-prefs" in args)
		return
	press(scene, "Opcje")
	var tabs := scene.find_child("Tabs", true, false) as TabContainer
	tabs.current_tab = 1
	await process_frame
	binding(scene, "Pokaż całą planszę").pressed.emit()
	input_key(KEY_F)
	expect(has_label(scene, "już używane"), "Camera binding collision is shown")
	input_key(KEY_H)
	expect(has_label(scene, "Zapisano przypisanie"), "Keyboard shortcut was saved")
	var key := InputMap.action_get_events("match_fit")[0] as InputEventKey
	expect(key.physical_keycode == KEY_H, "InputMap uses the changed key")
	var file := ConfigFile.new()
	expect(file.load("user://settings.cfg") == OK and file.get_value("match", "match_fit", "") == "key:72",
		"Binding is persisted with the other user preferences")
	binding(scene, "Wycentruj pole pod kursorem").pressed.emit()
	for down in [true, false]:
		var input := InputEventMouseButton.new()
		input.button_index = MOUSE_BUTTON_XBUTTON1
		input.pressed = down
		root.push_input(input)
	var mouse := InputMap.action_get_events("match_center_field")[0] as InputEventMouseButton
	expect(mouse.button_index == MOUSE_BUTTON_XBUTTON1, "Mouse button is remapped through InputMap")
	press(scene, "Przywróć sterowanie domyślne")
	expect((InputMap.action_get_events("match_fit")[0] as InputEventKey).physical_keycode == KEY_HOME,
		"Default restores Home")
	if errors == 0:
		print("MATCH_CONTROLS_OK")
	quit(errors)


func panel_scroll(scene: Node, name: String) -> ScrollContainer:
	return scene.find_child(name + "Scroll", true, false) as ScrollContainer


func test_match_preferences(scene: Control, write: bool) -> void:
	if write:
		press(scene, "Opcje")
		var tabs := scene.find_child("Tabs", true, false) as TabContainer
		tabs.current_tab = 1
		await process_frame
		binding(scene, "Pokaż całą planszę").pressed.emit()
		input_key(KEY_H)
		press(scene, "Wróć")
	var key := InputMap.action_get_events("match_fit")[0] as InputEventKey
	expect(key.physical_keycode == KEY_H, "The custom shortcut is loaded into InputMap")
	press(scene, "Nowa gra")
	press(scene, "Losowa postać", 0)
	press(scene, "Losowa postać", 1)
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	await process_frame
	var speed := scene.find_child("Speed", true, false) as OptionButton
	var common_panels := {"History": "Dziennik", "Decks": "Talie", "Players": "Gracze", "Actions": "Akcje"}
	for name: String in common_panels:
		expect(panel_scroll(scene, name).is_visible_in_tree() == write, "Panel state on entry: " + name)
	if not write:
		# Open the controls needed to recreate the contextual panels in a fresh match.
		press(scene, "Gracze")
		press(scene, "Akcje")
	var status := scene.find_child("MatchScreen", true, false).get_node("%Status") as Label
	press(scene, status.text.split(" · ")[1])
	binding(scene, "Zaklęcie próby").pressed.emit()
	var plan := children_of_type(scene, "Button").filter(func(control):
		return (control.is_visible_in_tree() and control.text.begins_with("Zaklęcie próby") and
			control.text.contains("początek własnej tury")))
	expect(not plan.is_empty(), "A selected spell offers a plan for the next turn")
	if not plan.is_empty():
		plan[0].pressed.emit()
	for name: String in ["Plans", "Details"]:
		expect(scene.find_child(name + "Toggle", true, false).is_visible_in_tree(), "Contextual panel is available: " + name)
		expect(panel_scroll(scene, name).is_visible_in_tree() == write, "Contextual panel preference: " + name)
	if write:
		speed.select(3)
		speed.item_selected.emit(3)
		press(scene, "Szczegóły")
		press(scene, "Zaplanowane")
		for name: String in common_panels:
			press(scene, common_panels[name])
			expect(not panel_scroll(scene, name).is_visible_in_tree(), "Panel folds: " + name)
		expect(not panel_scroll(scene, "Details").is_visible_in_tree() and
			not panel_scroll(scene, "Plans").is_visible_in_tree(), "Both contextual panels fold")
	else:
		expect(speed.selected == 3, "Animation speed is restored on a new process")
		await capture("restored_match_preferences")
	if errors == 0:
		print("MATCH_PREFERENCES_WRITTEN" if write else "MATCH_PREFERENCES_RELOADED")
	quit(errors)
