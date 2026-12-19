// Builds the province map for Worldline from world-atlas country shapes.
// Each country is split into provinces with a Lloyd-relaxed Voronoi diagram, clipped
// to the country's coastline. Outputs:
//   client/public/map/world.json              (projected SVG geometry for the client)
//   server/Worldline.Api/Data/modern.json      (scenario: nations + province attributes)
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import * as topojson from "topojson-client";
import { geoNaturalEarth1, geoPath, geoArea, geoCentroid } from "d3-geo";
import { Delaunay } from "d3-delaunay";
import polygonClipping from "polygon-clipping";
import seedrandom from "seedrandom";
import { STATS, ENERGY_STATES } from "./nation-stats.mjs";
import { CITIES } from "./cities.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "..");
const rng = seedrandom("worldline-1");

const W = 2400, H = 1200;
const topo = JSON.parse(fs.readFileSync(path.join(here, "node_modules/world-atlas/countries-50m.json"), "utf8"));
const features = topojson.feature(topo, topo.objects.countries).features.filter(f => f.properties.name !== "Antarctica");

const projection = geoNaturalEarth1().fitExtent([[10, 10], [W - 10, H - 10]], { type: "FeatureCollection", features });
const pathGen = geoPath(projection);

// ---------- nations ----------
const nations = new Map(); // code -> nation
const usedCodes = new Set(Object.values(STATS).map(s => s[0]));
function codeFor(name) {
  const s = STATS[name];
  if (s) return s[0];
  let base = name.replace(/[^A-Za-z]/g, "").toUpperCase().slice(0, 3).padEnd(3, "X");
  let c = base, i = 0;
  while (usedCodes.has(c) && !nations.has(c)) c = base.slice(0, 2) + String.fromCharCode(65 + (i++ % 26));
  usedCodes.add(c);
  return c;
}

const groups = new Map(); // code -> { name, features: [] }
for (const f of features) {
  const name = f.properties.name;
  const code = codeFor(name);
  if (!groups.has(code)) groups.set(code, { name, features: [] });
  const g = groups.get(code);
  g.features.push(f);
  // Prefer the sovereign's own name (the entry with full stats).
  if (STATS[name] && STATS[name].length > 1) g.name = name;
}

const prettyName = {
  "United States of America": "United States", "Dem. Rep. Congo": "DR Congo", "Central African Rep.": "Central African Republic",
  "Dominican Rep.": "Dominican Republic", "Bosnia and Herz.": "Bosnia and Herzegovina", "S. Sudan": "South Sudan",
  "Eq. Guinea": "Equatorial Guinea", "N. Cyprus": "Northern Cyprus", "Solomon Is.": "Solomon Islands",
  "Marshall Is.": "Marshall Islands", "Antigua and Barb.": "Antigua and Barbuda", "St. Vin. and Gren.": "Saint Vincent",
  "St. Kitts and Nevis": "Saint Kitts and Nevis", "eSwatini": "Eswatini", "Macedonia": "North Macedonia",
};

// ---------- geometry helpers ----------
function projectedRings(feature) {
  const rings = [];
  let cur = null;
  const ctx = {
    moveTo(x, y) { cur = [[x, y]]; rings.push(cur); },
    lineTo(x, y) { cur.push([x, y]); },
    closePath() { if (cur && cur.length) cur.push(cur[0]); },
    arc() {}, rect() {},
  };
  geoPath(projection, ctx)(feature);
  return rings.filter(r => r.length >= 4);
}
function ringArea(r) { let a = 0; for (let i = 0; i < r.length - 1; i++) a += r[i][0] * r[i + 1][1] - r[i + 1][0] * r[i][1]; return a / 2; }
function multiArea(mp) { return mp.reduce((s, poly) => s + poly.reduce((t, r, i) => t + (i === 0 ? 1 : -1) * Math.abs(ringArea(r)), 0), 0); }
function pointInRing(pt, r) {
  let inside = false;
  for (let i = 0, j = r.length - 1; i < r.length; j = i++) {
    const [xi, yi] = r[i], [xj, yj] = r[j];
    if ((yi > pt[1]) !== (yj > pt[1]) && pt[0] < ((xj - xi) * (pt[1] - yi)) / (yj - yi) + xi) inside = !inside;
  }
  return inside;
}
function pointInMulti(pt, mp) { return mp.some(poly => pointInRing(pt, poly[0]) && !poly.slice(1).some(h => pointInRing(pt, h))); }
function bbox(mp) {
  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
  for (const poly of mp) for (const [x, y] of poly[0]) { x0 = Math.min(x0, x); y0 = Math.min(y0, y); x1 = Math.max(x1, x); y1 = Math.max(y1, y); }
  return [x0, y0, x1, y1];
}
function polyCentroid(ring) {
  let a = 0, cx = 0, cy = 0;
  for (let i = 0; i < ring.length - 1; i++) {
    const f = ring[i][0] * ring[i + 1][1] - ring[i + 1][0] * ring[i][1];
    a += f; cx += (ring[i][0] + ring[i + 1][0]) * f; cy += (ring[i][1] + ring[i + 1][1]) * f;
  }
  if (Math.abs(a) < 1e-9) return ring[0];
  return [cx / (3 * a), cy / (3 * a)];
}
function labelPoint(mp) {
  let best = mp[0], ba = -1;
  for (const poly of mp) { const a = Math.abs(ringArea(poly[0])); if (a > ba) { ba = a; best = poly; } }
  let c = polyCentroid(best[0]);
  if (!pointInMulti(c, [best])) {
    // fall back to the vertex-average nudged toward an interior sample
    const [x0, y0, x1, y1] = bbox([best]);
    for (let k = 0; k < 200; k++) {
      const p = [x0 + rng() * (x1 - x0), y0 + rng() * (y1 - y0)];
      if (pointInMulti(p, [best])) { c = p; break; }
    }
  }
  return c;
}
const fmt = v => Math.round(v * 10) / 10;
function toPath(mp) {
  let d = "";
  for (const poly of mp) for (const r of poly) {
    d += "M" + r.slice(0, -1).map(([x, y]) => fmt(x) + "," + fmt(y)).join("L") + "Z";
  }
  return d;
}

// ---------- province generation ----------
const provinces = [];
const countryOutlines = [];
const DIRS = ["East", "Northeast", "North", "Northwest", "West", "Southwest", "South", "Southeast"];

for (const [code, g] of groups) {
  const rings = g.features.flatMap(projectedRings);
  if (!rings.length) continue;
  let shape;
  try { shape = polygonClipping.xor(...rings.map(r => [r])); } catch { shape = rings.map(r => [r]); }
  const area = multiArea(shape);
  if (area < 0.5) continue;

  const stats = STATS[g.name] && STATS[g.name].length > 1 ? STATS[g.name] : null;
  const geoAreaKm2 = g.features.reduce((s, f) => s + geoArea(f), 0) * 6371 * 6371;

  // Province count: more for larger countries, with a floor so small European states still get several.
  let k = Math.round(Math.pow(area, 0.4) / 2.6);
  if (stats && stats[1] > 50) k += 2;
  k = Math.max(1, Math.min(48, k));

  // Seeds: at least one per sizable landmass, the rest spread by area.
  const parts = shape.map(p => ({ poly: p, a: Math.abs(ringArea(p[0])) })).sort((a, b) => b.a - a.a);
  const seeds = [];
  const sample = (mp) => {
    const [x0, y0, x1, y1] = bbox(mp);
    for (let t = 0; t < 500; t++) {
      const p = [x0 + rng() * (x1 - x0), y0 + rng() * (y1 - y0)];
      if (pointInMulti(p, mp)) return p;
    }
    return polyCentroid(mp[0][0]);
  };
  for (const part of parts) if (part.a > 40 && seeds.length < k) seeds.push(sample([part.poly]));
  const bigParts = parts.filter(p => p.a > 40).map(p => p.poly);
  const seedArea = bigParts.length ? bigParts : [parts[0].poly];
  while (seeds.length < k) seeds.push(sample(seedArea));

  // Lloyd relaxation using sampled points (robust for concave shapes).
  const [bx0, by0, bx1, by1] = bbox(shape);
  const samples = [];
  for (let t = 0; t < Math.min(6000, k * 250); t++) {
    const p = [bx0 + rng() * (bx1 - bx0), by0 + rng() * (by1 - by0)];
    if (pointInMulti(p, seedArea)) samples.push(p);
  }
  for (let iter = 0; iter < 6 && seeds.length > 1 && samples.length; iter++) {
    const del = Delaunay.from(seeds);
    const acc = seeds.map(() => [0, 0, 0]);
    let last = 0;
    for (const s of samples) { last = del.find(s[0], s[1], last); acc[last][0] += s[0]; acc[last][1] += s[1]; acc[last][2]++; }
    acc.forEach((a, i) => { if (a[2]) seeds[i] = [a[0] / a[2], a[1] / a[2]]; });
  }

  const pad = 2;
  const vor = seeds.length > 1 ? Delaunay.from(seeds).voronoi([bx0 - pad, by0 - pad, bx1 + pad, by1 + pad]) : null;
  const center = polyCentroid(parts[0].poly[0]);
  const local = [];
  seeds.forEach((s, i) => {
    let cellShape = shape;
    if (vor) {
      const cell = vor.cellPolygon(i);
      if (!cell) return;
      try { cellShape = polygonClipping.intersection(shape, [cell]); } catch { return; }
    }
    const a = multiArea(cellShape);
    if (!cellShape.length || a < 0.05) return;
    const lp = labelPoint(cellShape);
    const ang = Math.atan2(-(lp[1] - center[1]), lp[0] - center[0]);
    const dir = DIRS[((Math.round(ang / (Math.PI / 4)) % 8) + 8) % 8];
    const dist = Math.hypot(lp[0] - center[0], lp[1] - center[1]);
    local.push({ shape: cellShape, area: a, lp, dir, dist });
  });
  if (!local.length) continue;

  // Capital province: nearest to the real capital, else the biggest.
  let capIdx = 0;
  if (stats) {
    const cp = projection([stats[5], stats[6]]);
    if (cp) {
      let bd = Infinity;
      local.forEach((p, i) => {
        const d = pointInMulti(cp, p.shape) ? -1 : Math.hypot(p.lp[0] - cp[0], p.lp[1] - cp[1]);
        if (d < bd) { bd = d; capIdx = i; }
      });
    }
  } else {
    local.forEach((p, i) => { if (p.area > local[capIdx].area) capIdx = i; });
  }

  const display = prettyName[g.name] || g.name;
  const maxDist = Math.max(...local.map(p => p.dist)) || 1;
  const nameCount = {};
  const roman = ["", " II", " III", " IV", " V", " VI", " VII", " VIII"];
  local.forEach((p, i) => {
    let name;
    if (i === capIdx) name = stats ? stats[4] : display;
    else if (local.length > 3 && p.dist < maxDist * 0.25) name = `Central ${display}`;
    else name = `${p.dir} ${display}`;
    nameCount[name] = (nameCount[name] || 0) + 1;
    if (nameCount[name] > 1) name += roman[Math.min(nameCount[name] - 1, 7)] || ` ${nameCount[name]}`;
    p.name = name;
  });

  // Population weights: capital gets a premium, others vary.
  const weights = local.map((p, i) => (i === capIdx ? 2.5 : 1) * (0.6 + rng() * 0.8) * Math.pow(p.area, 0.35));
  const wsum = weights.reduce((a, b) => a + b, 0);

  // Nation record.
  let nation = nations.get(code);
  if (!nation) {
    const pop = stats ? stats[1] : Math.max(0.05, Math.min(60, (geoAreaKm2 * 35) / 1e6));
    const gdp = stats ? stats[2] : Math.round(pop * 3.2 * 10) / 10;
    nation = {
      code, name: display,
      population: pop, gdp,
      government: stats ? stats[3] : "Republic",
      military: stats ? stats[7] : Math.round(pop * 1.4),
      quality: stats ? stats[8] : 0.6,
      color: null, capitalProvince: null,
    };
    nations.set(code, nation);
  }

  local.forEach((p, i) => {
    const id = `${code}-${String(provinces.filter(q => q.owner === code).length + 1).padStart(2, "0")}`;
    const [lon, lat] = projection.invert(p.lp);
    provinces.push({
      id, name: p.name, owner: code,
      area: Math.round(p.area * 10) / 10,
      lon: fmt(lon), lat: fmt(lat),
      popShare: weights[i] / wsum,
      isCapital: i === capIdx,
      shape: p.shape, lp: p.lp,
    });
    if (i === capIdx && !nation.capitalProvince) nation.capitalProvince = id;
  });
  countryOutlines.push({ c: code, d: toPath(shape) });
}

// ---------- adjacency ----------
const CELL = 1.5;
const grid = new Map();
const key = (x, y) => `${Math.floor(x / CELL)},${Math.floor(y / CELL)}`;
provinces.forEach((p, idx) => {
  for (const poly of p.shape) for (const r of poly) {
    // densify long edges so shared borders register even with sparse vertices
    for (let i = 0; i < r.length - 1; i++) {
      const [x0, y0] = r[i], [x1, y1] = r[i + 1];
      const n = Math.max(1, Math.ceil(Math.hypot(x1 - x0, y1 - y0) / CELL));
      for (let s = 0; s < n; s++) {
        const x = x0 + ((x1 - x0) * s) / n, y = y0 + ((y1 - y0) * s) / n;
        const kk = key(x, y);
        if (!grid.has(kk)) grid.set(kk, new Set());
        grid.get(kk).add(idx);
      }
    }
  }
});
const touch = new Map();
for (const set of grid.values()) {
  if (set.size < 2) continue;
  const arr = [...set];
  for (let i = 0; i < arr.length; i++) for (let j = i + 1; j < arr.length; j++) {
    const a = Math.min(arr[i], arr[j]), b = Math.max(arr[i], arr[j]);
    const kk = a * 100000 + b;
    touch.set(kk, (touch.get(kk) || 0) + 1);
  }
}
provinces.forEach(p => { p.neighbors = new Set(); p.seaNeighbors = new Set(); });
for (const [kk, count] of touch) {
  if (count < 3) continue;
  const a = Math.floor(kk / 100000), b = kk % 100000;
  provinces[a].neighbors.add(b); provinces[b].neighbors.add(a);
}

// Coastal detection: a province is coastal if part of its border is not shared with another province.
// Approximate by sampling border points and checking whether any other province's grid cell is nearby.
provinces.forEach((p, idx) => {
  let total = 0, lonely = 0;
  for (const poly of p.shape) for (const r of poly) for (let i = 0; i < r.length - 1; i += 2) {
    total++;
    const set = grid.get(key(r[i][0], r[i][1]));
    if (!set || set.size === 1) lonely++;
  }
  p.coastal = total > 0 && lonely / total > 0.08;
});

// Sea links between coastal provinces within ~25px (roughly 400 km) that are not land neighbours.
const SEA = 25;
const coastIdx = provinces.map((p, i) => i).filter(i => provinces[i].coastal);
const coastPts = coastIdx.map(i => {
  const pts = [];
  for (const poly of provinces[i].shape) { const r = poly[0]; const step = Math.max(1, Math.floor(r.length / 40)); for (let j = 0; j < r.length; j += step) pts.push(r[j]); }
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

// ---------- attributes ----------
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
function resourceFor(p) {
  const energy = ENERGY_STATES.has(p.owner);
  return pick([
    ["grain", 22], ["timber", 12], ["iron", 10], ["coal", 9], ["oil", energy ? 28 : 6], ["gas", energy ? 14 : 4],
    ["rare_earths", 3], ["gold", 4], ["uranium", 2], ["copper", 6], ["fish", p.coastal ? 14 : 0], ["none", 10],
  ]);
}

// Distinct, readable nation colours from a golden-angle hue walk.
let hue = 17;
const sortedNations = [...nations.values()].sort((a, b) => b.gdp - a.gdp);
for (const n of sortedNations) {
  hue = (hue + 137.508) % 360;
  const s = 26 + Math.floor(rng() * 20), l = 40 + Math.floor(rng() * 16);
  n.color = `hsl(${Math.round(hue)}, ${s}%, ${l}%)`;
}

const outProvinces = provinces.map((p, idx) => {
  const n = nations.get(p.owner);
  const devBase = Math.max(1, Math.min(10, Math.round(Math.log10((n.gdp / n.population) * 1000 + 1) * 2.2 - 3 + (p.isCapital ? 2 : 0) + (rng() * 2 - 1))));
  return {
    id: p.id, name: p.name, owner: p.owner,
    lon: p.lon, lat: p.lat, area: p.area,
    terrain: terrainFor(p.lat), resource: resourceFor(p),
    coastal: p.coastal, isCapital: p.isCapital,
    population: Math.round(n.population * p.popShare * 1000) / 1000, // millions
    development: devBase,
    industry: Math.max(0, Math.min(10, devBase - 2 + Math.round(rng() * 3))),
    neighbors: [...p.neighbors].map(i => provinces[i].id),
    seaNeighbors: [...p.seaNeighbors].map(i => provinces[i].id),
  };
});

const scenario = {
  id: "modern",
  name: "Modern Day",
  description: "The world as it stands at the start of 2027. Every nation is playable.",
  startYear: 2027, startMonth: 1,
  nations: sortedNations,
  provinces: outProvinces,
};
function provinceAt(pt) {
  for (const p of provinces) {
    const [x0, y0, x1, y1] = p.bbox ?? (p.bbox = bbox(p.shape));
    if (pt[0] < x0 || pt[0] > x1 || pt[1] < y0 || pt[1] > y1) continue;
    if (pointInMulti(pt, p.shape)) return p;
  }
  // Coastal cities can fall just outside the simplified coastline: snap to the nearest label point.
  let best = null, bd = 6;
  for (const p of provinces) { const d = Math.hypot(p.lp[0] - pt[0], p.lp[1] - pt[1]); if (d < bd) { bd = d; best = p; } }
  return best;
}
const cities = [];
const capitalSources = Object.values(STATS).filter(s => s.length > 1).map(s => [s[4], s[5], s[6], true]);
for (const [name, lon, lat, cap] of [...capitalSources, ...CITIES.map(c => [...c, false])]) {
  const pt = projection([lon, lat]);
  if (!pt) continue;
  const p = provinceAt(pt);
  if (!p) continue;
  cities.push({ n: name, x: fmt(pt[0]), y: fmt(pt[1]), p: p.id, cap });
}

const mapOut = {
  width: W, height: H,
  provinces: provinces.map(p => ({ id: p.id, n: p.name, c: p.owner, d: toPath(p.shape), x: fmt(p.lp[0]), y: fmt(p.lp[1]) })),
  countries: countryOutlines,
  cities,
};

fs.mkdirSync(path.join(root, "client/public/map"), { recursive: true });
fs.mkdirSync(path.join(root, "server/Worldline.Api/Data"), { recursive: true });
fs.writeFileSync(path.join(root, "client/public/map/world.json"), JSON.stringify(mapOut));
fs.writeFileSync(path.join(root, "server/Worldline.Api/Data/modern.json"), JSON.stringify(scenario, null, 1));

const isolated = outProvinces.filter(p => !p.neighbors.length && !p.seaNeighbors.length).length;
console.log(`cities=${cities.length}`);
console.log(`nations=${nations.size} provinces=${outProvinces.length} isolated=${isolated}`);
console.log(`map=${(fs.statSync(path.join(root, "client/public/map/world.json")).size / 1e6).toFixed(2)}MB`);
for (const c of ["USA", "FRA", "DEU", "RUS", "GBR", "JPN"]) {
  const ps = outProvinces.filter(p => p.owner === c);
  console.log(c, ps.length, ps.slice(0, 4).map(p => `${p.name}[${p.neighbors.length}/${p.seaNeighbors.length}]`).join(", "));
}
