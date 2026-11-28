const assert = require("node:assert/strict");
const {readFileSync} = require("node:fs");
const {chromium} = require("playwright");

async function check() {
  const [base, publishedPath] = process.argv.slice(2);
  const field = "podstawka.grod";
  const branchId = number => String(number).padStart(32, "0");
  const url = base + "/api/mechanics?catalog=1&scope=fields&id=" + field;
  const action = (mechanic_id, parameters, extra = {}) => ({
    mechanic_id, parameters, review_status: "approved", trigger: "in_branch", ...extra,
  });
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage({viewport: {width: 1440, height: 900}});
    const errors = [];
    page.on("pageerror", error => errors.push(error.message));
    const read = async () => (await (await page.request.get(url)).json()).assignments;
    const previous = await read();
    const captioned = previous.find(entry => entry.mechanic_id === "choose_action").branches[0];
    assert.equal(captioned.presentation, undefined);
    const gold = action("grant_resource", {resource: "gold", amount: 3, target: "self"});
    const branch = (number, ...actions) => ({id: branchId(number), actions});
    const entry = action("choose_action", {repeat: true}, {
      trigger: "on_enter", optional: true, branches: [
        branch(1, action("shop", {item: "podstawka.wyposazenie.r01_c01", price: 100})),
        {...captioned, actions: [action("choose_action", {}, {branches: [branch(2, gold)]})]},
      ],
    });
    const save = assignments => page.request.post(url, {data: {scope: "fields", id: field, previous, assignments}});
    for (const id of ["", "wrong", captioned.id, branchId(2)]) {
      const invalid = structuredClone(entry);
      invalid.branches[0].id = id;
      assert.equal((await save([invalid])).status(), 400);
    }
    for (const amount of [2147483648, 1.5, true, "10"]) {
      const invalid = structuredClone(entry);
      invalid.branches[1].actions[0].branches[0].actions[0].parameters.amount = amount;
      assert.equal((await save([invalid])).status(), 400);
    }
    const textInEffect = structuredClone(entry);
    textInEffect.branches[0].presentation = {caption: "Treść w definicji"};
    assert.equal((await save([textInEffect])).status(), 400);
    const invalidRepeat = structuredClone(entry);
    delete invalidRepeat.optional;
    assert.equal((await save([invalidRepeat])).status(), 400);
    assert.deepEqual(await read(), previous);
    const boundary = structuredClone(entry);
    const boundaryAmount = boundary.branches[1].actions[0].branches[0].actions[0].parameters;
    boundaryAmount.amount = 2147483647;
    assert.ok((await save([boundary])).ok());
    assert.equal((await read())[0].branches[1].actions[0].branches[0].actions[0].parameters.amount, 2147483647);
    const restored = await page.request.post(url, {data: {scope: "fields", id: field,
      previous: await read(), assignments: [entry]}});
    assert.ok(restored.ok());
    await page.goto(base + "/?catalog=1&field=" + field);
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    const amountField = page.getByRole("spinbutton", {name: "Liczba", exact: true});
    await amountField.fill("2147483648");
    assert.equal(await amountField.getAttribute("aria-invalid"), "true");
    assert.equal(await amountField.evaluate(input => input.validity.rangeOverflow), true);
    await amountField.fill("4");
    assert.equal(await amountField.getAttribute("aria-invalid"), null);
    assert.equal(await page.getByRole("textbox", {name: "Nazwa wariantu"}).count(), 0);
    const add = page.getByRole("button", {name: "Dodaj wariant wyboru"}).first();
    await add.click();
    await page.getByRole("button", {name: "Dodaj akcję wariantu"}).last().click();
    await page.getByRole("combobox", {name: "Mechanika", exact: true}).last().selectOption("grant_resource");
    await page.getByRole("combobox", {name: "Status mechaniki"}).last().selectOption("approved");
    const saved = page.waitForResponse(response => response.url().includes("/api/mechanics") &&
      response.request().method() === "POST");
    await page.getByRole("button", {name: "Zapisz mechaniki"}).click();
    assert.ok((await saved).ok());
    await page.reload();
    const [stored] = await read();
    assert.equal(stored.branches[0].id, branchId(1));
    assert.equal(stored.branches[1].id, captioned.id);
    assert.equal(stored.branches[1].presentation, undefined);
    assert.equal(stored.branches[1].actions[0].branches[0].actions[0].parameters.amount, 4);
    assert.match(stored.branches[2].id, /^[0-9a-f]{32}$/);
    assert.equal(stored.branches[2].presentation, undefined);

    for (const [spell, destination, optionalAtStart] of [
      ["podstawka.wyposazenie_i_zaklecia.r03_c03", "same_ring_unoccupied", true],
      ["podstawka.zaklecia.r04_c01", "discard_pile", false],
    ]) {
      const path = base + "/api/mechanics?catalog=1&scope=cards&id=" + spell;
      const previous = (await (await page.request.get(path)).json()).assignments;
      const assignments = ["turn_start", "after_movement"].map(trigger => action("move_card",
        {card: "face_up_event", destination}, {trigger, optional: trigger === "turn_start" && optionalAtStart}));
      const updated = await page.request.post(path, {data: {scope: "cards", id: spell, previous, assignments}});
      assert.ok(updated.ok(), await updated.text());
      assert.deepEqual((await (await page.request.get(path)).json()).assignments, assignments);
    }

    const published = page.waitForResponse(response => response.url().includes("/api/catalog-export"));
    await page.getByRole("button", {name: "Eksportuj do Godota"}).click();
    const result = await published;
    assert.ok(result.ok());
    assert.ok(!(await result.json()).diagnostics.some(item => item.blocking));
    const pack = JSON.parse(readFileSync(publishedPath, "utf8"));
    const [choice] = pack.setup.spaces.find(space => space.id === field).effects;
    assert.equal(choice.kind, "action");
    assert.equal(choice.source, field);
    assert.equal(choice.prompt, undefined);
    assert.deepEqual(choice.options.map(option => option.id), stored.branches.map(branch => branch.id));
    assert.ok(choice.options.every(option => option.label === undefined && option.presentation === undefined));
    assert.equal(pack.choiceCaptions[field][captioned.id], "Wróżbita");
    assert.deepEqual(errors, []);
    console.log("EDITOR_DECISIONS_OK");
  } finally {
    await browser.close();
  }
}

check().catch(error => { console.error(error); process.exitCode = 1; });
