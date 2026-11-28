const assert = require("node:assert/strict");
const {readFileSync, copyFileSync} = require("node:fs");
const {chromium} = require("playwright");

async function check() {
  const [base, publishedPath, initialPath, otherVersion] = process.argv.slice(2);
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage({viewport: {width: 1440, height: 900}});
    const errors = [];
    page.on("pageerror", error => errors.push(error.message));
    const endpoint = "/api/opponent-groups?catalog=1";
    const read = async (path = endpoint) => (await (await page.request.get(base + path)).json());
    const post = (path, data) => page.request.post(base + path, {data});
    const responseFor = path => page.waitForResponse(response => response.url().includes(path) &&
      response.request().method() === "POST");
    const field = "podstawka.grod";
    const firstEnemy = "test.enemy_a";
    const secondEnemy = "test.enemy_b";
    const weapon = "test.weapon";
    const amulet = "test.victory";
    const groupDialog = page.getByRole("dialog", {name: "Grupy przeciwników"});
    const groupName = groupDialog.getByRole("textbox", {name: "Nazwa", exact: true});
    const groupPicker = groupDialog.getByRole("combobox", {name: "Grupa", exact: true});
    const groupCards = groupDialog.getByRole("listbox", {name: "Karty w grupie"});
    const close = groupDialog.getByRole("button", {name: "Zamknij"});
    const open = () => page.getByRole("button", {name: "Grupy przeciwników", exact: true}).click();
    async function saveGroup(label, cards) {
      await groupName.fill(label);
      await groupCards.selectOption(cards);
      const saved = responseFor(endpoint.split("?")[0]);
      await groupDialog.getByRole("button", {name: "Zapisz grupę"}).click();
      assert.ok((await saved).ok());
      await groupDialog.getByText("Zapisano grupy przeciwników.").waitFor();
      return groupPicker.inputValue();
    }
    const assignment = (mechanic_id, trigger, parameters, extra = {}) => ({
      mechanic_id, trigger, parameters, review_status: "approved", ...extra,
    });
    const combat = opponent => assignment("combat", "on_encounter", {stat: "power", opponent, strength: 4});
    const condition = (...types) => ({all: types.map(type => ({
      type, parameters: type === "enemy_stat" ? {stat: "power"} : {},
    }))});
    const bonus = (delta, opponent) => assignment("bonus_stat", "in_branch", {stat: "power", delta}, {opponent});
    async function saveRules(scope, id, assignments, expected = 200) {
      const path = `/api/mechanics?catalog=1&scope=${scope}&id=${id}`;
      const previous = (await read(path)).assignments;
      const response = await post(path, {scope, id, assignments, previous});
      assert.equal(response.status(), expected, await response.text());
    }
    const review = (id, previous_status, review_status) => post("/api/review?catalog=1", {id, previous_status, review_status});
    async function publish() {
      const published = responseFor("/api/catalog-export");
      await page.getByRole("button", {name: "Eksportuj do Godota"}).click();
      const result = await published;
      assert.ok(result.ok(), await result.text());
      const body = await result.json();
      assert.ok(!body.diagnostics.some(item => item.blocking), JSON.stringify(body.diagnostics));
      return body;
    }

    await page.setViewportSize({width: 1180, height: 900});
    await page.goto(base + "/?catalog=1&field=" + field);
    const trigger = page.getByRole("button", {name: "Grupy przeciwników", exact: true});
    await trigger.focus();
    await page.keyboard.press("Enter");
    await groupDialog.waitFor();
    await page.keyboard.press("Escape");
    await page.waitForFunction(() => document.activeElement.id === "catalog-groups");
    const versionBar = await page.locator(".catalog-versions").boundingBox();
    assert.ok(versionBar.x + versionBar.width <= 1180);
    await page.setViewportSize({width: 1440, height: 900});
    await open();
    const first = await saveGroup("Pierwsza grupa", [firstEnemy, secondEnemy]);
    await groupPicker.selectOption("");
    const second = await saveGroup("Druga grupa", [firstEnemy]);
    assert.notEqual(first, second);
    const initial = (await read()).groups;
    assert.deepEqual((await read(`/api/opponent-groups?catalog=${otherVersion}`)).groups, {});
    const renamed = await saveGroup("Druga grupa po zmianie nazwy", [firstEnemy]);
    assert.equal(second, renamed);
    assert.equal((await post(endpoint, {previous: initial, groups: initial})).status(), 409);
    const current = (await read()).groups;
    const invalid = {...current, [first]: {name: "Błąd", cards: [weapon]}};
    assert.equal((await post(endpoint, {previous: current, groups: invalid})).status(), 400);
    await close.click();

    for (const id of [firstEnemy, secondEnemy]) {
      await saveRules("cards", id, [combat("source_card")]);
      assert.ok((await review(id, "pending", "approved")).ok());
    }
    const branch = {id: "00000000000000000000000000000001", actions: [bonus(2, first), bonus(3, first)]};
    await saveRules("cards", weapon, [assignment("choose_action", "before_combat", {}, {
      optional: true, condition: condition("owns_source", "enemy_stat"), branches: [branch],
    })]);
    await page.goto(base + "/?catalog=1#" + weapon);
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    const opponent = page.getByRole("combobox", {name: "Tylko przeciwko"}).last();
    assert.equal(await opponent.inputValue(), first);
    await opponent.selectOption(second);
    const savedWeapon = responseFor("/api/mechanics");
    await page.getByRole("button", {name: "Zapisz mechaniki"}).click();
    assert.ok((await savedWeapon).ok());
    await saveRules("cards", amulet, [assignment("win_combat", "on_encounter", {opponent: second},
      {condition: condition("owns_source")})]);
    for (const id of [weapon, amulet]) assert.ok((await review(id, "pending", "approved")).ok());

    const start = assignment("run_actions", "on_enter", {scope: "once"}, {actions: [
      {...combat("any_enemy"), trigger: "in_branch"},
      assignment("grant_resource", "in_branch", {resource: "gold", amount: 1, target: "self"}),
    ]});
    const broken = structuredClone(start);
    broken.actions[0].parameters.opponent_groups = ["group_missing"];
    await saveRules("fields", field, [broken], 400);
    broken.actions[0].parameters.opponent_groups = [first, first];
    await saveRules("fields", field, [broken], 400);
    await saveRules("fields", field, [start]);
    await page.goto(base + "/?catalog=1&field=" + field);
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    await page.getByRole("listbox", {name: "Grupy generowanego przeciwnika"}).selectOption([first, second]);
    const savedCombat = responseFor("/api/mechanics");
    await page.getByRole("button", {name: "Zapisz mechaniki"}).click();
    assert.ok((await savedCombat).ok());
    await page.reload();
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    assert.deepEqual(await page.getByRole("listbox", {name: "Grupy generowanego przeciwnika"})
      .evaluate(select => [...select.selectedOptions].map(option => option.value).sort()), [first, second].sort());

    await open();
    await groupPicker.selectOption(second);
    const denied = responseFor("/api/opponent-groups");
    await groupDialog.getByRole("button", {name: "Usuń grupę"}).click();
    assert.equal((await denied).status(), 400);
    await groupDialog.getByText(/jest używana/).waitFor();
    await close.click();
    await publish();
    copyFileSync(publishedPath, initialPath);
    const initialPack = JSON.parse(readFileSync(publishedPath, "utf8"));
    assert.deepEqual([...initialPack.setup.opponentGroups[first]].sort(), [firstEnemy, secondEnemy]);
    assert.ok((await review(firstEnemy, "approved", "pending")).ok());
    const retired = await publish();
    assert.ok(retired.diagnostics.some(entry => entry.record === weapon && entry.message.includes(firstEnemy)));
    const retiredPack = JSON.parse(readFileSync(publishedPath, "utf8"));
    assert.deepEqual(retiredPack.setup.opponentGroups[second], []);
    assert.deepEqual(retiredPack.setup.opponentGroups[first], [secondEnemy]);
    assert.ok(!retiredPack.setup.cards.some(card => card.id === firstEnemy));
    assert.deepEqual(errors, []);
    console.log("EDITOR_OPPONENT_GROUPS_OK");
  } finally {
    await browser.close();
  }
}

check().catch(error => { console.error(error); process.exitCode = 1; });
