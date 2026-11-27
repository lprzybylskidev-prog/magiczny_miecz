// Keep desktop panel proportions between visits; keyboard arrows also resize them.
for (const [selector, key] of [[".detail-grid", "cards"], [".board-grid", "boards"]]) {
  const grid = document.querySelector(selector);
  const panels = [...grid.children];
  let proportions = [1, 1, 1.4];
  try {
    const stored = JSON.parse(localStorage.getItem(`catalog-panels-${key}`));
    if (Array.isArray(stored) && stored.length === 3 && stored.every(n => Number.isFinite(n) && n > 0)) proportions = stored;
  } catch { /* Use defaults when browser storage is unavailable. */ }
  const apply = () => {
    grid.style.setProperty("--panel-columns", proportions.map(n => `minmax(260px, ${n}fr)`).join(" 8px "));
    grid.querySelectorAll(".panel-divider").forEach((handle, index) => {
      const share = Math.round(100 * proportions[index] / (proportions[index] + proportions[index + 1]));
      handle.setAttribute("aria-valuenow", share);
      handle.setAttribute("aria-valuetext", `Szerokość lewego panelu: ${share}% obu paneli`);
    });
  };
  const persist = () => {
    try { localStorage.setItem(`catalog-panels-${key}`, JSON.stringify(proportions)); } catch { /* Storage is optional. */ }
  };
  apply();
  panels.forEach((panel, index) => {
    panel.style.gridColumn = index * 2 + 1;
    if (index === 2) return;
    const handle = document.createElement("div");
    handle.className = "panel-divider";
    handle.tabIndex = 0;
    handle.setAttribute("role", "separator");
    handle.setAttribute("aria-orientation", "vertical");
    handle.setAttribute("aria-valuemin", "0");
    handle.setAttribute("aria-valuemax", "100");
    handle.setAttribute("aria-label", "Zmień szerokość paneli; strzałki lewo i prawo, dwuklik przywraca układ");
    handle.style.gridColumn = index * 2 + 2;
    const resize = (delta, widths) => {
      const total = widths[index] + widths[index + 1];
      const left = Math.max(260, Math.min(total - 260, widths[index] + delta));
      proportions = widths.map((width, i) => i === index ? left : i === index + 1 ? total - left : width);
      apply();
    };
    handle.addEventListener("pointerdown", event => {
      if (event.button !== 0) return;
      event.preventDefault();
      const widths = panels.map(p => p.getBoundingClientRect().width);
      const start = event.clientX;
      handle.setPointerCapture(event.pointerId);
      handle.classList.add("dragging");
      handle.onpointermove = e => resize(e.clientX - start, widths);
      handle.onlostpointercapture = () => {
        handle.onpointermove = null;
        handle.classList.remove("dragging");
        persist();
      };
    });
    handle.addEventListener("keydown", event => {
      if (!["ArrowLeft", "ArrowRight"].includes(event.key)) return;
      event.preventDefault();
      resize(event.key === "ArrowLeft" ? -30 : 30, panels.map(p => p.getBoundingClientRect().width));
      persist();
    });
    handle.addEventListener("dblclick", () => { proportions = [1, 1, 1.4]; apply(); persist(); });
    grid.append(handle);
    apply();
  });
}
