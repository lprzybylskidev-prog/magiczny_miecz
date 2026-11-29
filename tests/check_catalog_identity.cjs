const assert = require("node:assert/strict");
const fs = require("node:fs");
const {chromium} = require("playwright");

(async () => {
  const root = new URL(process.argv[2]);
  const browser = await chromium.launch();
  try {
    const context = await browser.newContext({viewport: {width: 1440, height: 900},
      permissions: ["clipboard-read", "clipboard-write"]});
    const page = await context.newPage();
    const errors = [];
    page.on("pageerror", error => errors.push(error.message));
    const endpoint = (path, version = 1) => {
      const url = new URL(path, root);
      url.searchParams.set("catalog", String(version));
      return url.toString();
    };
    const data = async (path, version) => (await page.request.get(endpoint(path, version))).json();
    const post = async (path, payload, version) => {
      const response = await page.request.post(endpoint(path, version), {data: payload});
      assert(response.ok(), await response.text());
      return response.json();
    };
    const cards = await data("/api/cards");
    const board = (await data("/api/boards"))[0];
    const card = cards.find(entry => entry.type === "postac" && entry.pawn_id);
    const pawn = cards.find(entry => entry.id === card.pawn_id);
    const pawnBack = cards.find(entry => entry.id === pawn.back_id);
    const back = cards.find(entry => entry.id === card.back_id);
    const mechanics = await data(`/api/mechanics?scope=cards&id=${encodeURIComponent(card.id)}`);
    const [mechanicId, definition] = Object.entries(mechanics.definitions)[0];
    const [conditionId, condition] = Object.entries(mechanics.conditions)[0];
    const previous = (await data("/api/opponent-groups")).groups;
    const added = await post("/api/opponent-groups", {previous, groups: {
      ...previous, group_snapshot_check: {name: "Grupa próby tożsamości", cards: []}
    }});
    const group = added.groups.group_snapshot_check;
    const uuids = [...cards, ...(await data("/api/boards")).flatMap(item => [item, ...item.fields]),
      ...Object.values(mechanics.definitions), ...Object.values(mechanics.conditions),
      ...Object.values(added.groups)].map(entry => entry.uuid);
    assert.equal(new Set(uuids).size, uuids.length);
    assert(uuids.every(uuid => /^[0-9a-f-]{36}$/.test(uuid)));
    await page.goto(new URL("/?catalog=1", root).toString());

    async function search(uuid, open = true) {
      await page.getByRole("button", {name: "Szukaj UUID"}).click();
      await page.locator("#uuid-query").fill(uuid);
      await page.locator("#uuid-form").getByRole("button", {name: "Szukaj", exact: true}).click();
      await page.locator("#uuid-result").waitFor();
      assert.equal(await page.locator("#uuid-found code").textContent(), uuid);
      await page.locator("#uuid-found").getByRole("button", {name: "Kopiuj UUID"}).click();
      assert.equal(await page.evaluate(() => navigator.clipboard.readText()), uuid);
      if (open) await page.locator("#uuid-open").click();
      else await page.locator("#uuid-close").click();
    }

    await search(card.uuid);
    await page.locator("#card-uuid code").waitFor();
    assert.equal(await page.locator("#card-uuid code").textContent(), card.uuid);
    await page.locator("#card-uuid").getByRole("button", {name: "Kopiuj UUID"}).click();
    assert.equal(await page.evaluate(() => navigator.clipboard.readText()), card.uuid);
    await search(pawn.uuid);
    await page.locator('.gallery [data-role="pawn-front"] code').waitFor();
    assert.equal(await page.locator('.gallery [data-role="pawn-front"] code').textContent(), pawn.uuid);
    await search(pawnBack.uuid);
    assert.equal(await page.locator('.gallery [data-role="pawn-back"] code').textContent(), pawnBack.uuid);
    await search(back.uuid);
    await page.locator(`.gallery [data-role="back"] code:text-is("${back.uuid}")`).waitFor();
    await search(board.uuid);
    await page.locator("#board-uuid code").waitFor();
    assert.equal(await page.locator("#board-uuid code").textContent(), board.uuid);
    await search(board.fields[0].uuid);
    await page.locator("#field-uuid code").waitFor();
    assert.equal(await page.locator("#field-uuid code").textContent(), board.fields[0].uuid);
    await search(definition.uuid, false);
    await search(condition.uuid, false);
    await search(group.uuid);
    await page.locator("#group-uuid code").waitFor();
    assert.equal(await page.locator("#group-uuid code").textContent(), group.uuid);

    const copy = await post("/api/catalog-copy", {});
    const copied = (await data("/api/opponent-groups", copy.id)).groups;
    assert.equal(copied.group_snapshot_check.uuid, group.uuid);
    const changed = await post("/api/opponent-groups", {previous: copied,
      groups: {...copied, group_snapshot_check: {...group, name: "Grupa po zmianie"}}}, copy.id);
    assert.equal(changed.groups.group_snapshot_check.uuid, group.uuid);
    const found = await data(`/api/definition?uuid=${group.uuid}`, copy.id);
    assert.equal(found.name, "Grupa po zmianie");
    assert.equal((await data(`/api/definition?uuid=${group.uuid}`)).name, group.name);
    await page.goto(endpoint("/", copy.id));
    const publication = page.waitForResponse(response =>
      new URL(response.url()).pathname === "/api/catalog-export" && response.request().method() === "POST");
    await page.getByRole("button", {name: "Eksportuj do Godota"}).click();
    assert((await publication).ok());
    if (process.argv[3]) {
      const exported = JSON.parse(fs.readFileSync(process.argv[3], "utf8"));
      assert.equal(exported.catalogVersion, copy.id);
      assert.equal(exported.definitionUuids.opponentGroups.group_snapshot_check, group.uuid);
      assert.equal(exported.definitionUuids.mechanics[mechanicId], definition.uuid);
      assert.equal(exported.definitionUuids.conditions[conditionId], condition.uuid);
    }
    assert.deepEqual(errors, []);
    console.log("EDITOR_UUID_CHECKS_OK");
  } finally {
    await browser.close();
  }
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
