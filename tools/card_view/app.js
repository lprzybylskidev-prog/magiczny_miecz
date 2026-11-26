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
const sourceLabel = (value) => sets[value] || value;
const typeLabel = (value) => kinds[value] || value;
const subtypeLabel = (value) => subtypes[value] || value;
const classification = (card) => [typeLabel(card.type), subtypeLabel(card.subtype)].filter(Boolean).join(" · ");
const normalize = (value) => value.toLocaleLowerCase("pl").replaceAll("ł", "l")
  .normalize("NFD").replace(/\p{Diacritic}/gu, "");
const endpoint = (route, card) => `${route}?id=${encodeURIComponent(card.id)}`;
const reviews = {pending: "Do weryfikacji", approved: "Zatwierdzona", invalid: "Błędna"};
const review = (card) => card.review_status ??
  (!card.back_id || card.subtype === "nieoznaczony" ? "invalid" : "pending");
const isCard = (card) => card?.face === "awers" && card.type !== "pion";
const elements = ["query", "set", "category", "subtype", "review-filter", "count", "results", "initial",
  "details", "metadata", "card-title", "status", "art-view", "sheet-view", "gallery", "side-template",
  "editor", "name", "text", "save", "save-status", "ocr-panel", "ocr", "record-id", "review-actions",
  "review-message"];
const ui = Object.fromEntries(elements.map((id) => [id, $(id)]));
const state = { cards: new Map(), selected: null, view: "art", saving: false };
const sort = new Intl.Collator("pl");

async function request(url, options) {
  const response = await fetch(url, options);
  if (!response.ok) {
    const error = await response.json().catch(() => ({}));
    throw new Error(error.error || `Błąd odczytu (${response.status})`);
  }
  return response.json();
}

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

function matchesSearch(card, query) {
  return (!ui["review-filter"].value || review(card) === ui["review-filter"].value) &&
    (!query || normalize(`${card.name} ${classification(card)} ${card.text || ""}`).includes(query));
}

function updateFilters() {
  const cards = frontCards().filter((card) => !ui.set.value || card.set === ui.set.value);
  fillOptions(ui.category, cards.map((card) => card.type), typeLabel);
  const query = normalize(ui.query.value.trim());
  const matches = cards.filter((card) => (!ui.category.value || card.type === ui.category.value) &&
    matchesSearch(card, query));
  fillOptions(ui.subtype, matches.map((card) => card.subtype)
    .filter((value) => value !== "nieoznaczony"), subtypeLabel);
}

function renderList(selectVisible = false, center = false) {
  updateFilters();
  const query = normalize(ui.query.value.trim());
  const fronts = frontCards();
  const visible = fronts.filter((card) =>
    (!ui.set.value || card.set === ui.set.value) &&
    (!ui.category.value || card.type === ui.category.value) &&
    (!ui.subtype.value || card.subtype === ui.subtype.value) && matchesSearch(card, query));
  visible.sort((first, second) => sort.compare(first.name, second.name));
  const fragment = document.createDocumentFragment();
  for (const card of visible) {
    const item = document.createElement("li");
    const button = document.createElement("button");
    button.className = "card-choice";
    button.type = "button";
    button.setAttribute("aria-current", String(state.selected?.id === card.id));
    button.dataset.id = card.id;
    const image = document.createElement("img");
    image.src = endpoint("/thumb", card);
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
    button.append(image, label, badge);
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
  location.hash = card.id;
  const kind = document.createElement("span");
  kind.className = "classification";
  kind.textContent = classification(card);
  ui.metadata.replaceChildren(sourceLabel(card.set) + " · ", kind);
  if (card.variant) ui.metadata.append(" · " + card.variant);
  ui["card-title"].textContent = card.name;
  ui.name.value = card.name;
  ui.text.value = card.text || "";
  renderReview(card);
  ui["review-message"].textContent = "";
  ui["record-id"].textContent = card.id;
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
  sheet.hidden = !card || state.view !== "sheet";
  infoArea.hidden = !card;
  if (!card) {
    const missing = panel.querySelector(".missing");
    missing.textContent = role.startsWith("pawn") ? "Brak grafiki pionka" : "Brak powiązanego rewersu";
    missing.hidden = false;
    return panel;
  }
  const info = card.source;
  const sourceLink = panel.querySelector(".source-link");
  sourceLink.href = endpoint("/source", card) + (info.page ? `#page=${info.page}` : "");
  sourceLink.setAttribute("aria-label", `Oryginalny skan: ${label}, ${name}`);
  panel.querySelector(".crop-meta").textContent = [
    info.page ? `str. ${info.page}` : "",
    info.row ? `rząd ${info.row}, kol. ${info.column}` : "",
    state.view === "sheet" && info.box ? `${info.box[2]} × ${info.box[3]} px` : "",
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
    image.src = endpoint("/art", card);
    image.alt = `${label}: ${name}`;
    art.href = image.src;
  }
  return panel;
}

for (const view of ["art", "sheet"]) {
  ui[`${view}-view`].addEventListener("click", () => {
    state.view = view;
    renderGallery();
  });
}
for (const key of ["query", "set", "category", "subtype", "review-filter"]) {
  ui[key].addEventListener("input", () => renderList(true));
}
ui["review-actions"].addEventListener("click", async (event) => {
  const status = event.target.dataset.review;
  const card = state.selected;
  if (!status || !card || state.saving) return;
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
      body: JSON.stringify({id: card.id, name: ui.name.value, text: ui.text.value || null,
        previous_name: card.name, previous_text: card.text}),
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
      `${type === "title" ? "Nagłówek" : "Opis"} · ${record.ocr.engine}\n${record.text.trim()}`)
      .join("\n\n") || "Brak zapisanego odczytu.";
  } catch (error) {
    if (card === state.selected) ui.ocr.textContent = error.message;
  }
});

try {
  const data = await request("/api/cards");
  state.cards = new Map(data.map((card) => [card.id, card]));
  for (const [id, name] of Object.entries(sets)) {
    if (data.some((card) => isCard(card) && card.set === id)) ui.set.add(new Option(name, id));
  }
  const requested = state.cards.get(location.hash.slice(1));
  const character = requested?.type === "pion" ? data.find((card) => card.pawn_id === requested.id) : null;
  const preferred = isCard(requested) ? requested :
    character || data.find((card) => isCard(card) && card.name === "Godzina Duchów");
  if (preferred) showCard(preferred);
  renderList(true, Boolean(preferred));
} catch (error) {
  ui.initial.textContent = error.message;
}
