export function connectOpponentGroups(open, request) {
  const dialog = document.getElementById("opponent-groups");
  const form = dialog.querySelector("form");
  const picker = form.elements.group;
  const name = form.elements.name;
  const cards = form.elements.cards;
  const remove = form.querySelector("[data-remove]");
  const status = form.querySelector("[role=status]");
  const save = form.querySelector("[type=submit]");
  let previous;

  function select(identifier = "") {
    picker.value = identifier;
    const group = previous[identifier];
    name.value = group?.name ?? "";
    const members = new Set(group?.cards);
    for (const option of cards.options) option.selected = members.has(option.value);
    remove.disabled = !group;
    status.textContent = "";
  }

  function populate(data, identifier = "") {
    previous = data.groups;
    const sorted = (entries) => entries.sort(([, a], [, b]) => a.localeCompare(b, "pl"));
    picker.replaceChildren(new Option("Nowa grupa", ""),
      ...sorted(Object.entries(previous).map(([key, group]) => [key, group.name]))
        .map(([key, label]) => new Option(label, key)));
    cards.replaceChildren(...sorted(Object.entries(data.cards))
      .map(([key, label]) => new Option(`${label} · ${key}`, key)));
    select(identifier);
  }

  open.addEventListener("click", async () => {
    open.disabled = true;
    try {
      populate(await request("/api/opponent-groups"));
      dialog.showModal();
    } catch (error) {
      document.getElementById("catalog-message").textContent = error.message;
    } finally {
      open.disabled = false;
    }
  });

  async function update(groups, identifier) {
    save.disabled = true;
    remove.disabled = true;
    picker.disabled = true;
    try {
      const data = await request("/api/opponent-groups", {
        method: "POST", headers: {"Content-Type": "application/json"},
        body: JSON.stringify({previous, groups}),
      });
      populate(data, identifier);
      document.dispatchEvent(new Event("opponent-groups-changed"));
      status.textContent = "Zapisano grupy przeciwników.";
    } catch (error) {
      status.textContent = error.message;
    } finally {
      save.disabled = false;
      picker.disabled = false;
      remove.disabled = !picker.value;
    }
  }

  picker.addEventListener("change", () => select(picker.value));
  form.addEventListener("submit", (event) => {
    event.preventDefault();
    const identifier = picker.value || "group_" + crypto.randomUUID().replaceAll("-", "");
    void update({...previous, [identifier]: {
      name: name.value.trim(),
      cards: [...cards.selectedOptions].map((option) => option.value),
    }}, identifier);
  });
  remove.addEventListener("click", () => {
    const groups = {...previous};
    delete groups[picker.value];
    void update(groups, "");
  });
  form.querySelector("[data-close]").addEventListener("click", () => dialog.close());
  dialog.addEventListener("close", () => open.focus());
}
