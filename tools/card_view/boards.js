import { request, versionUrl } from "/versions.js";
import { createBoardEditor } from "/board_edit.js";
import { showMechanics } from "/mechanics.js";
import { showUuid } from "/identity.js";

const $ = (id) => document.getElementById(id);
const state = {boards: new Map(), fields: new Map(), board: null, field: null, loading: false, saving: false};
const reviews = {pending: "Do weryfikacji", approved: "Zatwierdzone", invalid: "Błędne"};
const review = (field) => field.review_status ?? "pending";
const directions = {north: "północ", south: "południe", east: "wschód", west: "zachód"};
const opposite = {north: "south", south: "north", east: "west", west: "east"};
const encode = encodeURIComponent;
const endpoint = (route, entry) => versionUrl(`${route}?id=${encode(entry.id)}`);


export async function loadBoards(fieldId, boardId) {
  if (state.boards.has(boardId)) selectBoard(boardId);
  if (state.boards.size && fieldId) openField(fieldId);
  if (state.boards.size || state.loading) return;

  state.loading = true;
  $("board-message").textContent = "Wczytywanie plansz…";
  try {
    const boards = await request("/api/boards");
    for (const board of boards) {
      state.boards.set(board.id, board);
      for (const field of board.fields) state.fields.set(field.id, field);
      $("board-choice").add(new Option(board.name, board.id));
    }
    if (!boards.length) throw new Error("Katalog plansz jest pusty.");
    selectBoard(state.boards.has(boardId) ? boardId : boards[0].id);
    if (fieldId) openField(fieldId);
    $("board-message").textContent = "";
    $("board-content").hidden = false;
  } catch (error) {
    $("board-message").textContent = error.message;
  } finally {
    state.loading = false;
  }
}

function openField(id) {
  if (!state.fields.has(id)) return;
  selectBoard([...state.boards.values()].find(board => board.fields.some(field => field.id === id)).id);
  selectField(id);
}

function positionTarget(button, polygon, width, height) {
  const xs = polygon.map(([x]) => x);
  const ys = polygon.map(([, y]) => y);
  const left = Math.min(...xs);
  const top = Math.min(...ys);
  const spanX = Math.max(...xs) - left;
  const spanY = Math.max(...ys) - top;
  button.style.left = `${left / width * 100}%`;
  button.style.top = `${top / height * 100}%`;
  button.style.width = `${spanX / width * 100}%`;
  button.style.height = `${spanY / height * 100}%`;
  const points = polygon.map(([x, y]) => `${(x - left) / spanX * 100}% ${(y - top) / spanY * 100}%`);
  button.style.clipPath = `polygon(${points.join(",")})`;
}

function selectBoard(id) {
  const board = state.boards.get(id);
  state.board = board;
  $("board-choice").value = id;
  showUuid($("board-uuid"), board.uuid);
  const select = $("field-choice");
  select.replaceChildren(new Option("Wybierz pole", ""));
  const [width, height] = board.size;
  $("board-overlay").setAttribute("viewBox", `0 0 ${width} ${height}`);
  const image = $("board-image");
  image.width = width;
  image.height = height;
  image.alt = `Plansza „${board.name}”`;
  image.src = endpoint("/board-art", board);
  $("board-source").href = endpoint("/board-source", board) + `#page=${board.source.page}`;
  $("board-map").style.setProperty("--map-width", `calc(78dvh * ${width / height})`);
  const targets = document.createDocumentFragment();
  for (const field of board.fields) {
    select.add(new Option(field.name, field.id));
    const target = document.createElement("button");
    target.type = "button";
    target.className = "board-target";
    target.dataset.field = field.id;
    target.title = field.name;
    target.setAttribute("aria-label", field.name);
    target.setAttribute("aria-pressed", "false");
    positionTarget(target, field.polygon, width, height);
    targets.append(target);
  }
  $("board-outlines").replaceChildren(targets);
  selectField("");
}

const editor = createBoardEditor({
  state, request,
  onSave(field, geometryChanged) {
    if (geometryChanged) {
      const target = [...$("board-outlines").children].find((button) => button.dataset.field === field.id);
      positionTarget(target, field.polygon, ...state.board.size);
      updatePawn(field);
      const preview = endpoint("/field-art", field) + `&version=${Date.now()}`;
      $("field-preview").href = preview;
      $("field-image").src = preview;
    }
    renderLinks(field);
  },
});

function updatePawn(field) {
  const [width, height] = state.board.size;
  $("board-pawn").style.left = `${field.pawn[0] / width * 100}%`;
  $("board-pawn").style.top = `${field.pawn[1] / height * 100}%`;
}

function selectField(id) {
  editor.highlight();
  const field = state.fields.get(id);
  state.field = field;
  $("field-choice").value = id;
  $("field-details").hidden = !field;
  $("board-pawn").hidden = !field;
  for (const button of $("board-outlines").children) {
    button.setAttribute("aria-pressed", String(button.dataset.field === id));
  }
  if (!field) return;

  $("board-edit-message").textContent = "";
  updatePawn(field);
  $("field-area").textContent = state.board.areas[field.area];
  $("field-title").textContent = field.name;
  $("field-review-message").textContent = "";
  renderReview();
  $("field-preview").href = endpoint("/field-art", field);
  $("field-image").src = $("field-preview").href;
  $("field-image").alt = `Wycinek pola „${field.name}”`;
  $("field-name").value = field.name;
  $("field-text").value = field.text;
  showMechanics($("field-mechanics"), "fields", field, request);
  $("field-id").textContent = field.id;
  showUuid($("field-uuid"), field.uuid);
  $("field-save-status").textContent = "";
  $("field-ocr-panel").open = false;
  $("field-ocr").textContent = "";
  renderRules(field);
  renderLinks(field);
}

function renderRules(field) {
  const rules = field.rules ?? [];
  $("field-rules").hidden = !rules.length;
  $("field-rule-list").replaceChildren(...rules.map((rule, index) => {
    const item = document.createElement("li");
    const source = document.createElement("a");
    source.href = endpoint("/field-rule", field) + `&index=${index}#page=${rule.page}`;
    source.target = "_blank";
    source.rel = "noopener";
    source.textContent = `${rule.section} · strona ${rule.page} ↗`;
    item.append(source);
    return item;
  }));
}

function renderLinks(field) {
  const items = [];
  for (const link of state.board.links) {
    const next = link.start === field.id ? link.end : link.two_way && link.end === field.id ? link.start : null;
    if (!next) continue;

    const target = state.fields.get(next);
    const item = document.createElement("li");
    const button = document.createElement("button");
    button.type = "button";
    button.textContent = target.name;
    button.dataset.field = target.id;
    const highlight = () => editor.highlight(target.id, link.two_way ? "both" : "out");
    item.addEventListener("pointerenter", highlight);
    item.addEventListener("pointerleave", () => {
      if (!button.matches(":focus-visible")) editor.highlight();
    });
    button.addEventListener("focus", highlight);
    button.addEventListener("blur", () => {
      if (!item.matches(":hover")) editor.highlight();
    });
    item.append(button);
    const reverse = link.start !== field.id;
    const heading = reverse ? link.reverse_direction ?? opposite[link.direction] : link.direction;
    const roll = reverse ? link.reverse_roll : link.roll;
    const details = [directions[heading], roll && `Rzut ${roll}`, link.kind === "wrap" && "Przez brzeg", link.condition];
    if (details.some(Boolean)) {
      const detail = document.createElement("p");
      detail.textContent = details.filter(Boolean).join(" · ");
      item.append(detail);
    }
    items.push(item);
  }
  $("field-links").replaceChildren(...items);
  $("field-no-moves").hidden = items.length > 0;
}

function renderReview() {
  $("field-save").disabled = state.saving;
  if (!state.field) return;

  const status = review(state.field);
  $("field-status").textContent = reviews[status];
  $("field-status").dataset.review = status;
  for (const button of $("field-review-actions").children) {
    button.hidden = button.dataset.review === status;
    button.disabled = state.saving;
  }
}

$("field-review-actions").addEventListener("click", async (event) => {
  const status = event.target.closest("button")?.dataset.review;
  const field = state.field;
  if (!status || !field || state.saving) return;

  state.saving = true;
  renderReview();
  $("field-review-message").textContent = "Zapisywanie…";
  try {
    const saved = await request("/api/field-review", {
      method: "POST", headers: {"Content-Type": "application/json"},
      body: JSON.stringify({id: field.id, review_status: status, previous_status: review(field)}),
    });
    field.review_status = saved.review_status;
    if (state.field === field) $("field-review-message").textContent = "Zapisano status.";
  } catch (error) {
    if (state.field === field) $("field-review-message").textContent = error.message;
  } finally {
    state.saving = false;
    renderReview();
  }
});

$("show-cards").addEventListener("click", () => {
  if (!editor.active) editor.highlight();
});
$("board-choice").addEventListener("change", (event) => selectBoard(event.target.value));
$("field-choice").addEventListener("change", (event) => selectField(event.target.value));
for (const id of ["board-outlines", "field-links"]) {
  $(id).addEventListener("click", (event) => {
    const button = event.target.closest("button[data-field]");
    if (button && !editor.selectTarget(button.dataset.field)) selectField(button.dataset.field);
  });
}

$("field-ocr-panel").addEventListener("toggle", async () => {
  if (!$("field-ocr-panel").open || !state.field) return;
  const field = state.field;
  $("field-ocr").textContent = "Wczytywanie…";
  try {
    const data = await request(endpoint("/api/field-ocr", field));
    if (state.field?.id === field.id) {
      $("field-ocr").textContent = data.body?.text ?? "Surowy odczyt jest niedostępny w tym środowisku.";
    }
  } catch (error) {
    if (state.field?.id === field.id) $("field-ocr").textContent = error.message;
  }
});

$("field-editor").addEventListener("submit", async (event) => {
  event.preventDefault();
  if (state.saving || !state.field || editor.active) return;
  const field = state.field;
  state.saving = true;
  renderReview();
  $("field-save-status").textContent = "Zapisywanie…";
  try {
    const saved = await request("/api/fields", {
      method: "POST", headers: {"Content-Type": "application/json"},
      body: JSON.stringify({
        id: field.id, name: $("field-name").value, text: $("field-text").value,
        previous_name: field.name, previous_text: field.text,
      }),
    });
    Object.assign(field, saved);
    if (state.board.id === field.id.split(".")[0]) {
      const option = [...$("field-choice").options].find((entry) => entry.value === field.id);
      option.textContent = field.name;
      const target = [...$("board-outlines").children].find((entry) => entry.dataset.field === field.id);
      target.title = field.name;
      target.setAttribute("aria-label", field.name);
    }
    if (state.field?.id === field.id) {
      $("field-name").value = field.name;
      showMechanics($("field-mechanics"), "fields", field, request);
      $("field-title").textContent = field.name;
      $("field-image").alt = `Wycinek pola „${field.name}”`;
      $("field-save-status").textContent = "Zapisano.";
    }
  } catch (error) {
    if (state.field?.id === field.id) $("field-save-status").textContent = error.message;
  } finally {
    state.saving = false;
    renderReview();
  }
});


const ringsDialog = $("board-rings-dialog");
$("board-rings").addEventListener("click", () => {
  const board = state.board;
  if (!board) return;
  const ordered = new Set([...(board.rings ?? []), ...Object.keys(board.areas)]);
  $("board-rings-options").replaceChildren(...Array.from(ordered, (id) => {
    const row = document.createElement("p");
    const label = document.createElement("label");
    const box = document.createElement("input");
    box.type = "checkbox";
    box.value = id;
    box.checked = (board.rings ?? []).includes(id);
    label.append(box, " ", board.areas[id]);
    row.append(label);
    return row;
  }));
  $("board-rings-message").textContent = "";
  ringsDialog.showModal();
});
$("board-rings-cancel").addEventListener("click", () => ringsDialog.close());
ringsDialog.addEventListener("close", () => $("board-rings").focus());
$("board-rings-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  const board = state.board;
  const save = $("board-rings-save");
  save.disabled = true;
  try {
    const rings = Array.from($("board-rings-options").querySelectorAll("input:checked"), (box) => box.value);
    const response = await request("/api/board-rings", {
      method: "POST", headers: {"Content-Type": "application/json"},
      body: JSON.stringify({id: board.id, rings, previous_rings: board.rings ?? []}),
    });
    board.rings = response.rings;
    ringsDialog.close();
  } catch (error) {
    $("board-rings-message").textContent = error.message;
  } finally {
    save.disabled = false;
  }
});
