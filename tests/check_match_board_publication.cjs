// Run against the editor serving a disposable catalog.
const assert = require("node:assert/strict");
const fs = require("node:fs");
const {chromium} = require("playwright");

async function run(base, publication) {
  const browser = await chromium.launch();
  try {
    const page = await browser.newPage();
    const getBoards = async () => (await page.request.get(base + "/api/boards?catalog=1")).json();
    const initial = await getBoards();
    const board = initial.find(entry => entry.rings?.length > 0);
    assert.ok(board);
    const area = board.rings.find(ring => board.fields.some(field => field.area === ring && field.review_status === "approved"));
    const areaName = board.areas[area];
    const invalid = await page.request.post(base + "/api/board-rings?catalog=1", {
      data: {id: board.id, rings: ["missing"], previous_rings: board.rings},
    });
    assert.equal(invalid.status(), 400);
    await page.goto(base + "/?catalog=1");
    await page.getByRole("button", {name: "Plansze", exact: true}).click();
    await page.locator("#board-choice").selectOption(board.id);
    const opener = page.getByRole("button", {name: "Kręgi planszy"});
    await opener.focus();
    await opener.press("Enter");
    await page.getByRole("checkbox", {name: areaName, exact: true}).uncheck();
    const saved = page.waitForResponse(response => response.url().includes("/api/board-rings") &&
      response.request().method() === "POST");
    await page.getByRole("button", {name: "Zapisz kręgi"}).click();
    assert.ok((await saved).ok());
    await page.getByRole("dialog").waitFor({state: "hidden"});
    assert.equal(await opener.evaluate(button => document.activeElement === button), true);
    assert.ok(!(await getBoards()).find(entry => entry.id === board.id).rings.includes(area));
    const exported = page.waitForResponse(response => response.url().includes("/api/catalog-export"));
    await page.getByRole("button", {name: "Eksportuj do Godota", exact: true}).click();
    assert.ok((await exported).ok());
    const {setup} = JSON.parse(fs.readFileSync(publication, "utf8"));
    const published = setup.boards.find(entry => entry.id === board.id);
    assert.ok(published && !published.rings.includes(area));
    const field = board.fields.find(entry => entry.area === area && entry.review_status === "approved");
    const runtime = setup.spaces.find(entry => entry.id === field.id);
    assert.deepEqual(runtime.polygon, field.polygon.map(([x, y]) => ({x: x / published.width, y: y / published.height})));
    assert.deepEqual(runtime.pawn, {x: field.pawn[0] / published.width, y: field.pawn[1] / published.height});
    assert.equal(runtime.description, field.text);
    console.log("MATCH_BOARD_PUBLICATION_OK");
  } finally {
    await browser.close();
  }
}
run(process.argv[2], process.argv[3]).catch(error => { console.error(error); process.exitCode = 1; });
