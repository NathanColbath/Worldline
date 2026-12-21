// Builds the January 1400 world: the modern province shapes regrouped under the realms of 1400.
// Inputs (tools/medieval/):
//   realms-1400.json     realm table (code, name, government, religion, culture, techGroup, capital, ruler, wealth…)
//   territory-1400.json  provinceId -> realm code, or "" for native or empty land
//   names-1400.json      provinceId -> period name (optional per province)
//   cities-1400.json     [name, lon, lat, provinceId, isCapital]
//   natives-1400.json    provinceId -> { people, density: dense | medium | sparse }
// Outputs:
//   client/public/map/world-1400.json            projected geometry, period names, realm outlines, cities
//   server/Worldline.Api/Data/medieval-1400.json  scenario
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { geoNaturalEarth1 } from "d3-geo";
import polygonClipping from "polygon-clipping";
import seedrandom from "seedrandom";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "../..");
const rng = seedrandom("worldline-1400");
const read = f => JSON.parse(fs.readFileSync(path.join(here, f), "utf8"));
const fmt = v => Math.round(v * 10) / 10;

const world = JSON.parse(fs.readFileSync(path.join(root, "client/public/map/world.json"), "utf8"));
const modern = JSON.parse(fs.readFileSync(path.join(root, "server/Worldline.Api/Data/modern.json"), "utf8"));
const realmsRaw = read("realms-1400.json");
const realms = Array.isArray(realmsRaw) ? realmsRaw : realmsRaw.realms ?? Object.values(realmsRaw);
const territory = read("territory-1400.json");
const names = fs.existsSync(path.join(here, "names-1400.json")) ? read("names-1400.json") : {};
const citiesRaw = fs.existsSync(path.join(here, "cities-1400.json")) ? read("cities-1400.json") : [];
const natives = fs.existsSync(path.join(here, "natives-1400.json")) ? read("natives-1400.json") : {};

const proj = JSON.parse(fs.readFileSync(path.join(here, "out/projection.json"), "utf8"));
const projection = geoNaturalEarth1().scale(proj.scale ?? proj.k).translate(proj.translate ?? [proj.tx, proj.ty]);

const byId = new Map(modern.provinces.map(p => [p.id, p]));
const realmByCode = new Map(realms.map(r => [r.code, r]));
const problems = [];

// ---------------------------------------------------------------- ownership
const owner = {};
for (const p of modern.provinces) {
  let c = territory[p.id];
  if (c === undefined) { problems.push(`no territory entry for ${p.id}`); c = ""; }
  if (c && !realmByCode.has(c)) { problems.push(`${p.id} owned by unknown realm ${c}`); c = ""; }
  owner[p.id] = c;
}
for (const r of realms) {
  if (!modern.provinces.some(p => owner[p.id] === r.code)) problems.push(`realm ${r.code} has no provinces`);
  if (r.capital && owner[r.capital] !== r.code) {
    const mine = modern.provinces.filter(p => owner[p.id] === r.code).sort((a, b) => b.population - a.population)[0];
    problems.push(`capital ${r.capital} of ${r.code} not owned by it${mine ? `; using ${mine.id}` : ""}`);
    r.capital = mine?.id ?? null;
  }
  if (!r.capital) r.capital = modern.provinces.filter(p => owner[p.id] === r.code).sort((a, b) => b.population - a.population)[0]?.id ?? null;
}

// ---------------------------------------------------------------- provinces
const DEV = { western: 4, eastern: 3, muslim: 4, indian: 3.5, chinese: 4.5, nomad: 1.5, sub_saharan: 2, mesoamerican: 2.5, andean: 2.5, north_american: 1, oceanic: 1 };
const TERRAIN_FIX = { tundra: "tundra" };
const SILVER = new Set(["CZE-01", "CZE-02", "CZE-03"]);
const isSilver = p => SILVER.has(p.id) || /saxony|sachsen|bohemia|kutn|tyrol|tirol|potos|zacatecas|serbia|bosnia/i.test(p.name);
const SPICE_REGIONS = new Set(["indies", "india_south"]);
const SILK = /zhejiang|jiangsu|sichuan|guangdong|gilan|mazandaran|bursa|calabria/i;

function regionOf(p) {
  // Same rules as the server's Geography.RegionOf, done there on load when absent; here only for resources.
  return null;
}

const outProvinces = modern.provinces.map(p => {
  const code = owner[p.id];
  const realm = realmByCode.get(code);
  const nat = natives[p.id];
  let resource = { oil: "none", gas: "none", uranium: "none", coal: "iron", rare_earths: "none" }[p.resource] ?? p.resource;
  if (isSilver(p)) resource = "silver";
  if (SILK.test(p.name)) resource = "silk";
  const lonlat = [p.lon, p.lat];
  const spiceCoast = p.coastal && ((p.lon > 72 && p.lon < 78 && p.lat > 7 && p.lat < 16) || (p.lon > 79 && p.lon < 82 && p.lat > 5 && p.lat < 10)
    || (p.lon > 120 && p.lon < 135 && p.lat > -10 && p.lat < 5) || (p.lon > 95 && p.lon < 120 && p.lat > -8 && p.lat < 6));
  if (spiceCoast) resource = "spices";
  const out = {
    id: p.id, name: names[p.id] || p.name, owner: code, lon: p.lon, lat: p.lat, area: p.area,
    terrain: TERRAIN_FIX[p.terrain] ?? p.terrain, resource, coastal: p.coastal,
    isCapital: !!realm && realm.capital === p.id, population: 0, development: 1, industry: 0,
    neighbors: p.neighbors, seaNeighbors: p.seaNeighbors,
    religion: realm?.religion ?? "", culture: realm?.culture ?? "",
  };
  if (!code) {
    const density = nat?.density ?? "sparse";
    const per = density === "dense" ? 0.9 : density === "medium" ? 0.3 : 0.07;
    const k = Math.round(Math.max(1, p.area * per * (p.terrain === "desert" || p.terrain === "tundra" ? 0.3 : 1)));
    out.nativePeople = nat?.people ?? "";
    out.natives = k;
    out.population = Math.round(k) / 1000;
    out.religion = nat?.religion ?? (p.lon < -30 ? "animist" : p.lon > 110 && p.lat < -10 ? "animist" : "animist");
    out.culture = nat?.people ? nat.people.toLowerCase().replace(/[^a-z]+/g, "_") : "native";
  }
  return out;
});

// Distribute each realm's population over its provinces: today's people, damped, plus a capital bonus.
for (const r of realms) {
  const mine = outProvinces.filter(p => p.owner === r.code);
  if (!mine.length) continue;
  const w = mine.map(p => Math.pow(Math.max(0.02, byId.get(p.id).population), 0.6) * (p.isCapital ? 2 : 1) * (p.terrain === "desert" ? 0.5 : p.terrain === "tundra" ? 0.2 : 1));
  const sum = w.reduce((a, b) => a + b, 0);
  const base = DEV[r.techGroup] ?? 2;
  const perCap = (r.wealth ?? 1) / Math.max(r.population ?? 1, 0.01);
  mine.forEach((p, i) => {
    p.population = Math.round((r.population ?? 1) * (w[i] / sum) * 1000) / 1000;
    const modernDev = byId.get(p.id).development;
    const dev = base + (modernDev - 5) * 0.25 + (p.isCapital ? 2 : 0) + (p.coastal ? 0.4 : 0) + Math.log2(Math.max(0.2, perCap / 2)) * 0.6 + (rng() - 0.5);
    p.development = Math.max(1, Math.min(9, Math.round(dev)));
    p.industry = Math.max(0, Math.min(8, p.development - 2 + Math.round(rng() * 2 - 1)));
  });
}

// ---------------------------------------------------------------- nations
const COLORS = ["#b5473a", "#3a6fb5", "#c9a43a", "#4a8a52", "#8a4ab5", "#3aa5a0", "#b5713a", "#6a7d3a", "#a03a6e", "#5b5bb0", "#9c8a5a", "#3a8a7a"];
const nations = realms.filter(r => modern.provinces.some(p => owner[p.id] === r.code)).map((r, i) => ({
  code: r.code, name: r.name, short: r.short ?? "", color: r.color ?? COLORS[i % COLORS.length],
  population: r.population ?? 1, gdp: r.wealth ?? 1, government: r.government ?? "feudal_monarchy",
  military: r.army ?? 5, quality: r.quality ?? 0.8, capitalProvince: r.capital,
  religion: r.religion ?? "", culture: r.culture ?? "", techGroup: r.techGroup ?? "western",
  overlord: r.overlord && realmByCode.has(r.overlord) ? r.overlord : "", hre: !!r.hre, dynasty: r.dynasty ?? "",
  ruler: r.ruler ?? null, heir: r.heir ?? null, navy: r.navy ?? 0, rank: r.rank ?? 3,
  goals: r.goals ?? "", description: r.description ?? "",
})).sort((a, b) => b.gdp - a.gdp);
const emperor = realms.find(r => r.emperor)?.code ?? "";

// ---------------------------------------------------------------- geometry
function rings(d) {
  const out = [];
  for (const part of d.split("M").filter(Boolean)) {
    const pts = part.replace(/Z/g, "").split("L").map(s => s.split(",").map(Number)).filter(x => x.length === 2 && x.every(Number.isFinite));
    if (pts.length >= 3) out.push(pts);
  }
  return out;
}
const toPath = polys => polys.map(poly => poly.map(ring => "M" + ring.map(([x, y]) => `${fmt(x)},${fmt(y)}`).join("L") + "Z").join("")).join("");
const mapById = new Map(world.provinces.map(p => [p.id, p]));
console.time("outlines");
const countries = nations.map(n => {
  const polys = world.provinces.filter(p => owner[p.id] === n.code).map(p => rings(p.d).map(r => [r]));
  let merged = [];
  try {
    merged = polygonClipping.union(...polys.flat().map(x => [x]));
  } catch (e) {
    problems.push(`outline union failed for ${n.code}: ${e.message}`);
    merged = polys.flat().map(x => [x[0]]);
  }
  return { c: n.code, d: toPath(merged) };
});
console.timeEnd("outlines");

const cities = citiesRaw.map(c => {
  const [name, lon, lat, pid, cap] = Array.isArray(c) ? c : [c.n ?? c.name, c.lon, c.lat, c.p ?? c.province, c.cap ?? c.capital];
  const [x, y] = projection([lon, lat]);
  return { n: name, x: fmt(x), y: fmt(y), p: pid, cap: !!cap };
}).filter(c => mapById.has(c.p));

const mapOut = {
  width: world.width, height: world.height, version: 1400,
  provinces: world.provinces.map(p => ({ ...p, n: names[p.id] || p.n, c: owner[p.id] ?? "" })),
  countries,
  cities,
};
const scenario = {
  id: "medieval-1400", name: "The Age of Kings", era: "medieval", mapFile: "world-1400.json", mapVersion: 1400,
  description: "January 1400. Timur ravages Asia, the Ottomans blockade Constantinople, England and France glare across a fragile truce, two popes claim Saint Peter's throne, and beyond the Ocean Sea lie lands no European has seen. A dark and violent age: every realm is playable.",
  startYear: 1400, startMonth: 1, emperor,
  nations, provinces: outProvinces,
};

fs.writeFileSync(path.join(root, "client/public/map/world-1400.json"), JSON.stringify(mapOut));
fs.writeFileSync(path.join(root, "server/Worldline.Api/Data/medieval-1400.json"), JSON.stringify(scenario, null, 1));

const unowned = outProvinces.filter(p => !p.owner).length;
console.log(`realms ${nations.length}, provinces ${outProvinces.length}, native/unclaimed ${unowned}, cities ${cities.length}`);
console.log(`world population ${fmt(outProvinces.reduce((a, p) => a + p.population, 0))}M, wealth ${fmt(nations.reduce((a, n) => a + n.gdp, 0))}M ducats`);
if (problems.length) console.log(`${problems.length} problems:\n  ` + problems.slice(0, 40).join("\n  "));
