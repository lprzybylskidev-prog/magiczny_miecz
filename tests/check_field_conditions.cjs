const assert = require("node:assert/strict");
const {copyFileSync, readFileSync} = require("node:fs");
const {chromium} = require("playwright");

async function check() {
  const [base, publishedPath, availablePath] = process.argv.slice(2);
  const field = "podstawka.grod";
  const otherField = "jaskinia.sciana_ognia";
  const board = "jaskinia";
  const action = (mechanic_id, parameters, extra = {}) => ({
    mechanic_id, parameters, review_status: "approved", trigger: "on_enter", ...extra,
  });
  const gold = amount => action("grant_resource", {resource: "gold", amount, target: "self"});
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage({viewport: {width: 1440, height: 900}});
    const errors = [];
    page.on("pageerror", error => errors.push(error.message));
    const url = id => base + "/api/mechanics?catalog=1&scope=fields&id=" + id;
    const read = async id => (await (await page.request.get(url(id))).json()).assignments;
    const save = async (id, assignments) => page.request.post(url(id), {
      data: {id, scope: "fields", previous: await read(id), assignments},
    });
    const review = (previous_status, review_status) =>
      page.request.post(base + "/api/field-review?catalog=1", {data: {id: otherField, previous_status, review_status}});

    assert.equal((await save(field, [{...gold(3), condition: {all: [
      {type: "board_available", parameters: {board: "missing_board"}},
    ]}}])).status(), 400);
    assert.equal((await save(field, [{...gold(3), condition: {all: [
      {type: "field_empty", parameters: {board}},
    ]}}])).status(), 400);
    assert.ok((await save(otherField, [
      action("gain_stat", {stat: "power", amount: 2, target: "area"}),
      action("lose_stat", {stat: "gold", amount: 1, target: "all"}),
      action("lose_stat", {stat: "health", amount: 2, target: "all"}),
      action("heal", {amount: 2, target: "area"}),
      action("grant_resource", {resource: "spell", amount: 1, target: "one"}, {optional: true}),
    ])).ok());
    assert.ok((await review("pending", "approved")).ok());
    assert.ok((await save(field, [
      action("run_actions", {scope: "once"}, {optional: true, actions: [{...gold(2), trigger: "in_branch"}]}),
      gold(3),
    ])).ok());

    await page.goto(base + "/?catalog=1&field=" + field);
    const rows = page.locator(".mechanic-panel:visible .mechanic-controls > .mechanic-rows > .mechanic-row");
    await rows.last().waitFor();
    const addCondition = async (row, type) => {
      const section = row.locator(":scope > .mechanic-body > .mechanic-conditions");
      await section.getByRole("button", {name: "Dodaj warunek"}).click();
      await section.getByRole("combobox", {name: "Warunek wykonania"}).last().selectOption(type);
      return section;
    };
    const saveForm = async () => {
      const response = page.waitForResponse(item => item.url().includes("/api/mechanics") && item.request().method() === "POST");
      await page.getByRole("button", {name: "Zapisz mechaniki"}).click();
      assert.ok((await response).ok());
    };
    const publish = async () => {
      const response = page.waitForResponse(item => item.url().includes("/api/catalog-export"));
      await page.getByRole("button", {name: "Eksportuj do Godota"}).click();
      return response;
    };

    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    await addCondition(rows.first(), "field_empty");
    const all = await addCondition(rows.first(), "board_available");
    assert.equal(await all.locator(".mechanic-missing").count(), 1);
    const pendingBoard = all.getByRole("combobox", {name: "Plansza"});
    assert.equal(await pendingBoard.getAttribute("aria-invalid"), "true");
    const incomplete = await read(field);
    incomplete[0].condition = {all: [{type: "board_available", parameters: {board: "unresolved"}}]};
    assert.equal((await save(field, incomplete)).status(), 400);
    const firstStatus = rows.first().getByRole("combobox", {name: "Status mechaniki"}).first();
    await firstStatus.selectOption("pending");
    assert.equal(await pendingBoard.getAttribute("aria-invalid"), null);
    await saveForm();
    let stored = await read(field);
    assert.equal(stored[0].condition.all[1].parameters.board, "unresolved");
    const blocked = await publish();
    assert.equal(blocked.status(), 400);
    assert.match(await blocked.text(), /nieuzupełniony warunek/);

    await all.getByRole("combobox", {name: "Plansza"}).selectOption(board);
    assert.equal(await all.locator(".mechanic-missing").count(), 0);
    await firstStatus.selectOption("approved");
    const any = await addCondition(rows.last(), "board_available");
    await any.getByRole("combobox", {name: "Plansza"}).selectOption(board);
    await addCondition(rows.last(), "field_empty");
    await any.getByRole("combobox", {name: "Sposób sprawdzania"}).selectOption("any");
    await saveForm();
    await page.reload();
    stored = await read(field);
    assert.deepEqual(stored[0].condition.all.map(item => item.type), ["field_empty", "board_available"]);
    assert.deepEqual(stored[1].condition.any.map(item => item.type), ["board_available", "field_empty"]);
    assert.deepEqual(stored.map(item => Object.values(item.condition)[0].find(item => item.type === "board_available")
      .parameters.board), [board, board]);
    const resourceGroup = action("run_actions", {scope: "players"}, {actions:
      [["item", 10], ["companion", 20], ["spell", 40]].map(([resource, amount]) => ({
        ...gold(amount), trigger: "in_branch",
        condition: {all: [{type: "resource_min", parameters: {resource, amount: 1}}]},
      })),
    });
    assert.ok((await save(field, [...stored, resourceGroup])).ok());
    await page.reload();
    await rows.last().waitFor();
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    const testedResources = rows.last().locator(".condition-parameters").getByRole("combobox", {name: "Zasób", exact: true});
    assert.deepEqual(await testedResources.evaluateAll(selects => selects.map(select => select.value)), ["item", "companion", "spell"]);

    const available = await publish();
    assert.ok(available.ok());
    assert.ok(!(await available.json()).diagnostics.some(item => item.blocking));
    copyFileSync(publishedPath, availablePath);
    assert.ok((await review("approved", "pending")).ok());
    const unavailable = await publish();
    assert.ok(unavailable.ok());
    const diagnostics = (await unavailable.json()).diagnostics.filter(item => item.record === field);
    assert.deepEqual(diagnostics.map(item => item.assignment), ["run_actions", "grant_resource"]);
    assert.ok(diagnostics.every(item => !item.blocking && item.message.includes(board)));
    const readPack = path => JSON.parse(readFileSync(path, "utf8")).setup.spaces;
    const before = readPack(availablePath);
    const after = readPack(publishedPath);
    assert.ok(before.some(space => space.board === board));
    const targetEffects = before.find(space => space.id === otherField).effects;
    assert.deepEqual(targetEffects.slice(0, 4).map(effect => effect.target), ["area", "all", "all", "area"]);
    assert.equal(targetEffects[4].options[0].effects[0].target, "one");
    assert.ok(after.every(space => space.board !== board));
    assert.deepEqual(before.find(space => space.id === field), after.find(space => space.id === field));
    assert.deepEqual(errors, []);
    console.log("EDITOR_FIELD_CONDITIONS_OK");
  } finally {
    await browser.close();
  }
}

check().catch(error => { console.error(error); process.exitCode = 1; });
