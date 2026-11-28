import { iconButton } from "/icons.js";
import { validateRollTable } from "/roll_validation.js";

const panels = new WeakMap();
document.addEventListener("opponent-groups-changed", () => {
  for (const container of document.querySelectorAll(".mechanic-panel")) {
    const panel = panels.get(container);
    if (panel && panel.save.disabled && !panel.saving) void panel.load(true);
  }
});
const collator = new Intl.Collator("pl");
const reviews = {pending: "Do weryfikacji", approved: "Zatwierdzona", invalid: "Błędna"};
const unresolvedValues = new Set(["unresolved", "scripted", "unspecified"]);

function element(tag, text = "") {
  const node = document.createElement(tag);
  node.textContent = text;
  return node;
}

function section(name, ...contents) {
  const group = element("div");
  group.className = "mechanic-section";
  group.append(element("h4", name), ...contents);
  return group;
}

function labeled(label, control) {
  const wrapper = element("label", label);
  control.setAttribute("aria-label", label);
  wrapper.append(control);
  return wrapper;
}

function parameterFeedback(wrapper, control, read, isApproved, {allowUnresolved = false, validate = () => ""} = {}) {
  const message = element("small");
  message.className = "mechanic-input-error";
  message.id = `mechanic-error-${crypto.randomUUID()}`;
  message.hidden = true;
  control.setAttribute("aria-describedby", message.id);
  wrapper.append(message);
  const refresh = () => {
    const value = read();
    const missing = !allowUnresolved && unresolvedValues.has(value);
    control.setCustomValidity(missing && isApproved() ? "Uzupełnij wartość przed zatwierdzeniem." : validate(value));
    wrapper.classList.toggle("mechanic-missing", !control.disabled && missing);
    const error = control.disabled ? "" : control.validationMessage;
    message.textContent = error;
    message.hidden = !error;
    if (error) control.setAttribute("aria-invalid", "true");
    else control.removeAttribute("aria-invalid");
  };
  control.addEventListener("input", refresh);
  refresh();
  return refresh;
}

function selectOptions(options, value) {
  const select = element("select");
  for (const [id, label] of options) select.add(new Option(label, id));
  select.value = value;
  return select;
}

function parameterCaption(spec, value) {
  if (Array.isArray(value) && spec?.options) {
    return value.map(id => spec.options[id] ?? id).join(", ");
  }
  return spec?.options?.[value];
}

function parameterControl(spec, value) {
  if (spec.type === "enum") {
    const options = Object.entries(spec.options).map(([key, label]) => [key, key === "unresolved" ? "Nieustalone" : label]);
    const input = selectOptions(options, value);
    return [input, () => input.value];
  }
  if (spec.type === "symbols" && spec.options) {
    const input = selectOptions(Object.entries(spec.options), "");
    input.multiple = true;
    input.size = Math.min(5, Math.max(2, input.options.length));
    for (const option of input.options) option.selected = value.includes(option.value);
    return [input, () => [...input.selectedOptions].map(option => option.value)];
  }
  const input = element("input");
  if (spec.type === "symbol") {
    input.value = value;
    input.maxLength = 80;
    input.pattern = "[a-z][a-z0-9_]*";
    input.required = spec.required !== false;
    return [input, () => input.value.trim()];
  }
  if (spec.type === "symbols") {
    input.value = value.join(" ");
    return [input, () => input.value.trim().split(/\s+/).filter(Boolean)];
  }
  if (spec.type === "boolean") {
    input.type = "checkbox";
    input.checked = value;
    return [input, () => input.checked];
  }
  if (spec.type === "integer") {
    input.type = "number";
    input.required = true;
    input.step = 1;
    input.min = spec.min ?? -2147483648;
    input.max = spec.max ?? 2147483647;
    input.value = value;
    return [input, () => input.valueAsNumber];
  }
  throw new Error("Nieznany typ parametru mechaniki.");
}

function conditionEditor(definitions, initial, onChange, review) {
  const predicate = element("div");
  const tests = element("div");
  tests.className = "condition-list";
  const join = selectOptions([["all", "Wszystkie warunki"], ["any", "Dowolny warunek"]],
    initial ? Object.keys(initial)[0] : "all");
  const joinField = labeled("Sposób sprawdzania", join);
  const updateJoin = () => {
    joinField.hidden = tests.children.length < 2;
    add.disabled = tests.children.length >= 30;
  };
  const addPredicate = (saved) => {
    const line = element("div");
    line.className = "condition-row";
    const kind = selectOptions(Object.entries(definitions).map(([id, spec]) => [id, spec.name]),
      saved?.type ?? "resource_min");
    const parameters = element("div");
    parameters.className = "condition-parameters";
    const render = (values = {}) => {
      parameters.replaceChildren();
      const refreshers = [];
      const readers = Object.entries(definitions[kind.value].parameters).map(([name, spec]) => {
        const [control, read] = parameterControl(spec, values[name] ?? spec.default);
        const field = labeled(spec.label, control);
        refreshers.push(parameterFeedback(field, control, read, () => review.value === "approved"));
        parameters.append(field);
        return [name, read];
      });
      parameters.hidden = !readers.length;
      line.refreshValidity = () => refreshers.forEach(refresh => refresh());
      line.read = () => ({type: kind.value,
        parameters: Object.fromEntries(readers.map(([key, read]) => [key, read()]))});
    };
    kind.addEventListener("change", () => render());
    render(saved?.parameters);
    const remove = iconButton("trash", "Usuń warunek", () => {
      line.remove();
      updateJoin();
      onChange();
      add.focus();
    });
    remove.classList.add("danger-icon");
    line.append(labeled("Warunek wykonania", kind), remove, parameters);
    tests.append(line);
    updateJoin();
    return kind;
  };
  const add = iconButton("add", "Dodaj warunek", () => {
    addPredicate().focus();
    onChange();
  });
  for (const saved of Object.values(initial ?? {}).flat()) addPredicate(saved);
  const header = element("div");
  header.className = "mechanic-section-header";
  header.append(element("h4", "Warunki"), add);
  predicate.className = "mechanic-section mechanic-conditions";
  predicate.append(header, joinField, tests);
  updateJoin();
  review.addEventListener("change", () => [...tests.children].forEach(line => line.refreshValidity()));
  return {
    element: predicate,
    names: () => [...tests.children].map(line => definitions[line.read().type].name),
    read: () => tests.children.length ? {[join.value]: [...tests.children].map(line => line.read())} : null,
  };
}

class MechanicsPanel {
  constructor(container, scope, entry, request) {
    this.container = container;
    this.scope = scope;
    this.id = entry.id;
    this.text = entry.text;
    this.request = request;
    this.revision = 0;
    this.rows = element("div");
    this.rows.className = "mechanic-rows";
    this.status = element("span");
    this.status.setAttribute("role", "status");
    this.empty = element("p", "Brak zapisanych mechanik.");
    this.controls = element("fieldset");
    this.controls.className = "mechanic-controls";
    this.controls.hidden = true;

    this.save = element("button", "Zapisz mechaniki");
    this.save.type = "submit";
    this.save.disabled = true;
    this.add = iconButton("add", "Dodaj mechanikę", () => this.addRow());
    this.add.disabled = true;
    this.discard = iconButton("undo", "Odrzuć zmiany", () => {
      this.restoreDraft();
      this.status.textContent = "Odrzucono zmiany.";
      this.add.focus();
    });
    this.discard.classList.replace("icon-button", "discard-changes");
    this.discard.append(element("span", "Odrzuć zmiany"));
    this.discard.disabled = true;
    this.reload = iconButton("refresh", "Wczytaj ponownie", () => this.load(true));
    this.reload.hidden = true;
    const actions = element("div");
    actions.className = "mechanic-actions mechanic-footer";
    actions.append(this.add, this.discard, this.save);
    this.controls.append(this.empty, this.rows);

    this.form = element("form");
    this.form.className = "mechanic-form";
    actions.append(this.reload, this.status);
    this.form.append(this.controls, actions);
    this.form.addEventListener("input", () => this.changed());
    this.form.addEventListener("invalid", event => {
      for (let node = event.target.parentElement; node && node !== this.form; node = node.parentElement)
        if (node.tagName === "DETAILS") node.open = true;
    }, true);
    this.form.addEventListener("submit", (event) => this.saveAssignments(event));

    const heading = element("h3", "Mechaniki");
    const header = element("div");
    header.className = "mechanic-heading";
    const tools = element("div");
    tools.className = "mechanic-actions";
    const expand = root => {
      for (const node of root.children) {
        if (node.tagName === "DETAILS") { node.open = true; node.mount?.(); }
        expand(node);
      }
    };
    tools.append(iconButton("expand", "Rozwiń wszystkie", () => expand(this.rows)),
      iconButton("collapse", "Zwiń wszystkie", () => this.rows.querySelectorAll("details").forEach(row => { row.open = false; })));
    this.coverage = element("details");
    this.coverage.className = "mechanic-coverage";
    this.coverage.hidden = true;
    header.append(heading, tools);
    container.replaceChildren(header, this.coverage, this.form);
  }

  get active() {
    return panels.get(this.container) === this;
  }

  async load(reset) {
    const revision = ++this.revision;
    if (reset) this.status.textContent = "Wczytywanie mechanik…";
    try {
      const query = new URLSearchParams({scope: this.scope, id: this.id});
      const data = await this.request(`/api/mechanics?${query}`);
      if (!this.active || revision !== this.revision) return;
      this.definitions = data.definitions;
      this.triggers = data.triggers;
      this.conditions = data.conditions;
      this.opponents = data.opponents;
      this.opponentGroups = Object.entries(data.opponent_groups).map(([id, name]) => [id, "Grupa · " + name]);
      this.enemyOptions = [["", "Bez filtra"], ...Object.entries(data.opponent_filters),
        ...Object.entries(data.opponents).filter(([, card]) => card.subtype?.startsWith("wrog"))
          .map(([id, card]) => [id, card.name + " · " + card.set]).sort((a,b) => collator.compare(a[1], b[1]))];
      this.options = Object.values(data.definitions).sort((a, b) => collator.compare(a.name, b.name))
        .map(({id, name}) => [id, `${name} · ${id}`]);
      if (reset) {
        this.previous = data.assignments;
        this.showCoverage(data.issues);
        this.restoreDraft();
        this.controls.hidden = false;
        this.add.disabled = false;
        this.reload.hidden = true;
        this.status.textContent = "";
      }

    } catch (error) {
      if (this.active && revision === this.revision) {
        this.status.textContent = error.message;
        this.reload.hidden = false;
      }
    }
  }

  showCoverage(issues) {
    this.coverage.hidden = false;
    const summary = element("summary", issues.length
      ? "Reguły wymagają weryfikacji" : "Struktura i kompilacja reguł sprawdzone");
    const list = element("ul");
    for (const issue of new Set(issues)) list.append(element("li", issue));
    this.coverage.replaceChildren(summary, list);
  }

  restoreDraft() {
    this.rows.replaceChildren();
    for (const entry of this.previous) this.addRow(entry, false);
    this.updateRows();
    this.save.disabled = true;
    this.discard.disabled = true;
  }

  changed() {
    this.save.disabled = false;
    this.discard.disabled = false;
    this.status.textContent = "Niezapisane zmiany.";
  }

  updateRows(group = this.rows) {
    const rows = [...group.children];
    this.empty.hidden = this.rows.children.length > 0;
    rows.forEach((row, index) => {
      row.querySelector(".mechanic-number").textContent = index + 1;
      row.querySelector(':scope > .mechanic-body > .mechanic-actions > [data-direction="up"]').disabled = index === 0;
      row.querySelector(':scope > .mechanic-body > .mechanic-actions > [data-direction="down"]').disabled = index === rows.length - 1;
    });
  }

  addRow(entry = {}, dirty = true, group = this.rows, inheritedTrigger = () => "") {
    const mechanic = selectOptions([["", "Wybierz mechanikę"], ...this.options], entry.mechanic_id ?? "");
    mechanic.required = true;
    const nested = group !== this.rows;
    const trigger = nested
      ? {value: entry.trigger ?? "in_branch"}
      : selectOptions(Object.entries(this.triggers).filter(([id]) => id !== "in_branch"),
        entry.trigger ?? (this.scope === "fields" ? "on_enter" : "on_encounter"));
    const effectiveTrigger = () => trigger.value === "in_branch" ? inheritedTrigger() : trigger.value;
    const optional = element("input");
    optional.type = "checkbox";
    optional.checked = entry.optional ?? false;
    const review = selectOptions(Object.entries(reviews), entry.review_status ?? "pending");
    const condition = conditionEditor(this.conditions, entry.condition, () => {
      describeRow();
      this.changed();
    }, review);
    const reviewField = labeled("Status mechaniki", review);
    const badge = element("span");
    badge.className = "status mechanic-status";
    const enemyOptions = [...this.enemyOptions];
    if (entry.opponent && ![...enemyOptions, ...this.opponentGroups].some(([id]) => id === entry.opponent)) {
      enemyOptions.push([entry.opponent, this.opponents[entry.opponent]?.name ?? entry.opponent]);
    }
    const opponent = selectOptions([...enemyOptions, ...this.opponentGroups], entry.opponent ?? "");
    const description = element("p");
    description.className = "mechanic-description";
    const parameterGroup = element("div");
    parameterGroup.className = "mechanic-parameters";
    const row = element("details");
    row.className = "mechanic-row";
    row.open = dirty || (group === this.rows && group.children.length === 0);
    const summary = element("summary");
    const number = element("span");
    number.className = "mechanic-number";
    const title = element("strong");
    const context = element("small");
    summary.append(number, title, badge, context);
    const body = element("div");
    body.className = "mechanic-body";
    row.append(summary, body);
    const actions = element("div");
    actions.className = "mechanic-actions";
    const earlier = iconButton("up", "Przesuń wcześniej", () => {
      row.previousElementSibling?.before(row);
      this.updateRows(group);
      (earlier.disabled ? later : earlier).focus();
      this.changed();
    });
    earlier.dataset.direction = "up";
    const later = iconButton("down", "Przesuń później", () => {
      row.nextElementSibling?.after(row);
      this.updateRows(group);
      (later.disabled ? earlier : later).focus();
      this.changed();
    });
    later.dataset.direction = "down";
    const detach = iconButton("trash", "Odepnij mechanikę", () => {
      const next = row.nextElementSibling ?? row.previousElementSibling;
      row.remove();
      this.updateRows(group);
      this.changed();
      (next?.firstElementChild ?? group.previousElementSibling?.querySelector("button") ?? this.add).focus();
    });
    detach.classList.add("danger-icon");
    actions.append(earlier, later, detach);
    const timing = element("div");
    timing.className = "mechanic-context";
    const opponentField = labeled("Tylko przeciwko", opponent);
    const optionalField = labeled("Gracz może odmówić", optional);
    optionalField.classList.add("mechanic-checkbox");
    optionalField.prepend(optional);
    if (!nested) timing.append(labeled("Moment uruchomienia", trigger));
    if (nested && trigger.value !== "in_branch") {
      const legacy = element("p", `Zapisany moment wymaga weryfikacji reguły: ${this.triggers[trigger.value]}.`);
      legacy.setAttribute("role", "status");
      const convert = element("button", "Wykonuj w tej gałęzi");
      convert.type = "button";
      convert.addEventListener("click", () => {
        trigger.value = "in_branch";
        row.updateOpponent?.();
        review.value = "pending";
        legacy.remove();
        convert.remove();
        describeRow();
        this.changed();
      });
      timing.append(legacy, convert);
    }
    timing.append(optionalField, opponentField);
    const activation = section("Uruchomienie", timing);
    const parametersSection = section("Parametry", parameterGroup);
    const branchesSection = section("");
    const identity = element("div");
    identity.className = "mechanic-identity";
    identity.append(labeled("Mechanika", mechanic), reviewField);
    body.append(identity, description, activation, condition.element, parametersSection, branchesSection, actions);
    const describeRow = () => {
      badge.dataset.review = review.value;
      badge.textContent = reviews[review.value];
      badge.hidden = !mechanic.value;
      reviewField.dataset.review = review.value;
      if (!mechanic.value) {
        title.textContent = "Nowa mechanika";
        context.textContent = "";
        return;
      }
      title.textContent = this.definitions[mechanic.value].name;
      const values = Object.entries(row.assignment().parameters).flatMap(([key, value]) => {
        if (value === false || value === "" || unresolvedValues.has(value) || (key === "target" && value === "self")) return [];
        const spec = this.definitions[mechanic.value].parameters[key];
        return [parameterCaption(spec, value) ?? `${spec?.label ?? key}: ${value}`];
      });
      context.textContent = [nested && trigger.value === "in_branch" ? "" : this.triggers[trigger.value], ...condition.names(), opponent.value && !opponentField.hidden ? opponent.selectedOptions[0]?.textContent : "", ...values].filter(Boolean).join(" · ");
    };
    row.addEventListener("input", describeRow);
    row.addEventListener("change", describeRow);
    const renderParameters = (values = {}, branches = [], linearActions = [], legacyLabels) => {
      const definition = this.definitions[mechanic.value];
      description.textContent = definition?.description ?? "";
      activation.hidden = !definition;
      condition.element.hidden = !definition;
      description.hidden = !definition;
      reviewField.hidden = !definition;
      const updateOpponent = () => {
        const combatAction = ["bonus_stat", "avoid_combat", "repeat_combat", "choose_roll",
          "choose_combat_stat", "ranged_attack", "enemy_health"].includes(mechanic.value);
        const combatTrigger = !definition?.parameters.opponent &&
          ["before_combat", "after_combat"].includes(effectiveTrigger());
        opponentField.hidden = !(combatAction || combatTrigger || (entry.mechanic_id === mechanic.value && entry.opponent));
      };
      row.updateOpponent = updateOpponent;
      updateOpponent();
      if (!nested) trigger.onchange = () => {
        updateOpponent();
        for (const child of row.querySelectorAll(".mechanic-row")) child.updateOpponent();
      };
      parameterGroup.replaceChildren();
      parametersSection.hidden = !definition || !Object.keys(definition.parameters).length;
      branchesSection.hidden = true;
      const fields = new Map();
      const readParameters = () => Object.fromEntries([...fields]
        .filter(([, field]) => !field.wrapper.hidden)
        .map(([name, field]) => [name, field.read()])
        .filter(([name, value]) => !(fields.get(name).spec.required === false && Array.isArray(value) && !value.length)));
      const updateFields = () => {
        for (const [name, {spec, control, wrapper, refresh}] of fields) {
          const groupsUnavailable = name === "opponent_groups" &&
            (!control.options.length || fields.get("opponent").read() === "source_card");
          wrapper.hidden = groupsUnavailable || Object.entries(spec.when ?? {}).some(([parent, match]) =>
            !(Array.isArray(match) ? match : [match]).includes(fields.get(parent).read()));
          control.disabled = wrapper.hidden;
          refresh();
        }
      };
      const validityFor = (name, spec, value) => {
        if (name === "receive" && mechanic.value === "trade" && value !== "unresolved" && value === fields.get("offer")?.read())
          return "Wybierz dwa różne zasoby wymiany.";
        if (name === "strength" && mechanic.value === "combat" && value === 0 && review.value === "approved")
          return "Ustal siłę przeciwnika przed zatwierdzeniem.";
        if (name === "repeat" && mechanic.value === "choose_action" && value && !optional.checked && review.value === "approved")
          return "Powtarzany wybór musi pozwalać na zakończenie.";
        if (spec.type === "symbols" && !spec.options &&
            (value.length > 100 || new Set(value).size !== value.length || value.some(symbol => !/^[a-z][a-z0-9_]{0,79}$/.test(symbol))))
          return "Podaj do 100 różnych symboli. Każdy musi zaczynać się małą literą i mieć do 80 znaków.";
        return "";
      };
      for (const [name, spec] of Object.entries(definition?.parameters ?? {})
        .sort(([, a], [, b]) => Number(Boolean(a.when)) - Number(Boolean(b.when)))) {
        const [control, read] = parameterControl(spec, values[name] ?? spec.default);
        const wrapper = labeled(spec.label, control);
        const refresh = parameterFeedback(wrapper, control, read, () => review.value === "approved",
          {allowUnresolved: name === "unmatched", validate: value => validityFor(name, spec, value)});
        fields.set(name, {spec, control, wrapper, read, refresh});
        parameterGroup.append(wrapper);
        control.addEventListener("input", updateFields);
      }
      updateFields();
      optional.oninput = updateFields;
      const choice = mechanic.value === "choose_action";
      const linear = ["run_actions", "relocate"].includes(mechanic.value);
      const table = element("div");
      table.className = "roll-table";
      const tableStatus = element("p");
      tableStatus.setAttribute("role", "status");
      const validateTable = () => {
        if (mechanic.value !== "roll_dice") return;
        const params = readParameters();
        validateRollTable(params, [...table.children].map(line => line.bounds), tableStatus, review);
      };
      parameterGroup.oninput = validateTable;
      review.onchange = () => {
        updateFields();
        validateTable();
      };
      table.oninput = validateTable;
      review.setCustomValidity("");
      const addBranch = (branch, open = false) => {
        const line = element("details");
        line.className = "mechanic-branch";
        const summary = element("summary");
        const spec = {type: "integer"};
        const [low] = parameterControl(spec, branch.min);
        const [high] = parameterControl(spec, branch.max);
        const rangeStatus = element("p");
        rangeStatus.setAttribute("role", "status");
        rangeStatus.hidden = true;
        line.bounds = [low, high, rangeStatus];
        if (!choice) {
          for (const input of [low, high]) input.addEventListener("invalid", () => { line.open = true; });
        }
        const children = element("div");
        children.className = "mechanic-rows";
        let mounted = false;
        const readActions = () => mounted
          ? [...children.children].map(child => child.assignment()) : branch.actions;
        const describe = () => {
          const range = low.value === high.value ? low.value : low.value + "–" + high.value;
          const names = readActions().map(action => {
            const definition = this.definitions[action.mechanic_id];
            if (!definition) return "Nowa mechanika";
            const values = Object.entries(action.parameters).flatMap(([key, value]) => {
              if (key === "target" && value === "self") return [];
              if (value === false || value === "") return [];
              return [parameterCaption(definition.parameters[key], value) ?? value];
            });
            return [definition.name, ...values].join(" ");
          });
          const summaryText = names.join(", ") || "Brak akcji";
          summary.textContent = choice ? summaryText : range + " · " + summaryText;
        };
        line.addEventListener("input", describe);
        const mount = () => {
          if (mounted) return;
          mounted = true;
          for (const action of branch.actions) this.addRow(action, false, children, effectiveTrigger);
          this.updateRows(children);
        };
        line.mount = mount;
        line.addEventListener("toggle", () => {
          if (line.open) mount();
          describe();
        });
        const editor = element("div");
        editor.className = "branch-editor";
        const bounds = element("div");
        bounds.className = "branch-bounds";
        if (!choice) bounds.append(labeled("Wynik od", low), labeled("Wynik do", high));
        const actions = element("div");
        actions.className = "mechanic-actions branch-actions";
        const add = iconButton("add", choice ? "Dodaj akcję wariantu" : "Dodaj akcję wyniku", () => {
          this.addRow({}, true, children, effectiveTrigger);
          describe();
        });
        const remove = iconButton("trash", choice ? "Usuń wariant" : "Usuń zakres", () => {
          line.remove();
          validateTable();
          this.changed();
          branchesSection.querySelector("button").focus();
        });
        remove.classList.add("danger-icon");
        actions.append(add, remove);
        editor.append(bounds, rangeStatus, children, actions);
        line.append(summary, editor);
        line.read = () => ({
          ...(choice ? {id: branch.id} :
            {min: low.valueAsNumber, max: high.valueAsNumber}),
          actions: readActions(),
        });
        line.open = open;
        describe();
        table.append(line);
      };
      if (choice || mechanic.value === "roll_dice") {
        for (const branch of branches) addBranch(branch);
        const heading = element("div");
        heading.className = "mechanic-section-header";
        const addLabel = choice ? "Dodaj wariant wyboru" : "Dodaj zakres wyniku";
        const add = iconButton("add", addLabel, () => {
          const next = !choice && table.children.length ? table.lastElementChild.read().max + 1 : 1;
          addBranch(choice ? {id: crypto.randomUUID().replaceAll("-", ""), actions: []} :
            {min: next, max: next, actions: []}, true);
          validateTable();
          this.changed();
          table.lastElementChild.querySelector(choice ? 'button[aria-label="Dodaj akcję wariantu"]' : "input")?.focus();
        });
        const titles = {choose_action: "Warianty", roll_dice: "Wyniki rzutu"};
        heading.append(element("h4", titles[mechanic.value]), add);
        branchesSection.replaceChildren(heading, tableStatus, table);
        branchesSection.hidden = false;
      }
      const sequence = element("div");
      if (linear) {
        sequence.className = "mechanic-rows";
        const heading = element("div");
        heading.className = "mechanic-section-header";
        const title = mechanic.value === "relocate" ? "Czynności po przeniesieniu" : "Czynności";
        heading.append(element("h4", title), iconButton("add", "Dodaj czynność",
          () => this.addRow({}, true, sequence, effectiveTrigger)));
        for (const child of linearActions) this.addRow(child, false, sequence, effectiveTrigger);
        this.updateRows(sequence);
        branchesSection.replaceChildren(heading, sequence);
        branchesSection.hidden = false;
      }
      validateTable();
      row.assignment = () => ({
        ...(linear && sequence.children.length ? {actions: [...sequence.children].map(child => child.assignment())} : {}),
        ...(legacyLabels ? {legacy_group_labels: legacyLabels} : {}),
        ...(table.children.length ? {branches: [...table.children].map(line => line.read())} : {}),
        ...(opponent.value && !opponentField.hidden ? {opponent: opponent.value} : {}),
        review_status: review.value,
        ...(optional.checked ? {optional: true} : {}),
        ...(condition.read() ? {condition: condition.read()} : {}),
        mechanic_id: mechanic.value,
        trigger: trigger.value,
        parameters: readParameters(),
      });
    };
    renderParameters(entry.parameters, entry.branches, entry.actions, entry.legacy_group_labels);
    describeRow();
    mechanic.addEventListener("change", () => {
      review.value = "pending";
      renderParameters();
      describeRow();
      this.changed();
    });
    group.append(row);
    if (dirty) {
      this.updateRows(group);
      this.changed();
      mechanic.focus();
      row.scrollIntoView({block: "nearest"});
    }
  }

  async saveAssignments(event) {
    event.preventDefault();
    if (this.saving) return;
    this.saving = true;
    this.add.disabled = true;
    this.discard.disabled = true;
    const assignments = [...this.rows.children].map((row) => row.assignment());
    this.controls.disabled = true;
    this.reload.hidden = true;
    this.status.textContent = "Zapisywanie…";
    try {
      const saved = await this.request("/api/mechanics", {
        method: "POST",
        headers: {"Content-Type": "application/json"},
        body: JSON.stringify({scope: this.scope, id: this.id, previous: this.previous, assignments, include_issues: true}),
      });
      this.previous = saved.assignments;
      this.showCoverage(saved.issues);
      this.save.disabled = true;
      this.status.textContent = "Zapisano mechaniki.";
    } catch (error) {
      this.discard.disabled = false;
      this.status.textContent = error.message;
      this.reload.hidden = false;
    } finally {
      this.saving = false;
      this.add.disabled = false;
      this.controls.disabled = false;
    }
  }
}

export function showMechanics(container, scope, entry, request) {
  if (!entry) return;
  const current = panels.get(container);
  if (current?.id === entry.id) {
    if (current.text !== entry.text) {
      current.text = entry.text;
      current.load(current.previous === undefined);
    }
    return;
  }
  const panel = new MechanicsPanel(container, scope, entry, request);
  panels.set(container, panel);
  panel.load(true);
}
