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


func press(parent: Node, caption: String) -> void:
	for node in parent.find_children("*", "Button", true, false):
		if node.is_visible_in_tree() and node.text == caption:
			expect(not node.disabled, "Disabled button: " + caption)
			if not node.disabled:
				node.pressed.emit()
			return
	expect(false, "Missing button: " + caption)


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


func run() -> void:
	await process_frame
	scene = load("res://scenes/bootstrap.tscn").instantiate()
	root.add_child(scene)
	options_screen = scene.get_node("Options")
	options = options_screen.find_child("DisplayOptions", true, false)
	confirmation = root.find_child("DisplayConfirmation", true, false)
	expect(options != null and confirmation != null, "Display service is missing")
	if options == null or confirmation == null:
		quit(1)
		return

	var args := OS.get_cmdline_user_args()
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

	if "--check-reload" in args or "--check-defaults" in args:
		await settle()
		press(scene, "Opcje")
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
	expect(menu_buttons.map(func(button: Button): return button.text) == ["Nowa gra", "Opcje", "Wyjdź z gry"],
		"Main menu actions appear together and in order")
	press(scene, "Opcje")
	await settle()
	check_options_screen()
	expect(not scene.get_node("GameScreen").visible, "Options replace the main menu on screen")
	await capture("ustawienia_start")
	expect(options.find_child("Resolution", true, false).disabled, "Borderless locks resolution")
	choose("Mode", 0)
	choose("Resolution", 0)
	press(options, "Zastosuj")
	await settle()
	expect(root.mode == Window.MODE_WINDOWED and confirmation.visible, "Windowed preview")
	expect(not FileAccess.file_exists(CONFIG), "Unconfirmed changes must not create settings.cfg")
	press(confirmation, "Zachowaj ustawienia")
	await settle()
	expect(options_screen.visible and not confirmation.visible and config_value("mode") == 0, "Windowed confirmation")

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

	press(scene, "Opcje")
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
	press(scene, "Czarodziej")
	var card := scene.find_children("*", "TextureRect", true, false).front() as TextureRect
	expect(card.texture != null and card.stretch_mode == TextureRect.STRETCH_KEEP_ASPECT_CENTERED, "Card preserves aspect")
	await settle()
	for button: Button in scene.find_children("*", "Button", true, false):
		if button.is_visible_in_tree() and button.text == "Anuluj":
			check_inside(button, root.get_visible_rect())
			expect(button.size.x >= 80, "Cancel has room for its caption")
	await capture("wybor_postaci")
	press(scene, "Zatwierdź postać")
	press(scene, "Wybierz postać")
	press(scene, "Książę")
	press(scene, "Zatwierdź postać")
	press(scene, "Rozpocznij grę")
	press(scene, "Przejmij turę")
	press(scene, "Rzuć kością")
	var state := scene.find_children("*", "Label", true, false).filter(
		func(label: Label): return label.text.begins_with("Rzut:")).front() as Label
	var board := root.find_child("MatchBoard", true, false) as Control
	expect(board != null and board.visible and state != null, "Active match shows the board and rolled value")

	root.size = Vector2i(1920, 1080)
	await settle()
	var board_pixels: Vector2 = board.size * root.content_scale_factor
	var focus_before_options := root.gui_get_focus_owner()
	press(scene, "Opcje")
	expect(not state.is_visible_in_tree() and not board.is_visible_in_tree(), "Options replace the match view on screen")
	press(options_screen, "Wróć")
	expect(not options_screen.visible and state.is_visible_in_tree() and board.is_visible_in_tree(), "Back restores the same match view")
	expect(root.gui_get_focus_owner() == focus_before_options, "Back restores match focus")
	for scale in range(6):
		press(scene, "Opcje")
		choose("UiScale", scale)
		press(options, "Zastosuj")
		press(options_screen, "Wróć")
		await settle()
		expect(is_equal_approx(root.content_scale_factor, 0.75 + 0.25 * scale), "UI scale index %d" % scale)
		expect((board.size * root.content_scale_factor).distance_to(board_pixels) < 3, "Board size independent of UI scale")

	if "--check-sizes" in args:
		for size: Vector2i in SIZES:
			root.size = size
			await settle()
			expect(root.size == size, "Client area %s (actual %s)" % [size, root.size])
			var limits := root.get_visible_rect()
			check_inside(board, limits)
			var settings_button := scene.find_children("*", "Button", true, false).filter(
				func(button: Button): return button.text == "Opcje" and button.is_visible_in_tree()).front() as Button
			check_inside(settings_button, limits)
			expect(is_instance_valid(state) and state.is_visible_in_tree(), "Changing display preserves the current move")
			if size in CAPTURES:
				await capture("partia_%dx%d" % [size.x, size.y])
			press(scene, "Opcje")
			await settle()
			check_options_screen()
			if size in CAPTURES:
				await capture("opcje_%dx%d" % [size.x, size.y])
			press(options_screen, "Wróć")

	# Changing the native mode in the middle of a turn must also preserve the current move.
	toggle()
	await settle()
	expect(confirmation.visible and root.mode == Window.MODE_EXCLUSIVE_FULLSCREEN, "Fullscreen during a match")
	press(confirmation, "Zachowaj ustawienia")
	await settle()
	expect(is_instance_valid(state) and state.is_visible_in_tree(), "Fullscreen preserves active match")
	toggle()
	await settle()
	press(confirmation, "Zachowaj ustawienia")
	await settle()

	root.size = Vector2i(640, 480)
	await settle()
	expect(root.content_scale_factor < 2 and root.get_visible_rect().size.y >= 379, "UI scale restricted in a small window")
	press(scene, "Opcje")
	await settle()
	check_options_screen()
	await capture("opcje_640x480")
	var escape := InputEventKey.new()
	escape.pressed = true
	escape.keycode = KEY_ESCAPE
	root.push_input(escape)
	expect(not options_screen.visible and state.is_visible_in_tree(), "Escape returns to the same match")

	# Leave a known configuration for the independent startup check.
	root.size = Vector2i(1280, 720)
	await settle()
	press(scene, "Opcje")
	choose("UiScale", 2)
	press(options, "Zastosuj")
	expect(config_value("window_size") == Vector2i(1280, 720), "Manual resize is saved on Apply")
	finish()


func check_options_screen() -> void:
	var limits := root.get_visible_rect()
	var page := options_screen.get_global_rect()
	expect(page.grow(1).encloses(limits) and limits.grow(1).encloses(page), "Options fill the viewport")
	var tabs := options_screen.find_child("Tabs", true, false) as TabContainer
	expect(tabs.get_tab_count() == 1 and tabs.get_tab_title(0) == "Wyświetlanie", "Display tab is the only configured tab")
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
	press(scene, "Opcje")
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
	press(scene, "Opcje")
	expect(options.find_child("Monitor", true, false).disabled, "Wayland delegates monitor choice to compositor")
	expect(options.find_child("Mode", true, false).is_item_disabled(1), "Wayland reports one fullscreen mode")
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


func finish() -> void:
	if failures == 0:
		print("DISPLAY_CHECKS_OK")
	quit(0 if failures == 0 else 1)
