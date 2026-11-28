// Run against an editor serving a disposable copy of the ordinary catalog.
const assert = require("node:assert/strict");
const {chromium} = require("playwright");

async function checkRollTable(page, base, field) {
  const endpoint = base + "/api/mechanics?catalog=1";
  const read = async () => (await (await page.request.get(endpoint + "&scope=fields&id=" + field)).json()).assignments;
  const previous = await read();
  const reward = {
    mechanic_id: "grant_resource", trigger: "in_branch", review_status: "approved",
    parameters: {resource: "gold", target: "self", amount: 3},
  };
  const group = {
    mechanic_id: "run_actions", trigger: "in_branch", review_status: "approved",
    parameters: {scope: "once"}, actions: [reward, {
      mechanic_id: "skip_turns", trigger: "in_branch", optional: true, review_status: "approved",
      parameters: {turns: 1, includes_current: false, target: "one"},
    }],
  };
  const table = {
    mechanic_id: "roll_dice", trigger: "on_enter", review_status: "approved",
    parameters: {count: 2, sides: 6},
    branches: [{min: 2, max: 6, actions: [group]}, {min: 7, max: 12, actions: []}],
  };
  const save = (expected, entry) => page.request.post(endpoint, {data: {
    scope: "fields", id: field, previous: expected, assignments: [entry],
  }});
  for (const ranges of [[[1, 6], [7, 12]], [[2, 6], [6, 12]], [[6, 2], [7, 12]],
    [[2, 6], [8, 12]], [[2, 6], [7, 13]], [[2.5, 6], [7, 12]], [[2, 12], [2, 12]], []]) {
    const response = await save(previous, {...table, branches: ranges.map(([min, max]) => ({min, max, actions: []}))});
    assert.equal(response.status(), 400);
  }
  for (const [count, sides] of [[0, 6], [2, 1], [1.5, 6], [101, 6], [2, 1001]]) {
    const response = await save(previous, {...table, parameters: {count, sides}});
    assert.equal(response.status(), 400);
  }
  assert.deepEqual(await read(), previous);
  const draft = {...table, review_status: "pending", branches: []};
  assert.ok((await save(previous, draft)).ok());
  assert.deepEqual(await read(), [draft]);
  const rejectedExport = await page.request.post(base + "/api/catalog-export?catalog=1", {data: {}});
  assert.equal(rejectedExport.status(), 400);
  const implicitContext = structuredClone(table);
  delete implicitContext.branches[0].actions[0].trigger;
  delete implicitContext.branches[0].actions[0].actions[0].trigger;
  assert.ok((await save([draft], implicitContext)).ok());
  assert.deepEqual(await read(), [table]);

  await page.reload();
  const count = page.getByRole("spinbutton", {name: "Liczba kości", exact: true});
  await count.waitFor();
  await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
  const starts = page.getByRole("spinbutton", {name: "Wynik od"});
  const ends = page.getByRole("spinbutton", {name: "Wynik do"});
  assert.equal(await page.getByRole("combobox", {name: "Moment uruchomienia"}).count(), 1);
  await starts.nth(1).fill("6");
  assert.match(await ends.nth(1).evaluate(input => input.validationMessage), /nakłada/);
  await starts.nth(1).fill("7");
  await count.fill("1");
  assert.equal(await ends.nth(1).getAttribute("max"), "6");
  assert.equal(await ends.nth(1).evaluate(input => input.validity.rangeOverflow), true);
  await count.fill("2");
  assert.equal(await ends.nth(1).evaluate(input => input.validity.valid), true);
  await starts.nth(1).fill("8");
  const review = page.getByRole("combobox", {name: "Status mechaniki"}).first();
  assert.match(await review.evaluate(input => input.validationMessage), /luki/);
  await page.getByRole("combobox", {name: "Skutek wyniku spoza tabeli"}).selectOption("no_effect");
  assert.equal(await review.evaluate(input => input.validity.valid), true);
  const saved = page.waitForResponse(response => response.url().includes("/api/mechanics") &&
    response.request().method() === "POST");
  await page.getByRole("button", {name: "Zapisz mechaniki"}).click();
  assert.ok((await saved).ok());
  await page.reload();
  const reread = await read();
  assert.equal(reread[0].parameters.unmatched, "no_effect");
  assert.deepEqual(reread[0].branches[0].actions, [group]);
  await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
  assert.equal(await page.getByRole("combobox", {name: "Cel", exact: true}).last().inputValue(), "one");
  assert.equal(await page.getByRole("textbox", {name: "Nazwa wariantu"}).count(), 0);
  assert.equal(reread[0].branches[1].min, 8);
}

async function check() {
  const base = process.argv[2];
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage({viewport: {width: 1440, height: 900}});
    const errors = [];
    page.on("pageerror", error => errors.push(error.message));
    const field = "podstawka.grod";
    const destination = "podstawka.studnia_wiecznosci";
    const crossArea = "podstawka.krypta_upiorow";
    const board = async () => (await (await page.request.get(base + "/api/boards?catalog=1")).json())[0];
    const url = base + "/?catalog=1&field=" + field;
    const boardData = await board();
    const geometry = boardData.fields.find(entry => entry.id === field);
    const fieldEndpoint = base + "/api/fields?catalog=1";
    for (const data of [[], "pole", {id: field, name: "x".repeat(301), text: geometry.text}]) {
      assert.equal((await page.request.post(fieldEndpoint, {data})).status(), 400);
    }
    const edit = {
      id: field, previous_name: geometry.name, previous_text: geometry.text, text: geometry.text,
    };
    const responses = await Promise.all(["Pole testowe A", "Pole testowe B"].map(name =>
      page.request.post(fieldEndpoint, {data: {...edit, name}})));
    assert.deepEqual(responses.map(response => response.status()).sort(), [200, 409]);
    const changed = await responses.find(response => response.ok()).json();
    assert.ok((await page.request.post(fieldEndpoint, {
      data: {...edit, previous_name: changed.name, name: geometry.name},
    })).ok());
    const [width, height] = boardData.size;
    const saveGeometry = change => page.request.post(base + "/api/field-geometry?catalog=1", {
      data: {id: field, previous_polygon: geometry.polygon, previous_pawn: geometry.pawn,
        polygon: geometry.polygon, pawn: geometry.pawn, ...change},
    });
    for (const change of [
      {pawn: [width + 1, height]},
      {pawn: [geometry.pawn[0] + 0.5, geometry.pawn[1]]},
      {polygon: [geometry.polygon[0], geometry.polygon[0], geometry.polygon[1]]},
    ]) {
      const invalid = await saveGeometry(change);
      assert.equal(invalid.status(), 400);
    }
    assert.equal((await saveGeometry({previous_pawn: [0, 0]})).status(), 409);
    assert.ok((await saveGeometry({})).ok());
    await page.goto(url);
    await page.locator("#edit-routes").click();
    const target = page.locator("#route-target");
    await target.selectOption(destination);
    await page.locator('input[name="route-direction"][value="both"]').check();
    await page.locator("#route-heading").selectOption("north");
    await page.locator("#route-roll").fill("6");
    await page.locator("#route-reverse-heading").selectOption("west");
    await page.locator("#route-reverse-roll").fill("2");
    await page.locator("#route-wrap").check();
    await page.locator("#route-apply").click();
    await target.selectOption(crossArea);
    await page.locator("#route-roll").fill("3");
    await page.locator("#route-apply").click();
    await page.locator("#route-stay-roll").fill("2");
    assert.ok(await page.locator("#board-save").isDisabled());
    assert.match(await page.locator("#route-movement-error").textContent(), /przypisany do trasy/);
    await page.locator("#route-stay-roll").fill("1");
    await page.locator("#route-choice-roll").fill("1");
    assert.ok(await page.locator("#board-save").isDisabled());
    await page.locator("#route-choice-roll").fill("5");
    const saved = page.waitForResponse(response => response.url().includes("/api/field-links"));
    await page.locator("#board-save").click();
    assert.ok((await saved).ok());

    await page.reload();
    await page.locator("#edit-routes").click();
    assert.equal(await page.locator("#route-stay-roll").inputValue(), "1");
    assert.equal(await page.locator("#route-choice-roll").inputValue(), "5");
    assert.ok(await page.locator("#route-list").getByText("Rzut 6 / 2").isVisible());
    const current = await board();
    const incident = current.links.filter(link => link.start === field || link.end === field);
    const route = incident.find(link => link.end === destination);
    assert.equal(route.reverse_direction, "west");
    assert.ok(incident.some(link => link.end === crossArea && !link.two_way));
    const invalid = await page.request.post(base + "/api/field-links?catalog=1", {data: {
      id: field, previous_links: incident, previous_movement: current.movement,
      links: incident.map(link => link === route ? {...link, reverse_roll: 2.5} : link),
      movement: current.movement,
    }});
    assert.equal(invalid.status(), 400);
    assert.deepEqual((await board()).links, current.links);

    await page.locator("#board-cancel").click();
    await checkRollTable(page, base, field);
    const published = page.waitForResponse(response => response.url().includes("/api/catalog-export"));
    await page.getByRole("button", {name: "Eksportuj do Godota"}).click();
    const result = await published;
    assert.ok(result.ok());
    assert.ok(!(await result.json()).diagnostics.some(item => item.blocking));
    assert.deepEqual(errors, []);
    console.log("EDITOR_BOARD_ROUTES_OK");
  } finally {
    await browser.close();
  }
}

check().catch(error => { console.error(error); process.exitCode = 1; });
