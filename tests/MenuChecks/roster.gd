extends SceneTree

var errors := 0


func _initialize() -> void:
	call_deferred("test_menu")


func children_of_type(node: Node, kind: String) -> Array[Node]:
	var found: Array[Node] = []
	if node.is_class(kind):
		found.append(node)
	for child in node.get_children():
		found.append_array(children_of_type(child, kind))
	return found


func expect(condition: bool, message: String) -> void:
	if not condition:
		printerr(message)
		errors += 1


func button(scene: Node, label: String, occurrence := 0) -> Button:
	var matches := children_of_type(scene, "Button").filter(
		func(control): return control.text == label and control.is_visible_in_tree())
	if occurrence >= matches.size():
		expect(false, "Missing button: " + label)
		return Button.new()
	return matches[occurrence]


func press(scene: Node, label: String, occurrence := 0) -> void:
	var control := button(scene, label, occurrence)
	expect(not control.disabled, "Button is disabled: " + label)
	if not control.disabled:
		control.pressed.emit()


func has_label(scene: Node, label: String) -> bool:
	return children_of_type(scene, "Label").any(
		func(control): return control.is_visible_in_tree() and control.text.contains(label))


func send_key(keycode: Key) -> void:
	for pressed in [true, false]:
		var event := InputEventKey.new()
		event.keycode = keycode
		event.pressed = pressed
		root.push_input(event)


func rename_player(scene: Node, index: int, value: String) -> LineEdit:
	var edit := scene.find_children("PlayerName", "LineEdit", true, false)[index] as LineEdit
	edit.grab_focus()
	edit.text = value
	edit.text_submitted.emit(value)
	return edit


func capture(label: String) -> void:
	var output := OS.get_environment("MM_DISPLAY_CAPTURE_DIR")
	if output.is_empty() or DisplayServer.get_name() == "headless":
		return
	await RenderingServer.frame_post_draw
	expect(root.get_texture().get_image().save_png(output.path_join(label + ".png")) == OK, "Screenshot: " + label)


func wait_for_notice(notice: Label, text: String) -> String:
	var deadline := Time.get_ticks_msec() + 5000
	while not notice.text.contains(text) and Time.get_ticks_msec() < deadline:
		await process_frame
	expect(notice.text.contains(text), "Missing notice: " + text)
	return notice.text


func test_six(scene: Control) -> void:
	var check_layout := DisplayServer.get_name() != "headless"
	await create_timer(0.2).timeout
	var edit := rename_player(scene, 1, "Ż".repeat(24))
	expect(edit.text == "Ż".repeat(24), "A 24-character name fits the slot")
	for index in range(4):
		press(scene, "+ Dodaj gracza")
	expect(has_label(scene, "Gracze  6 / 6") and not button(scene, "Usuń").disabled, "Add up to six players")
	expect(scene.find_children("PlayerName", "LineEdit", true, false).size() == 6, "One tile per place")
	for index in range(6):
		press(scene, "Losowa postać", index)
	edit.grab_focus()
	expect(not button(scene, "Rozpocznij grę").disabled, "Six separate characters can be drawn")
	await process_frame
	if check_layout:
		expect(root.get_visible_rect().grow(1).encloses(button(scene, "Rozpocznij grę").get_global_rect()),
			"Start stays within the viewport with six players")
	await capture("szesc_miejsc_640x480")
	press(scene, "Zmień postać", 1)
	expect(has_label(scene, "Ż".repeat(24)) and has_label(scene, "Brak grafiki"), "Long name and missing artwork on picker")
	var picker := scene.find_child("CharacterPicker", true, false)
	await process_frame
	if check_layout:
		expect(root.get_visible_rect().grow(1).encloses(button(scene, "Zatwierdź postać").get_global_rect()),
			"Confirmation stays within the small viewport")
	await capture("brak_grafiki_640x480")
	press(scene, "Anuluj")
	press(scene, "Usuń")
	expect(has_label(scene, "Gracze  5 / 6") and edit == scene.find_children("PlayerName", "LineEdit", true, false)[0],
		"Removing a neighbor preserves the edited tile and its name")
	press(scene, "+ Dodaj gracza")
	expect(scene.find_children("PlayerName", "LineEdit", true, false)[5].text == "Gracz 1", "Reuse the free default name")
	await process_frame
	expect(not is_instance_valid(picker), "Picker is freed after cancellation")


func test_menu() -> void:
	var arguments := OS.get_cmdline_user_args()
	var six := "--six" in arguments
	var small := six or "--small" in arguments
	DisplayServer.window_set_size(Vector2i(640, 480) if small else Vector2i(960, 540))
	var scene := load("res://scenes/bootstrap.tscn").instantiate() as Control
	root.add_child(scene)
	await process_frame
	var captions: Array[String] = []
	for control: Button in children_of_type(scene, "Button"):
		if control.is_visible_in_tree():
			captions.append(control.text)
	expect(captions == ["Nowa gra", "Kontynuuj", "Wczytaj grę", "Opcje", "Wyjdź z gry"], "Startup opens the main menu")
	expect(scene.find_child("MatchBoard", true, false) == null, "Startup has no match board")
	if small and DisplayServer.get_name() != "headless":
		root.size = Vector2i(640, 480)
		await create_timer(0.2).timeout
		expect(root.size == Vector2i(640, 480), "Layout starts at the minimum window size")
		for caption in captions:
			expect(root.get_visible_rect().grow(1).encloses(button(scene, caption).get_global_rect()),
				"Main menu action fits the minimum window")
	await capture("menu_glowne_640x480" if small else "menu_glowne")
	expect(button(scene, "Nowa gra").has_focus(), "New Game receives the startup focus")
	send_key(KEY_TAB)
	expect(button(scene, "Wczytaj grę").has_focus(), "Tab skips the disabled Continue and reaches Load")
	send_key(KEY_TAB)
	expect(button(scene, "Opcje").has_focus(), "Tab advances to Options")
	send_key(KEY_ENTER)
	expect(scene.find_child("DisplayOptions", true, false) != null, "Enter activates Options")
	send_key(KEY_ESCAPE)
	expect(button(scene, "Opcje").has_focus(), "Escape restores focus to Options")
	button(scene, "Nowa gra").grab_focus()
	press(scene, "Nowa gra")
	if six:
		await test_six(scene)
		finish()
		return
	expect(has_label(scene, "Gracze  2 / 6"), "Two slots by default, with room for six")
	expect(button(scene, "Usuń", 0).disabled and button(scene, "Usuń", 1).disabled, "Minimum two players")
	expect(button(scene, "Rozpocznij grę").disabled, "The initial lineup is empty")
	expect(button(scene, "Wybierz postać").theme_type_variation == "PrimaryButton" and
		button(scene, "Usuń").get_theme_stylebox("disabled") != button(scene, "Usuń").get_theme_stylebox("normal"),
		"Button variants and disabled style resolve")
	var name_edit := rename_player(scene, 0, "  Łucja  ")
	expect(name_edit.text == "Łucja", "Names are trimmed on commit")
	rename_player(scene, 1, "łUCJA")
	expect(has_label(scene, "Ta nazwa jest już zajęta."), "Duplicate names are rejected")
	rename_player(scene, 1, "Marek")
	expect(not has_label(scene, "Ta nazwa jest już zajęta."), "A valid edit clears the error")
	var pick := button(scene, "Wybierz postać")
	pick.grab_focus()
	press(scene, "Wybierz postać")
	await process_frame
	expect(button(scene, "Zatwierdź postać").disabled, "Confirm requires a highlight")
	var characters := ["Awanturnik", "Barbarzyńca", "Czarodziej", "Demon", "Kapłan", "Książę", "Troll", "Zdobywca"]
	for character in characters:
		press(scene, character)
		expect(not button(scene, "Zatwierdź postać").disabled, character + " is selectable")
		expect(children_of_type(scene, "TextureRect").any(
			func(texture: TextureRect): return texture.is_visible_in_tree() and texture.texture != null),
			character + " has a card preview")
	expect(has_label(scene, "Wyposażenie: Miecz, Tarcza") and
		has_label(scene, "Pole startowe: Osada"), "Zdobywca shows his equipment and start field")
	if small and DisplayServer.get_name() != "headless":
		await process_frame
		expect(root.get_visible_rect().grow(1).encloses(button(scene, "Zatwierdź postać").get_global_rect()),
			"Confirmation stays visible with eight characters in the minimum window")
		expect(scene.find_child("ListScroll", true, false).get_global_rect().grow(1).encloses(
			button(scene, "Zdobywca").get_global_rect()), "The picker scrolls to the selected character")
	await capture("zdobywca_640x480" if small else "zdobywca")
	press(scene, "Demon")
	expect(has_label(scene, "Zaklęcia na start: 1") and has_label(scene, "Natura: zła"), "Demon shows his spell and alignment")
	press(scene, "Czarodziej")
	expect(has_label(scene, "Zaklęcia na start: 2") and
		has_label(scene, "Pole startowe: Studnia Wieczności"), "Czarodziej shows both spells and start field")
	press(scene, "Awanturnik")
	expect(has_label(scene, "Miecz 3") and has_label(scene, "Magia 3") and
		has_label(scene, "Pole startowe: Karczma"), "Highlight shows complete Awanturnik details")
	expect(children_of_type(scene, "TextureRect").any(
		func(texture: TextureRect): return texture.is_visible_in_tree() and texture.texture != null), "The card front loads")
	press(scene, "Losowa postać")
	var highlighted := scene.find_child("Characters", true, false).get_children().filter(
		func(control: Button): return control.button_pressed)[0] as Button
	expect(highlighted.text != "Awanturnik", "Random preview skips the current highlight")
	press(scene, "Losowa postać")
	expect(not highlighted.button_pressed, "Random preview can reroll")
	var picker := scene.find_child("CharacterPicker", true, false)
	send_key(KEY_ESCAPE)
	expect(pick.has_focus(), "Cancel restores focus to the same picker button")
	await process_frame
	expect(not is_instance_valid(picker), "The picker scene is freed")
	expect(button(scene, "Rozpocznij grę").disabled, "Cancel leaves the slot blank")
	press(scene, "Wybierz postać")
	press(scene, "Awanturnik")
	press(scene, "Zatwierdź postać")
	press(scene, "Wybierz postać")
	press(scene, "Awanturnik · Łucja")
	expect(button(scene, "Zatwierdź postać").disabled and has_label(scene, "Gracz: Łucja"),
		"Assigned characters show the edited name in the preview and cannot be confirmed")
	press(scene, "Losowa postać")
	expect(not button(scene, "Awanturnik · Łucja").button_pressed, "Random preview skips the occupied card")
	press(scene, "Anuluj")
	press(scene, "Losowa postać", 1)
	expect(not button(scene, "Rozpocznij grę").disabled, "Two complete players can start a match")
	expect(not button(scene, "+ Dodaj gracza").disabled, "The approved roster allows more seats")
	var start := button(scene, "Rozpocznij grę")
	for index in range(3):
		press(scene, "Opcje")
		var options := scene.find_child("DisplayOptions", true, false)
		press(scene, "Wróć")
		expect(start.is_visible_in_tree(), "One options callback returns exactly one screen")
		await process_frame
		expect(not is_instance_valid(options), "Options are freed after leaving")
	var setup := scene.find_child("Slots", true, false).owner
	press(scene, "Wróć")
	expect(button(scene, "Nowa gra").has_focus(), "Back returns focus to New Game")
	await process_frame
	expect(not is_instance_valid(setup), "Roster view is freed after leaving")
	press(scene, "Nowa gra")
	expect(not button(scene, "Rozpocznij grę").disabled and
		scene.find_children("PlayerName", "LineEdit", true, false)[0].text == "Łucja", "Re-entering restores the draft")
	press(scene, "Zmień postać", 1)
	press(scene, "Barbarzyńca")
	press(scene, "Zatwierdź postać")
	for index in range(4):
		press(scene, "+ Dodaj gracza")
	expect(has_label(scene, "Gracze  6 / 6"), "The published roster supports six seats")
	for character in ["Czarodziej", "Demon", "Kapłan", "Książę"]:
		press(scene, "Wybierz postać")
		press(scene, character)
		press(scene, "Zatwierdź postać")
	expect(not button(scene, "Rozpocznij grę").disabled, "All six seats accept published characters")
	scene.queue_free()
	await process_frame
	finish()


func finish() -> void:
	if errors == 0:
		print("ROSTER_MENU_OK")
	quit(errors)
