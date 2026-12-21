// Stage 1 of the 1400 map: lays historical-basemaps' world_1400 realms over Worldline's province shapes.
// Reads client/public/map/world.json (projected province paths) and tools/data/world_1400.geojson, recovers the
// map projection from known city positions, samples points inside every province and records which 1400 realm
// covers them. Output: tools/medieval/out/overlay-1400.json  { provinceId: { top, share, second, secondShare, land } }
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { geoNaturalEarth1, geoContains, geoBounds } from "d3-geo";
import { CITIES } from "../cities.mjs";
import { STATS } from "../nation-stats.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "../..");
const map = JSON.parse(fs.readFileSync(path.join(root, "client/public/map/world.json"), "utf8"));
const hist = JSON.parse(fs.readFileSync(path.join(root, "tools/data/world_1400.geojson"), "utf8"));

// ---- projection: geoNaturalEarth1 fitted to the land; recover scale + translate from city positions.
const known = new Map(CITIES.map(([n, lon, lat]) => [n, [lon, lat]]));
// STATS rows: [code, pop, gdp, government, capital, lon, lat, ...]
for (const s of Object.values(STATS)) if (Array.isArray(s) && s.length > 6) known.set(s[4], [s[5], s[6]]);
const pairs = map.cities.filter(c => known.has(c.n)).map(c => ({ xy: [c.x, c.y], ll: known.get(c.n) }));
const unit = geoNaturalEarth1().scale(1).translate([0, 0]);
// Least squares for x = k*ux + tx, y = k*uy + ty.
let n = 0, sux = 0, suy = 0, sx = 0, sy = 0, suu = 0, sxu = 0;
for (const p of pairs) {
  const [ux, uy] = unit(p.ll);
  n++; sux += ux; suy += uy; sx += p.xy[0]; sy += p.xy[1];
  suu += ux * ux + uy * uy; sxu += ux * p.xy[0] + uy * p.xy[1];
}
const k = (sxu - (sux * sx + suy * sy) / n) / (suu - (sux * sux + suy * suy) / n);
const tx = (sx - k * sux) / n, ty = (sy - k * suy) / n;
const projection = geoNaturalEarth1().scale(k).translate([tx, ty]);
const err = pairs.map(p => Math.hypot(projection(p.ll)[0] - p.xy[0], projection(p.ll)[1] - p.xy[1]));
console.log(`projection from ${pairs.length} cities: k=${k.toFixed(2)} t=(${tx.toFixed(1)},${ty.toFixed(1)}) median err=${err.sort((a, b) => a - b)[err.length >> 1].toFixed(2)}px max=${err.at(-1).toFixed(1)}px`);
fs.mkdirSync(path.join(here, "out"), { recursive: true });
fs.writeFileSync(path.join(here, "out/projection.json"), JSON.stringify({ scale: k, translate: [tx, ty] }));

// ---- province polygons from SVG path strings (M/L/Z only).
export function rings(d) {
  const out = [];
  for (const part of d.split(/(?=M)/)) {
    const pts = [...part.matchAll(/(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)/g)].map(m => [+m[1], +m[2]]);
    if (pts.length >= 3) out.push(pts);
  }
  return out;
}
function inRing(x, y, r) {
  let inside = false;
  for (let i = 0, j = r.length - 1; i < r.length; j = i++) {
    const [xi, yi] = r[i], [xj, yj] = r[j];
    if ((yi > y) !== (yj > y) && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) inside = !inside;
  }
  return inside;
}
const inPoly = (x, y, rs) => rs.reduce((c, r) => c ^ inRing(x, y, r), false);

const realms = hist.features.filter(f => f.geometry).map((f, i) => ({ i, name: f.properties.NAME || "?", subj: f.properties.SUBJECTO || "", partOf: f.properties.PARTOF || "", f, b: geoBounds(f) }));
const inBounds = (b, [lon, lat]) => lat >= b[0][1] - 0.01 && lat <= b[1][1] + 0.01 && (b[0][0] <= b[1][0] ? lon >= b[0][0] - 0.01 && lon <= b[1][0] + 0.01 : lon >= b[0][0] || lon <= b[1][0]);

const result = {};
let i = 0;
for (const p of map.provinces) {
  const rs = rings(p.d);
  const xs = rs.flat().map(q => q[0]), ys = rs.flat().map(q => q[1]);
  const [x0, x1, y0, y1] = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
  const step = Math.max(0.35, Math.sqrt(((x1 - x0) * (y1 - y0)) / 220));
  const counts = new Map();
  let total = 0;
  for (let y = y0 + step / 2; y < y1; y += step) for (let x = x0 + step / 2; x < x1; x += step) {
    if (!inPoly(x, y, rs)) continue;
    const ll = projection.invert([x, y]);
    if (!ll) continue;
    total++;
    const hit = realms.find(r => inBounds(r.b, ll) && geoContains(r.f, ll));
    const key = hit ? hit.name : "";
    counts.set(key, (counts.get(key) ?? 0) + 1);
  }
  const ranked = [...counts.entries()].sort((a, b) => b[1] - a[1]);
  const [top, topN] = ranked[0] ?? ["", 0];
  const [second, secN] = ranked[1] ?? ["", 0];
  result[p.id] = { top, share: total ? +(topN / total).toFixed(2) : 0, second, secondShare: total ? +(secN / total).toFixed(2) : 0, samples: total };
  if (++i % 300 === 0) console.log(i, "provinces");
}
fs.writeFileSync(path.join(here, "out/overlay-1400.json"), JSON.stringify(result, null, 1));
const split = Object.values(result).filter(r => r.secondShare >= 0.3).length;
console.log(`done: ${map.provinces.length} provinces, ${split} straddle a 1400 border (second realm >= 30%)`);
