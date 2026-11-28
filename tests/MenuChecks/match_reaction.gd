extends "roster.gd"


func _initialize() -> void:
	call_deferred("test_reaction")


func test_reaction() -> void:
	var scene := load("res://scenes/bootstrap.tscn").instantiate() as Control
	root.add_child(scene)
	await process_frame
	press(scene, "Nowa gra")
	press(scene, "Losowa postać", 0)
	press(scene, "Losowa postać", 1)
	press(scene, "Rozpocznij grę")
	press(scene, "Gotowy")
	await process_frame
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
	press(scene, "Przepuść zaklęcie")
	expect(not board.is_visible_in_tree(), "Returning to the active player asks for Ready again")
	press(scene, "Gotowy")
	expect(board.is_visible_in_tree() and has_label(scene, "Przed ruchem"), "Original turn resumes")
	if errors == 0:
		print("MATCH_REACTION_UI_OK")
	quit(errors)
