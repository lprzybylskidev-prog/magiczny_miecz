import { request } from "/versions.js";

export const filterKeys = ["query", "set", "category", "subtype", "review-filter"];

export function mountBulkBacks({cards, findCard, isDisabled, isSaving, setSaving, receiveArtwork, cardListContent, artworkUrl}) {
  const $ = (id) => document.getElementById(id);
  const sort = new Intl.Collator("pl");
  const bulkFilters = Object.fromEntries(filterKeys.map((key) => [key, $(`bulk-${key}`)]));

  const bulk = {matches: [], visible: [], selected: new Set(), preview: null, previewReady: false};
  const currentBack = (card) => findCard(card.back_id);
  const backImage = (card) => currentBack(card)?.image ?? null;
  const selectedTargets = () => bulk.matches.filter((card) => bulk.selected.has(card.id));
  const bulkFile = $("bulk-file");
  const bulkCards = $("bulk-cards");
  const bulkPreview = $("bulk-preview").querySelector("img");

  function updateControls() {
    const disabled = isDisabled();
    const selected = bulk.selected.size;
    $("bulk-filters").disabled = disabled;
    bulkCards.inert = disabled;
    const selectAll = $("bulk-select-results");
    const first = bulk.visible[0];
    const mixed = first && bulk.visible.some((card) => backImage(card) !== backImage(first));
    selectAll.disabled = disabled || mixed || selected === bulk.visible.length;
    selectAll.dataset.tooltip = mixed ? "Najpierw wybierz kartę, aby ustalić rewers" : "Zaznacz wyniki";
    $("bulk-clear-selection").disabled = disabled || !selected;
    bulkFile.disabled = disabled;
    $("bulk-remove-file").disabled = disabled;
    $("bulk-save").disabled = disabled || !selected || !bulk.previewReady;
  }

  function render() {
    bulk.matches = cards(bulkFilters);
    bulk.matches.sort((first, second) => sort.compare(first.name, second.name));
    bulk.selected = new Set(selectedTargets().map((card) => card.id));
    bulkCards.replaceChildren(...bulk.matches.map((card) => {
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
    }));
    bulkCards.parentElement.scrollTop = 0;
    renderSelection();
  }

  function renderSelection() {
    const targets = selectedTargets();
    $("bulk-count").textContent = `Wybrano ${targets.length}`;
    const first = targets[0];
    const firstBack = first ? currentBack(first) : null;
    bulk.visible = first ? bulk.matches.filter((card) => backImage(card) === backImage(first)) : bulk.matches;
    const visibleIds = new Set(bulk.visible.map((card) => card.id));
    for (const checkbox of bulkCards.querySelectorAll("input")) {
      const id = checkbox.dataset.id;
      checkbox.closest("li").hidden = !visibleIds.has(id);
      checkbox.checked = bulk.selected.has(id);
    }
    const group = first ? (firstBack ? " · ten sam rewers" : " · bez rewersu") : "";
    $("bulk-results").textContent = `${bulk.visible.length} w wynikach${group}`;
    $("bulk-empty").hidden = Boolean(bulk.visible.length);
    const preview = $("bulk-current").querySelector("img");
    const placeholder = $("bulk-current-state");
    if (firstBack) {
      const url = artworkUrl("/art", firstBack);
      if (preview.getAttribute("src") !== url) preview.src = url;
    } else {
      preview.removeAttribute("src");
    }
    preview.hidden = !firstBack;
    placeholder.parentElement.hidden = Boolean(firstBack);
    if (!firstBack) placeholder.textContent = first ? "Wybrane karty nie mają rewersu" : "Zaznacz karty";
    updateControls();
  }

  function selectBulkResults(checked) {
    bulk.selected = new Set(checked ? bulk.visible.map((card) => card.id) : []);
    $("bulk-message").textContent = "";
    renderSelection();
  }

  function showBulkPreview(ready, message) {
    bulk.previewReady = ready;
    bulkPreview.hidden = !ready;
    const placeholder = $("bulk-preview-state");
    placeholder.parentElement.hidden = ready;
    placeholder.textContent = message;
    updateControls();
  }

  function updateBulkPreview() {
    bulkPreview.removeAttribute("src");
    if (bulk.preview) URL.revokeObjectURL(bulk.preview);
    const file = bulkFile.files[0];
    bulk.preview = file ? URL.createObjectURL(file) : null;
    const label = file ? "Zmień grafikę" : "Wybierz grafikę";
    $("bulk-file-label").textContent = label;
    bulkFile.setAttribute("aria-label", label);
    $("bulk-filename").textContent = file?.name ?? "PNG, JPEG lub WebP";
    $("bulk-remove-file").hidden = !file;
    showBulkPreview(false, file ? "Wczytywanie podglądu…" : "Wybierz plik");
    const url = bulk.preview;
    if (!url) return;
    bulkPreview.src = url;
    bulkPreview.decode().then(() => {
      if (bulk.preview === url) showBulkPreview(true, "");
    }).catch(() => {
      if (bulk.preview === url) showBulkPreview(false, "Nie można odczytać grafiki");
    });
  }

  bulkFilters.query.addEventListener("keydown", (event) => {
    if (event.key === "Enter") event.preventDefault();
  });
  $("bulk-filters").addEventListener("input", () => {
    $("bulk-message").textContent = "";
    render();
  });
  bulkCards.addEventListener("change", (event) => {
    const {checked, dataset: {id}} = event.target;
    if (checked) bulk.selected.add(id);
    else bulk.selected.delete(id);
    $("bulk-message").textContent = "";
    renderSelection();
  });
  $("bulk-select-results").addEventListener("click", () => selectBulkResults(true));
  $("bulk-clear-selection").addEventListener("click", () => selectBulkResults(false));
  bulkFile.addEventListener("change", () => {
    $("bulk-message").textContent = "";
    updateBulkPreview();
  });
  $("bulk-remove-file").addEventListener("click", () => {
    bulkFile.value = "";
    $("bulk-message").textContent = "";
    updateBulkPreview();
    bulkFile.focus();
  });
  $("bulk-form").addEventListener("submit", async (event) => {
    event.preventDefault();
    const file = bulkFile.files[0];
    const targets = selectedTargets();
    if (!file || !bulk.previewReady || !targets.length || isSaving()) return;
    const form = new FormData();
    form.set("targets", JSON.stringify(targets.map((card) => ({
      id: card.id, previous: currentBack(card)?.image ?? null, back_id: card.back_id ?? null,
    }))));
    form.set("image", file);
    setSaving(true);
    $("bulk-message").textContent = "Zapisywanie rewersów…";
    try {
      const updated = await request("/api/card-bulk-back", {method: "POST", body: form});
      receiveArtwork(updated);
      bulk.selected.clear();
      bulkFile.value = "";
      updateBulkPreview();
      render();
      $("bulk-message").textContent = `Zapisano rewersy kart (${targets.length}).`;
    } catch (error) {
      $("bulk-message").textContent = error.message;
    } finally {
      setSaving(false);
    }
  });

  return {
    render,
    updateControls,
    addSet: (id, name) => bulkFilters.set.add(new Option(name, id)),
  };
}
