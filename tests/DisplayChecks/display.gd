extends SceneTree

const CONFIG := "user://settings.cfg"
const SIZES := [
	Vector2i(1280, 720), Vector2i(1920, 1080), Vector2i(2560, 1440), Vector2i(3840, 2160),
	Vector2i(1920, 1200), Vector2i(2560, 1600), Vector2i(3200, 2000),
	Vector2i(2560, 1080), Vector2i(3440, 1440), Vector2i(5120, 1440),
	Vector2i(1024, 768), Vector2i(1600, 1200), Vector2i(1280, 1024),
]
const CAPTURES := [Vector2i(1024, 768), Vector2i(1280, 1024), Vector2i(1920, 1080),
	Vector2i(1920, 1200), Vector2i(2560, 1080), Vector2i(5120, 1440)]

var failures := 0
var options_screen: Control
var options: Control
var confirmation: ConfirmationDialog
var scene: Control
var output := OS.get_environment("MM_DISPLAY_CAPTURE_DIR")


func _initialize() -> void:
	run.call_deferred()


func expect(condition: bool, message: String) -> void:
	if not condition:
		failures += 1
		printerr(message)


func visible_button(parent: Node, caption: String, occurrence := 0) -> Button:
	for node: Button in parent.find_children("*", "Button", true, false):
		if node.is_visible_in_tree() and node.text == caption:
			if occurrence == 0:
				return node
			occurrence -= 1
	expect(false, "Missing button: " + caption)
	return null


func press(parent: Node, caption: String) -> void:
	var button := visible_button(parent, caption)
	if button != null:
		expect(not button.disabled, "Disabled button: " + caption)
		if not button.disabled:
			button.pressed.emit()


func open_options() -> void:
	press(scene, "Opcje")
	options = scene.find_child("DisplayOptions", true, false) as Control
	options_screen = options.owner


func choose(field: String, index: int) -> void:
	var option := options.find_child(field, true, false) as OptionButton
	expect(not option.disabled and index < option.item_count and not option.is_item_disabled(index),
		"Unavailable option: %s [%d]" % [field, index])
	option.select(index)
	option.item_selected.emit(index)


func settle() -> void:
	await process_frame
	await create_timer(0.18, true, false, true).timeout
	await process_frame


func check_inside(control: Control, limits: Rect2) -> void:
	expect(limits.grow(1).encloses(control.get_global_rect()), "%s outside %s: %s" %
		[control.name, limits, control.get_global_rect()])


func capture(label: String) -> void:
	if output.is_empty():
		return
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	expect(image.save_png(output.path_join(label + ".png")) == OK, "Screenshot: " + label)


func config_value(key: String, fallback: Variant = null) -> Variant:
	var config := ConfigFile.new()
	if config.load(CONFIG) != OK:
		return fallback
	return config.get_value("display", key, fallback)


func toggle() -> void:
	var input := InputEventKey.new()
	input.pressed = true
	input.alt_pressed = true
	input.keycode = KEY_ENTER
	root.push_input(input)


func check_picker_actions() -> void:
	for caption in ["Anuluj", "Losowa postać", "Zatwierdź postać"]:
		var control := visible_button(scene, caption)
		if control != null:
			check_inside(control, root.get_visible_rect())


func send_key(keycode: Key) -> void:
	var event := InputEventKey.new()
	event.keycode = keycode
	event.pressed = true
	root.push_input(event)
	event = event.duplicate()
	event.pressed = false
	root.push_input(event)


func click(position: Vector2) -> void:
	for pressed in [true, false]:
		var event := InputEventMouseButton.new()
		event.button_index = MOUSE_BUTTON_LEFT
		event.position = position
		event.global_position = position
		event.pressed = pressed
		root.push_input(event)


func run() -> void:
	await process_frame
	scene = load("res://scenes/bootstrap.tscn").instantiate()
	root.add_child(scene)
	confirmation = root.find_child("DisplayConfirmation", true, false) as ConfirmationDialog
	expect(confirmation != null, "Display service is missing")
	if confirmation == null:
		quit(1)
		return

	var args := OS.get_cmdline_user_args()
	if "--check-embedded" in args:
		await check_embedded()
		finish()
		return

	if "--check-exit" in args:
		await check_exit()
		return

	if "--check-monitors" in args:
		await check_monitors()
		finish()
		return

	if "--check-wayland" in args:
		await check_wayland()
		finish()
		return

	if "--check-fullscreen-transition" in args:
		await check_fullscreen_transition()
		finish()
		return

	if "--check-reload" in args or "--check-defaults" in args:
		await settle()
		open_options()
		var reload := "--check-reload" in args
		expect(root.mode == (Window.MODE_WINDOWED if reload else Window.MODE_FULLSCREEN), "Startup display mode")
		if not reload:
			expect(options.find_child("Monitor", true, false).selected == DisplayServer.get_primary_screen(),
				"Invalid or missing monitor falls back to primary")
		expect(Engine.max_fps == (120 if reload else 60), "Startup FPS")
		expect(is_equal_approx(root.content_scale_factor, 1.25 if reload else 1), "Startup UI scale")
		if reload:
			expect(root.size == config_value("window_size"), "Startup window size")
		finish()
		return

	await settle()
	expect(root.mode == Window.MODE_FULLSCREEN, "Default borderless desktop")
	expect(root.size == DisplayServer.screen_get_size(root.current_screen), "Native borderless resolution")
	var menu_buttons := scene.find_children("*", "Button", true, false).filter(
		func(button: Button): return button.is_visible_in_tree())
	expect(menu_buttons.map(func(button: Button): return button.text) ==
		["Nowa gra", "Kontynuuj", "Wczytaj grę", "Opcje", "Wyjdź z gry"],
		"Main menu actions appear together and in order")
	expect(visible_button(scene, "Kontynuuj").disabled, "Continue is disabled without a save")
	open_options()
	await settle()
	check_options_screen()
	expect(not menu_buttons[0].is_visible_in_tree(), "Options replace the main menu on screen")
	await capture("ustawienia_start")
	expect(options.find_child("Resolution", true, false).disabled, "Borderless locks resolution")
	choose("Mode", 0)
	choose("Resolution", 0)
	visible_button(options, "Zastosuj").grab_focus()
	press(options, "Zastosuj")
	await settle()
	expect(root.mode == Window.MODE_WINDOWED and confirmation.visible, "Windowed preview")
	var previous_focus := visible_button(options, "Zastosuj")
	expect(confirmation.gui_get_focus_owner() == confirmation.get_cancel_button(), "The modal focuses Cancel")
	click(visible_button(options_screen, "Wróć").get_global_rect().get_center())
	send_key(KEY_TAB)
	expect(confirmation.visible and options_screen.is_inside_tree() and
		confirmation.gui_get_focus_owner() != null, "The modal blocks background clicks and traps Tab")
	expect(not FileAccess.file_exists(CONFIG), "Unconfirmed changes must not create settings.cfg")
	press(confirmation, "Zachowaj ustawienia")
	await settle()
	expect(options_screen.visible and not confirmation.visible and config_value("mode") == 0, "Windowed confirmation")
	expect(root.gui_get_focus_owner() == previous_focus, "The modal restores the previous focus")

	var confirmed_size := root.size
	choose("Mode", 1)
	press(options, "Zastosuj")
	await settle()
	expect(root.mode == Window.MODE_EXCLUSIVE_FULLSCREEN and confirmation.visible, "Exclusive fullscreen preview")
	press(confirmation, "Zachowaj ustawienia")
	await settle()
	expect(config_value("mode") == 1 and not confirmation.visible, "Exclusive fullscreen confirmation")
	press(options_screen, "Wróć")

	toggle()
	await settle()
	expect(root.mode == Window.MODE_WINDOWED and root.size == confirmed_size and confirmation.visible, "Alt+Enter restores windowed size")
	press(confirmation, "Zachowaj ustawienia")
	await settle()
	toggle()
	await settle()
	expect(root.mode == Window.MODE_EXCLUSIVE_FULLSCREEN and confirmation.visible, "Alt+Enter restores last fullscreen")
	press(confirmation, "Przywróć poprzednie")
	await settle()
	expect(root.mode == Window.MODE_WINDOWED and config_value("mode") == 0, "Immediate rollback")

	open_options()
	choose("Mode", 2)
	press(options, "Zastosuj")
	await settle()
	expect(root.mode == Window.MODE_FULLSCREEN and confirmation.visible, "Borderless preview")
	await capture("potwierdzenie")
	expect(config_value("mode") == 0, "Preview preserves the on-disk config")
	await create_timer(15.0, true, false, true).timeout
	expect(root.mode == Window.MODE_WINDOWED and options_screen.visible and not confirmation.visible, "15-second rollback")
	expect(config_value("mode") == 0, "Timeout leaves previous settings on disk")

	choose("FpsLimit", 2)
	choose("VSync", 1)
	choose("UiScale", 2)
	press(options, "Zastosuj")
	await settle()
	expect(Engine.max_fps == 120 and is_equal_approx(root.content_scale_factor, 1.25), "Immediate FPS and scale")
	expect(DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_DISABLED, "VSync off")
	expect(config_value("vsync") == false and config_value("fps_limit") == 120, "Performance options persisted")
	choose("FpsLimit", 6)
	press(options, "Cofnij zmiany")
	expect(options.find_child("FpsLimit", true, false).selected == 2, "Discard changes")
	press(options, "Przywróć ustawienia domyślne")
	expect(options.find_child("Mode", true, false).selected == 2 and options.find_child("VSync", true, false).selected == 0
		and options.find_child("UiScale", true, false).selected == 1 and options.find_child("FpsLimit", true, false).selected == 1,
		"Reset populates default values")
	press(options, "Zastosuj")
	await settle()
	expect(root.mode == Window.MODE_FULLSCREEN and Engine.max_fps == 60 and confirmation.visible, "Default settings preview")
	var synced := DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_ENABLED
	if not synced and "--allow-vsync-driver-limit" in args:
		print("VSYNC_DRIVER_LIMIT")
	else:
		expect(synced, "VSync on")
	press(confirmation, "Przywróć poprzednie")
	await settle()
	expect(root.mode == Window.MODE_WINDOWED and Engine.max_fps == 120, "Rollback restores performance options")
	press(options_screen, "Wróć")

	press(scene, "Nowa gra")
	press(scene, "Wybierz postać")
	press(scene, "Awanturnik")
	await settle()
	var previews := scene.find_children("*", "TextureRect", true, false).filter(
		func(texture: TextureRect): return texture.is_visible_in_tree() and texture.texture != null)
	expect(not previews.is_empty() and previews[0].stretch_mode == TextureRect.STRETCH_KEEP_ASPECT_CENTERED,
		"Card preview loads and preserves aspect")
	for button: Button in scene.find_children("*", "Button", true, false):
		if button.is_visible_in_tree() and button.text == "Anuluj":
			check_inside(button, root.get_visible_rect())
			expect(button.size.x >= 80, "Cancel has room for its caption")
	await capture("wybor_postaci")
	press(scene, "Zatwierdź postać")
	visible_button(scene, "Wybierz postać").grab_focus()
	press(scene, "Wybierz postać")
	press(scene, "Barbarzyńca")
	press(scene, "Zatwierdź postać")
	var start_button := visible_button(scene, "Rozpocznij grę")
	var character_button := visible_button(scene, "Zmień postać", 1)
	var options_button := visible_button(scene, "Opcje")
	expect(not start_button.disabled, "A complete roster can start a match")

	root.size = Vector2i(1920, 1080)
	await settle()
	var focus_before_options := root.gui_get_focus_owner()
	expect(focus_before_options == character_button, "The selected slot has focus")
	open_options()
	expect(not start_button.is_visible_in_tree(), "Options replace the roster on screen")
	press(options_screen, "Wróć")
	expect(options_screen.get_parent() == null and start_button.is_visible_in_tree(), "Back restores the same roster")
	expect(root.gui_get_focus_owner() == focus_before_options, "Back restores roster focus")
	for scale in range(6):
		open_options()
		choose("UiScale", scale)
		press(options, "Zastosuj")
		press(options_screen, "Wróć")
		await settle()
		expect(is_equal_approx(root.content_scale_factor, 0.75 + 0.25 * scale), "UI scale index %d" % scale)
		check_inside(start_button, root.get_visible_rect())
		press(scene, "Zmień postać")
		await process_frame
		check_picker_actions()
		press(scene, "Anuluj")

	if "--check-sizes" in args:
		for size: Vector2i in SIZES:
			root.size = size
			await settle()
			expect(root.size == size, "Client area %s (actual %s)" % [size, root.size])
			var limits := root.get_visible_rect()
			check_inside(options_button, limits)
			check_inside(start_button, limits)
			expect(start_button.is_visible_in_tree() and not start_button.disabled and character_button.is_visible_in_tree(),
				"Changing display preserves the completed roster and its start action")
			if size in CAPTURES:
				await capture("konfiguracja_%dx%d" % [size.x, size.y])
				press(scene, "Zmień postać")
				await process_frame
				check_picker_actions()
				press(scene, "Anuluj")
			open_options()
			await settle()
			check_options_screen()
			if size in CAPTURES:
				await capture("opcje_%dx%d" % [size.x, size.y])
			press(options_screen, "Wróć")

	# Changing the native mode must preserve the roster.
	toggle()
	await settle()
	expect(confirmation.visible and root.mode == Window.MODE_EXCLUSIVE_FULLSCREEN, "Fullscreen during roster setup")
	press(confirmation, "Zachowaj ustawienia")
	await settle()
	expect(start_button.is_visible_in_tree() and character_button.is_visible_in_tree(), "Fullscreen preserves the roster")
	toggle()
	await settle()
	press(confirmation, "Zachowaj ustawienia")
	await settle()

	root.size = Vector2i(640, 480)
	await settle()
	expect(root.content_scale_factor < 2 and root.get_visible_rect().size.y >= 379, "UI scale restricted in a small window")
	open_options()
	await settle()
	check_options_screen()
	var fields := options.find_child("FieldsScroll", true, false) as ScrollContainer
	expect(fields.scroll_vertical == 0, "Options open with the first field visible in the minimum window")
	await capture("opcje_640x480")
	send_key(KEY_ESCAPE)
	expect(options_screen.get_parent() == null and start_button.is_visible_in_tree(), "Escape returns to the same roster")

	# Persist the minimum window before exercising the modal at its effective scale.
	open_options()
	press(options, "Zastosuj")
	press(options_screen, "Wróć")
	toggle()
	await settle()
	press(confirmation, "Zachowaj ustawienia")
	await settle()
	toggle()
	await settle()
	expect(root.size == Vector2i(640, 480) and confirmation.visible, "Confirmation fits the minimum window")
	await capture("potwierdzenie_640x480")
	press(confirmation, "Zachowaj ustawienia")
	await settle()

	# Leave a known configuration for the independent startup check.
	root.size = Vector2i(1280, 720)
	await settle()
	open_options()
	choose("UiScale", 2)
	press(options, "Zastosuj")
	expect(config_value("window_size") == Vector2i(1280, 720), "Manual resize is saved on Apply")
	finish()


func check_options_screen() -> void:
	var limits := root.get_visible_rect()
	var page := options_screen.get_global_rect()
	expect(page.grow(1).encloses(limits) and limits.grow(1).encloses(page), "Options fill the viewport")
	var tabs := options_screen.find_child("Tabs", true, false) as TabContainer
	var titles := range(tabs.get_tab_count()).map(func(index: int): return tabs.get_tab_title(index))
	expect(titles == ["Wyświetlanie", "Sterowanie", "Rozgrywka"] and tabs.current_tab == 0,
		"Display opens as the first settings tab")
	expect(tabs.get_tab_bar().global_position.y < options.global_position.y, "Tabs sit above the settings")
	check_inside(tabs, limits)
	for button: Button in options_screen.find_children("*", "Button", true, false):
		if button.text in ["Wróć", "Zastosuj", "Cofnij zmiany", "Przywróć ustawienia domyślne"]:
			check_inside(button, limits)


func check_exit() -> void:
	await settle()
	expect(root.mode == Window.MODE_WINDOWED, "Exit test starts with the saved windowed profile")
	var new_size := Vector2i(1160, 700)
	root.size = new_size
	await settle()
	expect(root.size == new_size and config_value("window_size") != new_size, "Exit test starts with an unsaved resize")
	press(scene, "Wyjdź z gry")
	expect(config_value("window_size") == new_size, "Quit saves the current window size")
	if failures > 0:
		quit(1)
		return
	print("MENU_EXIT_CHECK_OK")
	await settle()
	expect(false, "Quit must end the game process")
	quit(1)


func check_monitors() -> void:
	await settle()
	open_options()
	var monitor := options.find_child("Monitor", true, false) as OptionButton
	var resolution := options.find_child("Resolution", true, false) as OptionButton
	expect(DisplayServer.get_screen_count() == 2 and monitor.item_count == 2, "Two monitors detected")
	if monitor.item_count != 2:
		return
	var original := monitor.selected
	var other := 1 - original
	var initial_resolution := resolution.get_item_text(0)
	choose("Monitor", other)
	expect(resolution.get_item_text(0) != initial_resolution, "Resolution refreshed for the other monitor")
	press(options, "Zastosuj")
	await settle()
	await settle()
	expect(root.current_screen == other and root.mode == Window.MODE_FULLSCREEN, "Borderless moved to the other monitor")
	expect(root.size == DisplayServer.screen_get_size(other), "Borderless adopts the target monitor resolution")
	expect(confirmation.visible, "Monitor change requires confirmation")
	press(confirmation, "Zachowaj ustawienia")
	await settle()
	var saved_monitor: String = config_value("monitor", "")
	expect(not saved_monitor.is_empty() and monitor.selected == other, "Monitor selection saved")
	var xrandr := OS.get_environment("MM_XRANDR_EXECUTABLE")
	var connector := OS.get_environment("MM_TEST_REMOVABLE_MONITOR")
	if not xrandr.is_empty() and not connector.is_empty():
		expect(monitor.get_item_text(other).contains(connector), "Monitor name from RandR")
		expect(OS.execute(xrandr, ["--output", connector, "--off"]) == 0, "Disconnect virtual monitor")
		await create_timer(2.0, true, false, true).timeout
		expect(monitor.item_count == 1 and monitor.selected == 0, "Display selection falls back after disconnect")
		expect(root.current_screen == 0 and root.mode == Window.MODE_FULLSCREEN, "Game recovered on the remaining monitor")
		expect(config_value("monitor") == saved_monitor, "Fallback keeps the last confirmed monitor preference on disk")


func check_wayland() -> void:
	await settle()
	expect(DisplayServer.get_name() == "Wayland", "Native Wayland backend")
	expect(root.mode == Window.MODE_FULLSCREEN, "Wayland starts in borderless desktop")
	open_options()
	expect(options.find_child("Monitor", true, false).disabled, "Wayland delegates monitor choice to compositor")
	var mode := options.find_child("Mode", true, false) as OptionButton
	expect(mode.item_count == 2 and mode.get_item_text(1) == "Pełny ekran" and not mode.is_item_disabled(1),
		"Wayland offers fullscreen through the compositor")
	expect(options.find_child("Resolution", true, false).disabled, "Wayland borderless uses desktop size")
	choose("Mode", 0)
	choose("Resolution", 0)
	press(options, "Zastosuj")
	await settle()
	expect(root.mode == Window.MODE_WINDOWED and confirmation.visible, "Wayland windowed preview")
	press(confirmation, "Zachowaj ustawienia")
	await settle()
	expect(config_value("mode") == 0, "Wayland windowed confirmed")
	press(options_screen, "Wróć")
	toggle()
	await settle()
	expect(root.mode == Window.MODE_FULLSCREEN and confirmation.visible, "Wayland Alt+Enter")
	expect(root.size == DisplayServer.screen_get_size(root.current_screen), "Wayland native full resolution at compositor scale")
	press(confirmation, "Zachowaj ustawienia")
	await settle()
	expect(config_value("mode") == 2, "Wayland borderless confirmed")
	await capture("wayland_borderless")


func check_fullscreen_transition() -> void:
	await settle()
	open_options()
	var mode := options.find_child("Mode", true, false) as OptionButton
	var fullscreen_index := 1
	var fullscreen_mode := Window.MODE_FULLSCREEN if DisplayServer.get_name() == "Wayland" else Window.MODE_EXCLUSIVE_FULLSCREEN
	expect(mode.get_item_text(fullscreen_index) == "Pełny ekran", "The fullscreen choice is available by name")
	choose("Mode", 0)
	press(options, "Zastosuj")
	await wait_until_confirmable()
	press(confirmation, "Zachowaj ustawienia")
	expect(config_value("mode") == 0, "Saved windowed mode before the transition")

	choose("Mode", fullscreen_index)
	press(options, "Zastosuj")
	expect(confirmation.visible and confirmation.get_ok_button().disabled,
		"Wait for the display server before enabling confirmation")
	confirmation.confirmed.emit()
	expect(confirmation.visible and config_value("mode") == 0,
		"A premature confirmation neither reverts nor writes settings")
	await wait_until_confirmable()
	expect(root.mode == fullscreen_mode, "Fullscreen is active")
	await capture("pelny_ekran")
	press(confirmation, "Zachowaj ustawienia")
	var expected_id := mode.get_item_id(fullscreen_index)
	expect(not confirmation.visible and config_value("mode") == expected_id and mode.selected == fullscreen_index,
		"Fullscreen was saved and remains selected")
	print("FULLSCREEN_CONFIRMED ", DisplayServer.get_name(), " screen=", root.current_screen, " size=", root.size)

	input_windowed_preview()
	await wait_until_confirmable()
	press(confirmation, "Przywróć poprzednie")
	await settle()
	var restore_deadline := Time.get_ticks_msec() + 5500
	while root.mode != fullscreen_mode and Time.get_ticks_msec() < restore_deadline:
		await process_frame
	expect(root.mode == fullscreen_mode and config_value("mode") == expected_id, "Cancel restores confirmed fullscreen")

	input_windowed_preview()
	await wait_until_confirmable()
	press(confirmation, "Zachowaj ustawienia")
	expect(config_value("mode") == 0, "Return to windowed mode was saved")
	if DisplayServer.get_name() == "Wayland":
		choose("Mode", fullscreen_index)
		press(options, "Zastosuj")
		press(confirmation, "Przywróć poprzednie")
		await settle()
		var rollback_deadline := Time.get_ticks_msec() + 5500
		while (root.mode != Window.MODE_WINDOWED or confirmation.visible) and Time.get_ticks_msec() < rollback_deadline:
			await process_frame
		expect(root.mode == Window.MODE_WINDOWED and not confirmation.visible and config_value("mode") == 0,
			"Pending cancellation should restore windowed mode (actual: %s, dialog: %s, saved: %s)" %
			[root.mode, confirmation.visible, config_value("mode")])
		return
	choose("Mode", fullscreen_index)
	press(options, "Zastosuj")
	root.mode = Window.MODE_WINDOWED
	await create_timer(5.3, true, false, true).timeout
	var status := options.find_child("Status", true, false) as Label
	expect(not confirmation.visible and not status.text.is_empty() and config_value("mode") == 0,
		"An unapplied native fullscreen transition expires without changing the saved mode")


func input_windowed_preview() -> void:
	toggle()
	expect(confirmation.visible and confirmation.get_ok_button().disabled, "Alt+Enter starts a pending windowed preview")


func wait_until_confirmable() -> void:
	var deadline := Time.get_ticks_msec() + 5500
	while confirmation.visible and confirmation.get_ok_button().disabled and Time.get_ticks_msec() < deadline:
		await process_frame
	expect(confirmation.visible and not confirmation.get_ok_button().disabled,
		"The window reached the requested display state")


func check_embedded() -> void:
	await settle()
	expect(Engine.is_embedded_in_editor(), "The game is embedded in an external window")
	open_options()
	for field in ["Mode", "Monitor", "Resolution"]:
		expect(options.find_child(field, true, false).disabled, field + " is managed by the editor")
	var note := options.find_child("PlatformNote", true, false) as Label
	expect(note.is_visible_in_tree() and note.text.contains("Embed Game on Next Play"),
		"The form tells the user how to enable fullscreen")
	await settle()
	var scroll := options.find_child("FieldsScroll", true, false) as ScrollContainer
	check_inside(note, scroll.get_global_rect())
	toggle()
	await settle()
	expect(root.mode == Window.MODE_WINDOWED and not confirmation.visible, "Alt+Enter leaves the embedded window alone")
	choose("FpsLimit", 2)
	press(options, "Zastosuj")
	expect(not confirmation.visible and Engine.max_fps == 120 and config_value("mode") == 2,
		"Other settings can be saved without overwriting the standalone mode")


func finish() -> void:
	if failures == 0:
		print("DISPLAY_CHECKS_OK")
	quit(0 if failures == 0 else 1)
