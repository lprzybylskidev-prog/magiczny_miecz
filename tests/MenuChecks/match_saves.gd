extends "roster.gd"


func _initialize() -> void:
	call_deferred("test_saves")


func key(code: Key) -> void:
	var input := InputEventKey.new()
	input.physical_keycode = code
	input.pressed = true
	root.push_input(input)
	input = input.duplicate()
	input.pressed = false
	root.push_input(input)


func click_at(point: Vector2) -> void:
	for down in [true, false]:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.position = point
		click.global_position = point
		click.pressed = down
		root.push_input(click)


func check_modal_bounds(dialog: ConfirmationDialog, caption: String) -> void:
	if DisplayServer.get_name() == "headless":
		return
	var window := Rect2(Vector2.ZERO, root.size)
	var client := Rect2(Vector2.ZERO, dialog.size)
	var actions := dialog.get_ok_button().get_parent().get_children(true)
	var menu := dialog.find_child("MatchMenu", true, false)
	if menu != null:
		actions.append(menu)
	for action in actions:
		if not action is Button or not action.is_visible_in_tree():
			continue
		var bounds: Rect2 = action.get_global_rect()
		expect(client.encloses(bounds), caption + " stays within the dialog: " + action.text)
		bounds.position += Vector2(dialog.position)
		expect(window.encloses(bounds), caption + " remains inside the viewport")


func test_saves() -> void:
	var startup := "--startup" in OS.get_cmdline_user_args()
	if startup:
		var settings := ConfigFile.new()
		settings.set_value("match", "development", true)
		settings.set_value("match", "development_intercept", true)
		expect(settings.save("user://settings.cfg") == OK, "DEV preference is persisted before a new match")
	var scene := load("res://scenes/bootstrap.tscn").instantiate() as Control
	root.add_child(scene)
	await process_frame
	if "--small" in OS.get_cmdline_user_args():
		DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
		DisplayServer.window_set_size(Vector2i(640, 480))
		await create_timer(0.35).timeout
		expect(root.size == Vector2i(640, 480), "The save flow is exercised at the minimum window size")
	elif "--wide" in OS.get_cmdline_user_args():
		DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
		DisplayServer.window_set_position(Vector2i(80, 80))
		DisplayServer.window_set_size(Vector2i(1200, 760))
		await create_timer(0.35).timeout
		expect(root.size == Vector2i(1200, 760), "Expected a 1200 × 760 viewport, got %s" % root.size)
	if startup:
		await test_startup(scene)
		return
	if "--journal" in OS.get_cmdline_user_args():
		await test_journal(scene)
		return
	if "--auto" in OS.get_cmdline_user_args():
		await test_automatic_save(scene)
		return
	if "--finished" in OS.get_cmdline_user_args():
		await test_finished_save(scene)
		return
	for phase in ["handoff", "roll", "dice", "move", "resolve", "draw", "encounter", "decision", "end", "opening"]:
		if "--exit-" + phase in OS.get_cmdline_user_args():
			await test_phase_exit(scene, phase, false)
			return
		if "--resume-" + phase in OS.get_cmdline_user_args():
			await test_phase_exit(scene, phase, true)
			return
	if "--manage" in OS.get_cmdline_user_args():
		await test_management(scene)
		return
	if "--incompatible" in OS.get_cmdline_user_args():
		expect(button(scene, "Kontynuuj").disabled, "An incompatible publication cannot be continued")
		press(scene, "Wczytaj grę")
		await process_frame
		expect(has_label(scene, "Próba wyjścia") and has_label(scene, "Niezgodna publikacja"),
			"The list still displays metadata and explains the incompatibility")
		expect(button(scene, "Wczytaj").disabled, "An incompatible save cannot be loaded")
		if errors == 0:
			print("MATCH_SAVE_INCOMPATIBLE_UI_OK")
		quit(errors)
		return
	if "--resume" in OS.get_cmdline_user_args():
		expect(not button(scene, "Kontynuuj").disabled, "Continue survives process restart")
		press(scene, "Kontynuuj")
		await process_frame
		var reopened := scene.find_child("RollDialog", true, false) as ConfirmationDialog
		expect(reopened != null and reopened.visible, "Continue restores the pending roll")
		if reopened != null and reopened.visible:
			reopened.canceled.emit()
			await process_frame
			expect(has_label(scene, "Wybór pola"), "Normal roll resumes the saved operation")
		if errors == 0:
			print("MATCH_SAVE_RESTART_OK")
		quit(errors)
		return

	expect(button(scene, "Kontynuuj").disabled, "Continue is disabled in an empty profile")
	press(scene, "Nowa gra")
	if "--dev-cards" in OS.get_cmdline_user_args():
		await test_development_cards(scene)
		return
	var player_name := "Ż".repeat(24)
	rename_player(scene, 0, player_name)
	press(scene, "Losowa postać", 0)
	press(scene, "Losowa postać", 1)
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	var dev := scene.find_child("Development", true, false) as Button
	dev.button_pressed = true
	await process_frame
	expect(has_label(scene, "TRYB DEV"), "Enabled DEV is shown")
	press(scene, player_name)
	await process_frame
	expect(has_label(scene, "UUID pionka"), "Published UUID is shown in the details")
	if DisplayServer.get_name() != "headless":
		var pawn_uuid := children_of_type(scene, "Label").filter(
			func(label): return label.is_visible_in_tree() and label.text.begins_with("UUID pionka "))
		expect(pawn_uuid.size() == 1, "There is one displayed pawn UUID")
		if pawn_uuid.size() == 1:
			var uuid_text: String = pawn_uuid[0].text.trim_prefix("UUID pionka ")
			press(pawn_uuid[0].get_parent(), "Kopiuj")
			expect(DisplayServer.clipboard_get() == uuid_text, "Copy exports the exact published identifier")
	await capture("dev_uuid")
	press(scene, "Edytuj postać")
	await process_frame
	var editor := scene.find_child("PlayerEditor", true, false) as ConfirmationDialog
	check_modal_bounds(editor, "Both edit actions")
	expect(editor.visible and children_of_type(editor, "SpinBox").size() >= 4, "Edition uses the published statistics")
	for row in editor.find_child("Stats", true, false).get_children():
		if row is HBoxContainer and row.get_child(0).text == "Złoto":
			row.get_child(1).value = 8
	editor.confirmed.emit()
	await process_frame
	expect(has_label(scene, "Złoto 8"), "The ordinary details reflect the edited resource")
	dev.button_pressed = false
	await process_frame
	expect(not has_label(scene, "UUID pionka"), "Disabling DEV hides identifiers")
	dev.button_pressed = true
	await process_frame
	press(scene, "Rzuć na ruch")
	await process_frame
	var roller := scene.find_child("RollDialog", true, false) as ConfirmationDialog
	expect(roller.visible, "DEV opens a blocking modal before the roll")
	check_modal_bounds(roller, "Both roll actions")
	var dev_options := scene.find_child("DevelopmentOptions", true, false) as MenuButton
	if DisplayServer.get_name() != "headless":
		var point := dev_options.get_global_rect().get_center()
		expect(not Rect2(roller.position, roller.size).has_point(point), "The background control is outside the modal")
		click_at(point)
		await process_frame
		expect(not dev_options.get_popup().visible and roller.visible, "A background click cannot open DEV options or dismiss the roll")
		var focus := roller.gui_get_focus_owner()
		expect(focus != null and focus.get_viewport() == roller, "Keyboard focus remains inside the roll modal")
	await capture("dev_roll")
	roller.custom_action.emit("save")
	await process_frame
	var form := scene.find_child("SaveDialog", true, false) as ConfirmationDialog
	expect(form.visible, "The game can be saved while waiting for a roll")
	if form.visible:
		check_modal_bounds(form, "Both save actions")
		var name := form.find_child("SaveName", true, false) as LineEdit
		name.text = "Oczekujący rzut"
		form.confirmed.emit()
		await process_frame
	expect(roller.visible, "Saving reinstates the random decision")
	roller.confirmed.emit()
	await process_frame
	expect(has_label(scene, "Wybór pola"), "The selected die result advances the same move")
	if DisplayServer.get_name() != "headless":
		click_at(dev_options.get_global_rect().get_center())
		await process_frame
		expect(dev_options.get_popup().visible, "The same click opens DEV options once the modal closes")
		dev_options.get_popup().hide()
	press(scene, "Edytuj postać")
	await process_frame
	for row in editor.find_child("Stats", true, false).get_children():
		if row is HBoxContainer and row.get_child(0).text == "Złoto":
			row.get_child(1).value = 9
	editor.confirmed.emit()
	await process_frame
	expect(has_label(scene, "Złoto 9"), "There is a newer state than the recorded roll")
	var history := scene.find_child("History", true, false)
	var roll_entry: Button
	for row in history.get_children():
		if row is Button and row.text.begins_with("↶") and row.text.contains("wynik ruchu"):
			roll_entry = row
			break
	expect(roll_entry != null, "A journal row points to the exact roll checkpoint")
	if roll_entry != null:
		var pointer := InputEventMouseButton.new()
		pointer.button_index = MOUSE_BUTTON_RIGHT
		pointer.pressed = true
		roll_entry.gui_input.emit(pointer)
		var history_menu := scene.find_child("HistoryMenu", true, false) as PopupMenu
		expect(history_menu.visible, "Right click opens checkpoint actions")
		history_menu.hide()
		history_menu.id_pressed.emit(1)
		await process_frame
		expect(form.visible, "The existing save dialog opens for a historical entry")
		var title := form.find_child("SaveName", true, false) as LineEdit
		title.text = "Krok z dziennika"
		form.confirmed.emit()
		await process_frame
		expect(has_label(scene, "Złoto 9"), "A historical save leaves the current state unchanged")
		roll_entry.gui_input.emit(pointer)
		history_menu.hide()
		history_menu.id_pressed.emit(0)
		await process_frame
		expect(has_label(scene, "Wybór pola"), "Rewind restores legal move selection")
		press(scene, player_name)
		expect(has_label(scene, "Złoto 8"), "Rewind removes later stat changes")
	key(KEY_F5)
	await process_frame
	expect(has_label(scene, "Zapisano szybko"), "Quick save uses the mapped shortcut")
	key(KEY_F9)
	await process_frame
	var confirm := scene.find_child("ConfirmLeave", true, false) as ConfirmationDialog
	expect(confirm.visible and confirm.title == "Wczytać szybki zapis?", "Quick load requires confirmation")
	if confirm.visible:
		confirm.canceled.emit()
		await process_frame
		expect(not confirm.visible and has_label(scene, "Wybór pola"), "Cancel keeps the current move")
		key(KEY_F9)
		await process_frame
		var quick_path := ""
		var original := PackedByteArray()
		for filename in DirAccess.get_files_at("user://saves"):
			var path := "user://saves/" + filename
			var bytes := FileAccess.get_file_as_bytes(path)
			var header = JSON.parse_string(bytes.slice(12, 12 + bytes.decode_u32(8)).get_string_from_utf8())
			if header.kind == 2:
				quick_path = path
				original = bytes
				break
		expect(not quick_path.is_empty(), "There is a quick save to corrupt after confirmation opens")
		if not quick_path.is_empty():
			var corrupt := original.duplicate()
			corrupt[-1] ^= 255
			expect(write_save_bytes(quick_path, corrupt), "Simulate a file becoming damaged after preflight")
			confirm.confirmed.emit()
			await process_frame
			var alert := scene.find_child("SaveAlert", true, false) as AcceptDialog
			expect(alert.visible and alert.dialog_text.contains("uszkodzona"), "A failed restore explains the error")
			alert.hide()
			alert.confirmed.emit()
			await process_frame
			expect(has_label(scene, "Wybór pola") and scene.find_child("ConfirmLeave", true, false) == confirm,
				"A failed restore keeps the running match instance")
			expect(write_save_bytes(quick_path, original), "Restore the original quick save")
			key(KEY_F9)
			await process_frame
		expect(confirm.visible, "Quick load can be retried")
		confirm.confirmed.emit()
		await process_frame
		expect(has_label(scene, "Wybór pola"), "Quick load restores the selected movement state")
	# The second process must bypass the newer damaged quick save.
	var directory := DirAccess.open("user://saves")
	expect(directory != null and directory.get_files().size() == 3, "Named, quick and historical saves share the same store")
	if directory != null:
		var found_history := false
		for filename in directory.get_files():
			var bytes := FileAccess.get_file_as_bytes("user://saves/" + filename)
			var length := bytes.decode_u32(8)
			var header = JSON.parse_string(bytes.slice(12, 12 + length).get_string_from_utf8())
			if header.kind == 2:
				var file := FileAccess.open("user://saves/" + filename, FileAccess.READ_WRITE)
				file.seek(file.get_length() - 1)
				file.store_8(bytes[-1] ^ 255)
				file.close()
			elif header.kind == 3:
				var saved = JSON.parse_string(bytes.slice(12 + length).get_string_from_utf8())
				expect(saved.state.journal[-1].kind == 3, "Historical save ends at the roll event")
				expect(saved.state.participants.players[0].stats.gold == 8, "Historical archive uses the state of its journal entry")
				found_history = true
				directory.remove(filename)
		expect(found_history, "The historical snapshot was written to disk")
	if errors == 0:
		print("MATCH_SAVE_UI_OK")
	quit(errors)


func write_save_bytes(path: String, bytes: PackedByteArray) -> bool:
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		return false
	var written := file.store_buffer(bytes)
	file.close()
	return written


func test_development_cards(scene: Node) -> void:
	var setup: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://assets/match_catalog.json")).setup
	for index in 2:
		press(scene, "Wybierz postać")
		press(scene, setup.characterPool[index].name)
		press(scene, "Zatwierdź postać")
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	var dev := scene.find_child("Development", true, false) as Button
	dev.button_pressed = true
	press(scene, "Gracz 1")
	for action in ["Dodaj kartę z talii", "Dodaj kopię karty"]:
		press(scene, action)
		await process_frame
		var chooser := scene.find_child("CardDrawDialog", true, false) as ConfirmationDialog
		expect(chooser.visible and chooser.title == "Dodaj kartę", "Inventory uses the card picker")
		check_modal_bounds(chooser, "Both inventory card actions")
		var search := chooser.find_child("CardSearch", true, false) as LineEdit
		expect(search.has_focus(), "The card picker focuses search")
		search.text = "Miecz"
		search.text_changed.emit(search.text)
		press(chooser, "Miecz · wyposazenie")
		expect(not chooser.get_ok_button().disabled, "A selected card can be confirmed")
		await process_frame
		if DisplayServer.get_name() != "headless":
			var preview := chooser.find_child("PreviewScroll", true, false) as Control
			expect(preview.get_global_rect().end.y <= chooser.get_ok_button().get_global_rect().position.y,
				"The card preview and undo remain above the confirmation actions")
		await capture("dev_inventory_card")
		chooser.confirmed.emit()
		await process_frame
	var swords := func() -> Array[Node]:
		return children_of_type(scene, "Button").filter(func(control):
			return control.is_visible_in_tree() and control.text == "Miecz")
	expect(swords.call().size() == 2, "The cards from stock and from a copy are both present")
	press(scene, "Miecz", 1)
	expect(has_label(scene, "UUID"), "The selected inventory instance exposes its definition UUID")
	press(scene, "Usuń kartę")
	await process_frame
	expect(swords.call().size() == 1, "Removing one selected instance leaves the other copy")
	if errors == 0:
		print("MATCH_DEV_INVENTORY_UI_OK")
	quit(errors)


func test_startup(scene: Node) -> void:
	press(scene, "Nowa gra")
	for index in 2:
		press(scene, "Losowa postać", index)
		await process_frame
		var picker := scene.find_child("CharacterDraw", true, false) as ConfirmationDialog
		expect(picker.visible and picker.title == "Wybierz wynik losowania postaci", "DEV intercepts the available roster draw")
		if index == 0:
			var candidates := children_of_type(picker.find_child("CardRows", true, false), "Button")
			expect(candidates.size() > 1 and picker.get_ok_button().disabled, "The roster offers legal results before selection")
			candidates[0].pressed.emit()
			expect(not picker.get_ok_button().disabled, "Selecting a character enables confirmation")
			picker.confirmed.emit()
		else:
			picker.canceled.emit()
		await process_frame
	press(scene, "Rozpocznij grę")
	await process_frame
	var draw := scene.find_child("CardDrawDialog", true, false) as ConfirmationDialog
	expect(draw != null and draw.visible and draw.title == "Wybierz pierwszego gracza", "DEV intercepts the first seat")
	if draw != null and draw.visible:
		check_modal_bounds(draw, "Both draw actions")
		var candidates := draw.find_child("CardRows", true, false)
		var selected: Array[Node] = children_of_type(candidates, "Button").filter(
			func(control): return control.text.begins_with("Gracz 2"))
		expect(selected.size() == 1, "The requested player is an available result")
		if selected.size() == 1:
			selected[0].pressed.emit()
			draw.confirmed.emit()
			await process_frame
	for attempt in 10:
		if draw == null or not draw.visible:
			break
		draw.canceled.emit()
		await process_frame
	expect(has_label(scene, "Gracz 2"), "The selected player receives the initial handoff")
	press(scene, "Gotowy")
	expect(has_label(scene, "Gracz 2") and has_label(scene, "TRYB DEV"), "Startup resumes in the same DEV session")
	if errors == 0:
		print("MATCH_DEV_STARTUP_OK")
	quit(errors)


func test_management(scene: Node) -> void:
	press(scene, "Wczytaj grę")
	await process_frame
	expect(has_label(scene, "Oczekujący rzut"), "Named save is listed")
	var rows := scene.find_child("Rows", true, false)
	var manual: Node
	for row in rows.get_children():
		if row is PanelContainer and has_label(row, "Oczekujący rzut"):
			manual = row
			break
	expect(manual != null, "The manual save belongs to the game group")
	if manual != null:
		press(manual, "Zmień nazwę")
		await process_frame
		var rename := scene.find_child("Rename", true, false) as ConfirmationDialog
		expect(rename.visible, "Rename opens the existing form")
		check_modal_bounds(rename, "Both rename actions")
		var title := rename.find_child("SaveName", true, false) as LineEdit
		title.text = "Próba zmiany nazwy"
		rename.confirmed.emit()
		await process_frame
		expect(has_label(scene, "Próba zmiany nazwy"), "The changed name is shown after reopening metadata")
		for row in rows.get_children():
			if row is PanelContainer and has_label(row, "Próba zmiany nazwy"):
				press(row, "Usuń")
				break
		await process_frame
		var confirm := scene.find_child("Confirm", true, false) as ConfirmationDialog
		expect(confirm.visible and confirm.title == "Usunąć zapis?", "Deletion waits for confirmation")
		confirm.confirmed.emit()
		await process_frame
		expect(not confirm.visible and not has_label(scene, "Próba zmiany nazwy"),
			"Confirmation closes and the deleted save disappears from the list")
	if errors == 0:
		print("MATCH_SAVE_MANAGEMENT_OK")
	quit(errors)


func test_automatic_save(scene: Node) -> void:
	press(scene, "Opcje")
	var tabs := scene.find_child("Tabs", true, false) as TabContainer
	tabs.current_tab = 2
	await process_frame
	var interval := scene.find_child("AutoSaveInterval", true, false) as SpinBox
	var retention := scene.find_child("AutoSaveRetention", true, false) as SpinBox
	var automatic := scene.find_child("AutoSave", true, false) as CheckButton
	expect(automatic.button_pressed, "Automatic saving is enabled by default")
	expect(interval.value == 1 and retention.value == 5, "Automatic saving defaults to every turn and five files")
	interval.value = 2
	retention.value = 1
	press(scene, "Wróć")
	press(scene, "Nowa gra")
	press(scene, "Losowa postać", 0)
	press(scene, "Losowa postać", 1)
	press(scene, "Rozpocznij grę")
	for turn in range(1, 5):
		press(scene, "Gotowy")
		press(scene, "Rzuć na ruch")
		press(scene, "Idź · Bezdroża")
		press(scene, "Potwierdź · Idź · Bezdroża")
		press(scene, "Zakończ turę")
		await process_frame
		if turn == 1:
			expect(DirAccess.open("user://saves") == null, "The first turn respects the two-turn interval")
			key(KEY_F5)
			await process_frame
		elif turn == 2:
			expect(DirAccess.open("user://saves").get_files().size() == 2, "The second turn adds one automatic save")
	var directory := DirAccess.open("user://saves")
	expect(directory.get_files().size() == 2, "Only the newest automatic save remains alongside quick save")
	press(scene, "Gotowy")
	press(scene, "Menu")
	press(scene, "Opuść rozgrywkę")
	press(scene, "Zapisz i wyjdź")
	await process_frame
	var save := scene.find_child("SaveDialog", true, false) as ConfirmationDialog
	var title := save.find_child("SaveName", true, false) as LineEdit
	title.text = "Próba zapisu przed wyjściem"
	save.confirmed.emit()
	await process_frame
	expect(button(scene, "Nowa gra").has_focus() and directory.get_files().size() == 3, "Exit succeeds after a durable save")
	press(scene, "Opcje")
	tabs = scene.find_child("Tabs", true, false) as TabContainer
	tabs.current_tab = 2
	automatic = scene.find_child("AutoSave", true, false) as CheckButton
	expect(automatic.button_pressed and
			(scene.find_child("AutoSaveInterval", true, false) as SpinBox).value == 2 and
			(scene.find_child("AutoSaveRetention", true, false) as SpinBox).value == 1,
			"The changed automatic-save settings persist")
	automatic.button_pressed = false
	press(scene, "Wróć")
	press(scene, "Nowa gra")
	press(scene, "Losowa postać", 0)
	press(scene, "Losowa postać", 1)
	press(scene, "Rozpocznij grę")
	for turn in 2:
		press(scene, "Gotowy")
		press(scene, "Rzuć na ruch")
		press(scene, "Idź · Bezdroża")
		press(scene, "Potwierdź · Idź · Bezdroża")
		press(scene, "Zakończ turę")
		await process_frame
	expect(directory.get_files().size() == 3, "Disabled automatic saving creates no file for the new match")
	key(KEY_F5)
	await process_frame
	press(scene, "Menu")
	press(scene, "Opuść rozgrywkę")
	await process_frame
	press(scene, "Wczytaj grę")
	await process_frame
	var rows := scene.find_child("Rows", true, false)
	var groups := rows.get_children().filter(func(row): return row is Label)
	var entries := rows.get_children().filter(func(row): return row is PanelContainer)
	expect(groups.size() == 2 and entries.size() == 4 and groups[0].text == groups[1].text,
		"Distinct matches with the same name appear in separate groups")
	if errors == 0:
		print("MATCH_AUTOSAVE_UI_OK")
	quit(errors)


func test_finished_save(scene: Node) -> void:
	press(scene, "Nowa gra")
	press(scene, "Losowa postać", 0)
	press(scene, "Losowa postać", 1)
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	key(KEY_F5)
	await process_frame
	press(scene, "Rzuć na ruch")
	press(scene, "Idź · Bezdroża")
	press(scene, "Potwierdź · Idź · Bezdroża")
	await process_frame
	expect(has_label(scene, "wygrywa"), "The ordinary engine ends the match")
	press(scene, "Menu główne")
	press(scene, "Anuluj")
	await process_frame
	expect(has_label(scene, "wygrywa"), "Cancel returns to the result")
	press(scene, "Menu główne")
	press(scene, "Zapisz i wyjdź")
	await process_frame
	var save := scene.find_child("SaveDialog", true, false) as ConfirmationDialog
	var title := save.find_child("SaveName", true, false) as LineEdit
	title.text = "Zakończona partia"
	var profile := DirAccess.open("user://")
	expect(profile.rename("saves", "saved-files") == OK, "The earlier save is isolated for I/O failure simulation")
	var blocker := FileAccess.open("user://saves", FileAccess.WRITE)
	expect(blocker != null, "An ordinary file prevents creating the save directory")
	if blocker != null:
		blocker.close()
	save.confirmed.emit()
	await process_frame
	var message := save.find_child("SaveError", true, false) as Label
	expect(save.visible and not message.text.is_empty(), "A disk failure keeps the match open and explains the error")
	expect(profile.remove("saves") == OK and profile.rename("saved-files", "saves") == OK, "Original storage is restored")
	save.confirmed.emit()
	await process_frame
	press(scene, "Kontynuuj")
	await process_frame
	expect(has_label(scene, "wygrywa"), "Continue restores the finished result")
	press(scene, "Zapisz grę")
	await process_frame
	save = scene.find_child("SaveDialog", true, false) as ConfirmationDialog
	var target := save.find_child("SaveTarget", true, false) as OptionButton
	expect(target.item_count == 2, "The current match offers its existing manual entry for overwrite")
	target.select(1)
	target.item_selected.emit(1)
	save.confirmed.emit()
	await process_frame
	var confirm := scene.find_child("ConfirmLeave", true, false) as ConfirmationDialog
	expect(confirm.visible and confirm.title == "Nadpisać zapis?", "Overwrite requires confirmation")
	confirm.canceled.emit()
	await process_frame
	expect(save.visible and DirAccess.get_files_at("user://saves").size() == 2, "Cancel returns to the form without writing")
	title = save.find_child("SaveName", true, false) as LineEdit
	title.text = "Zaktualizowana partia"
	save.confirmed.emit()
	await process_frame
	confirm.confirmed.emit()
	await process_frame
	expect(not save.visible and DirAccess.get_files_at("user://saves").size() == 2, "Confirmed overwrite replaces the existing file")
	press(scene, "Menu główne")
	await process_frame
	press(scene, "Wczytaj grę")
	await process_frame
	expect(has_label(scene, "Zaktualizowana partia") and has_label(scene, "Szybki zapis"), "Both saves survive the result")
	press(scene, "Wczytaj", 1)
	await process_frame
	expect(not has_label(scene, "wygrywa") and button(scene, "Rzuć na ruch") != null, "The earlier entry restores a playable turn")
	if errors == 0:
		print("MATCH_FINISHED_SAVE_OK")
	quit(errors)


func phase_dialog(scene: Node, phase: String) -> ConfirmationDialog:
	if phase == "dice":
		return scene.find_child("RollDialog", true, false) as ConfirmationDialog
	if phase in ["draw", "opening"]:
		return scene.find_child("CardDrawDialog", true, false) as ConfirmationDialog
	return null


func phase_action(phase: String) -> String:
	return {
		"handoff": "Gotowy", "roll": "Rzuć na ruch", "move": "Idź · Bezdroża",
		"resolve": "Zbadaj pole", "encounter": "Nagroda próby", "decision": "Pomiń", "end": "Zakończ turę"
	}.get(phase, "")


func expect_phase(scene: Node, phase: String) -> void:
	var dialog := phase_dialog(scene, phase)
	if phase in ["dice", "draw", "opening"]:
		expect(dialog != null and dialog.visible, "The pending random operation is shown: " + phase)
		if dialog != null and dialog.visible:
			check_modal_bounds(dialog, "Random operation")
			expect(phase_menu_button(dialog) != null, "Menu is accessible during " + phase)
	else:
		expect(button(scene, phase_action(phase)).is_visible_in_tree(), "Expected phase: " + phase)


func test_phase_exit(scene: Node, phase: String, resume: bool) -> void:
	if resume:
		press(scene, "Kontynuuj")
		await process_frame
		expect_phase(scene, phase)
		var dialog := phase_dialog(scene, phase)
		if dialog != null and dialog.visible:
			dialog.canceled.emit()
		else:
			press(scene, phase_action(phase))
		await process_frame
		match phase:
			"opening":
				for attempt in 2:
					var draw := phase_dialog(scene, phase)
					if draw != null and draw.visible:
						draw.canceled.emit()
						await process_frame
				expect_phase(scene, "handoff")
			"handoff": expect_phase(scene, "roll")
			"roll", "dice": expect_phase(scene, "move")
			"move": expect(button(scene, "Potwierdź · Idź · Bezdroża").is_visible_in_tree(), "Move remains legal")
			"resolve": expect_phase(scene, "encounter")
			"draw": expect_phase(scene, "encounter")
			"encounter": expect_phase(scene, "decision")
			"decision": expect_phase(scene, "end")
			"end": expect_phase(scene, "handoff")
	else:
		await prepare_exit_phase(scene, phase)
		expect_phase(scene, phase)
		var dialog := phase_dialog(scene, phase)
		if dialog != null:
			await capture("pending_" + phase)
		var origin := button(scene, phase_action(phase)) if dialog == null else null
		if origin != null:
			origin.grab_focus()
		await open_leave_prompt(scene, dialog)
		press(scene, "Anuluj")
		press(scene, "Wróć do gry")
		await process_frame
		expect_phase(scene, phase)
		if origin != null:
			# Closing the menu may rebuild the handoff controls.
			expect(button(scene, phase_action(phase)).has_focus(), "Cancel restores phase focus")
		await open_leave_prompt(scene, dialog)
		press(scene, "Zapisz i wyjdź")
		await process_frame
		var save := scene.find_child("SaveDialog", true, false) as ConfirmationDialog
		expect(save.visible, "Save and exit opens the standard form")
		check_modal_bounds(save, "Save and exit")
		var title := save.find_child("SaveName", true, false) as LineEdit
		title.text = "Próba wyjścia · " + phase
		await capture("exit_" + phase)
		save.confirmed.emit()
		await process_frame
		expect(button(scene, "Nowa gra").is_visible_in_tree(), "A durable save returns to the main menu")
		var count := DirAccess.get_files_at("user://saves").size()
		expect(count == 1, "Save and exit writes one file for " + phase)
		await prepare_exit_phase(scene, phase)
		await open_leave_prompt(scene, phase_dialog(scene, phase))
		press(scene, "Wyjdź bez zapisywania")
		await process_frame
		expect(button(scene, "Nowa gra").is_visible_in_tree(), "Discard returns to the main menu")
		expect(DirAccess.get_files_at("user://saves").size() == count, "Discard creates no new file")
	if errors == 0:
		print("MATCH_PHASE_%s_OK %s" % ["RESUME" if resume else "EXIT", phase])
	quit(errors)


func open_leave_prompt(scene: Node, dialog: ConfirmationDialog) -> void:
	if dialog != null:
		var menu := phase_menu_button(dialog)
		if menu != null:
			menu.pressed.emit()
	else:
		press(scene, "Menu")
	await process_frame
	press(scene, "Opuść rozgrywkę")
	await process_frame


func phase_menu_button(dialog: ConfirmationDialog) -> Button:
	var menu := dialog.find_child("MatchMenu", true, false) as Button
	return menu if menu != null and menu.is_visible_in_tree() else null


func prepare_exit_phase(scene: Node, phase: String) -> void:
	var config := ConfigFile.new()
	config.load("user://settings.cfg")
	config.set_value("match", "development", false)
	config.set_value("match", "development_intercept", phase in ["dice", "draw", "opening"])
	config.set_value("match", "animation", 3)
	expect(config.save("user://settings.cfg") == OK, "Save exit test preferences")
	press(scene, "Nowa gra")
	press(scene, "Losowa postać", 0)
	press(scene, "Losowa postać", 1)
	if phase == "opening":
		config.set_value("match", "development", true)
		expect(config.save("user://settings.cfg") == OK, "Intercept the first player selection")
	press(scene, "Rozpocznij grę")
	await process_frame
	if phase in ["handoff", "opening"]:
		return
	press(scene, "Gotowy")
	if phase in ["dice", "draw"]:
		(scene.find_child("Development", true, false) as Button).button_pressed = true
	if phase == "roll":
		return
	press(scene, "Rzuć na ruch")
	await process_frame
	if phase == "dice":
		return
	if phase == "draw":
		(scene.find_child("RollDialog", true, false) as ConfirmationDialog).canceled.emit()
		await process_frame
	if phase == "move":
		return
	await journal_move(scene)
	if phase == "resolve":
		return
	press(scene, "Zbadaj pole")
	await process_frame
	if phase in ["draw", "encounter"]:
		return
	press(scene, "Nagroda próby")
	await process_frame
	if phase == "end":
		press(scene, "Pomiń")
		await process_frame


func journal_rows(scene: Node, phrase: String) -> Array[Node]:
	return scene.find_child("History", true, false).get_children().filter(
		func(row): return (row is Button or row is Label) and row.text.contains(phrase))


func journal_action(scene: Node, phrase: String, action: int, keyboard := false) -> void:
	var rows := journal_rows(scene, phrase)
	expect(rows.size() == 1 and rows[0] is Button and rows[0].text.begins_with("↶"), "One checkpoint: " + phrase)
	if rows.size() != 1 or not rows[0] is Button:
		return
	var row := rows[0] as Button
	expect(row.tooltip_text.begins_with(row.text.trim_prefix("↶ ")), "The full entry is available when clipped")
	var scroll := scene.find_child("HistoryScroll", true, false) as ScrollContainer
	scroll.ensure_control_visible(row)
	await process_frame
	if keyboard:
		row.grab_focus()
		var shortcut := InputEventKey.new()
		shortcut.physical_keycode = KEY_F10
		shortcut.shift_pressed = true
		shortcut.pressed = true
		root.push_input(shortcut)
	elif DisplayServer.get_name() == "headless":
		var mouse := InputEventMouseButton.new()
		mouse.button_index = MOUSE_BUTTON_RIGHT
		mouse.pressed = true
		row.gui_input.emit(mouse)
	else:
		var point: Vector2 = rows[0].get_global_rect().intersection(scroll.get_global_rect()).get_center()
		expect(scroll.get_global_rect().has_point(point), "The checkpoint row is visible after scrolling")
		var mouse := InputEventMouseButton.new()
		mouse.button_index = MOUSE_BUTTON_RIGHT
		mouse.pressed = true
		mouse.position = point
		mouse.global_position = point
		root.push_input(mouse)
	var menu := scene.find_child("HistoryMenu", true, false) as PopupMenu
	expect(menu.visible, "Checkpoint menu opens: " + phrase)
	if menu.visible:
		expect(menu.get_focused_item() == 0, "Rewind is focused when the menu opens")
		menu.hide()
		menu.id_pressed.emit(action)


func test_journal(scene: Node) -> void:
	var config := ConfigFile.new()
	config.set_value("match", "development_intercept", false)
	config.set_value("match", "animation", 3)
	expect(config.save("user://settings.cfg") == OK, "Save journal test preferences")
	press(scene, "Nowa gra")
	press(scene, "Losowa postać", 0)
	press(scene, "Losowa postać", 1)
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	var dev := scene.find_child("Development", true, false) as Button
	dev.button_pressed = true
	await process_frame
	press(scene, "Rzuć na ruch")
	await process_frame
	await journal_move(scene)
	expect(journal_rows(scene, "Złoto +2").size() == 1, "The encounter awards gold before the choice")
	var skip := button(scene, "Pomiń")
	expect(skip.is_visible_in_tree(), "The optional second reward is offered")
	press(scene, "Pomiń")
	await process_frame

	await journal_action(scene, "Złoto +2", 0, true)
	await process_frame
	expect(button(scene, "Pomiń").is_visible_in_tree(), "Rewinding the statistic restores the pending decision")
	expect(scene.find_child("MatchBoard", true, false).has_focus(), "Rewind gives focus back to the board")
	await capture("journal_stat")
	press(scene, "Użyj")
	await process_frame
	expect(journal_rows(scene, "Złoto +3").size() == 1, "The replay takes the other branch")

	await journal_action(scene, "dobiera Nagroda próby", 1)
	await process_frame
	var save := scene.find_child("SaveDialog", true, false) as ConfirmationDialog
	expect(save.visible, "The draw checkpoint can be saved before resolving the encounter")
	if save.visible:
		var title := save.find_child("SaveName", true, false) as LineEdit
		title.text = "Dobór z dziennika"
		save.confirmed.emit()
		await process_frame
	expect(journal_rows(scene, "Złoto +3").size() == 1, "Saving the draw leaves the chosen branch intact")

	await journal_action(scene, "dobiera Nagroda próby", 0)
	await process_frame
	expect(journal_rows(scene, "Złoto +").is_empty(), "Rewinding the draw deletes both later rewards")
	expect(journal_rows(scene, "dobiera Nagroda próby").size() == 1, "The chosen card stays drawn")
	await capture("journal_draw")

	await journal_action(scene, "przechodzi na pole", 0)
	await process_frame
	expect(journal_rows(scene, "dobiera Nagroda próby").is_empty(), "Rewinding movement removes the draw")
	await capture("journal_move")

	await journal_action(scene, "wynik ruchu", 0)
	await process_frame
	expect(journal_rows(scene, "przechodzi na pole").is_empty() and has_label(scene, "Wybór pola"),
		"Rewinding the roll removes the move and restores legal destinations")
	await journal_move(scene)
	expect(journal_rows(scene, "przechodzi na pole").size() == 1 and journal_rows(scene, "dobiera Nagroda próby").size() == 1,
		"Playing from the roll adds a single new move and draw")

	dev.button_pressed = false
	await process_frame
	var old := journal_rows(scene, "wynik ruchu")
	expect(old.size() == 1 and not old[0].text.begins_with("↶"), "Disabling DEV keeps the ordinary entry")
	dev.button_pressed = true
	await process_frame
	old = journal_rows(scene, "wynik ruchu")
	expect(old.size() == 1 and not old[0].text.begins_with("↶"), "Re-enabling DEV cannot restore discarded checkpoints")
	await capture("journal_without_history")

	press(scene, "Menu")
	press(scene, "Opuść rozgrywkę")
	press(scene, "Wyjdź bez zapisywania")
	await process_frame
	press(scene, "Wczytaj grę")
	await process_frame
	expect(has_label(scene, "Dobór z dziennika"), "The historical save is listed")
	press(scene, "Wczytaj")
	await process_frame
	expect(journal_rows(scene, "dobiera Nagroda próby").size() == 1 and journal_rows(scene, "Złoto +").is_empty(),
		"Loading restores the exact draw without either later reward")
	press(scene, "Nagroda próby")
	await process_frame
	expect(button(scene, "Pomiń").is_visible_in_tree(), "The restored encounter reaches its optional choice")
	expect(journal_rows(scene, "dobiera Nagroda próby").size() == 1 and
		journal_rows(scene, "Złoto +2").size() == 1 and journal_rows(scene, "Złoto +3").is_empty(),
		"Loading preserves the draw, applies its first reward once and discards the old branch")
	if errors == 0:
		print("MATCH_JOURNAL_UI_OK")
	quit(errors)


func journal_move(scene: Node) -> void:
	press(scene, "Idź · Bezdroża")
	var confirm := children_of_type(scene, "Button").filter(
		func(control): return control.is_visible_in_tree() and control.text.begins_with("Potwierdź · Idź"))
	expect(confirm.size() == 1, "A legal move can be confirmed")
	if confirm.size() == 1:
		confirm[0].pressed.emit()
	await process_frame
