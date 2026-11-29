const assert = require("node:assert/strict");
const {readFileSync, copyFileSync} = require("node:fs");
const {chromium} = require("playwright");

async function check() {
    const [base, publishedPath, initialPath, otherVersion, screenshotDir] = process.argv.slice(2);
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
    const optionalAmulet = "test.optional_victory";
    const character = "test.character";
    const groupView = page.getByRole("region", {name: "Grupy przeciwników", exact: true});
    const groupName = groupView.getByRole("textbox", {name: "Nazwa grupy", exact: true});
    const groupNav = page.getByRole("navigation", {name: "Katalog zasobów"});
    const groupsLink = groupNav.getByRole("link", {name: "Grupy przeciwników", exact: true});
    const cardSearch = groupView.getByRole("searchbox", {name: "Szukaj przeciwnika"});
    const groupSearch = groupView.getByRole("searchbox", {name: "Szukaj grupy"});
    const member = id => groupView.locator(`#group-cards input[data-id="${id}"]`);
    const open = () => groupsLink.click();
    async function saveGroup(label) {
      await groupName.fill(label);
      const saved = responseFor(endpoint.split("?")[0]);
      await groupView.getByRole("button", {name: "Zapisz grupę"}).click();
      assert.ok((await saved).ok());
      await groupView.getByText("Zapisano grupę.", {exact: true}).waitFor();
      return new URL(page.url()).searchParams.get("group");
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
    async function checkHeader(width) {
      const versionBar = await page.locator(".catalog-versions").boundingBox();
      const navBar = await groupNav.boundingBox();
      const rightEdge = await page.locator(".catalog-versions").evaluate(bar =>
        Math.max(...[...bar.children].filter(child => child.getClientRects().length && child.offsetWidth)
          .map(child => child.getBoundingClientRect().right)));
      assert.ok(navBar.x + navBar.width <= versionBar.x);
      assert.ok(rightEdge <= width);
    }

    await page.setViewportSize({width: 1180, height: 720});
    await page.goto(base + "/?catalog=1&field=" + field);
    await groupsLink.focus();
    await page.keyboard.press("Enter");
    await groupView.waitFor();
    assert.equal(await groupsLink.getAttribute("aria-current"), "page");
    assert.deepEqual(await groupNav.locator("button, a").allTextContents(), ["Karty", "Plansze", "Rewersy", "Grupy przeciwników"]);
    assert.equal(await page.locator("#opponent-groups").count(), 0);
    await checkHeader(1180);
    const create = groupView.getByRole("button", {name: "Nowa grupa", exact: true});
    await create.click();
    assert.equal(await groupName.evaluate(node => node === document.activeElement), true);
    await cardSearch.fill("test.enemy_a");
    await member(firstEnemy).focus();
    await page.keyboard.press("Space");
    assert.ok(await member(firstEnemy).isChecked());
    await cardSearch.fill("Przeciwnik B");
    assert.equal(await member(firstEnemy).count(), 0);
    await member(secondEnemy).check();
    await cardSearch.fill("");
    const membersOnly = groupView.getByRole("checkbox", {name: "Tylko w grupie"});
    await membersOnly.check();
    assert.equal(await groupView.locator("#group-cards input:checked").count(), 2);
    const setFilter = groupView.getByRole("combobox", {name: "Zestaw"});
    const subtypeFilter = groupView.getByRole("combobox", {name: "Podtyp"});
    await setFilter.selectOption("podstawka");
    await subtypeFilter.selectOption("wrog_bestia");
    assert.ok(await member(firstEnemy).isChecked());
    await subtypeFilter.selectOption({label: "Wszystkie podtypy"});
    await setFilter.selectOption({label: "Wszystkie zestawy"});
    const first = await saveGroup("Pierwsza grupa");
    assert.ok(first);
    const saveBox = await groupView.getByRole("button", {name: "Zapisz grupę"}).boundingBox();
    assert.ok(saveBox.y + saveBox.height <= 720);
    await page.waitForFunction(id => {
      const image = document.querySelector(`#group-cards input[data-id="${id}"] + span img`);
      return image?.complete && image.naturalWidth > 0;
    }, firstEnemy);
    if (screenshotDir) await page.screenshot({path: screenshotDir + "/groups-1180.png"});
    await create.click();
    await cardSearch.fill("test.enemy_a");
    await member(firstEnemy).check();
    await cardSearch.fill("");
    const second = await saveGroup("Druga grupa");
    assert.notEqual(first, second);
    const initial = (await read()).groups;
    assert.deepEqual((await read(`/api/opponent-groups?catalog=${otherVersion}`)).groups, {});
    const renamed = await saveGroup("Druga grupa po zmianie nazwy");
    assert.equal(second, renamed);
    assert.equal((await post(endpoint, {previous: initial, groups: initial})).status(), 409);
    const current = (await read()).groups;
    const invalid = {...current, [first]: {name: "Błąd", cards: [weapon]}};
    assert.equal((await post(endpoint, {previous: current, groups: invalid})).status(), 400);
    await groupSearch.fill("pierwsza");
    assert.equal(await groupView.getByRole("list", {name: "Grupy"}).getByRole("button").count(), 1);
    await groupSearch.fill("");
    await page.reload();
    await groupView.getByRole("heading", {name: "Druga grupa po zmianie nazwy"}).waitFor();
    assert.ok(await member(firstEnemy).isChecked());
    await groupName.fill("Niezapisany szkic");
    await groupNav.getByRole("link", {name: "Rewersy", exact: true}).click();
    await page.getByRole("heading", {name: "Masowa podmiana rewersów"}).waitFor();
    await open();
    assert.equal(await groupName.inputValue(), "Niezapisany szkic");
    await groupView.getByRole("button", {name: "Odrzuć zmiany"}).click();
    assert.equal(await groupName.inputValue(), "Druga grupa po zmianie nazwy");
    await create.click();
    const unused = await saveGroup("Grupa do usunięcia");
    page.once("dialog", dialog => dialog.accept());
    const deleted = responseFor("/api/opponent-groups");
    await groupView.getByRole("button", {name: "Usuń grupę"}).click();
    assert.ok((await deleted).ok());
    await groupView.getByText("Usunięto grupę.", {exact: true}).waitFor();
    assert.ok(!Object.hasOwn((await read()).groups, unused));
    await page.setViewportSize({width: 1440, height: 900});

    for (const id of [firstEnemy, secondEnemy]) {
      await saveRules("cards", id, [combat("source_card")]);
      assert.ok((await review(id, "pending", "approved")).ok());
    }
    const branch = {id: "00000000000000000000000000000001", actions: [
      {...bonus(2, first), condition: {all: [{type: "resource_min", parameters: {resource: "power", amount: 4}}]}},
      {...bonus(3, first), condition: {any: [
        {type: "at_field", parameters: {field}},
        {type: "inventory_min", parameters: {amount: 2}},
      ]}},
    ]};
    const reaction = assignment("run_actions", "after_combat", {scope: "once"}, {
      condition: {all: [{type: "combat_result", parameters: {result: "loss"}}]},
      actions: [assignment("prevent_effect", "in_branch", {target: "self", effect: "combat_health_loss"}, {
        optional: true, opponent: second, condition: {any: [
          {type: "at_field", parameters: {field: "podstawka.studnia_wiecznosci"}},
          {type: "inventory_min", parameters: {amount: 2}},
          {type: "enemy_stat", parameters: {stat: "power"}},
        ]},
      })],
    });
    await saveRules("cards", weapon, [assignment("choose_action", "before_combat", {}, {
      optional: true, condition: {all: [...condition("owns_source", "enemy_stat").all,
        {type: "stat_below", parameters: {stat: "gold", amount: 2}},
      ]}, branches: [branch],
    }), reaction]);
    await page.goto(base + "/?catalog=1#" + weapon);
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    const opponent = page.getByRole("combobox", {name: "Tylko przeciwko"}).nth(2);
    assert.equal(await opponent.inputValue(), first);
    await opponent.selectOption(second);
    const savedWeapon = responseFor("/api/mechanics");
    await page.getByRole("button", {name: "Zapisz mechaniki"}).click();
    assert.ok((await savedWeapon).ok());
    const readWeapon = (await read(`/api/mechanics?catalog=1&scope=cards&id=${weapon}`)).assignments[0];
    assert.deepEqual(readWeapon.branches[0].actions.map(child => child.condition),
      branch.actions.map(child => child.condition));
    const victory = opponent => assignment("win_combat", "on_encounter", {opponent},
      {condition: condition("owns_source")});
    await saveRules("cards", amulet, [victory(second), victory(firstEnemy)]);
    await saveRules("cards", optionalAmulet, [assignment("win_combat", "on_encounter", {opponent: second},
      {condition: condition("owns_source")})]);
    await page.goto(base + "/?catalog=1#" + optionalAmulet);
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    const victoryParameter = page.getByRole("combobox", {name: "Przeciwnik", exact: true});
    assert.equal(await victoryParameter.inputValue(), second);
    await page.getByRole("checkbox", {name: "Gracz może odmówić"}).check();
    const savedVictory = responseFor("/api/mechanics");
    await page.getByRole("button", {name: "Zapisz mechaniki"}).click();
    assert.ok((await savedVictory).ok());
    for (const id of [weapon, amulet, optionalAmulet]) assert.ok((await review(id, "pending", "approved")).ok());
    const extraRoll = assignment("choose_roll", "before_roll", {count: 2, choice: "highest"}, {
      optional: true, opponent: second, condition: condition("in_combat", "enemy_stat"),
    });
    const victoryTrial = assignment("roll_dice", "before_combat", {count: 1, sides: 6, unmatched: "no_effect"}, {
      optional: true, opponent: "power_enemy", branches: [
        {min: 1, max: 3, actions: [assignment("win_combat", "in_branch", {opponent: second})]},
        {min: 4, max: 6, actions: [assignment("win_combat", "in_branch", {opponent: first})]},
      ],
    });
    const defense = assignment("roll_dice", "before_spell_effect", {count: 1, sides: 6, unmatched: "no_effect"}, {
      branches: [{min: 1, max: 2, actions: [
        assignment("prevent_effect", "in_branch", {effect: "targeted_spell", target: "self"}),
      ]}],
    });
    await saveRules("cards", character, [extraRoll, victoryTrial, defense]);
    const healthCard = assignment("apply_status_card", "on_use", {card: character});
    await saveRules("cards", character, [healthCard], 400);
    const statusA = "test.status_a";
    const statusB = "test.status_b";
    const unsupported = {...assignment("accept_quest", "on_use", {goal: "defeat_enemy", amount: 1}), review_status: "pending"};
    await saveRules("cards", statusB, [unsupported]);
    const unsupportedPath = `/api/mechanics?catalog=1&scope=cards&id=${statusB}`;
    const unsupportedRules = await read(unsupportedPath);
    assert.deepEqual(unsupportedRules.assignments, [unsupported]);
    assert.match(unsupportedRules.issues.join(" "), /accept_quest/);
    await page.goto(base + "/?catalog=1#" + statusB);
    await page.getByText("Reguły wymagają weryfikacji", {exact: true}).click();
    await page.getByText(/Nieobsługiwana akcja.*accept_quest/).waitFor();
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    const unsupportedMechanic = page.getByRole("combobox", {name: "Mechanika", exact: true});
    await unsupportedMechanic.selectOption("trade");
    const rewardResource = page.getByRole("combobox", {name: "Otrzymywany zasób"});
    await rewardResource.selectOption("power");
    assert.equal(await rewardResource.getAttribute("aria-invalid"), "true");
    await rewardResource.selectOption("gold");
    assert.equal(await rewardResource.getAttribute("aria-invalid"), null);
    await unsupportedMechanic.selectOption("duel_card");
    const symbols = page.getByRole("textbox", {name: /Pokonywane symbole/});
    await symbols.fill("symbol symbol");
    assert.equal(await symbols.getAttribute("aria-invalid"), "true");
    await symbols.fill("pierwszy drugi");
    assert.equal(await symbols.getAttribute("aria-invalid"), null);
    const mechanicPanel = page.locator(".mechanic-panel:visible");
    for (const [id, definition] of Object.entries(unsupportedRules.definitions)) {
      await unsupportedMechanic.selectOption(id);
      const specs = Object.entries(definition.parameters);
      const expectedLabels = specs.filter(([, spec]) => Object.entries(spec.when ?? {}).every(([key, value]) =>
        (Array.isArray(value) ? value : [value]).includes(definition.parameters[key].default)
      )).map(([, spec]) => spec.label).sort();
      const controls = await mechanicPanel.locator(".mechanic-parameters [aria-label]:enabled").evaluateAll(inputs =>
        inputs.map(input => ({label: input.getAttribute("aria-label"), valid: input.validity.valid})));
      assert.deepEqual(controls.map(control => control.label).sort(), expectedLabels, id);
      assert.ok(controls.every(control => control.valid), id);
    }
    await mechanicPanel.getByRole("button", {name: "Dodaj warunek"}).click();
    const conditionSelector = mechanicPanel.getByRole("combobox", {name: "Warunek wykonania"});
    for (const [id, definition] of Object.entries(unsupportedRules.conditions)) {
      await conditionSelector.selectOption(id);
      const labels = await mechanicPanel.locator(".condition-parameters [aria-label]").evaluateAll(inputs =>
        inputs.map(input => input.getAttribute("aria-label")).sort());
      assert.deepEqual(labels, Object.values(definition.parameters).map(spec => spec.label).sort(), id);
    }
    await saveRules("cards", statusB, []);
    const applyStatus = card => assignment("apply_status_card", "on_use", {card});
    await saveRules("cards", statusA, [applyStatus(statusB)]);
    await saveRules("cards", statusB, [applyStatus(statusA)], 400);
    await page.goto(base + "/?catalog=1#" + statusA);
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    const marker = page.getByRole("combobox", {name: "Karta stanu", exact: true});
    assert.equal(await marker.inputValue(), statusB);
    assert.equal(await marker.locator(`option[value="${character}"]`).count(), 0);
    await page.goto(base + "/?catalog=1#" + character);
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    const characterFilters = page.getByRole("combobox", {name: "Tylko przeciwko"});
    assert.equal(await characterFilters.first().inputValue(), second);
    assert.equal(await characterFilters.nth(1).inputValue(), "power_enemy");
    const cardEndpoint = "/api/cards?catalog=1";
    const characterCard = (await read(cardEndpoint)).find(card => card.id === character);
    const keys = ["name", "text", "set", "type", "subtype", "miecz", "magia", "natura",
      "mgr_field_id", "resolution_order", "combat_stat", "combat_strength"];
    const details = Object.fromEntries(keys.map(key => [key, characterCard[key] ?? null]));
    const statusCard = (await read(cardEndpoint)).find(card => card.id === statusB);
    const statusDetails = Object.fromEntries(keys.map(key => [key, statusCard[key] ?? null]));
    const changeStatusRole = await post(cardEndpoint, {
      id: statusB, previous: statusDetails, values: {...statusDetails, type: "specjalna"},
    });
    assert.equal(changeStatusRole.status(), 400);
    assert.match(await changeStatusRole.text(), /Karta stanu jest używana/);
    await saveRules("cards", statusB, [assignment("set_status", "on_use",
      {status: "outlaw", target: "one", duration: "turns", turns: 1})]);
    assert.ok((await review(statusB, "pending", "approved")).ok());
    await saveRules("fields", "podstawka.osada", [assignment("apply_status_card", "on_enter", {card: statusB})]);
    const saveCard = (previous, values) => post(cardEndpoint, {id: character, previous, values});
    const sword = page.locator("#edit-miecz");
    await sword.fill("2147483648");
    assert.ok(await sword.evaluate(input => input.validity.rangeOverflow));
    await sword.fill(String(details.miecz));
    for (const value of [2147483648, -1, 1.5, "2", true]) {
      assert.equal((await saveCard(details, {...details, miecz: value})).status(), 400);
    }
    const draft = {...details, mgr_field_id: null};
    assert.ok((await saveCard(details, draft)).ok());
    assert.equal((await review(character, "pending", "approved")).status(), 400);
    assert.equal((await saveCard(details, details)).status(), 409);
    assert.ok((await saveCard(draft, details)).ok());
    assert.ok((await review(character, "pending", "approved")).ok());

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
    await page.getByRole("button", {name: "Dodaj mechanikę"}).filter({visible: true}).waitFor();
    await page.getByRole("button", {name: "Dodaj mechanikę"}).filter({visible: true}).click({trial: true});
    await page.getByRole("button", {name: "Rozwiń wszystkie"}).click();
    assert.deepEqual(await page.getByRole("listbox", {name: "Grupy generowanego przeciwnika"})
      .evaluate(select => [...select.selectedOptions].map(option => option.value).sort()), [first, second].sort());

    await open();
    await groupView.getByRole("button", {name: /Druga grupa po zmianie nazwy/}).click();
    const usage = groupView.getByRole("region", {name: "Wykorzystanie grupy"});
    assert.equal(await usage.getByRole("link").count(), 7);
    const characterLink = usage.getByRole("link", {name: "Postać próbna", exact: true}).first();
    assert.ok((await characterLink.getAttribute("href")).endsWith("#" + character));
    assert.match(await characterLink.locator("..").innerText(), /Postać · Przypisanie/);
    assert.ok((await usage.getByRole("link", {name: "Broń próbna"}).first().getAttribute("href")).endsWith("#" + weapon));
    const fieldLink = usage.getByRole("link", {name: "Gród", exact: true});
    assert.ok(new URL(await fieldLink.getAttribute("href"), base).searchParams.get("field") === field);
    assert.ok(await groupView.getByRole("button", {name: "Usuń grupę"}).isDisabled());
    const inUse = (await read()).groups;
    const removed = {...inUse};
    delete removed[second];
    const denied = await post(endpoint, {previous: inUse, groups: removed});
    assert.equal(denied.status(), 400);
    assert.match(await denied.text(), /jest używana/);
    for (const [width, height] of [[1440, 900], [2560, 1440]]) {
      await page.setViewportSize({width, height});
      const bounds = await groupView.getByRole("button", {name: "Zapisz grupę"}).boundingBox();
      assert.ok(bounds.y + bounds.height <= height);
      if (screenshotDir) await page.screenshot({path: `${screenshotDir}/groups-${width}.png`});
    }
    await fieldLink.click();
    await page.getByRole("heading", {name: "Gród", exact: true}).waitFor();
    await page.goBack();
    await groupView.getByRole("heading", {name: "Druga grupa po zmianie nazwy"}).waitFor();
    await publish();
    for (const width of [1180, 1440, 2560]) {
      await page.setViewportSize({width, height: 900});
      await checkHeader(width);
    }
    const copied = responseFor("/api/catalog-copy");
    await page.getByRole("button", {name: "Skopiuj wersję"}).click();
    const copiedResponse = await copied;
    assert.ok(copiedResponse.ok());
    await page.waitForURL(url => Number(url.searchParams.get("catalog")) > Number(otherVersion));
    const copyId = new URL(page.url()).searchParams.get("catalog");
    const copyEndpoint = `/api/opponent-groups?catalog=${copyId}`;
    assert.deepEqual(await read(copyEndpoint), await read());
    const copyGroups = (await read(copyEndpoint)).groups;
    const renamedCopy = structuredClone(copyGroups);
    renamedCopy[second].name = "Nazwa wyłącznie w kopii";
    assert.ok((await post(copyEndpoint, {previous: copyGroups, groups: renamedCopy})).ok());
    assert.notEqual((await read(copyEndpoint)).groups[second].name, (await read()).groups[second].name);
    const newGroup = "group_encounter_only";
    const copyGroupState = (await read(copyEndpoint)).groups;
    const newGroupState = {...copyGroupState, [newGroup]: {name: "Tylko pominięcie", cards: [firstEnemy]}};
    assert.ok((await post(copyEndpoint, {previous: copyGroupState, groups: newGroupState})).ok());
    const copyRules = `/api/mechanics?catalog=${copyId}&scope=cards&id=${character}`;
    const previous = (await read(copyRules)).assignments;
    assert.ok((await post(copyRules, {scope: "cards", id: character, previous, assignments: [
      ...previous, assignment("ignore_encounter", "on_encounter", {subject: newGroup}, {optional: true}),
    ]})).ok());
    const savedGroups = (await read(copyEndpoint)).groups;
    assert.match(savedGroups[newGroup].uuid, /^[0-9a-f-]{36}$/);
    const rejectedGroup = await post(copyEndpoint, {previous: savedGroups, groups: copyGroupState});
    assert.equal(rejectedGroup.status(), 400);
    assert.match(await rejectedGroup.text(), /ignore_encounter/);
    const withoutEnemy = structuredClone(savedGroups);
    withoutEnemy[first].cards = withoutEnemy[first].cards.filter(id => id !== secondEnemy);
    assert.ok((await post(copyEndpoint, {previous: savedGroups, groups: withoutEnemy})).ok());
    const copiedCardEndpoint = `/api/cards?catalog=${copyId}`;
    const enemy = (await read(copiedCardEndpoint)).find(card => card.id === secondEnemy);
    const enemyDetails = Object.fromEntries(keys.map(key => [key, enemy[key] ?? null]));
    const reclassify = () => post(copiedCardEndpoint, {id: secondEnemy, previous: enemyDetails,
      values: {...enemyDetails, subtype: "spotkanie"}});
    const addedEnemy = {...extraRoll, opponent: secondEnemy};
    const saveCopyRules = async assignments => post(copyRules, {scope: "cards", id: character,
      previous: (await read(copyRules)).assignments, assignments});
    assert.ok((await saveCopyRules([addedEnemy])).ok());
    const inUseEnemy = await reclassify();
    assert.equal(inUseEnemy.status(), 400);
    assert.match(await inUseEnemy.text(), /Karta wroga jest używana/);
    assert.ok((await saveCopyRules([])).ok());
    assert.ok((await reclassify()).ok());
    assert.equal((await saveCopyRules([addedEnemy])).status(), 400);
    assert.equal((await post("/api/catalog-delete?catalog=1", {})).status(), 400);
    assert.ok((await post(`/api/catalog-delete?catalog=${copyId}`, {})).ok());
    assert.equal((await page.request.get(base + copyEndpoint)).status(), 404);
    assert.ok((await page.request.get(base + endpoint)).ok());
    await page.goto(base + "/?catalog=1&field=" + field);
    copyFileSync(publishedPath, initialPath);
    const initialPack = JSON.parse(readFileSync(publishedPath, "utf8"));
    assert.deepEqual([...initialPack.setup.opponentGroups[first]].sort(), [firstEnemy, secondEnemy]);
    assert.ok((await review(firstEnemy, "approved", "pending")).ok());
    const retired = await publish();
    assert.ok(retired.diagnostics.some(entry => entry.record === weapon && entry.message.includes(firstEnemy)));
    assert.ok(retired.diagnostics.some(entry => entry.record === amulet && entry.assignment === "2 (win_combat)" &&
      entry.message.includes(firstEnemy)));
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
