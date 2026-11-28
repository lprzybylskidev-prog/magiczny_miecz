extends "roster.gd"


func _initialize() -> void:
	call_deferred("test_inventory")


func test_inventory() -> void:
	var scene := load("res://scenes/bootstrap.tscn").instantiate() as Control
	root.add_child(scene)
	await create_timer(0.25).timeout
	var wide := "--wide" in OS.get_cmdline_user_args()
	if DisplayServer.get_name() != "headless":
		expect(root.size == (Vector2i(1200, 760) if wide else Vector2i(640, 480)), "Inventory test window size")
	press(scene, "Nowa gra")
	press(scene, "Losowa postać", 0)
	press(scene, "Losowa postać", 1)
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	await process_frame

	var speed := scene.find_child("Speed", true, false) as OptionButton
	speed.select(2)
	speed.item_selected.emit(2)
	var notice := scene.find_child("Notice", true, false) as Label
	var status := notice.owner.get_node("%Status") as Label
	var active := status.text.split(" · ")[1]
	var other := "Gracz 2" if active == "Gracz 1" else "Gracz 1"
	var details := scene.find_child("Details", true, false)
	var own_draw := await wait_for_notice(notice, "dobiera Prywatna karta")
	expect(own_draw.begins_with(active), "Private starting draw is announced for the current player")
	var private_name := own_draw.get_slice("dobiera ", 1)

	button(scene, other).grab_focus()
	send_key(KEY_ENTER)
	var tabs := inventory_tabs(scene)
	expect(tabs != null and button(scene, "Zamknij ekwipunek").has_focus(), "Opening inventory sets focus")
	if tabs == null:
		quit(1)
		return
	tabs.grab_focus()
	send_key(KEY_RIGHT)
	expect(tabs.current_tab == 1, "Right arrow opens the next inventory category")
	if tabs.current_tab != 1:
		quit(errors)
		return
	var hidden := button(scene, "Zakryta karta")
	expect(hidden.icon != null, "The opponent's card has a back image")
	hidden.grab_focus()
	send_key(KEY_ENTER)
	expect(has_label(details, "Zakryta karta") and not has_label(details, "Prywatna karta"),
		"Selecting a hidden card does not reveal the face")
	expect(button(scene, "Zakryta karta").has_focus(), "Hidden card keeps focus")
	press(scene, "Zamknij ekwipunek")
	expect(button(scene, other).has_focus(), "Closing inventory returns focus to its player")

	press(scene, active)
	tabs = inventory_tabs(scene)
	tabs.current_tab = 1
	expect(button(scene, private_name).icon != null, "The same viewer can see their own face card")
	press(scene, private_name)
	press(scene, private_name + " · Zagraj · początek własnej tury")
	press(scene, "Anuluj plan")
	expect((await wait_for_notice(notice, "anulowano plan · " + private_name)).contains("na żądanie gracza"),
		"Manual cancellation is announced privately with its reason")
	press(scene, private_name + " · Zagraj · początek własnej tury")
	inventory_tabs(scene).current_tab = 0
	button(scene, "Zamknij ekwipunek").grab_focus()
	for index in range(13):
		send_key(KEY_TAB)
		await process_frame
	var last_name := "Wyposażenie próby 12"
	var last := button(scene, last_name)
	var scroll := scene.find_child("InventoryDock" if wide else "PlayersScroll", true, false) as ScrollContainer
	expect(last.has_focus() and scroll.is_ancestor_of(last), "Tab reaches the last card in the visible inventory")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		expect(scroll.scroll_vertical > 0 and scroll.get_global_rect().grow(1).encloses(last.get_global_rect()),
			"Keyboard navigation scrolls the last card fully into view")
	send_key(KEY_ENTER)
	expect(button(scene, last_name).has_focus() and has_label(details, "Opis wyposażenia 12."),
		"Selecting a long inventory row restores its focus and displays its details")
	if DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		expect(scroll.get_global_rect().grow(1).encloses(last.get_global_rect()),
			"The focused card remains visible after selection")
	await capture("dlugi_ekwipunek_" + ("1200x760" if wide else "640x480"))
	if wide and DisplayServer.get_name() != "headless":
		for size in [Vector2i(640, 480), Vector2i(1200, 760)]:
			root.size = size
			await create_timer(0.25).timeout
			var panel_name := "InventoryDock" if size.x == 1200 else "PlayersScroll"
			var panel := notice.owner.get_node("%" + panel_name) as ScrollContainer
			var focused := button(scene, last_name)
			expect(panel.is_ancestor_of(focused) and focused.has_focus() and focused.button_pressed,
				"Changing window size keeps the selection when the inventory moves")
			expect(panel.get_global_rect().grow(1).encloses(focused.get_global_rect()),
				"The selected row stays in view after resizing")

	press(scene, "Rzuć na ruch")
	press(scene, "Idź · Bezdroża")
	press(scene, "Potwierdź · Idź · Bezdroża")
	expect(button(scene, last_name).has_focus(), "A phase change preserves inventory focus")
	if DisplayServer.get_name() != "headless":
		await process_frame
		await RenderingServer.frame_post_draw
		expect(scroll.get_global_rect().grow(1).encloses(button(scene, last_name).get_global_rect()),
			"The focused card remains visible when the action rebuilds the inventory")
	var prompt := "Wybierz kartę do odłożenia"
	expect(notice.text.contains(prompt), "Pending decision is immediately visible above the board")
	expect((await wait_for_notice(notice, "Złoto +2")).contains(prompt), "Gold change is shown during the decision")
	expect((await wait_for_notice(notice, "Magia +3")).contains(prompt), "Second event from the same action is shown")
	await capture("powiadomienia_ekwipunek_" + ("1200x760" if wide else "640x480"))
	await create_timer(0.8).timeout
	expect(notice.text == prompt, "Decision remains after the informational notices expire")
	var first_name := "Wyposażenie próby 01"
	press(notice.owner.get_node("%Actions"), first_name)
	press(scene, "Potwierdź · " + first_name)
	expect(button(scene, last_name).has_focus() and has_label(details, "Opis wyposażenia 12."),
		"Losing an earlier card preserves the selected instance after its slot changes")
	send_key(KEY_ENTER)
	press(scene, "Potwierdź · " + last_name)
	var items := children_of_type(scroll, "Button").filter(func(row): return row.text == last_name)
	expect(items.is_empty(), "Lost card leaves the inventory")
	expect(inventory_tabs(scene).has_focus() and has_label(details, active + " ·"),
		"Losing a focused card restores focus to inventory categories and details to the character")
	expect((await wait_for_notice(notice, "traci " + last_name)).begins_with(active), "Card loss names its recipient")
	expect(not notice.text.contains(prompt), "The resolved decision is removed")

	press(scene, "Zakończ turę")
	expect(notice.text.is_empty() and notice.tooltip_text.is_empty() and button(scene, "Gotowy").has_focus(),
		"Handoff clears notices and takes focus")
	press(scene, "Gotowy")
	var other_draw := await wait_for_notice(notice, "dobiera Prywatna karta")
	expect(other_draw.begins_with(other) and not other_draw.contains(private_name),
		"The next player receives their own earlier private draw without seeing the previous player's card")
	expect(not button_is_visible(scene, "Anuluj plan") and not button_is_visible(scene, private_name),
		"The pending plan and the prior player's draw stay private")
	press(scene, "Rzuć na ruch")
	press(scene, "Idź · Bezdroża")
	press(scene, "Potwierdź · Idź · Bezdroża")
	for number in ["01", "02"]:
		var item_name: String = "Wyposażenie próby " + number
		press(notice.owner.get_node("%Actions"), item_name)
		press(scene, "Potwierdź · " + item_name)
	press(scene, "Zakończ turę")
	press(scene, "Gotowy")
	expect((await wait_for_notice(notice, "wykonuje plan · " + private_name)).begins_with(active),
		"The player's plan fires at their next turn opening")
	expect(not button_is_visible(scene, "Anuluj plan") and not button_is_visible(scene, "Zagraj · " + private_name),
		"Execution consumes the queued action and its card")
	if errors == 0:
		print("MATCH_INVENTORY_AND_NOTICES_OK")
	quit(errors)


func inventory_tabs(scene: Node) -> TabBar:
	var players := scene.find_child("Players", true, false)
	var dock := scene.find_child("Inventory", true, false)
	var tabs := children_of_type(players, "TabBar") + children_of_type(dock, "TabBar")
	expect(tabs.size() == 1, "Exactly one inventory is open")
	return tabs[0] if tabs.size() == 1 else null


func button_is_visible(scene: Node, text: String) -> bool:
	return children_of_type(scene, "Button").any(
		func(control): return control.is_visible_in_tree() and control.text == text)
