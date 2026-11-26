const $ = (id) => document.getElementById(id);
const shapeTools = {
  move: ["Przesuń obrys", "Chwyć obrys i przeciągnij go razem z punktem pionka.", "M12 2v20M2 12h20M9 5l3-3 3 3m-6 14 3 3 3-3M5 9l-3 3 3 3m14-6 3 3-3 3"],
  vertices: ["Przesuń wierzchołek", "Przeciągnij uchwyt na obrysie.", "M6 18 17 7M13 7h4v4M3 17h4v4H3zm14-14h4v4h-4z"],
  insert: ["Dodaj wierzchołek", "Kliknij blisko krawędzi, aby dodać wierzchołek.", "M4 19 19 4m-6 14h8m-4-4v8"],
  remove: ["Usuń wierzchołek", "Kliknij uchwyt, który chcesz usunąć.", "M4 19 19 4m-6 14h8"],
  polygon: ["Nowy wielokąt", "Klikaj narożniki. Zamknij obrys przyciskiem lub kliknięciem pierwszego punktu.", "M4 4h16v7h-8v9H4z"],
  rectangle: ["Prostokąt lub kwadrat", "Przeciągnij po przekątnej. Przytrzymaj Shift, aby narysować kwadrat.", "M3 6h18v12H3z"],
  ellipse: ["Elipsa lub koło", "Przeciągnij po przekątnej. Przytrzymaj Shift, aby narysować koło.", "M22 12a10 7 0 1 1-20 0 10 7 0 1 1 20 0Z"],
  pawn: ["Punkt pionka", "Kliknij wewnątrz obrysu, aby ustawić pionek.", "M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8Zm-3 0c0 4-4 5-4 8h14c0-3-4-4-4-8"],
  pan: ["Przesuń widok planszy", "Przeciągnij planszę po przybliżeniu.", "M8 13V6a1.5 1.5 0 0 1 3 0v5-7a1.5 1.5 0 0 1 3 0v7-5a1.5 1.5 0 0 1 3 0v6-3a1.5 1.5 0 0 1 3 0v5a7 7 0 0 1-13 4l-3-5a1.5 1.5 0 0 1 2.5-1.5Z"],
};
const trashIcon = "M4 7h16M9 7V4h6v3m3 0-1 13H7L6 7m4 4v5m4-5v5";
const diceDirections = ["north", "west", "south", "east"];

function svg(tag, attrs) {
  const node = document.createElementNS("http://www.w3.org/2000/svg", tag);
  for (const [name, value] of Object.entries(attrs)) node.setAttribute(name, value);
  return node;
}

function icon(path) {
  const image = svg("svg", {
    viewBox: "0 0 24 24", fill: "none", stroke: "currentColor", "stroke-width": 1.7,
    "stroke-linecap": "round", "stroke-linejoin": "round", "aria-hidden": true,
  });
  image.append(svg("path", {d: path}));
  return image;
}

function geometryBounds({polygon, pawn}) {
  const coordinates = [...polygon, pawn];
  return [0, 1].map((axis) => {
    const values = coordinates.map((point) => point[axis]);
    return [Math.min(...values), Math.max(...values)];
  });
}

function transformGeometry(geometry, transform) {
  return {
    polygon: geometry.polygon.map(transform),
    pawn: transform(geometry.pawn),
  };
}

function outline(tool, start, end, square) {
  const [x, y] = start;
  let [right, bottom] = end;
  if (square) {
    const side = Math.min(Math.abs(right - x), Math.abs(bottom - y));
    right = x + Math.sign(right - x) * side;
    bottom = y + Math.sign(bottom - y) * side;
  }
  if (right === x || bottom === y) return [];
  if (tool === "rectangle") return [[x, y], [right, y], [right, bottom], [x, bottom]];
  const center = [(x + right) / 2, (y + bottom) / 2];
  const used = new Set();
  return Array.from({length: 48}, (_, index) => {
    const angle = index * Math.PI / 24;
    return [Math.round(center[0] + (right - x) / 2 * Math.cos(angle)),
      Math.round(center[1] + (bottom - y) / 2 * Math.sin(angle))];
  }).filter((point) => {
    const key = point.join(",");
    if (used.has(key)) return false;
    used.add(key);
    return true;
  });
}

function nearestEdge(points, [x, y], tolerance) {
  let best = tolerance;
  let result = null;
  points.forEach(([ax, ay], index) => {
    const [bx, by] = points[(index + 1) % points.length];
    const dx = bx - ax;
    const dy = by - ay;
    const fraction = Math.max(0, Math.min(1, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy)));
    const distance = Math.hypot(x - ax - dx * fraction, y - ay - dy * fraction);
    if (distance < best) {
      best = distance;
      result = index + 1;
    }
  });
  return result;
}

export function createBoardEditor({state, request, onSave}) {
  const overlay = $("board-overlay");
  const map = $("board-map");
  const scroll = $("board-scroll");
  const targetSelect = $("route-target");
  let mode = null;
  let field;
  let draft;
  let history = [];
  let original;
  let drawing = null;
  let drag = null;
  let editedRoute = null;
  let saving = false;
  let selectedTool = "move";
  let zoomLevel = 0;
  let wheelGesture = null;
  const zoomLevels = [1, 1.5, 2, 3];
  function notice(message) {
    $("board-edit-message").textContent = mode ? "" : message;
    $("board-editor-status").textContent = mode ? message : "";
  }
  const incident = (link) => link.start === field.id || link.end === field.id;
  const other = (link) => link.start === field.id ? link.end : link.start;
  const direction = (link) => link.two_way ? "both" : link.start === field.id ? "out" : "in";
  const tool = () => selectedTool;
  const routeWay = () => document.querySelector('input[name="route-direction"]:checked').value;
  const toolbar = $("shape-toolbar");
  for (const [key, [label, , path]] of Object.entries(shapeTools)) {
    const button = document.createElement("button");
    button.type = "button";
    button.className = "icon-button";
    button.dataset.tool = key;
    button.dataset.tooltip = label;
    button.setAttribute("aria-label", label);
    button.append(icon(path));
    button.addEventListener("click", () => setTool(key));
    toolbar.append(button);
  }

  function zoom() {
    const width = map.clientWidth;
    const height = map.clientHeight;
    const [boardWidth, boardHeight] = state.board.size;
    const [x, y] = field.pawn;
    const originX = width <= scroll.clientWidth ? x / boardWidth : (scroll.scrollLeft + scroll.clientWidth / 2) / width;
    const originY = height <= scroll.clientHeight ? y / boardHeight : (scroll.scrollTop + scroll.clientHeight / 2) / height;
    map.style.setProperty("--board-zoom", zoomLevels[zoomLevel]);
    $("board-zoom-reset").textContent = `${zoomLevels[zoomLevel] * 100}%`;
    $("board-zoom-out").disabled = zoomLevel === 0;
    $("board-zoom-in").disabled = zoomLevel === zoomLevels.length - 1;
    scroll.scrollLeft = originX * map.clientWidth - scroll.clientWidth / 2;
    scroll.scrollTop = originY * map.clientHeight - scroll.clientHeight / 2;
    if (mode === "shape") drawShape();
  }

  function toggleControls() {
    const editing = Boolean(mode);
    $("board-editor").hidden = !editing;
    $("field-inspection").hidden = editing;
    $("board-map-controls").hidden = !editing;
    $("shape-tools").hidden = mode !== "shape";
    $("route-tools").hidden = mode !== "routes";
    $("board-controls").hidden = editing;
    $("board-pawn").hidden = mode === "shape" || !state.field;
    $("board-save").disabled = saving || Boolean(drawing || drag);
    $("shape-smaller").disabled = saving || Boolean(drawing || drag);
    $("shape-larger").disabled = saving || Boolean(drawing || drag);
    $("board-undo").disabled = saving || (!history.length && !drawing?.length);
    $("board-cancel").disabled = saving;
    $("shape-tools").inert = saving;
    $("route-tools").inert = saving;
    if (editing) map.dataset.edit = mode;
    else delete map.dataset.edit;
  }

  function start(nextMode) {
    if (!state.field || state.saving || mode) return;
    field = state.field;
    mode = nextMode;
    history = [];
    original = structuredClone(mode === "shape"
      ? {polygon: field.polygon, pawn: field.pawn}
      : state.board.links.filter(incident));
    draft = structuredClone(original);
    $("board-edit-context").textContent = state.board.name;
    notice("");
    toggleControls();
    if (mode === "shape") {
      $("board-outlines").inert = true;
      setTool("move");
      toolbar.querySelector('[data-tool="move"]').focus({preventScroll: true});
    } else {
      targetSelect.replaceChildren(new Option("Wybierz pole lub kliknij je na planszy", ""));
      for (const target of state.board.fields) {
        if (target.id !== field.id && target.area === field.area) targetSelect.add(new Option(target.name, target.id));
      }
      $("route-dice").hidden = state.board.id !== "krypta_upiorow";
      for (const button of $("board-outlines").children) {
        button.toggleAttribute("data-route-unavailable", ![...targetSelect.options].some((option) => option.value === button.dataset.field));
      }
      resetRoute();
      drawRoutes();
      targetSelect.focus({preventScroll: true});
    }
  }

  function finish() {
    const focusedButton = mode === "shape" ? "edit-shape" : "edit-routes";
    mode = null;
    wheelGesture = null;
    drawing = null;
    drag = null;
    $("board-outlines").inert = false;
    delete overlay.dataset.tool;
    highlight();
    for (const button of $("board-outlines").children) button.removeAttribute("data-route-unavailable");
    zoomLevel = 0;
    zoom();
    toggleControls();
    $(focusedButton).focus({preventScroll: true});
    notice("");
  }

  function remember(previous = draft) {
    wheelGesture = null;
    history.push(structuredClone(previous));
  }

  function drawShape() {
    const points = drag?.outline ?? drawing ?? draft.polygon;
    overlay.replaceChildren(svg(drawing ? "polyline" : "polygon", {
      points: points.join(" "), fill: drawing ? "none" : "#ffcf5660", "data-shape": "",
      stroke: "#ffdd82", "stroke-width": 2, "vector-effect": "non-scaling-stroke",
    }));
    const radius = 6 * state.board.size[0] / Math.max(1, map.clientWidth);
    if (["vertices", "insert", "remove", "polygon"].includes(tool())) {
      points.forEach(([cx, cy], index) => overlay.append(svg("circle", {
        cx, cy, r: radius, fill: "#ffdb84", stroke: "#2d2519",
        "vector-effect": "non-scaling-stroke", "stroke-width": 1.5, "data-vertex": index,
      })));
    }
    overlay.append(svg("circle", {
      cx: draft.pawn[0], cy: draft.pawn[1], r: radius * .8,
      fill: "#fff9dd", stroke: "#272a21", "stroke-width": 2, "vector-effect": "non-scaling-stroke",
      "pointer-events": "none",
    }));
    overlay.removeAttribute("hidden");
    $("close-polygon").hidden = !drawing;
    $("close-polygon").disabled = (drawing?.length ?? 0) < 3;
    toggleControls();
  }

  function setTool(key) {
    if (drag || saving) return;
    wheelGesture = null;
    selectedTool = key;
    drawing = key === "polygon" ? [] : null;
    overlay.dataset.tool = key;
    for (const button of toolbar.children) {
      button.setAttribute("aria-pressed", String(button.dataset.tool === key));
    }
    const [label, help] = shapeTools[key];
    $("shape-tool-name").textContent = label;
    $("shape-help").textContent = help;
    notice("");
    drawShape();
  }

  function imagePoint(event) {
    const bounds = overlay.getBoundingClientRect();
    return [event.clientX - bounds.left, event.clientY - bounds.top].map((value, axis) => {
      const limit = state.board.size[axis];
      const span = axis ? bounds.height : bounds.width;
      return Math.max(0, Math.min(limit, Math.round(value * limit / span)));
    });
  }

  function closePolygon() {
    if ((drawing?.length ?? 0) < 3) return;
    remember();
    draft.polygon = drawing;
    setTool("vertices");
  }

  overlay.addEventListener("pointerdown", (event) => {
    if (mode !== "shape" || saving || event.button !== 0 || drag) return;
    wheelGesture = null;
    if (tool() === "pan") {
      if (event.pointerType === "mouse") {
        drag = {pointer: event.pointerId, pan: [event.clientX + scroll.scrollLeft, event.clientY + scroll.scrollTop]};
        overlay.setPointerCapture(event.pointerId);
      }
      return;
    }
    const point = imagePoint(event);
    const vertex = event.target.dataset.vertex;
    const index = vertex === undefined ? null : Number(vertex);
    notice("");
    if (tool() === "polygon") {
      if (index === 0 && drawing.length >= 3) return closePolygon();
      if (drawing.length < 256) drawing.push(point);
    } else if (tool() === "remove" && index !== null && draft.polygon.length > 3) {
      remember();
      draft.polygon.splice(index, 1);
    } else if (tool() === "insert" && draft.polygon.length < 256) {
      const tolerance = 12 * state.board.size[0] / overlay.clientWidth;
      const edge = nearestEdge(draft.polygon, point, tolerance);
      if (edge !== null) {
        remember();
        draft.polygon.splice(edge, 0, point);
      }
    } else if (tool() === "pawn") {
      remember();
      draft.pawn = point;
    } else if (["rectangle", "ellipse"].includes(tool()) || (tool() === "vertices" && index !== null) ||
               (tool() === "move" && event.target.hasAttribute("data-shape"))) {
      drag = {index, start: point, previous: structuredClone(draft), pointer: event.pointerId};
      overlay.setPointerCapture(event.pointerId);
    }
    drawShape();
  });

  function moveShape(event) {
    if (drag?.pointer !== event.pointerId) return;
    if (drag.pan) {
      scroll.scrollTo(drag.pan[0] - event.clientX, drag.pan[1] - event.clientY);
      return;
    }
    const point = imagePoint(event);
    if (tool() === "move") {
      const delta = geometryBounds(drag.previous).map(([low, high], axis) =>
        Math.max(-low, Math.min(state.board.size[axis] - high, point[axis] - drag.start[axis])));
      draft = transformGeometry(drag.previous, (position) => position.map((value, axis) => value + delta[axis]));
    } else if (drag.index !== null) {
      draft.polygon[drag.index] = point;
    } else {
      drag.outline = outline(tool(), drag.start, point, event.shiftKey);
    }
    drawShape();
  }

  overlay.addEventListener("pointermove", moveShape);
  overlay.addEventListener("pointerup", (event) => {
    if (drag?.pointer !== event.pointerId) return;
    moveShape(event);
    if (drag.pan) {
      drag = null;
      return;
    }
    if (drag.outline?.length >= 3) draft.polygon = drag.outline;
    if (JSON.stringify(draft) !== JSON.stringify(drag.previous)) remember(drag.previous);
    drag = null;
    drawShape();
  });
  overlay.addEventListener("pointercancel", () => {
    if (!drag) return;
    const previous = drag.previous;
    drag = null;
    if (previous) {
      draft = previous;
      drawShape();
    }
  });

  function resizeShape(multiplier, usingWheel = false) {
    if (mode !== "shape" || saving || drawing || drag) return;
    const now = performance.now();
    const continued = usingWheel && wheelGesture && now - wheelGesture.time < 240;
    const base = continued ? wheelGesture.base : draft;
    const limits = geometryBounds(base);
    const center = limits.map(([min, max]) => (min + max) / 2);
    const maximum = Math.min(...limits.map(([min, max], axis) => {
      const radius = (max - min) / 2;
      return radius ? Math.min(center[axis], state.board.size[axis] - center[axis]) / radius : Infinity;
    }));
    const factor = Math.min(maximum, (continued ? wheelGesture.factor : 1) * multiplier);
    const next = transformGeometry(base, (point) => point.map((value, axis) =>
      Math.round(center[axis] + (value - center[axis]) * factor)));
    if (new Set(next.polygon.map((point) => point.join(","))).size !== next.polygon.length ||
        JSON.stringify(next) === JSON.stringify(draft)) {
      return;
    }
    if (!continued) remember();
    wheelGesture = usingWheel ? {base, factor, time: now} : null;
    draft = next;
    notice("");
    drawShape();
  }

  overlay.addEventListener("wheel", (event) => {
    if (mode !== "shape" || tool() === "pan" || saving || drawing || drag || event.ctrlKey ||
        !event.deltaY || (!event.target.hasAttribute("data-shape") && !event.target.hasAttribute("data-vertex"))) return;
    event.preventDefault();
    const multiplier = Math.exp(-Math.sign(event.deltaY) * 0.045);
    resizeShape(multiplier, true);
  }, {passive: false});
  $("shape-smaller").addEventListener("click", () => resizeShape(1 / 1.045));
  $("shape-larger").addEventListener("click", () => resizeShape(1.045));

  function highlight(id, way = "out") {
    overlay.replaceChildren();
    for (const button of $("board-outlines").children) {
      button.toggleAttribute("data-route-highlight", button.dataset.field === id && Boolean(id));
    }
    overlay.toggleAttribute("hidden", !id);
    if (!id) return;

    const [x1, y1] = state.field.pawn;
    const [x2, y2] = state.fields.get(id).pawn;
    const scale = state.board.size[0] / Math.max(1, map.clientWidth);
    const defs = svg("defs", {});
    const marker = svg("marker", {
      id: "route-arrow", viewBox: "0 0 10 10", refX: 9, refY: 5, markerWidth: 4,
      markerHeight: 4, orient: "auto-start-reverse",
    });
    marker.append(svg("path", {d: "M0 0 L10 5 L0 10 Z", fill: "#a7fff9"}));
    defs.append(marker);
    overlay.append(defs, svg("line", {
      x1, y1, x2, y2, stroke: "#122a2a", "stroke-width": 5 * scale,
    }), svg("line", {
      x1, y1, x2, y2, stroke: "#a7fff9", "stroke-width": 3 * scale,
      ...(way !== "out" ? {"marker-start": "url(#route-arrow)"} : {}),
      ...(way !== "in" ? {"marker-end": "url(#route-arrow)"} : {}),
    }));
  }

  function previewRouteForm() {
    highlight(targetSelect.value, routeWay());
  }

  function resetRoute(index = null) {
    editedRoute = index;
    const link = draft[index];
    targetSelect.value = link ? other(link) : "";
    const way = link ? direction(link) : "out";
    document.querySelector(`input[name="route-direction"][value="${way}"]`).checked = true;
    $("route-form-title").textContent = link ? "Edytowana trasa" : "Nowa trasa";
    $("route-roll").value = link?.roll ?? "";
    $("route-wrap").checked = link?.kind === "wrap";
    $("route-apply").textContent = link ? "Zastosuj zmianę trasy" : "Dodaj trasę";
    $("route-new").textContent = link ? "Nowa trasa" : "Wyczyść";
    $("route-new").hidden = !link;
    previewRouteForm();
  }

  function drawRoutes() {
    const rows = draft.map((link, index) => {
      const row = document.createElement("li");
      row.className = "route-row";
      row.toggleAttribute("data-editing", index === editedRoute);
      const id = other(link);
      const way = direction(link);
      const arrow = {out: "→", in: "←", both: "↔"}[way];
      const target = state.fields.get(id).name;
      const edit = document.createElement("button");
      edit.type = "button";
      edit.className = "route-label";
      edit.title = "Edytuj trasę";
      const symbol = document.createElement("span");
      symbol.className = "route-arrow";
      symbol.textContent = arrow;
      const label = document.createElement("span");
      label.className = "route-name";
      label.textContent = target;
      edit.append(symbol, label);
      if (link.roll) {
        const roll = document.createElement("small");
        roll.textContent = `Rzut ${link.roll}`;
        edit.append(roll);
      }
      edit.addEventListener("click", () => {
        resetRoute(index);
        drawRoutes();
        targetSelect.focus();
      });
      const remove = document.createElement("button");
      remove.type = "button";
      remove.className = "icon-button route-delete";
      remove.title = `Usuń trasę · ${target}`;
      remove.append(icon(trashIcon));
      remove.setAttribute("aria-label", `Usuń trasę · ${target}`);
      remove.addEventListener("click", () => {
        remember();
        draft.splice(index, 1);
        resetRoute();
        drawRoutes();
      });
      row.append(edit, remove);
      row.addEventListener("pointerenter", () => highlight(id, way));
      row.addEventListener("pointerleave", previewRouteForm);
      row.addEventListener("focusin", () => highlight(id, way));
      row.addEventListener("focusout", (event) => {
        if (!row.contains(event.relatedTarget)) previewRouteForm();
      });
      return row;
    });
    $("route-list").replaceChildren(...rows);
    $("route-empty").hidden = rows.length > 0;
    toggleControls();
  }

  $("route-form").addEventListener("submit", (event) => {
    event.preventDefault();
    const target = targetSelect.value;
    if (!target || saving) return;
    const way = routeWay();
    const roll = Number($("route-roll").value);
    const wrap = $("route-wrap").checked;
    if (roll && way === "both") {
      notice("Trasa z wynikiem rzutu ma jeden kierunek. Powrót dodaj jako osobną trasę.");
      return;
    }
    const link = {
      start: way === "in" ? target : field.id,
      end: way === "in" ? field.id : target,
      two_way: way === "both",
      kind: wrap ? "wrap" : "path",
      ...(roll ? {roll, direction: diceDirections[roll - 1],
        condition: `Wynik ${roll} lub wybór przy wyniku 6.${wrap ? " Przejście na przeciwległy brzeg." : ""}`} : {}),
    };
    const previous = draft[editedRoute];
    if (!previous || other(previous) !== target || direction(previous) !== way ||
        previous.kind !== link.kind || previous.roll !== link.roll) {
      remember();
      if (previous) draft[editedRoute] = link;
      else draft.push(link);
    }
    resetRoute();
    drawRoutes();
    notice("");
  });

  $("route-new").addEventListener("click", () => { resetRoute(); drawRoutes(); });
  targetSelect.addEventListener("change", () => {
    $("route-new").hidden = !targetSelect.value && editedRoute === null;
    previewRouteForm();
  });
  $("route-form").addEventListener("change", (event) => {
    if (event.target.name === "route-direction") previewRouteForm();
  });
  $("close-polygon").addEventListener("click", closePolygon);
  $("board-zoom-out").addEventListener("click", () => { zoomLevel--; zoom(); });
  $("board-zoom-in").addEventListener("click", () => { zoomLevel++; zoom(); });
  $("board-zoom-reset").addEventListener("click", () => { zoomLevel = 0; zoom(); });
  new ResizeObserver(() => {
    if (mode === "shape") drawShape();
  }).observe(map);
  $("edit-shape").addEventListener("click", () => start("shape"));
  $("edit-routes").addEventListener("click", () => start("routes"));
  $("board-cancel").addEventListener("click", finish);
  $("board-undo").addEventListener("click", () => {
    wheelGesture = null;
    if (drawing?.length) drawing.pop();
    else if (history.length) draft = history.pop();
    if (mode === "shape") drawShape();
    else { resetRoute(); drawRoutes(); }
    notice("");
  });
  $("board-save").addEventListener("click", async () => {
    if (!mode || saving) return;
    if (mode === "routes" && targetSelect.value) {
      notice("Zastosuj edytowaną trasę albo wyczyść formularz przed zapisem.");
      return;
    }
    const geometry = mode === "shape";
    saving = true;
    toggleControls();
    try {
      const data = geometry ? {
        id: field.id, ...draft, previous_polygon: original.polygon, previous_pawn: original.pawn,
      } : {id: field.id, links: draft, previous_links: original};
      if (JSON.stringify(draft) !== JSON.stringify(original)) {
        const saved = await request(geometry ? "/api/field-geometry" : "/api/field-links", {
          method: "POST", headers: {"Content-Type": "application/json"}, body: JSON.stringify(data),
        });
        if (geometry) Object.assign(field, {polygon: saved.polygon, pawn: saved.pawn});
        else state.board.links = saved;
      }
      finish();
      onSave(field, geometry);
      notice("Zapisano.");
    } catch (error) {
      notice(error.message);
    } finally {
      saving = false;
      toggleControls();
    }
  });

  return {
    get active() { return Boolean(mode); },
    highlight,
    selectTarget(id) {
      if (mode === "routes" && !saving && [...targetSelect.options].some((option) => option.value === id)) {
        targetSelect.value = id;
        $("route-new").hidden = false;
        previewRouteForm();
      }
      return Boolean(mode);
    },
  };
}
