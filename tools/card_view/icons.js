const paths = {
  add: "M12 5v14M5 12h14",
  up: "M12 19V5m-6 6 6-6 6 6",
  down: "M12 5v14m-6-6 6 6 6-6",
  trash: "M4 7h16M9 7V4h6v3m3 0-1 13H7L6 7m4 4v5m4-5v5",
  copy: "M8 8h12v12H8V8ZM5 16H4V4h12v1",
  undo: "M8 5 3 10l5 5m-5-5h10a6 6 0 0 1 6 6v3",
  cancel: "m6 6 12 12M18 6 6 18",
  check: "m5 12 4 4 10-10",
  warning: "M12 4 3 20h18L12 4Zm0 6v4m0 3h.01",
  refresh: "M20 5v5h-5m5 0a8 8 0 1 0 .2 4",
  expand: "m7 9 5-5 5 5m-10 6 5 5 5-5",
  collapse: "m7 5 5 5 5-5m-10 14 5-5 5 5",
  cards: "M8 5h10a2 2 0 0 1 2 2v13H8a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2Zm-5 11V4h12m-6 7h8m-8 4h6",
  boards: "m3 6 6-3 6 3 6-3v15l-6 3-6-3-6 3V6Zm6-3v15m6-12v15",
  backs: "M6 6h10a2 2 0 0 1 2 2v11a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2Zm2-3h10a3 3 0 0 1 3 3v11m-10-8 3 4-3 4-3-4 3-4Z",
  star: "m12 3 2.7 5.6 6.2.9-4.4 4.3 1 6.1-5.5-2.9-5.5 2.9 1-6.1-4.4-4.3 6.2-.9L12 3Z",
  export: "M12 3v12m-5-5 5 5 5-5M4 15v5h16v-5",
  image: "M4 5h16v14H4V5Zm0 10 5-4 3 3 3-2 5 4m-5-7h.01",
  upload: "M12 16V4m-5 5 5-5 5 5M4 16v4h16v-4",
  shape: "M5 5h3v3H5zm11 0h3v3h-3zM5 16h3v3H5zm11 0h3v3h-3zM8 6.5h8m1.5 1.5v8m-1.5 1.5H8M6.5 8v8",
  routes: "M7 5H4v3h3V5Zm13 11h-3v3h3v-3ZM7 6.5h5a3 3 0 1 1 0 6H9a2.5 2.5 0 0 0 0 5h8",
  groups: "M14 8a3 3 0 1 1-6 0 3 3 0 0 1 6 0ZM4 20v-2a5 5 0 0 1 5-5h4a5 5 0 0 1 5 5v2M17 5a3 3 0 0 1 0 6m2 3a5 5 0 0 1 3 4v2",
  polygon: "M5 6h14v7h-7v5H5V6Zm4 6 2 2 4-4",
  zoomIn: "M10 7v6m-3-3h6m2.5 5.5L21 21M17 10a7 7 0 1 1-14 0 7 7 0 0 1 14 0Z",
  zoomOut: "M7 10h6m2.5 5.5L21 21M17 10a7 7 0 1 1-14 0 7 7 0 0 1 14 0Z",
  minus: "M5 12h14",
  selectAll: "M8 5H4v15h15v-5m-1-7L9 17l-4-4m8-8h7v7",
  clearSelection: "M8 5H4v15h15v-5m-9-6 7 7m0-7-7 7",
};

export function svg(tag, attributes) {
  const node = document.createElementNS("http://www.w3.org/2000/svg", tag);
  for (const [name, value] of Object.entries(attributes)) node.setAttribute(name, value);
  return node;
}

export function glyph(name) {
  const image = svg("svg", {
    viewBox: "0 0 24 24", fill: "none", stroke: "currentColor", "stroke-width": 1.7,
    "stroke-linecap": "round", "stroke-linejoin": "round", "aria-hidden": "true",
  });
  image.append(svg("path", {d: paths[name] ?? name}));
  return image;
}

export function setIcon(button, name, label) {
  button.classList.add("icon-button");
  button.replaceChildren(glyph(name));
  button.setAttribute("aria-label", label);
  button.dataset.tooltip = label;
}

export function iconButton(name, label, action) {
  const button = document.createElement("button");
  button.type = "button";
  setIcon(button, name, label);
  button.addEventListener("click", action);
  return button;
}

for (const button of document.querySelectorAll("[data-icon]")) {
  setIcon(button, button.dataset.icon, button.getAttribute("aria-label") || button.textContent.trim());
  button.removeAttribute("title");
}
for (const button of document.querySelectorAll("[data-symbol]")) {
  button.prepend(glyph(button.dataset.symbol));
}

const tooltip = document.createElement("span");
tooltip.className = "control-tooltip";
tooltip.setAttribute("aria-hidden", "true");
tooltip.hidden = true;
document.body.append(tooltip);
let anchor;

function hideTooltip() {
  tooltip.hidden = true;
  anchor = null;
}

function showTooltip(element) {
  if (!element?.dataset.tooltip) return;
  anchor = element;
  tooltip.textContent = anchor.dataset.tooltip;
  tooltip.hidden = false;
  const box = anchor.getBoundingClientRect();
  const width = tooltip.offsetWidth;
  const height = tooltip.offsetHeight;
  tooltip.style.left = Math.max(8, Math.min(window.innerWidth - width - 8, box.left + (box.width - width) / 2)) + "px";
  tooltip.style.top = (box.top >= height + 8 ? box.top - height - 6 : box.bottom + 6) + "px";
}

document.addEventListener("pointerover", (event) => {
  const target = event.target.closest("[data-tooltip]");
  if (target !== anchor) showTooltip(target);
});
document.addEventListener("pointerout", (event) => {
  if (anchor?.contains(event.target) && !anchor.contains(event.relatedTarget)) hideTooltip();
});
document.addEventListener("focusin", (event) => {
  if (event.target.matches(":focus-visible")) showTooltip(event.target.closest("[data-tooltip]"));
});
document.addEventListener("focusout", hideTooltip);
document.addEventListener("click", hideTooltip);
document.addEventListener("keydown", (event) => { if (event.key === "Escape") hideTooltip(); });
window.addEventListener("scroll", hideTooltip, true);
window.addEventListener("resize", hideTooltip);
