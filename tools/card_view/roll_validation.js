export function validateRollTable(params, ranges, tableStatus, review) {
  const adjusted = params.adjustment !== "none";
  const minimum = adjusted ? -(2 ** 31) : params.count;
  const maximum = adjusted ? 2 ** 31 - 1 : params.sides * params.count;
  const valid = [];
  for (const [low, high, status] of ranges) {
    low.min = high.min = minimum;
    low.max = high.max = maximum;
    high.setCustomValidity("");
    if (high.valueAsNumber < low.valueAsNumber) {
      high.setCustomValidity("Koniec przedziału musi być równy początkowi lub od niego większy.");
    }
    if (low.validity.valid && high.validity.valid) valid.push([low, high, status]);
    status.textContent = low.validationMessage || high.validationMessage;
    status.hidden = !status.textContent;
  }
  valid.sort(([first], [second]) => first.valueAsNumber - second.valueAsNumber);
  let gap = !valid.length;
  for (let index = 1; index < valid.length; index++) {
    const previous = valid[index - 1][1].valueAsNumber;
    const current = valid[index][0].valueAsNumber;
    if (current <= previous) {
      const [, high, status] = valid[index];
      high.setCustomValidity("Ten przedział nakłada się na wcześniejszy.");
      status.textContent = high.validationMessage;
      status.hidden = false;
    }
    if (current > previous + 1) gap = true;
  }
  let issue = "";
  if (params.context === "stat_check" && !adjusted) {
    issue = "Próba parametru wymaga korekty o wskazany parametr.";
  } else if (!ranges.length) {
    issue = "Dodaj przynajmniej jeden przedział.";
  } else if (valid.length === ranges.length && params.unmatched !== "no_effect") {
    if (gap) {
      issue = "Wypełnij luki między przedziałami albo wybierz brak efektu.";
    } else if (params.unmatched !== "clamp" && (adjusted || valid[0][0].valueAsNumber !== minimum ||
        valid.at(-1)[1].valueAsNumber !== maximum)) {
      issue = "Uzupełnij skrajne wyniki albo wybierz skutek wyniku spoza tabeli.";
    }
  }
  tableStatus.textContent = issue;
  tableStatus.hidden = !issue;
  review.setCustomValidity(review.value === "approved" ? issue : "");
}
