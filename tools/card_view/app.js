import { mountUuidSearch, showUuid, uuidControls } from "/identity.js";
import { setIcon } from "/icons.js";
import { catalog, request, versionUrl } from "/versions.js";
import { showMechanics } from "/mechanics.js";
import { filterKeys, mountBulkBacks } from "/bulk_backs.js";
import { mountOpponentGroups } from "/opponent_groups.js";

const $ = (id) => document.getElementById(id);

const sets = {
  podstawka: "Podstawka", grod: "Gród", jaskinia: "Jaskinia",
  labirynt_magow: "Labirynt Magów", krypta_upiorow: "Krypta Upiorów", magia: "Magia",
};
const kinds = {
  postac: "Postać", pion: "Pion postaci", zdarzenie: "Zdarzenie", zaklecie: "Zaklęcie",
  wyposazenie: "Wyposażenie", grod: "Karta Grodu", jaskinia: "Karta Jaskini",
  krypta: "Karta Krypty", labirynt: "Karta Labiryntu", upior: "Upiór",
  kredyt: "Kredyt", charakter: "Charakter", kamien: "Kamień", specjalna: "Karta specjalna",
  wyjety: "Wyjęty spod prawa", zakonczenie: "Alternatywne zakończenie",
};
const subtypes = {
  spotkanie: "Spotkanie", miejsce: "Miejsce", nieznajomy: "Nieznajomy",
  przyjaciel: "Przyjaciel", przedmiot: "Przedmiot", przedmiot_magiczny: "Przedmiot magiczny",
  wrog: "Wróg", wrog_bestia: "Wróg – Bestia", wrog_demon: "Wróg – Demon",
  nieoznaczony: "Brak podtypu na skanie",
};
const encounterTypes = ["zdarzenie", "grod", "jaskinia", "krypta", "labirynt"];
const natureLabels = {dobra: "Dobra", zla: "Zła", chaotyczna: "Chaotyczna", dowolna: "Dowolna"};
const statLabels = {miecz: "Miecz", magia: "Magia"};
const roman = ["I", "II", "III", "IV", "V", "VI"];
const editKeys = ["name", "text", "set", "type", "subtype", "miecz", "magia", "natura", "mgr_field_id",
  "resolution_order", "combat_stat", "combat_strength"];
const numberKeys = ["miecz", "magia", "resolution_order", "combat_strength"];
const control = (key) => $(["name", "text"].includes(key) ? key : `edit-${key}`);
const detailsValues = (card) => Object.fromEntries(editKeys.map((key) => [key, card[key] ?? null]));
const boardOptions = new Map();
let boardRequest;
const sourceLabel = (value) => sets[value] || value;
const typeLabel = (value) => kinds[value] || value;
const subtypeLabel = (value) => subtypes[value] || value;
const classification = (card) => [typeLabel(card.type), subtypeLabel(card.subtype)].filter(Boolean).join(" · ");
const normalize = (value) => value.toLocaleLowerCase("pl").replaceAll("ł", "l")
  .normalize("NFD").replace(/\p{Diacritic}/gu, "");
const endpoint = (route, card) => versionUrl(`${route}?id=${encodeURIComponent(card.id)}`);
const reviews = {pending: "Do weryfikacji", approved: "Zatwierdzona", invalid: "Błędna"};
const review = (card) => card.review_status ??
  (!card.back_id || card.subtype === "nieoznaczony" ? "invalid" : "pending");
const isCard = (card) => card?.face === "awers" && card.type !== "pion";
const elements = ["query", "set", "category", "subtype", "review-filter", "count", "results", "initial",
  "details", "metadata", "card-title", "status", "art-view", "sheet-view", "gallery", "side-template",
  "editor", "name", "text", "save", "save-status", "ocr-panel", "ocr", "record-id", "review-actions",
  "review-message"];
const ui = Object.fromEntries(elements.map((id) => [id, $(id)]));
const state = { cards: new Map(), selected: null, view: "art", saving: false, page: "cards" };
const sort = new Intl.Collator("pl");


function addOptions(select, labels, empty) {
  if (empty) select.add(new Option(empty, ""));
  for (const [id, name] of Object.entries(labels)) select.add(new Option(name, id));
}

addOptions(control("set"), sets);
addOptions(control("type"), Object.fromEntries(Object.entries(kinds).filter(([id]) => id !== "pion")));
addOptions(control("subtype"), subtypes, "Brak podtypu");
addOptions(control("natura"), natureLabels, "Nieustalona");
addOptions(control("combat_stat"), statLabels, "Nieustalona");
control("resolution_order").add(new Option("Nieustalona", ""));
roman.forEach((label, index) => control("resolution_order").add(new Option(label, index + 1)));
control("mgr_field_id").add(new Option("Nieustalone", ""));

function loadBoardOptions() {
  if (boardRequest) return boardRequest;
  const select = control("mgr_field_id");
  select.disabled = true;
  boardRequest = request("/api/boards").then((boards) => {
    for (const board of boards) {
      const group = document.createElement("optgroup");
      group.label = board.name;
      const ordered = [...board.fields].sort((a, b) => sort.compare(a.name, b.name));
      for (const field of ordered) {
        const sameName = ordered.filter((other) => other.name === field.name);
        const direction = field.id.split("_").at(-1);
        const suffix = {polnoc: "północ", poludnie: "południe", wschod: "wschód", zachod: "zachód"}[direction];
        const label = sameName.length > 1 ? `${field.name} · ${suffix || board.areas[field.area]}` : field.name;
        boardOptions.set(field.id, label);
        group.append(new Option(label, field.id));
      }
      select.append(group);
    }
    select.disabled = false;
  }).catch(() => {
    boardRequest = null;
    if (control("type").value === "postac") $("save-status").textContent = "Nie udało się wczytać listy pól plansz.";
  });
  return boardRequest;
}

function updateMgrLink() {
  const id = control("mgr_field_id").value;
  const link = $("mgr-link");
  link.hidden = !id;
  link.href = id ? versionUrl(`/?field=${encodeURIComponent(id)}`) : "";
  if (id) link.textContent = `Pokaż pole „${boardOptions.get(id)}” na planszy ↗`;
}

function editVisibility() {
  const kind = control("type").value;
  const character = kind === "postac";
  const encounter = encounterTypes.includes(kind);
  const enemy = encounter && control("subtype").value.startsWith("wrog");
  const alignment = kind === "charakter";
  $("edit-subtype-row").hidden = !encounter;
  $("character-fields").hidden = $("character-fields").disabled = !character;
  $("encounter-fields").hidden = $("encounter-fields").disabled = !encounter;
  $("enemy-fields").hidden = !enemy;
  for (const key of ["combat_stat", "combat_strength"]) control(key).disabled = !enemy;
  $("description-row").hidden = alignment;
  control("name").readOnly = alignment;
  if (alignment) control("name").value = "Charakter";
}

function showEditor(card) {
  for (const key of editKeys) control(key).value = card[key] ?? "";
  $("order-note").hidden = card.resolution_order_source !== "subtype";
  const mgr = $("mgr-ocr");
  mgr.hidden = !card.mgr_ocr || Boolean(card.mgr_field_id);
  mgr.textContent = card.mgr_ocr ? `MGR z OCR: ${card.mgr_ocr}` : "";
  editVisibility();
  updateMgrLink();
  if (card.type === "postac") {
    loadBoardOptions().then(() => {
      if (card.id === state.selected?.id && !control("mgr_field_id").value) {
        control("mgr_field_id").value = state.selected.mgr_field_id ?? "";
        updateMgrLink();
      }
    });
  }
}

control("type").addEventListener("change", () => {
  if (control("name").readOnly) control("name").value = state.selected.name;
  editVisibility();
  if (control("type").value === "postac") loadBoardOptions();
});
control("subtype").addEventListener("change", editVisibility);
control("resolution_order").addEventListener("change", () => { $("order-note").hidden = true; });
control("mgr_field_id").addEventListener("change", updateMgrLink);

function frontCards() {
  return [...state.cards.values()].filter(isCard);
}

function fillOptions(select, values, renderLabel) {
  const current = select.value;
  select.options.length = 1;
  const codes = [...new Set(values.filter(Boolean))];
  codes.sort((first, second) => sort.compare(renderLabel(first), renderLabel(second)));
  for (const code of codes) select.add(new Option(renderLabel(code), code));
  select.value = codes.includes(current) ? current : "";
  select.closest(".conditional-filter").hidden = !codes.length;
}


function filteredCards(fronts, filters) {
  const query = normalize(filters.query.value.trim());
  const inSet = fronts.filter((card) => !filters.set.value || card.set === filters.set.value);
  fillOptions(filters.category, inSet.map((card) => card.type), typeLabel);
  const matches = inSet.filter((card) =>
    (!filters.category.value || card.type === filters.category.value) &&
    (!filters["review-filter"].value || review(card) === filters["review-filter"].value) &&
    (!query || normalize(`${card.name} ${classification(card)} ${card.text || ""}`).includes(query)));
  fillOptions(filters.subtype, matches.map((card) => card.subtype)
    .filter((value) => value !== "nieoznaczony"), subtypeLabel);
  return matches.filter((card) => !filters.subtype.value || card.subtype === filters.subtype.value);
}

function cardListContent(card) {
  const image = document.createElement("img");
  image.src = artworkUrl("/thumb", card);
  image.alt = "";
  image.loading = "lazy";
  const label = document.createElement("span");
  const name = document.createElement("strong");
  name.textContent = card.name;
  const set = document.createElement("small");
  set.textContent = [sourceLabel(card.set), classification(card), card.variant].filter(Boolean).join(" · ");
  const badge = document.createElement("span");
  const status = review(card);
  badge.className = "choice-status";
  badge.dataset.review = status;
  badge.title = reviews[status];
  badge.role = "img";
  badge.setAttribute("aria-label", reviews[status]);
  label.append(name, set);
  return [image, label, badge];
}

function cardSelectionTile(card) {
  const item = document.createElement("li");
  const row = document.createElement("label");
  row.className = "bulk-card";
  const check = document.createElement("input");
  check.type = "checkbox";
  check.dataset.id = card.id;
  const [image, description, status] = cardListContent(card);
  const art = document.createElement("span");
  art.className = "bulk-card-art";
  art.append(image, status);
  row.append(check, art, description);
  item.append(row);
  return item;
}

function renderList(selectVisible = false, center = false) {
  const fronts = frontCards();
  const visible = filteredCards(fronts, ui);
  visible.sort((first, second) => sort.compare(first.name, second.name));
  const fragment = document.createDocumentFragment();
  for (const card of visible) {
    const item = document.createElement("li");
    const button = document.createElement("button");
    button.className = "card-choice";
    button.type = "button";
    button.setAttribute("aria-current", String(state.selected?.id === card.id));
    button.dataset.id = card.id;
    button.append(...cardListContent(card));
    button.addEventListener("click", () => showCard(card));
    item.append(button);
    fragment.append(item);
  }
  ui.results.replaceChildren(fragment);
  ui.count.textContent = `${visible.length} z ${fronts.length}`;
  if (selectVisible && !visible.some((card) => card.id === state.selected?.id)) {
    showCard(visible[0] || null);
  }
  if (center) ui.results.querySelector('[aria-current="true"]')?.scrollIntoView({block: "nearest"});
}

$("jump-to-card-data").addEventListener("click", () => {
  const heading = $("card-data-heading");
  heading.focus();
  heading.scrollIntoView({block: "start"});
});

function showCard(card) {
  if (state.saving) return;
  state.selected = card;
  ui.details.hidden = !card;
  ui.initial.hidden = Boolean(card);
  ui.initial.textContent = "Brak kart pasujących do filtrów.";
  for (const button of ui.results.querySelectorAll("button")) {
    button.setAttribute("aria-current", String(button.dataset.id === card?.id));
  }
  if (!card) return;
  if (state.page === "cards" && location.hash !== `#${card.id}`) {
    history.pushState(null, "", versionUrl(`/#${card.id}`));
  }
  const kind = document.createElement("span");
  kind.className = "classification";
  kind.textContent = classification(card);
  ui.metadata.replaceChildren(sourceLabel(card.set) + " · ", kind);
  if (card.variant) ui.metadata.append(" · " + card.variant);
  ui["card-title"].textContent = card.name;
  showEditor(card);
  showMechanics($("card-mechanics"), "cards", card, request);
  $("art-status").textContent = "";
  renderReview(card);
  ui["review-message"].textContent = "";
  ui["record-id"].textContent = card.id;
  showUuid($("card-uuid"), card.uuid);
  ui["save-status"].textContent = "";
  ui["ocr-panel"].open = false;
  ui.ocr.textContent = "";
  renderGallery();
}

function renderReview(card) {
  const status = review(card);
  ui.status.textContent = reviews[status];
  ui.status.dataset.review = status;
  for (const button of ui["review-actions"].querySelectorAll("button")) {
    button.hidden = button.dataset.review === status;
    button.disabled = state.saving;
  }
}

function setSaving(isSaving) {
  state.saving = isSaving;
  ui.save.disabled = isSaving;
  bulkBacks.updateControls();
  for (const button of ui.gallery.querySelectorAll(".pick-art")) {
    button.disabled = isSaving || button.dataset.unavailable === "true";
  }
  if (state.selected) renderReview(state.selected);
}

function renderGallery() {
  const front = state.selected;
  if (!front) return;
  const isCharacter = front.type === "postac";
  const sides = [
    ["front", "Awers", front],
    ["back", "Rewers", state.cards.get(front.back_id)],
  ];
  if (isCharacter) {
    const pawn = state.cards.get(front.pawn_id);
    sides.push(
      ["pawn-front", "Pionek – awers", pawn],
      ["pawn-back", "Pionek – rewers", state.cards.get(pawn?.back_id)],
    );
  }
  ui.details.dataset.character = String(isCharacter);
  ui.gallery.dataset.pawn = String(isCharacter);
  for (const view of ["art", "sheet"]) {
    ui[`${view}-view`].setAttribute("aria-pressed", String(view === state.view));
  }
  ui.gallery.replaceChildren(...sides.map(([role, label, card]) => sidePanel(role, label, card, front.name)));
}

function sidePanel(role, label, card, name) {
  const panel = ui["side-template"].content.firstElementChild.cloneNode(true);
  panel.dataset.role = role;
  panel.querySelector("figcaption").textContent = label;
  const art = panel.querySelector(".art-link");
  const sheet = panel.querySelector(".sheet");
  const infoArea = panel.querySelector(".origin");
  art.hidden = !card || state.view !== "art";
  sheet.hidden = !card?.source || state.view !== "sheet";
  infoArea.hidden = !card;
  if (card?.uuid && role !== "front") panel.append(uuidControls(card.uuid));
  if (card?.id === new URLSearchParams(location.search).get("record")) {
    panel.tabIndex = -1;
    requestAnimationFrame(() => panel.focus());
  }
  const pick = panel.querySelector(".pick-art");
  const file = panel.querySelector(".art-file");
  setIcon(pick, card ? "upload" : "add", `${card ? "Podmień grafikę" : "Dodaj grafikę"} · ${label}`);
  pick.dataset.unavailable = String(role === "pawn-back" && !state.selected.pawn_id);
  pick.disabled = state.saving || pick.dataset.unavailable === "true";
  if (pick.disabled && !state.saving) pick.dataset.tooltip = "Najpierw dodaj awers pionka";
  pick.addEventListener("click", () => file.click());
  file.addEventListener("change", () => {
    if (file.files.length) saveArtwork(file.files[0], role, card);
    file.value = "";
  });
  if (!card || (!card.source && state.view === "sheet")) {
    const missing = panel.querySelector(".missing");
    missing.textContent = card ? "Grafika dodana z pliku" :
      (role.startsWith("pawn") ? "Brak grafiki pionka" : "Brak powiązanego rewersu");
    missing.hidden = false;
    return panel;
  }
  const info = card.source ?? {};
  const sourceLink = panel.querySelector(".source-link");
  sourceLink.hidden = !card.source;
  sourceLink.href = endpoint("/source", card) + (info.page ? `#page=${info.page}` : "");
  sourceLink.setAttribute("aria-label", `Oryginalny skan: ${label}, ${name}`);
  panel.querySelector(".crop-meta").textContent = [
    info.page ? `str. ${info.page}` : "",
    info.row ? `rząd ${info.row}, kol. ${info.column}` : "",
    state.view === "sheet" && info.box ? `${info.box[2]} × ${info.box[3]} px` : "",
    card.uploaded_art ? "Własna grafika" : "",
    card.copies?.length ? `${1 + card.copies.length} egz. w skanach` : "",
  ].filter(Boolean).join(" · ");
  if (state.view === "sheet") {
    const image = sheet.querySelector("img");
    const outline = sheet.querySelector(".crop-outline");
    image.src = endpoint("/sheet", card);
    image.alt = `Arkusz źródłowy: ${label}, ${name}`;
    outline.hidden = !info.box || !info.size;
    if (info.box && info.size) {
      const [width, height] = info.size;
      const [x, y, w, h] = info.box;
      Object.assign(outline.style, {
        left: `${x / width * 100}%`, top: `${y / height * 100}%`,
        width: `${w / width * 100}%`, height: `${h / height * 100}%`,
      });
    }
  } else {
    const image = art.querySelector("img");
    image.addEventListener("error", () => {
      art.hidden = true;
      const missing = panel.querySelector(".missing");
      missing.textContent = "Pliku grafiki brakuje lub nie da się go otworzyć.";
      missing.hidden = false;
      pick.textContent = "Dodaj grafikę";
    });
    image.src = artworkUrl("/art", card);
    image.alt = `${label}: ${name}`;
    art.href = image.src;
  }
  return panel;
}

function artworkUrl(route, card) {
  return endpoint(route, card) + (card.uploaded_art ? `&v=${card.uploaded_art.sha256}` : "");
}

function receiveArtwork(updated) {
  for (const card of updated) state.cards.set(card.id, card);
  if (state.selected) state.selected = state.cards.get(state.selected.id);
  renderGallery();
  renderList();
}

async function saveArtwork(file, role, previous) {
  if (state.saving) return;
  setSaving(true);
  $("art-status").textContent = "Zapisywanie grafiki…";
  const params = new URLSearchParams({id: state.selected.id, role, filename: file.name});
  if (previous) params.set("previous", previous.image);
  try {
    const updated = await request(`/api/card-art?${params}`, {
      method: "POST", headers: {"Content-Type": "application/octet-stream"}, body: file,
    });
    receiveArtwork(updated);
    $("art-status").textContent = "Zapisano grafikę.";
  } catch (error) {
    $("art-status").textContent = error.message;
  } finally {
    setSaving(false);
  }
}

const bulkBacks = mountBulkBacks({
  cards: (filters) => filteredCards(frontCards(), filters), findCard: (id) => state.cards.get(id),
  isDisabled: () => state.saving || !state.cards.size, isSaving: () => state.saving,
  setSaving, receiveArtwork, cardSelectionTile, artworkUrl,
});
const opponentGroups = mountOpponentGroups({
  findCard: (id) => state.cards.get(id), cardSelectionTile, sourceLabel, subtypeLabel, normalize,
});

for (const view of ["art", "sheet"]) {
  ui[`${view}-view`].addEventListener("click", () => {
    state.view = view;
    renderGallery();
  });
}
for (const key of filterKeys) {
  ui[key].addEventListener("input", () => renderList(true));
}
function validateApprovalFields(card) {
  const fields = card.type === "postac" ? ["miecz", "magia", "natura", "mgr_field_id"] :
    encounterTypes.includes(card.type) && card.subtype?.startsWith("wrog")
      ? ["resolution_order", "combat_stat", "combat_strength"] : [];
  const missing = fields.find(key => card[key] == null);
  if (!missing) return true;
  const input = control(missing);
  if (input.closest("[hidden]")) {
    ui["review-message"].textContent = "Zapisz uzupełnione dane karty przed zatwierdzeniem.";
  } else {
    input.setCustomValidity("Uzupełnij i zapisz to pole przed zatwierdzeniem.");
    input.reportValidity();
    input.setCustomValidity("");
  }
  return false;
}

ui["review-actions"].addEventListener("click", async (event) => {
  const status = event.target.closest("button")?.dataset.review;
  const card = state.selected;
  if (!status || !card || state.saving || status === "approved" && !validateApprovalFields(card)) return;
  setSaving(true);
  ui["review-message"].textContent = "Zapisywanie…";
  try {
    const updated = await request("/api/review", {
      method: "POST", headers: {"Content-Type": "application/json"},
      body: JSON.stringify({id: card.id, review_status: status, previous_status: review(card)}),
    });
    state.cards.set(updated.id, updated);
    state.selected = updated;
    setSaving(false);
    renderList();
    ui["review-message"].textContent = "Zapisano status.";
  } catch (error) {
    ui["review-message"].textContent = error.message;
  } finally {
    setSaving(false);
  }
});

ui.editor.addEventListener("submit", async (event) => {
  event.preventDefault();
  const card = state.selected;
  if (!card || state.saving) return;
  setSaving(true);
  ui["save-status"].textContent = "Zapisywanie…";
  try {
    const updated = await request("/api/cards", {
      method: "POST", headers: {"Content-Type": "application/json"},
      body: JSON.stringify({
        id: card.id, previous: detailsValues(card), values: Object.fromEntries(editKeys.map((key) => {
          const input = control(key);
          const value = input.disabled ? card[key] ?? "" : input.value;
          return [key, value === "" ? null : numberKeys.includes(key) ? Number(value) : value];
        })),
      }),
    });
    state.cards.set(updated.id, updated);
    setSaving(false);
    showCard(updated);
    renderList();
    ui["save-status"].textContent = "Zapisano w katalogu gry.";
  } catch (error) {
    ui["save-status"].textContent = error.message;
  } finally {
    setSaving(false);
  }
});
ui["ocr-panel"].addEventListener("toggle", async () => {
  const card = state.selected;
  if (!ui["ocr-panel"].open || !card) return;
  ui.ocr.textContent = "Wczytywanie…";
  try {
    const records = await request(endpoint("/api/ocr", card));
    if (card !== state.selected) return;
    ui.ocr.textContent = Object.entries(records).map(([type, record]) =>
      `${{title: "Nagłówek", body: "Opis", order: "Kolejność", character_info: "Natura i MGR", sword: "Miecz", magic: "Magia"}[type]} · ${record.ocr.engine}\n${record.text.trim()}`)
      .join("\n\n") || "Brak zapisanego odczytu.";
  } catch (error) {
    if (card === state.selected) ui.ocr.textContent = error.message;
  }
});

async function showCatalog(page, fieldId, boardId) {
  state.page = page;
  for (const name of ["cards", "boards", "backs", "groups"]) {
    $(`${name}-view`).hidden = page !== name;
    const tab = $(`show-${name}`);
    if (tab.tagName === "A") tab.setAttribute("aria-current", page === name ? "page" : "false");
    else tab.setAttribute("aria-pressed", String(page === name));
  }
  if (page === "backs" && state.cards.size) bulkBacks.render();
  if (page === "groups") void opponentGroups.open();
  if (page !== "boards") return;

  try {
    const {loadBoards} = await import("/boards.js");
    await loadBoards(fieldId, boardId);
  } catch (error) {
    $("board-message").textContent =
      "Nie udało się wczytać podglądu plansz. Uruchom ponownie serwer katalogu i odśwież stronę.";
    console.error(error);
  }
}

function openLocation() {
  const params = new URLSearchParams(location.search);
  const field = params.get("field");
  if (params.get("view") === "rewersy") return showCatalog("backs");
  if (params.get("view") === "grupy") return showCatalog("groups");
  if (params.get("view") === "plansze" || field) return showCatalog("boards", field, params.get("board"));
  showCatalog("cards");
  const card = state.cards.get(location.hash.slice(1));
  if (isCard(card) && card.id !== state.selected?.id) showCard(card);
}

function navigate(path) {
  path = versionUrl(path);
  if (`${location.pathname}${location.search}${location.hash}` === path) return;
  history.pushState(null, "", path);
  openLocation();
  window.scrollTo(0, 0);
}

$("show-cards").addEventListener("click", () => navigate(state.selected ? `/#${state.selected.id}` : "/"));
$("show-boards").addEventListener("click", () => {
  if (state.page !== "boards") navigate("/?view=plansze");
});
for (const [tab, view] of [["show-backs", "rewersy"], ["show-groups", "grupy"]]) {
  const link = $(tab);
  link.href = versionUrl(`/?view=${view}`);
  link.addEventListener("click", (event) => {
    if (event.button || event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
    event.preventDefault();
    if (view !== "grupy" || state.page !== "groups") navigate(link.href);
  });
}
mountUuidSearch();
window.addEventListener("popstate", openLocation);
if (catalog) openLocation();

bulkBacks.updateControls();
try {
  if (!catalog) throw new Error("Brak wersji katalogu. Uruchom import kart i odśwież listę wersji.");
  const data = await request("/api/cards");
  state.cards = new Map(data.map((card) => [card.id, card]));
  for (const [id, name] of Object.entries(sets)) {
    if (data.some((card) => isCard(card) && card.set === id)) {
      ui.set.add(new Option(name, id));
      bulkBacks.addSet(id, name);
    }
  }
  const requested = state.cards.get(location.hash.slice(1));
  const character = requested?.type === "pion" ? data.find((card) => card.pawn_id === requested.id) : null;
  const preferred = isCard(requested) ? requested :
    character || data.find((card) => isCard(card) && card.name === "Godzina Duchów");
  if (preferred) showCard(preferred);
  renderList(true, Boolean(preferred) && state.page === "cards");
  if (state.page === "backs") bulkBacks.render();
  opponentGroups.refreshCards();
} catch (error) {
  ui.initial.textContent = error.message;
  $("bulk-message").textContent = error.message;
}
