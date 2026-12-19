// Builds Worldline's province map from Natural Earth admin-1 states and provinces (public domain).
// Real first-level divisions are kept where a country has a sensible number; countries with very fine
// divisions are merged into their official regions, or clustered to a size suited to the country.
// A shared-arc topology keeps borders gap-free and gives exact adjacency. Outputs:
//   client/public/map/world.json              projected geometry for the client
//   server/Worldline.Api/Data/modern.json      scenario: nations + province attributes
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { topology } from "topojson-server";
import { presimplify, simplify, quantile } from "topojson-simplify";
import * as topojson from "topojson-client";
import { geoNaturalEarth1, geoPath, geoArea, geoCentroid, geoContains } from "d3-geo";
import seedrandom from "seedrandom";
import { STATS, ENERGY_STATES } from "./nation-stats.mjs";
import { CITIES } from "./cities.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "..");
const rng = seedrandom("worldline-admin1-1");
const W = 2400, H = 1200;

// ---------------------------------------------------------------- source data
console.time("load");
const src = JSON.parse(fs.readFileSync(path.join(here, "data/ne_10m_admin_1_states_provinces.geojson"), "utf8"));
console.timeEnd("load");

const SOVEREIGN = { GB1: "GBR", FR1: "FRA", NL1: "NLD", US1: "USA", DN1: "DNK", FI1: "FIN", AU1: "AUS", NZ1: "NZL", CH1: "CHN", KA1: "KAZ", CU1: "USA" };
const ALIAS = { SDS: "SSD", SAH: "MAR", KAS: "IND", VAT: "ITA", SMR: "ITA", MCO: "FRA", PSX: "PSE", ALD: "FIN" };
const DROP = new Set(["ATA", "PGA", "CLP", "CSI", "ATF", "HMD", "SGS", "IOT", "UMI", "ESB", "WSB", "USG", "KAB"]);
const PRETTY = {
  "United States of America": "United States", "Democratic Republic of the Congo": "DR Congo", "Republic of the Congo": "Congo",
  "The Bahamas": "Bahamas", "Macedonia": "North Macedonia", "Swaziland": "Eswatini", "East Timor": "Timor-Leste",
  "Guinea Bissau": "Guinea-Bissau", "S. Sudan": "South Sudan", "Federated States of Micronesia": "Micronesia",
  "Gaza Strip": "Palestine", "United Republic of Tanzania": "Tanzania", "Republic of Serbia": "Serbia", "Czechia": "Czechia",
  "Ivory Coast": "Côte d'Ivoire", "Northern Cyprus": "Northern Cyprus", "Somaliland": "Somaliland",
};
const statsByCode = new Map(Object.values(STATS).filter(s => s.length > 1).map(s => [s[0], s]));

function nationOf(p) {
  if (DROP.has(p.adm0_a3)) return null;
  if (ALIAS[p.adm0_a3]) return ALIAS[p.adm0_a3];
  if (statsByCode.has(p.adm0_a3)) return p.adm0_a3;
  if (SOVEREIGN[p.sov_a3] && p.adm0_a3 !== p.sov_a3) return SOVEREIGN[p.sov_a3];
  return p.adm0_a3;
}

const features = [];
const nationName = new Map();
for (const f of src.features) {
  const code = nationOf(f.properties);
  if (!code || !f.geometry) continue;
  f.properties._code = code;
  features.push(f);
  if (!nationName.has(code) || f.properties.adm0_a3 === code)
    nationName.set(code, PRETTY[f.properties.admin] ?? f.properties.admin);
}
if (nationName.has("PSE")) nationName.set("PSE", "Palestine");
console.log("features", features.length, "nations", nationName.size);

// ---------------------------------------------------------------- topology + simplification
console.time("topology");
let topo = topology({ p: { type: "FeatureCollection", features } }, 1e6);
topo = presimplify(topo);
topo = simplify(topo, quantile(topo, 0.10));
console.timeEnd("topology");
const geoms = topo.objects.p.geometries; // same order as `features`

// ---------------------------------------------------------------- grouping into provinces
const byNation = new Map();
geoms.forEach((g, i) => {
  const code = features[i].properties._code;
  if (!byNation.has(code)) byNation.set(code, []);
  byNation.get(code).push(i);
});

const areaKm2 = i => geoArea(features[i]) * 6371 * 6371;
const centroidOf = i => geoCentroid(features[i]);

function kmeans(idx, k) {
  const pts = idx.map(i => ({ i, c: centroidOf(i), w: Math.sqrt(areaKm2(i) + 1) }));
  const centers = [pts[Math.floor(rng() * pts.length)].c];
  while (centers.length < k) {
    const d = pts.map(p => Math.min(...centers.map(c => (p.c[0] - c[0]) ** 2 + (p.c[1] - c[1]) ** 2)));
    let r = rng() * d.reduce((a, b) => a + b, 0), j = 0;
    while ((r -= d[j]) > 0 && j < d.length - 1) j++;
    centers.push(pts[j].c);
  }
  let assign = new Array(pts.length).fill(0);
  for (let it = 0; it < 20; it++) {
    assign = pts.map(p => { let b = 0, bd = Infinity; centers.forEach((c, j) => { const dd = (p.c[0] - c[0]) ** 2 + (p.c[1] - c[1]) ** 2; if (dd < bd) { bd = dd; b = j; } }); return b; });
    centers.forEach((_, j) => {
      const m = pts.filter((_, n) => assign[n] === j);
      if (!m.length) return;
      const w = m.reduce((a, p) => a + p.w, 0);
      centers[j] = [m.reduce((a, p) => a + p.c[0] * p.w, 0) / w, m.reduce((a, p) => a + p.c[1] * p.w, 0) / w];
    });
  }
  const groups = new Map();
  pts.forEach((p, n) => { if (!groups.has(assign[n])) groups.set(assign[n], []); groups.get(assign[n]).push(p.i); });
  return [...groups.values()];
}

const groups = []; // { code, members: [featureIdx], name }
for (const [code, idx] of byNation) {
  const area = idx.reduce((a, i) => a + areaKm2(i), 0);
  const target = Math.max(1, Math.round(Math.max(2, Math.pow(area, 0.4) / 5.5)));
  let parts;
  if (idx.length <= target) parts = idx.map(i => [i]);
  else {
    // Official regions where most divisions carry one; untagged ones (overseas, enclaves) stand alone.
    const regions = new Map();
    const loose = [];
    for (const i of idx) {
      const r = features[i].properties.region;
      if (!r) { loose.push(i); continue; }
      if (!regions.has(r)) regions.set(r, []);
      regions.get(r).push(i);
    }
    const tagged = idx.length - loose.length;
    if (tagged >= idx.length * 0.8 && regions.size >= Math.max(2, target * 0.3) && regions.size <= target * 1.25)
      parts = [...regions.values(), ...loose.map(i => [i])];
    else parts = kmeans(idx, Math.min(idx.length, target));
  }
  for (const members of parts) {
    const byArea = [...members].sort((a, b) => areaKm2(b) - areaKm2(a));
    const region = members.length > 1 ? features[members[0]].properties.region : null;
    const sameRegion = region && members.every(i => features[i].properties.region === region);
    let name = sameRegion ? region : features[byArea[0]].properties.name ?? nationName.get(code);
    if (!sameRegion && members.length > 1 && !features[byArea[0]].properties.region) name = features[byArea[0]].properties.name;
    groups.push({ code, members, name: name || nationName.get(code) });
  }
}
console.log("provinces", groups.length);

// ---------------------------------------------------------------- projection + geometry
const allLand = { type: "FeatureCollection", features: features.map((f, i) => ({ type: "Feature", geometry: fixWinding(topojson.feature(topo, geoms[i]).geometry) })) };
const projection = geoNaturalEarth1().fitExtent([[10, 10], [W - 10, H - 10]], allLand);

function projectedRings(geometry) {
  const rings = [];
  let cur = null;
  const ctx = {
    moveTo(x, y) { cur = [[x, y]]; rings.push(cur); },
    lineTo(x, y) { cur.push([x, y]); },
    closePath() { if (cur && cur.length) cur.push(cur[0]); },
    arc() {}, rect() {},
  };
  geoPath(projection, ctx)(geometry);
  return rings.filter(r => r.length >= 4);
}
const fmt = v => Math.round(v * 10) / 10;
function toPath(rings) {
  let d = "";
  for (const r of rings) {
    const pts = [];
    for (const [x, y] of r.slice(0, -1)) {
      const p = [fmt(x), fmt(y)];
      const last = pts[pts.length - 1];
      if (!last || last[0] !== p[0] || last[1] !== p[1]) pts.push(p);
    }
    if (pts.length >= 3) d += "M" + pts.map(p => p[0] + "," + p[1]).join("L") + "Z";
  }
  return d;
}
function ringArea(r) { let a = 0; for (let i = 0; i < r.length - 1; i++) a += r[i][0] * r[i + 1][1] - r[i + 1][0] * r[i][1]; return a / 2; }
function pointInRing(pt, r) {
  let inside = false;
  for (let i = 0, j = r.length - 1; i < r.length; j = i++) {
    const [xi, yi] = r[i], [xj, yj] = r[j];
    if ((yi > pt[1]) !== (yj > pt[1]) && pt[0] < ((xj - xi) * (pt[1] - yi)) / (yj - yi) + xi) inside = !inside;
  }
  return inside;
}
function inRings(pt, rings) { let c = 0; for (const r of rings) if (pointInRing(pt, r)) c++; return c % 2 === 1; }
function labelPoint(rings) {
  let best = rings[0], ba = -1;
  for (const r of rings) { const a = Math.abs(ringArea(r)); if (a > ba) { ba = a; best = r; } }
  let cx = 0, cy = 0, a = 0;
  for (let i = 0; i < best.length - 1; i++) { const f = best[i][0] * best[i + 1][1] - best[i + 1][0] * best[i][1]; a += f; cx += (best[i][0] + best[i + 1][0]) * f; cy += (best[i][1] + best[i + 1][1]) * f; }
  let c = Math.abs(a) > 1e-9 ? [cx / (3 * a), cy / (3 * a)] : best[0];
  if (!inRings(c, rings)) {
    // Best interior sample: the point farthest from the ring edge among a grid of candidates.
    const xs = best.map(p => p[0]), ys = best.map(p => p[1]);
    const [x0, x1, y0, y1] = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
    let bd = -1;
    for (let gx = 1; gx < 12; gx++) for (let gy = 1; gy < 12; gy++) {
      const p = [x0 + (x1 - x0) * gx / 12, y0 + (y1 - y0) * gy / 12];
      if (!inRings(p, [best])) continue;
      let dmin = Infinity;
      for (let i = 0; i < best.length - 1; i += 2) dmin = Math.min(dmin, Math.hypot(best[i][0] - p[0], best[i][1] - p[1]));
      if (dmin > bd) { bd = dmin; c = p; }
    }
  }
  return c;
}

/** d3 reads polygon winding on the sphere: a ring wound the wrong way means "the whole globe except this". Fix those. */
function fixWinding(geom) {
  const fixPoly = rings => {
    const poly = { type: "Polygon", coordinates: rings };
    return geoArea(poly) > 2 * Math.PI ? rings.map(r => [...r].reverse()) : rings;
  };
  if (geom.type === "Polygon") return { ...geom, coordinates: fixPoly(geom.coordinates) };
  if (geom.type === "MultiPolygon") return { ...geom, coordinates: geom.coordinates.map(fixPoly) };
  return geom;
}

console.time("merge");
const provinces = groups.map((gr, gi) => {
  const merged = fixWinding(topojson.merge(topo, gr.members.map(i => geoms[i])));
  const rings = projectedRings(merged);
  const area = rings.reduce((s, r) => s + Math.abs(ringArea(r)), 0);
  return { ...gr, gi, merged, rings, area, lp: rings.length ? labelPoint(rings) : null };
}).filter(p => p.rings.length && p.area > 0.002);
console.timeEnd("merge");

// ---------------------------------------------------------------- adjacency (exact, from shared arcs)
const featNeighbors = topojson.neighbors(geoms);
const provOfFeature = new Map();
provinces.forEach((p, pi) => p.members.forEach(i => provOfFeature.set(i, pi)));
provinces.forEach(p => { p.neighbors = new Set(); p.seaNeighbors = new Set(); });
featNeighbors.forEach((nbrs, i) => {
  const a = provOfFeature.get(i);
  if (a == null) return;
  for (const j of nbrs) { const b = provOfFeature.get(j); if (b != null && b !== a) { provinces[a].neighbors.add(b); provinces[b].neighbors.add(a); } }
});

// Coast: arcs used by only one feature are coastline.
const arcUse = new Map();
const arcsOf = g => g.type === "Polygon" ? g.arcs.flat() : g.type === "MultiPolygon" ? g.arcs.flat(2) : [];
geoms.forEach(g => { for (const a of arcsOf(g)) { const k = a < 0 ? ~a : a; arcUse.set(k, (arcUse.get(k) || 0) + 1); } });
provinces.forEach(p => {
  p.coastal = p.members.some(i => arcsOf(geoms[i]).some(a => arcUse.get(a < 0 ? ~a : a) === 1));
});

// Sea lanes between nearby coastal provinces (~25px, roughly 400 km) that are not land neighbours.
const SEA = 25;
const coastIdx = provinces.map((p, i) => i).filter(i => provinces[i].coastal);
const coastPts = coastIdx.map(i => {
  const pts = [];
  for (const r of provinces[i].rings) { const step = Math.max(1, Math.floor(r.length / 40)); for (let j = 0; j < r.length; j += step) pts.push(r[j]); }
  return pts;
});
const sgrid = new Map();
coastIdx.forEach((pi, n) => {
  for (const [x, y] of coastPts[n]) {
    const kk = `${Math.floor(x / SEA)},${Math.floor(y / SEA)}`;
    if (!sgrid.has(kk)) sgrid.set(kk, new Set());
    sgrid.get(kk).add(n);
  }
});
coastIdx.forEach((pi, n) => {
  const cand = new Set();
  for (const [x, y] of coastPts[n]) {
    const gx = Math.floor(x / SEA), gy = Math.floor(y / SEA);
    for (let dx = -1; dx <= 1; dx++) for (let dy = -1; dy <= 1; dy++) {
      const s = sgrid.get(`${gx + dx},${gy + dy}`);
      if (s) for (const m of s) if (m > n) cand.add(m);
    }
  }
  for (const m of cand) {
    const pj = coastIdx[m];
    if (provinces[pi].neighbors.has(pj)) continue;
    let close = false;
    outer: for (const a of coastPts[n]) for (const b of coastPts[m]) if (Math.hypot(a[0] - b[0], a[1] - b[1]) < SEA) { close = true; break outer; }
    if (close) { provinces[pi].seaNeighbors.add(pj); provinces[pj].seaNeighbors.add(pi); }
  }
});

// ---------------------------------------------------------------- cities and capitals
const cityList = [];
const capitalSources = Object.values(STATS).filter(s => s.length > 1).map(s => [s[4], s[5], s[6], true, s[0]]);
for (const [name, lon, lat, cap, code] of [...capitalSources, ...CITIES.map(c => [...c, false, null])]) {
  const pt = projection([lon, lat]);
  if (!pt) continue;
  let pi = provinces.findIndex(p => geoContains(p.merged, [lon, lat]));
  if (pi < 0) {
    let bd = 8;
    provinces.forEach((p, i) => { if (!p.lp) return; const d = Math.hypot(p.lp[0] - pt[0], p.lp[1] - pt[1]); if (d < bd) { bd = d; pi = i; } });
  }
  if (pi < 0) continue;
  provinces[pi].cities = (provinces[pi].cities || 0) + (cap ? 3 : 1);
  if (cap && (!code || provinces[pi].code === code)) provinces[pi].capitalOf = provinces[pi].code;
  cityList.push({ n: name, x: fmt(pt[0]), y: fmt(pt[1]), pi, cap });
}

// ---------------------------------------------------------------- nations, ids, attributes
const nations = new Map();
for (const [code] of byNation) {
  const s = statsByCode.get(code);
  const ps = provinces.filter(p => p.code === code);
  if (!ps.length) continue;
  const km2 = byNation.get(code).reduce((a, i) => a + areaKm2(i), 0);
  const pop = s ? s[1] : Math.max(0.03, Math.min(60, (km2 * 35) / 1e6));
  nations.set(code, {
    code, name: nationName.get(code) ?? code,
    population: pop, gdp: s ? s[2] : Math.round(pop * 3.2 * 10) / 10,
    government: s ? s[3] : "Republic",
    military: s ? s[7] : Math.round(pop * 1.4),
    quality: s ? s[8] : 0.6,
    color: null, capitalProvince: null,
  });
}

// Stable ids: per nation, ordered north-west to south-east.
const ids = new Map();
for (const code of nations.keys()) {
  const ps = provinces.map((p, i) => ({ p, i })).filter(x => x.p.code === code).sort((a, b) => (a.p.lp[1] - b.p.lp[1]) || (a.p.lp[0] - b.p.lp[0]));
  const seen = {};
  ps.forEach(({ p, i }, n) => {
    ids.set(i, `${code}-${String(n + 1).padStart(2, "0")}`);
    seen[p.name] = (seen[p.name] || 0) + 1;
    if (seen[p.name] > 1) p.name = `${p.name} (${seen[p.name]})`;
  });
  const cap = ps.find(x => x.p.capitalOf === code) ?? ps.reduce((b, x) => (!b || (x.p.cities || 0) > (b.p.cities || 0) || x.p.area > b.p.area * 3 ? x : b), null);
  if (cap) { cap.p.isCapital = true; nations.get(code).capitalProvince = ids.get(cap.i); }
}

function pick(weighted) {
  const total = weighted.reduce((s, [, w]) => s + w, 0);
  let r = rng() * total;
  for (const [v, w] of weighted) { if ((r -= w) <= 0) return v; }
  return weighted[0][0];
}
function terrainFor(lat) {
  const a = Math.abs(lat);
  if (a > 62) return pick([["tundra", 70], ["forest", 20], ["mountains", 10]]);
  if (a > 35) return pick([["plains", 40], ["forest", 30], ["hills", 20], ["mountains", 10]]);
  if (a > 15) return pick([["desert", 30], ["plains", 32], ["hills", 22], ["mountains", 16]]);
  return pick([["jungle", 40], ["plains", 30], ["hills", 20], ["mountains", 10]]);
}
function resourceFor(code, coastal) {
  const energy = ENERGY_STATES.has(code);
  return pick([
    ["grain", 22], ["timber", 12], ["iron", 10], ["coal", 9], ["oil", energy ? 28 : 6], ["gas", energy ? 14 : 4],
    ["rare_earths", 3], ["gold", 4], ["uranium", 2], ["copper", 6], ["fish", coastal ? 14 : 0], ["none", 10],
  ]);
}

let hue = 17;
const sortedNations = [...nations.values()].sort((a, b) => b.gdp - a.gdp);
for (const n of sortedNations) {
  hue = (hue + 137.508) % 360;
  const s = 26 + Math.floor(rng() * 20), l = 40 + Math.floor(rng() * 16);
  n.color = `hsl(${Math.round(hue)}, ${s}%, ${l}%)`;
}

const outProvinces = [];
for (const code of nations.keys()) {
  const n = nations.get(code);
  const list = provinces.map((p, i) => ({ p, i })).filter(x => x.p.code === code);
  const weights = list.map(({ p }) => Math.pow(p.area + 0.01, 0.35) * (1 + (p.cities || 0) * 0.8) * (p.isCapital ? 2 : 1) * (0.8 + rng() * 0.4));
  const wsum = weights.reduce((a, b) => a + b, 0);
  list.forEach(({ p, i }, k) => {
    const [lon, lat] = projection.invert(p.lp);
    const devBase = Math.max(1, Math.min(10, Math.round(Math.log10((n.gdp / n.population) * 1000 + 1) * 2.2 - 3 + (p.isCapital ? 2 : 0) + (p.cities ? 1 : 0) + (rng() * 2 - 1))));
    outProvinces.push({
      id: ids.get(i), name: p.name, owner: code,
      lon: fmt(lon), lat: fmt(lat), area: fmt(p.area),
      terrain: terrainFor(lat), resource: resourceFor(code, p.coastal),
      coastal: p.coastal, isCapital: !!p.isCapital,
      population: Math.round(n.population * (weights[k] / wsum) * 1000) / 1000,
      development: devBase,
      industry: Math.max(0, Math.min(10, devBase - 2 + Math.round(rng() * 3))),
      neighbors: [...p.neighbors].map(j => ids.get(j)).filter(Boolean),
      seaNeighbors: [...p.seaNeighbors].map(j => ids.get(j)).filter(Boolean),
    });
  });
}

const countryOutlines = [...nations.keys()].map(code => {
  const members = provinces.filter(p => p.code === code).flatMap(p => p.members);
  return { c: code, d: toPath(projectedRings(fixWinding(topojson.merge(topo, members.map(i => geoms[i]))))) };
});

const scenario = {
  id: "modern", name: "Modern Day", mapVersion: 2,
  description: "The world as it stands at the start of 2027. Every nation is playable.",
  startYear: 2027, startMonth: 1,
  nations: sortedNations,
  provinces: outProvinces,
};
const mapOut = {
  width: W, height: H, version: 2,
  provinces: provinces.map((p, i) => ({ id: ids.get(i), n: p.name, c: p.code, d: toPath(p.rings), x: fmt(p.lp[0]), y: fmt(p.lp[1]) })).filter(p => p.id),
  countries: countryOutlines,
  cities: cityList.map(c => ({ n: c.n, x: c.x, y: c.y, p: ids.get(c.pi), cap: c.cap })),
};

fs.mkdirSync(path.join(root, "client/public/map"), { recursive: true });
fs.writeFileSync(path.join(root, "client/public/map/world.json"), JSON.stringify(mapOut));
fs.writeFileSync(path.join(root, "server/Worldline.Api/Data/modern.json"), JSON.stringify(scenario, null, 1));

const isolated = outProvinces.filter(p => !p.neighbors.length && !p.seaNeighbors.length).length;
console.log(`nations=${nations.size} provinces=${outProvinces.length} isolated=${isolated} cities=${cityList.length}`);
console.log(`map=${(fs.statSync(path.join(root, "client/public/map/world.json")).size / 1e6).toFixed(2)}MB`);
for (const c of ["USA", "DEU", "FRA", "GBR", "RUS", "ITA", "UKR", "POL", "SVN", "TUR"]) {
  const ps = outProvinces.filter(p => p.owner === c);
  console.log(c, ps.length, ps.slice(0, 6).map(p => `${p.name}[${p.neighbors.length}/${p.seaNeighbors.length}]`).join(", "));
}
