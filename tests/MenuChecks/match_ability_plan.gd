extends "roster.gd"


func _initialize() -> void:
	call_deferred("test_ability_plan")


func test_ability_plan() -> void:
	var scene := load("res://scenes/bootstrap.tscn").instantiate() as Control
	root.add_child(scene)
	await create_timer(0.25).timeout
	press(scene, "Nowa gra")
	var published := "--published" in OS.get_cmdline_user_args()
	if published:
		for character in ["Czarodziej", "Kapłan"]:
			press(scene, "Wybierz postać")
			press(scene, character)
			press(scene, "Zatwierdź postać")
	else:
		press(scene, "Losowa postać", 0)
		press(scene, "Losowa postać", 1)
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	await process_frame

	var match_scene := scene.find_child("MatchBoard", true, false).owner
	var status := match_scene.get_node("%Status") as Label
	var active := status.text.split(" · ")[1]
	var other := "Gracz 2" if active == "Gracz 1" else "Gracz 1"
	var actions := match_scene.get_node("%Actions")
	if published:
		press(scene, active)
		var expected := "Pomiń spotkanie · spotkania" if active == "Gracz 1" else "Rzuć na zwycięstwo · demony"
		expect(button_ending(actions, expected) != null, "The standard publication offers the active character's ability")
		if errors == 0:
			print("MATCH_PUBLISHED_ABILITY_UI_OK")
		quit(errors)
		return
	var suffix := "Pomiń spotkanie · spotkania"
	press(scene, other)
	expect(button_ending(actions, suffix) == null, "Other player's character offers no plan")
	press(scene, active)
	var offer := button_ending(actions, suffix)
	expect(offer != null, "Selecting own character exposes its plan")
	if offer == null:
		quit(errors)
		return
	expect(offer.tooltip_text.ends_with("przy następnym pasującym spotkaniu"), "Plan describes its trigger")
	offer.grab_focus()
	send_key(KEY_ENTER)
	var queue := match_scene.get_node("%Plans")
	expect(has_label(queue, "Pomiń spotkanie"), "Character plan enters the queue")
	var cancel := button(queue, "Anuluj plan")
	expect(cancel.has_focus(), "Focus moves to the new queue entry")
	if DisplayServer.get_name() != "headless":
		await process_frame
		await RenderingServer.frame_post_draw
		var scroll := match_scene.get_node("%PlansScroll") as ScrollContainer
		expect(scroll.get_global_rect().grow(1).encloses(cancel.get_global_rect()), "Focused cancellation scrolls into view")
	await capture("plan_postaci")
	send_key(KEY_ENTER)
	expect(not has_label(queue, "Pomiń spotkanie") and actions.is_ancestor_of(root.gui_get_focus_owner()),
		"Keyboard cancellation removes the character plan and returns focus to actions")
	press(actions, suffix)

	move_to_meeting(scene)
	expect(has_label(scene, "Koniec tury"), "Planned ability resolves without repeating the decision")
	expect(not has_label(queue, "Pomiń spotkanie"), "Ability is consumed when the encounter matches")
	press(scene, active)
	expect(has_stat(scene, "Złoto · 3"), "Planned ignore prevents the meeting's penalty")
	press(scene, "Zakończ turę")
	press(scene, "Gotowy")
	move_to_meeting(scene)
	expect(not has_label(scene, "Koniec tury"), "Other player receives their ordinary decision")
	var skip := button_ending(actions, "Pomiń")
	expect(skip != null, "The optional response can be declined")
	if skip != null:
		press(actions, skip.text)
		expect(has_stat(scene, "Złoto · 2"), "Declining applies the ordinary penalty")
	if errors == 0:
		print("MATCH_CHARACTER_PLAN_UI_OK")
	quit(errors)


func move_to_meeting(scene: Node) -> void:
	press(scene, "Rzuć na ruch")
	press(scene, "Idź · Bezdroża")
	press(scene, "Potwierdź · Idź · Bezdroża")


func button_ending(scope: Node, suffix: String) -> Button:
	for control in children_of_type(scope, "Button"):
		if control.is_visible_in_tree() and control.text.ends_with(suffix):
			return control
	return null


func has_stat(scene: Node, description: String) -> bool:
	return children_of_type(scene.find_child("Players", true, false), "Label").any(
		func(control): return control.is_visible_in_tree() and control.tooltip_text == description)
