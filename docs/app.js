const DATABASE_URL = "https://bdtaxcalculator-583ce-default-rtdb.firebaseio.com";

const $ = id => document.getElementById(id);
const fmt = n => (n || 0).toLocaleString("en-US", { maximumFractionDigits: 0 });
const round = n => Math.round(n);

let years = [];

function validateYear(y) {
  if (!y || typeof y.name !== "string" || !y.name.trim()) return "name is required.";
  const amounts = [y.minimumTax, y.newTaxpayerMinimumTax, y.salaryExemptCap, y.rebateCap, y.disabledDependentExtra];
  if (amounts.some(a => typeof a !== "number" || a < 0)) return "amounts must be numbers and not negative.";
  const percents = [y.salaryExemptPercent, y.rebateInvestmentPercent, y.rebateIncomePercent];
  if (percents.some(p => typeof p !== "number" || p < 0 || p > 100)) return "percentages must be between 0 and 100.";

  const t = y.thresholds;
  if (!Array.isArray(t) || t.length === 0 || t.some(x => !x)) return "thresholds list is empty or has a gap.";
  if (t.some(x => typeof x.category !== "string" || !x.category.trim() || typeof x.amount !== "number" || x.amount < 0))
    return "every threshold needs a category and a non-negative amount.";
  if (new Set(t.map(x => x.category.trim())).size !== t.length) return "threshold categories must be unique.";

  const s = y.slabs;
  if (!Array.isArray(s) || s.length === 0 || s.some(x => !x)) return "slabs list is empty or has a gap.";
  if (s[s.length - 1].amount != null) return "the last slab must have no amount.";
  if (s.slice(0, -1).some(x => !(x.amount > 0))) return "every slab except the last needs an amount greater than 0.";
  if (s.some(x => typeof x.rate !== "number" || x.rate < 0 || x.rate > 100)) return "slab rates must be between 0 and 100.";
  return null;
}

function parseYears(data) {
  if (!data || typeof data !== "object" || Object.keys(data).length === 0)
    throw new Error("No tax rules found at taxRules/years.");
  for (const [key, y] of Object.entries(data)) {
    const error = validateYear(y);
    if (error) throw new Error(`Year '${key}': ${error}`);
  }
  const list = Object.values(data);
  if (new Set(list.map(y => y.name)).size !== list.length) throw new Error("Two years have the same name.");
  list.sort((a, b) => a.name.localeCompare(b.name));
  for (const y of list) {
    y.thresholds = y.thresholds
      .map(t => ({ category: t.category.trim(), amount: t.amount }))
      .sort((a, b) => a.amount - b.amount || a.category.localeCompare(b.category));
  }
  return list;
}

function calculate(year, input) {
  const exemption = round(Math.min(input.salary * year.salaryExemptPercent / 100, year.salaryExemptCap));
  const taxable = input.salary - exemption + input.otherIncome;

  let remaining = taxable;
  const taxFree = Math.min(remaining, input.threshold);
  const lines = [{ slab: `First ${fmt(input.threshold)}`, income: taxFree, rate: 0, tax: 0 }];
  remaining -= taxFree;

  for (const slab of year.slabs) {
    if (remaining <= 0) break;
    const income = slab.amount != null ? Math.min(remaining, slab.amount) : remaining;
    const label = slab.amount != null ? `Next ${fmt(slab.amount)}` : "Rest";
    lines.push({ slab: label, income, rate: slab.rate, tax: round(income * slab.rate / 100) });
    remaining -= income;
  }

  const grossTax = lines.reduce((sum, l) => sum + l.tax, 0);
  const rebate = round(Math.min(
    input.investment * year.rebateInvestmentPercent / 100,
    taxable * year.rebateIncomePercent / 100,
    year.rebateCap));
  const maxInvestment = year.rebateInvestmentPercent > 0
    ? round(Math.min(taxable * year.rebateIncomePercent / 100, year.rebateCap) * 100 / year.rebateInvestmentPercent)
    : 0;
  const minimumTax = taxable > input.threshold
    ? (input.newTaxpayer ? year.newTaxpayerMinimumTax : year.minimumTax)
    : 0;
  const netTax = Math.max(grossTax - rebate, minimumTax);

  return { exemption, taxable, lines, grossTax, rebate, maxInvestment, minimumTax, netTax, payable: netTax - input.alreadyPaid };
}

function readAmount(id, label) {
  const text = $(id).value.trim().replace(/,/g, "");
  if (text === "") return 0;
  if (!/^\d+(\.\d+)?$/.test(text)) throw new Error(`${label}: enter a positive number.`);
  return Number(text);
}

function selectedYear() {
  return years[$("year").selectedIndex];
}

function fillRows(tbody, rows) {
  tbody.innerHTML = "";
  for (const cells of rows) {
    const tr = document.createElement("tr");
    for (const [text, cls] of cells) {
      const td = document.createElement("td");
      td.textContent = text;
      if (cls) td.className = cls;
      tr.appendChild(td);
    }
    tbody.appendChild(tr);
  }
}

function showYear() {
  const year = selectedYear();
  $("result").hidden = true;
  $("category").innerHTML = "";
  for (const t of year.thresholds) $("category").add(new Option(t.category));

  fillRows($("ruleValues").tBodies[0], [
    ["Minimum tax", fmt(year.minimumTax)],
    ["New taxpayer minimum tax", fmt(year.newTaxpayerMinimumTax)],
    ["Salary exemption %", year.salaryExemptPercent],
    ["Salary exemption cap", fmt(year.salaryExemptCap)],
    ["Rebate % of investment", year.rebateInvestmentPercent],
    ["Rebate % of taxable income", year.rebateIncomePercent],
    ["Rebate cap", fmt(year.rebateCap)],
    ["Disabled child extra threshold", fmt(year.disabledDependentExtra)]
  ].map(([label, value]) => [[label], [String(value), "num"]]));
  fillRows($("ruleThresholds").tBodies[0], year.thresholds.map(t => [[t.category], [fmt(t.amount), "num"]]));
  fillRows($("ruleSlabs").tBodies[0], year.slabs.map(s => [[s.amount != null ? fmt(s.amount) : "Rest"], [`${s.rate}%`, "num"]]));
}

function showYears(list) {
  const previous = $("year").value;
  years = list;
  $("year").innerHTML = "";
  for (const y of years) $("year").add(new Option(y.name));
  $("year").selectedIndex = years.some(y => y.name === previous)
    ? years.findIndex(y => y.name === previous)
    : years.length - 1;
  showYear();
}

$("year").addEventListener("change", showYear);

$("form").addEventListener("submit", e => {
  e.preventDefault();
  const year = selectedYear();
  if (!year) return;
  let input;
  try {
    input = {
      salary: readAmount("salary", "Salary"),
      otherIncome: readAmount("otherIncome", "Other income"),
      investment: readAmount("investment", "Investment"),
      alreadyPaid: readAmount("alreadyPaid", "Tax already paid")
    };
  } catch (err) {
    $("error").textContent = err.message;
    $("error").hidden = false;
    return;
  }
  $("error").hidden = true;

  const category = year.thresholds[$("category").selectedIndex];
  input.threshold = category.amount + ($("disabledDependent").checked ? year.disabledDependentExtra : 0);
  input.newTaxpayer = $("newTaxpayer").checked;
  const r = calculate(year, input);

  fillRows($("lines").tBodies[0], r.lines.map(l => [[l.slab], [fmt(l.income), "num"], [`${l.rate}%`, "num"], [fmt(l.tax), "num"]]));
  const summary = [
    ["Salary exemption", r.exemption],
    ["Taxable income", r.taxable],
    ["Tax on slabs", r.grossTax],
    ["Max investable amount", r.maxInvestment],
    ["Can still invest", Math.max(r.maxInvestment - input.investment, 0)],
    ["Investment rebate", -r.rebate],
    ["Minimum tax", r.minimumTax],
    ["Net tax liability", r.netTax, true],
    ["Already paid", -input.alreadyPaid],
    [r.payable >= 0 ? "Tax payable" : "Refundable", Math.abs(r.payable), true],
    ["Monthly (net tax / 12)", round(r.netTax / 12)]
  ];
  fillRows($("summary").tBodies[0], summary.map(([label, value]) => [[label], [fmt(value), "num"]]));
  summary.forEach(([, , total], i) => { if (total) $("summary").tBodies[0].rows[i].className = "total"; });
  $("result").hidden = false;
  $("result").scrollIntoView({ behavior: "smooth" });
});

async function loadRules() {
  const saved = localStorage.getItem("taxRules");
  if (saved) {
    showYears(parseYears(JSON.parse(saved)));
    $("status").textContent = `Using saved rules from ${localStorage.getItem("taxRulesAt")}.`;
  }
  try {
    const response = await fetch(`${DATABASE_URL}/taxRules/years.json`, { cache: "no-store" });
    if (!response.ok) throw new Error(`HTTP ${response.status}`);
    const data = await response.json();
    showYears(parseYears(data));
    const at = new Date().toLocaleString();
    localStorage.setItem("taxRules", JSON.stringify(data));
    localStorage.setItem("taxRulesAt", at);
    $("status").textContent = `Tax rules loaded from Firebase at ${at}.`;
  } catch (err) {
    $("status").textContent = saved
      ? `Could not load rules from Firebase (${err.message}). Using saved rules from ${localStorage.getItem("taxRulesAt")}.`
      : `Could not load tax rules (${err.message}). Connect to the internet and reload.`;
  }
}

loadRules();

if ("serviceWorker" in navigator) navigator.serviceWorker.register("sw.js");
