import { request, versionUrl } from "/versions.js";

const $ = id => document.getElementById(id);
const encode = encodeURIComponent;

export function uuidControls(uuid) {
  const row = $("identity-template").content.firstElementChild.cloneNode(true);
  row.querySelector("code").textContent = uuid;
  const copy = row.querySelector("button");
  copy.setAttribute("aria-label", "Kopiuj UUID");
  copy.addEventListener("click", async () => {
    try {
      await navigator.clipboard.writeText(uuid);
      copy.textContent = "Skopiowano";
    } catch {
      const selection = window.getSelection();
      selection.removeAllRanges();
      const range = document.createRange();
      range.selectNodeContents(row.querySelector("code"));
      selection.addRange(range);
      copy.textContent = "Zaznaczono";
    }
  });
  return row;
}

export function showUuid(container, uuid) {
  container.replaceChildren(...(uuid ? [uuidControls(uuid)] : []));
}

function destination(found) {
  const id = encode(found.id);
  switch (found.kind) {
    case "board": return `/?view=plansze&board=${id}`;
    case "field": return `/?view=plansze&field=${id}`;
    case "group": return `/?view=grupy&group=${id}`;
    case "card":
      if (found.front !== found.id) return `/?record=${id}#${encode(found.front)}`;
      if (found.face === "awers" && found.type !== "pion") return `/#${id}`;
      return `/art?id=${id}`;
    default: return null;
  }
}

export function mountUuidSearch() {
  const dialog = $("uuid-dialog");
  const query = $("uuid-query");
  const message = $("uuid-message");
  const result = $("uuid-result");
  const link = $("uuid-open");
  const submit = $("uuid-form").querySelector('button[type="submit"]');
  $("find-uuid").addEventListener("click", () => {
    dialog.showModal();
    query.focus();
  });
  $("uuid-close").addEventListener("click", () => dialog.close());
  link.addEventListener("click", () => dialog.close());
  $("uuid-form").addEventListener("submit", async event => {
    event.preventDefault();
    submit.disabled = true;
    result.hidden = true;
    message.textContent = "";
    try {
      const found = await request(`/api/definition?uuid=${encode(query.value.trim())}`);
      if (!found.uuid) {
        message.textContent = "W tej wersji katalogu nie ma definicji o podanym UUID.";
        return;
      }
      $("uuid-name").textContent = found.name;
      showUuid($("uuid-found"), found.uuid);
      $("uuid-description").textContent = found.definition?.description ?? "";
      $("uuid-parameters").replaceChildren(...Object.values(found.definition?.parameters ?? {}).map(parameter => {
        const label = document.createElement("dt");
        label.textContent = parameter.label;
        return label;
      }));
      const path = destination(found);
      link.hidden = !path;
      if (path) link.href = versionUrl(path);
      result.hidden = false;
      if (dialog.open) $("uuid-name").focus();
    } catch (error) {
      message.textContent = error.message;
    } finally {
      submit.disabled = false;
    }
  });
}
