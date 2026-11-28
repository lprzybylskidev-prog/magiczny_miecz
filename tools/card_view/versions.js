const $ = (id) => document.getElementById(id);
const picker = $("catalog-version");
const main = $("catalog-main");
const copy = $("catalog-copy");
const remove = $("catalog-delete");
const publish = $("catalog-export");
const message = $("catalog-message");
const diagnostics = $("catalog-diagnostics");
const locationParams = new URLSearchParams(location.search);
const date = new Intl.DateTimeFormat("pl", {dateStyle: "short", timeStyle: "medium"});
let versions = [];
let busy = false;

export let catalog = "";

export function versionUrl(path, identifier = catalog) {
  const url = new URL(path, location.origin);
  if (identifier) url.searchParams.set("catalog", identifier);
  else url.searchParams.delete("catalog");
  return url.pathname + url.search + url.hash;
}

export async function request(path, options) {
  const response = await fetch(versionUrl(path), options);
  if (!response.ok) {
    const details = await response.json().catch(() => ({}));
    throw new Error(details.error || `Błąd odczytu (${response.status})`);
  }
  return response.json();
}

function label(version) {
  return `#${version.id} ${version.name} · ${date.format(new Date(version.created_at))}${version.is_main ? " · główna" : ""}`;
}

function refreshControls() {
  const current = versions.find((item) => String(item.id) === catalog);
  picker.disabled = busy || !versions.length;
  picker.title = current ? label(current) : "";
  if (!busy) main.checked = Boolean(current?.is_main);
  main.disabled = busy || !current;
  copy.disabled = busy || !current;
  remove.disabled = busy || !current || Boolean(current.is_main);
  publish.disabled = busy || !current;
  remove.dataset.tooltip = main.checked ? "Zdejmij oznaczenie głównej wersji przed usunięciem" : "Usuń wersję";
}

async function refresh() {
  versions = await request("/api/versions");
  picker.replaceChildren(...versions.map((version) => new Option(label(version), version.id)));
  if (catalog && !versions.some((item) => String(item.id) === catalog)) {
    picker.prepend(new Option(`#${catalog} · wersja usunięta`, catalog));
  }
  if (!versions.length && !catalog) picker.add(new Option("Brak wersji", ""));
  picker.value = catalog;
  refreshControls();
}

function switchVersion(identifier, path = location.href) {
  location.assign(versionUrl(path, identifier));
}

async function update(path, data, onSuccess) {
  if (busy) return;
  busy = true;
  refreshControls();
  message.textContent = "";
  try {
    const result = await request(path, {
      method: "POST",
      headers: {"Content-Type": "application/json"},
      body: JSON.stringify(data),
    });
    await onSuccess(result);
  } catch (error) {
    message.textContent = error.message;
  } finally {
    busy = false;
    refreshControls();
  }
}

picker.addEventListener("change", () => switchVersion(picker.value));
$("catalog-refresh").addEventListener("click", async () => {
  try {
    await refresh();
    if (!catalog && versions.length) switchVersion(String(versions[0].id), "/");
    else message.textContent = "Odświeżono listę wersji.";
  } catch (error) {
    message.textContent = error.message;
  }
});
main.addEventListener("change", () => {
  void update("/api/catalog-main", {is_main: main.checked}, refresh);
});
copy.addEventListener("click", () => {
  void update("/api/catalog-copy", {}, (result) => switchVersion(String(result.id)));
});
remove.addEventListener("click", () => {
  const current = versions.find((item) => String(item.id) === catalog);
  if (!current || !window.confirm(`Usunąć wersję „${label(current)}” wraz z jej edycjami?`)) return;
  void update("/api/catalog-delete", {}, async () => {
    await refresh();
    switchVersion(String((versions.findLast((item) => item.is_main) ?? versions[0])?.id ?? ""), "/");
  });
});
publish.addEventListener("click", () => {
  diagnostics.hidden = true;
  void update("/api/catalog-export", {}, (result) => {
    message.textContent = `Eksport wersji #${result.id} · karty i postacie: ${result.cards} · pola: ${result.fields} · plansze: ${result.boards}.`;
    const entries = result.diagnostics ?? [];
    diagnostics.querySelector("ul").replaceChildren(...entries.map((entry) => {
      const item = document.createElement("li");
      const category = entry.blocking ? "Blokada startu" : "Ograniczenie";
      item.textContent = `${category} · ${entry.record} · ${entry.assignment} · ${entry.message}`;
      return item;
    }));
    diagnostics.hidden = entries.length === 0;
  });
});
try {
  await refresh();
  const requested = locationParams.get("catalog");
  const selected = versions.find((item) => String(item.id) === requested)
    ?? versions.findLast((item) => item.is_main) ?? versions[0];
  if (requested && !versions.some((item) => String(item.id) === requested)) {
    message.textContent = `Wersja #${requested} już nie istnieje.`;
  }
  catalog = selected ? String(selected.id) : "";
  picker.value = catalog;
  if (catalog) history.replaceState(null, "", versionUrl(location.href));
  refreshControls();
} catch (error) {
  message.textContent = error.message;
}
