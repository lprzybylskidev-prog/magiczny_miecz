import { request, versionUrl } from "/versions.js";
import { showUuid } from "/identity.js";

const $ = id => document.getElementById(id);
const collator = new Intl.Collator("pl");

export function mountOpponentGroups({findCard, cardSelectionTile, sourceLabel, subtypeLabel, normalize}) {
  const groupList = $("group-list");
  const cardList = $("group-cards");
  const name = $("group-name");
  const set = $("group-card-set");
  const subtype = $("group-card-subtype");
  const membersOnly = $("group-members-only");
  const status = $("group-status");
  const form = $("group-form");
  let data;
  let active = null;
  let members = new Set();
  let cards = [];
  let busy = false;

  function changed() {
    if (active === null) return false;
    const stored = data.groups[active];
    const saved = stored?.cards ?? [];
    return name.value !== (stored?.name ?? "") ||
      members.size !== saved.length || saved.some(id => !members.has(id));
  }

  function warnBeforeUnload(event) {
    event.preventDefault();
    event.returnValue = true;
  }

  function updateControls() {
    const dirty = changed();
    const usage = data?.usage[active] ?? [];
    $("group-new").disabled = busy || !data;
    $("group-reload").disabled = busy;
    $("group-save").disabled = busy || !dirty || !name.value.trim();
    $("group-discard").disabled = busy || !dirty;
    $("group-delete").disabled = busy || !active || usage.length > 0;
    $("group-delete").title = usage.length ? "Najpierw usuń odwołania do grupy w przypisaniach." : "";
    name.disabled = busy;
    groupList.inert = busy;
    cardList.inert = busy;
    $("group-member-count").textContent = `Karty w grupie: ${members.size}`;
    if (dirty || (busy && data)) window.addEventListener("beforeunload", warnBeforeUnload);
    else window.removeEventListener("beforeunload", warnBeforeUnload);
  }

  function renderGroups() {
    const query = normalize($("group-query").value.trim());
    const entries = Object.entries(data?.groups ?? {});
    const results = entries.filter(([id, group]) => normalize(`${group.name} ${id} ${group.uuid ?? ""}`).includes(query))
      .sort(([, a], [, b]) => collator.compare(a.name, b.name));
    groupList.replaceChildren(...results.map(([id, group]) => {
      const item = document.createElement("li");
      const button = document.createElement("button");
      button.type = "button";
      button.className = "card-choice group-choice";
      button.dataset.group = id;
      if (active === id) button.setAttribute("aria-current", "true");
      const label = document.createElement("strong");
      label.textContent = group.name;
      const details = document.createElement("small");
      details.textContent = `Karty: ${group.cards.length} · Użycia: ${data.usage[id].length}`;
      button.append(label, details);
      item.append(button);
      return item;
    }));
    $("group-list-count").textContent = `Grupy: ${results.length} z ${entries.length}`;
    $("group-list-message").textContent = results.length || !data ? "" :
      (entries.length ? "Brak grup pasujących do wyszukiwania." : "Brak zapisanych grup.");
  }

  function renderCards() {
    const query = normalize($("group-card-query").value.trim());
    const matches = cards.filter(card =>
      (!set.value || set.value === card.set) && (!subtype.value || subtype.value === card.subtype) &&
      (!membersOnly.checked || members.has(card.id)) &&
      normalize(`${card.name} ${card.id}`).includes(query));
    cardList.replaceChildren(...matches.map(card => {
      const item = cardSelectionTile(card);
      item.querySelector("input").checked = members.has(card.id);
      return item;
    }));
    $("group-card-results").textContent = `Wyniki: ${matches.length} z ${cards.length}`;
    $("group-card-empty").hidden = matches.length > 0;
  }

  function refreshCards() {
    if (!data) return;
    cards = Object.keys(data.cards).map(findCard).filter(Boolean)
      .sort((a, b) => collator.compare(a.name, b.name));
    for (const [control, key, label] of [[set, "set", sourceLabel], [subtype, "subtype", subtypeLabel]]) {
      const selected = control.value;
      const options = [...new Set(cards.map(card => card[key]))].sort((a, b) => collator.compare(label(a), label(b)));
      control.options.length = 1;
      for (const value of options) control.add(new Option(label(value), value));
      control.value = options.includes(selected) ? selected : "";
    }
    renderCards();
  }

  function renderUsage() {
    const usage = data.usage[active] ?? [];
    $("group-unused").textContent = usage.length ? "" : active ?
      "Żadne przypisanie w tej wersji nie korzysta z grupy." : "Użycie pojawi się po przypisaniu zapisanej grupy do mechaniki.";
    $("group-usage-list").replaceChildren(...usage.map(entry => {
      const item = document.createElement("li");
      const link = document.createElement("a");
      const record = encodeURIComponent(entry.record);
      link.href = versionUrl(entry.scope === "fields" ? `/?field=${record}` : `/#${record}`);
      link.textContent = entry.name;
      const details = document.createElement("small");
      details.textContent = `${entry.scope === "fields" ? "Pole" : entry.character ? "Postać" : "Karta"} · Przypisanie ${entry.assignment}`;
      item.append(link, details);
      return item;
    }));
  }

  function select(id) {
    active = id;
    const stored = data.groups[id];
    name.value = stored?.name ?? "";
    showUuid($("group-uuid"), stored?.uuid);
    members = new Set(stored?.cards);
    $("group-details-title").textContent = stored?.name ?? "Nowa grupa";
    $("group-start").textContent = "Wybierz grupę lub utwórz nową.";
    $("group-start").hidden = id !== null;
    $("group-content").hidden = id === null;
    renderGroups();
    renderCards();
    renderUsage();
    updateControls();
    if (!$("groups-view").hidden) {
      const url = new URL(location.href);
      if (id) url.searchParams.set("group", id);
      else url.searchParams.delete("group");
      history.replaceState(null, "", url);
    }
  }

  function canReplaceDraft() {
    return !changed() || window.confirm("Odrzucić niezapisane zmiany grupy?");
  }

  async function open(force = false) {
    if (busy || (changed() && !force)) return;
    busy = true;
    updateControls();
    const preferred = new URLSearchParams(location.search).get("group");
    try {
      data = await request("/api/opponent-groups");
      const id = Object.hasOwn(data.groups, preferred) ? preferred :
        Object.keys(data.groups).sort((a, b) => collator.compare(data.groups[a].name, data.groups[b].name))[0] ?? null;
      refreshCards();
      select(id);
      status.textContent = "";
    } catch (error) {
      const message = data ? status : $("group-start");
      message.textContent = error.message;
    } finally {
      busy = false;
      updateControls();
    }
  }

  async function save(groups, id, message) {
    if (busy) return;
    busy = true;
    updateControls();
    status.textContent = "Zapisywanie…";
    let saved = false;
    try {
      data = await request("/api/opponent-groups", {
        method: "POST",
        headers: {"Content-Type": "application/json"},
        body: JSON.stringify({previous: data.groups, groups}),
      });
      select(id);
      document.dispatchEvent(new Event("opponent-groups-changed"));
      (id ? status : $("group-start")).textContent = message;
      saved = true;
    } catch (error) {
      status.textContent = error.message;
    } finally {
      busy = false;
      updateControls();
      if (saved) (id ? name : $("group-new")).focus();
    }
  }

  $("group-new").addEventListener("click", () => {
    if (busy || !canReplaceDraft()) return;
    select("");
    membersOnly.checked = false;
    renderCards();
    status.textContent = "";
    name.focus();
  });
  $("group-reload").addEventListener("click", () => {
    if (canReplaceDraft()) void open(true);
  });
  $("group-query").addEventListener("input", renderGroups);
  groupList.addEventListener("click", event => {
    const choice = event.target.closest("button[data-group]");
    if (!choice || choice.dataset.group === active || !canReplaceDraft()) return;
    select(choice.dataset.group);
    status.textContent = "";
    groupList.querySelector('[aria-current="true"]')?.focus();
  });

  for (const control of [$("group-card-query"), set, subtype, membersOnly]) {
    control.addEventListener("input", () => {
      renderCards();
      $("group-gallery").scrollTop = 0;
    });
  }
  cardList.addEventListener("change", event => {
    const check = event.target;
    if (check.checked) members.add(check.dataset.id);
    else {
      members.delete(check.dataset.id);
      if (membersOnly.checked) {
        const item = check.closest("li");
        const next = item.nextElementSibling ?? item.previousElementSibling;
        item.remove();
        $("group-card-results").textContent = `Wyniki: ${cardList.children.length} z ${cards.length}`;
        $("group-card-empty").hidden = cardList.children.length > 0;
        (next?.querySelector("input") ?? membersOnly).focus();
      }
    }
    status.textContent = "";
    updateControls();
  });

  name.addEventListener("input", () => {
    status.textContent = "";
    updateControls();
  });
  $("group-discard").addEventListener("click", () => {
    select(active || null);
    status.textContent = "";
    if (active) name.focus();
    else $("group-new").focus();
  });
  form.addEventListener("submit", event => {
    event.preventDefault();
    if ($("group-save").disabled) return;
    const id = active || "group_" + crypto.randomUUID().replaceAll("-", "");
    void save({...data.groups, [id]: {name: name.value.trim(), cards: [...members]}}, id, "Zapisano grupę.");
  });
  $("group-delete").addEventListener("click", () => {
    if ($("group-delete").disabled || !window.confirm(`Usunąć grupę „${data.groups[active].name}”?`)) return;
    const groups = {...data.groups};
    delete groups[active];
    void save(groups, null, "Usunięto grupę.");
  });

  return {open, refreshCards};
}
