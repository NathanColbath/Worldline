import { RESOURCE_COLORS } from '../models';
import { GameState, MapData, MapMode } from '../models';
import { MapLabel, MapMarker, MapRoute, StripePattern } from './world-map.component';

const TERRAIN: Record<string, string> = {
  plains: '#93a46a', forest: '#4d7046', hills: '#9c875c', mountains: '#837f7a', desert: '#cdb87d', jungle: '#2f6340', tundra: '#aebcbe',
};

/** Blend between colours on a 0..1 scale. */
function ramp(t: number, stops: [number, number, number][]) {
  t = Math.max(0, Math.min(1, t));
  const seg = Math.min(stops.length - 2, Math.floor(t * (stops.length - 1)));
  const local = t * (stops.length - 1) - seg;
  const [a, b] = [stops[seg], stops[seg + 1]];
  const c = a.map((v, i) => Math.round(v + (b[i] - v) * local));
  return `rgb(${c[0]},${c[1]},${c[2]})`;
}

export function computeFills(g: GameState, mode: MapMode, opinion: (a: string, b: string) => number,
                             relation: (code: string) => 'self' | 'ally' | 'enemy' | 'other'): { fills: Record<string, string>; patterns: StripePattern[] } {
  const fills: Record<string, string> = {};
  const patterns = new Map<string, StripePattern>();
  const me = g.playerNation;
  const medieval = g.era === 'medieval';
  const known = medieval ? new Set(g.nations[me]?.realm?.known ?? []) : null;
  const colonies = new Map((g.colonies ?? []).map(c => [c.province, c]));

  for (const p of Object.values(g.provinces)) {
    const owner = g.nations[p.owner];
    let fill = owner?.color ?? (medieval ? '#5b5144' : '#555');
    // Terra incognita: lands this realm has never heard of stay dark.
    if (known && p.region && !known.has(p.region)) { fills[p.id] = '#1b2130'; continue; }
    switch (mode) {
      case 'diplomacy': {
        const r = relation(p.owner);
        fill = r === 'self' ? '#3d6fb8' : r === 'ally' ? '#3e8a5d' : r === 'enemy' ? '#a8433b'
          : ramp((opinion(me, p.owner) + 100) / 200, [[140, 70, 66], [110, 112, 118], [82, 128, 104]]);
        break;
      }
      case 'economy': {
        const perCap = p.gdp / Math.max(p.population, 0.001); // $k per person
        fill = ramp(Math.log10(perCap + 1) / 2.1, [[70, 50, 78], [140, 92, 64], [196, 172, 86], [128, 186, 128]]);
        break;
      }
      case 'unrest':
        fill = ramp(p.unrest / 100, [[72, 112, 90], [196, 176, 92], [184, 64, 54]]);
        break;
      case 'trade': {
        // Trade balance as a share of the owner's output: red deficit, green surplus.
        const t = owner?.trade;
        const bal = t && owner.gdp > 0 ? (t.exportValue - t.importValue) * 12 / owner.gdp : 0;
        fill = ramp(Math.max(0, Math.min(1, 0.5 + bal * 4)), [[150, 66, 60], [104, 108, 118], [70, 150, 104]]);
        break;
      }
      case 'resources':
        fill = RESOURCE_COLORS[p.resource] ?? RESOURCE_COLORS['none'];
        break;
      case 'supply': {
        const s = g.supplyMap?.[p.id] ?? 0;
        const mineOrFriend = relation(p.controller) === 'self' || relation(p.controller) === 'ally';
        fill = s > 0 ? ramp(Math.min(1, s / 8), [[150, 60, 52], [200, 168, 80], [72, 160, 98]])
          : relation(p.controller) === 'enemy' ? '#4a2a2a' : mineOrFriend ? '#5a3030' : '#2e333d';
        break;
      }
      case 'terrain':
        fill = TERRAIN[p.terrain] ?? '#888';
        break;
      case 'war': {
        // Your side blue, your enemies red, other belligerents amber/violet, everyone else dimmed.
        const c = p.controller;
        const r = relation(c);
        const w = g.wars.find(x => x.attackers.includes(c) || x.defenders.includes(c));
        fill = r === 'self' ? '#3f74c9' : r === 'ally' ? '#5a8fd6' : r === 'enemy' ? '#c4473c'
          : w ? (w.attackers.includes(c) ? '#b07a3a' : '#7a62a8') : '#3c414d';
        break;
      }
    }
    const colony = colonies.get(p.id);
    if (colony && mode !== 'terrain') {
      const id = `col-${colony.owner}-${mode}`.replace(/[^A-Za-z0-9-]/g, '');
      if (!patterns.has(id)) patterns.set(id, { id, base: fill, stripe: g.nations[colony.owner]?.color ?? '#000' });
      fills[p.id] = `url(#${id})`;
      continue;
    }
    if (p.owner && p.controller !== p.owner && mode !== 'terrain') {
      const occ = g.nations[p.controller]?.color ?? '#000';
      const id = `occ-${p.owner}-${p.controller}-${mode}`.replace(/[^A-Za-z0-9-]/g, '');
      if (!patterns.has(id)) patterns.set(id, { id, base: fill, stripe: occ });
      fill = `url(#${id})`;
    }
    fills[p.id] = fill;
  }
  return { fills, patterns: [...patterns.values()] };
}

// ---------------------------------------------------------------------------------------------
// Curved nation labels
// ---------------------------------------------------------------------------------------------

const vertexCache = new Map<string, number[][]>();
function vertices(id: string, d: string): number[][] {
  let v = vertexCache.get(id);
  if (!v) {
    const nums = d.match(/-?\d+(?:\.\d+)?/g)?.map(Number) ?? [];
    v = [];
    for (let i = 0; i + 1 < nums.length; i += 2) v.push([nums[i], nums[i + 1]]);
    vertexCache.set(id, v);
  }
  return v;
}

/** The capital's land-connected body (falls back to the largest body), using real province adjacency. */
function landBodies(pts: { id: string; x: number; y: number }[], capital: string | null | undefined, nb: (id: string) => string[]) {
  const own = new Map(pts.map(p => [p.id, p]));
  const bodies: { id: string; x: number; y: number }[][] = [];
  const seen = new Set<string>();
  for (const start of pts) {
    if (seen.has(start.id)) continue;
    const body = [start]; seen.add(start.id);
    for (let i = 0; i < body.length; i++)
      for (const n of nb(body[i].id)) { const q = own.get(n); if (q && !seen.has(n)) { seen.add(n); body.push(q); } }
    bodies.push(body);
  }
  bodies.sort((a, b) => b.length - a.length);
  const main = bodies.findIndex(b => b.some(p => p.id === capital));
  if (main > 0) bodies.unshift(...bodies.splice(main, 1));
  return bodies;
}

/** Group a nation's provinces into geographic clusters and keep the one around its capital. */
function clusterBodies(pts: { id: string; x: number; y: number }[], capital: string | null | undefined) {
  if (pts.length === 1) return [pts];
  const nn = pts.map(a => Math.min(...pts.filter(b => b !== a).map(b => Math.hypot(a.x - b.x, a.y - b.y)))).sort((a, b) => a - b);
  const link = Math.max(25, nn[Math.floor(nn.length / 2)] * 2.2);
  const seen = new Set<number>();
  const clusters: number[][] = [];
  pts.forEach((_, i) => {
    if (seen.has(i)) return;
    const cl = [i]; seen.add(i);
    for (let k = 0; k < cl.length; k++) {
      pts.forEach((q, j) => {
        if (!seen.has(j) && Math.hypot(q.x - pts[cl[k]].x, q.y - pts[cl[k]].y) <= link) { seen.add(j); cl.push(j); }
      });
    }
    clusters.push(cl);
  });
  const capIdx = pts.findIndex(p => p.id === capital);
  clusters.sort((a, b) => b.length - a.length);
  const main = clusters.findIndex(cl => cl.includes(capIdx));
  if (main > 0) clusters.unshift(...clusters.splice(main, 1));
  return clusters.map(cl => cl.map(i => pts[i]));
}

/**
 * One label per nation, set along a gentle curve that follows the country's long axis, sized to
 * the country's thickness and letter-spaced to fill its length.
 */
export function computeNationLabels(map: MapData, ownerOf: (provinceId: string) => string, names: Record<string, string>,
                                    capitals: Record<string, string | null | undefined> = {},
                                    landNeighbours?: (provinceId: string) => string[]): MapLabel[] {
  const dById = new Map(map.provinces.map(p => [p.id, p.d]));
  const byNation = new Map<string, { id: string; x: number; y: number }[]>();
  for (const p of map.provinces) {
    const c = ownerOf(p.id);
    if (!c) continue;
    if (!byNation.has(c)) byNation.set(c, []);
    byNation.get(c)!.push({ id: p.id, x: p.x, y: p.y });
  }

  const labels: MapLabel[] = [];
  for (const [code, all] of byNation) {
    const bodies = landNeighbours ? landBodies(all, capitals[code], landNeighbours) : clusterBodies(all, capitals[code]);
    const name = (names[code] ?? code).toUpperCase();
    bodies.forEach((cluster, i) => {
      const label = bodyLabel(i === 0 ? code : `${code}~${i}`, name, cluster, dById);
      if (label) labels.push(label);
    });
  }
  return labels;
}

/** Curved label for one land body of a nation; small islands fall back to a straight plate. */
function bodyLabel(id: string, name: string, cluster: { id: string; x: number; y: number }[], dById: Map<string, string>): MapLabel | null {
  const r = (n: number) => Math.round(n * 10) / 10;
  let pts: number[][] = [];
  const fallback = (): MapLabel | null => {
    if (pts.length < 3) pts = cluster.map(p => [p.x, p.y]);
    const xs = pts.map(p => p[0]), ys = pts.map(p => p[1]);
    const w = Math.max(...xs) - Math.min(...xs), h = Math.max(...ys) - Math.min(...ys);
    const cx = cluster.reduce((a, p) => a + p.x, 0) / cluster.length, cy = cluster.reduce((a, p) => a + p.y, 0) / cluster.length;
    const size = Math.min(Math.max(w, 2) / (name.length * 0.72), Math.max(h, 2) * 0.9, 40);
    const half = (name.length * size * 0.72) / 2 + 1;
    if (size < 0.6) return null;
    return { id, text: name, size: r(size), d: `M${r(cx - half)},${r(cy + size * 0.35)} L${r(cx + half)},${r(cy + size * 0.35)}`, textLength: null };
  };
    for (const p of cluster) {
      const v = vertices(p.id, dById.get(p.id)!);
      // Skip far-flung pieces of a province (islands across the date line, remote archipelagos).
      for (let i = 0; i < v.length; i += 2) if (Math.hypot(v[i][0] - p.x, v[i][1] - p.y) < 220) pts.push(v[i]);
    }
    if (pts.length < 6) return fallback();

    // Principal axis of the shape.
    let mx = 0, my = 0;
    for (const [x, y] of pts) { mx += x; my += y; }
    mx /= pts.length; my /= pts.length;
    let cxx = 0, cyy = 0, cxy = 0;
    for (const [x, y] of pts) { const dx = x - mx, dy = y - my; cxx += dx * dx; cyy += dy * dy; cxy += dx * dy; }
    const disc = Math.sqrt(((cxx - cyy) / 2) ** 2 + cxy * cxy);
    const l1 = (cxx + cyy) / 2 + disc, l2 = (cxx + cyy) / 2 - disc;
    let theta = 0.5 * Math.atan2(2 * cxy, cxx - cyy);
    if (l1 / Math.max(l2, 1e-6) < 1.35) theta = 0;            // roundish countries read horizontally
    let ux = Math.cos(theta), uy = Math.sin(theta);
    if (ux < -0.05 || (Math.abs(ux) <= 0.05 && uy > 0)) { ux = -ux; uy = -uy; } // keep text upright
    const nx = -uy, ny = ux;

    // Centre line: mid-point of the shape's cross-section in bins along the axis.
    const ts = pts.map(([x, y]) => (x - mx) * ux + (y - my) * uy);
    const ss = pts.map(([x, y]) => (x - mx) * nx + (y - my) * ny);
    const tmin = Math.min(...ts), tmax = Math.max(...ts), L = tmax - tmin;
    if (L < 4) return fallback();
    const B = 12;
    const lo = new Array(B).fill(Infinity), hi = new Array(B).fill(-Infinity);
    ts.forEach((t, i) => {
      const b = Math.min(B - 1, Math.floor(((t - tmin) / L) * B));
      lo[b] = Math.min(lo[b], ss[i]); hi[b] = Math.max(hi[b], ss[i]);
    });
    const samples: { t: number; c: number; w: number }[] = [];
    for (let b = 1; b < B - 1; b++) if (lo[b] < hi[b]) samples.push({ t: tmin + ((b + 0.5) / B) * L, c: (lo[b] + hi[b]) / 2, w: hi[b] - lo[b] });
    if (samples.length < 2) return fallback();

    // Weighted least-squares quadratic c(t) = a t^2 + b t + c0, with curvature capped.
    const fit = fitQuadratic(samples);
    const maxBend = 0.18 * L;
    const bendAt = (t: number) => fit.a * t * t;
    if (Math.abs(bendAt(L / 2)) > maxBend) fit.a = Math.sign(fit.a) * maxBend / ((L / 2) ** 2);
    const curve = (t: number) => fit.a * t * t + fit.b * t + fit.c;

    const t0 = tmin + 0.1 * L, t1 = tmax - 0.1 * L, tm = (t0 + t1) / 2;
    const P = (t: number) => [mx + t * ux + curve(t) * nx, my + t * uy + curve(t) * ny];
    const p0 = P(t0), p2 = P(t1), pm = P(tm);
    const ctrl = [2 * pm[0] - (p0[0] + p2[0]) / 2, 2 * pm[1] - (p0[1] + p2[1]) / 2];
    const len = Math.hypot(p2[0] - p0[0], p2[1] - p0[1]) * 1.02;

    const thick = samples.map(s => s.w).sort((a, b) => a - b)[Math.floor(samples.length / 2)];
    const chars = name.length;
    const size = Math.min(thick * 0.5, (len * 1.35) / chars, 140);
    if (size < 2.2) return fallback();
    const natural = chars * size * 0.72;
    const textLength = Math.min(len * 0.98, natural * 2.6);

    return ({
      id, text: name, size: r(size),
      d: `M${r(p0[0])},${r(p0[1])} Q${r(ctrl[0])},${r(ctrl[1])} ${r(p2[0])},${r(p2[1])}`,
      textLength: textLength > natural ? r(textLength) : null,
    });
}

function fitQuadratic(s: { t: number; c: number; w: number }[]) {
  // Normal equations for weighted least squares on [t^2, t, 1].
  const M = [[0, 0, 0], [0, 0, 0], [0, 0, 0]], v = [0, 0, 0];
  for (const { t, c, w } of s) {
    const f = [t * t, t, 1];
    for (let i = 0; i < 3; i++) { v[i] += w * f[i] * c; for (let j = 0; j < 3; j++) M[i][j] += w * f[i] * f[j]; }
  }
  if (s.length < 3) return { a: 0, b: 0, c: s.reduce((a, x) => a + x.c, 0) / s.length };
  const det = (m: number[][]) =>
    m[0][0] * (m[1][1] * m[2][2] - m[1][2] * m[2][1]) - m[0][1] * (m[1][0] * m[2][2] - m[1][2] * m[2][0]) + m[0][2] * (m[1][0] * m[2][1] - m[1][1] * m[2][0]);
  const D = det(M);
  if (Math.abs(D) < 1e-9) return { a: 0, b: 0, c: v[2] / Math.max(M[2][2], 1e-9) };
  const col = (k: number) => M.map((row, i) => row.map((x, j) => (j === k ? v[i] : x)));
  return { a: det(col(0)) / D, b: det(col(1)) / D, c: det(col(2)) / D };
}

// ---------------------------------------------------------------------------------------------
// Armies as NATO-style unit symbols
// ---------------------------------------------------------------------------------------------

/** A polyline through province centres; marked amphibious when it crosses water. */
export function routeFor(g: GameState, pos: Map<string, { x: number; y: number }>, from: string, path: string[], id: string,
                         kind: 'move' | 'plan'): MapRoute | null {
  const ids = [from, ...path];
  const pts = ids.map(i => pos.get(i)).filter((p): p is { x: number; y: number } => !!p);
  if (pts.length < 2) return null;
  let sea = false;
  for (let i = 1; i < ids.length; i++) if (!g.provinces[ids[i - 1]]?.neighbors.includes(ids[i])) sea = true;
  const last = pts[pts.length - 1];
  return { id, points: pts.map(p => `${p.x},${p.y}`).join(' '), end: [last.x, last.y], kind: kind === 'plan' ? 'plan' : sea ? 'amphibious' : 'move' };
}

/** Echelon marks above the frame: XX division, XXX corps, XXXX army, XXXXX army group. */
function echelon(strengthK: number) {
  return strengthK < 20 ? 'XX' : strengthK < 60 ? 'XXX' : strengthK < 250 ? 'XXXX' : 'XXXXX';
}

export function computeArmies(g: GameState, map: MapData, selectedArmy: string | null, focusNation: string | null = null, detailArmy: string | null = null): { markers: MapMarker[]; routes: MapRoute[] } {
  const me = g.playerNation;
  const pairs = (a: string) => g.treaties.some(t => t.type === 'alliance' && ((t.a === me && t.b === a) || (t.b === me && t.a === a)));
  const enemies = new Set(g.wars.flatMap(w => (w.attackers.includes(me) ? w.defenders : w.defenders.includes(me) ? w.attackers : [])));
  const inWar = new Set(g.wars.flatMap(w => [...w.attackers, ...w.defenders]));
  const pos = new Map(map.provinces.map(p => [p.id, p]));
  const stacks = new Map<string, number>();
  const markers: MapMarker[] = [];
  const routes: MapRoute[] = [];
  for (const a of g.armies) {
    const p = pos.get(a.province);
    if (!p) continue;
    const stack = stacks.get(a.province) ?? 0;
    stacks.set(a.province, stack + 1);
    const mine = a.owner === me;
    const affiliation = mine || pairs(a.owner) ? 'friend' : enemies.has(a.owner) ? 'hostile' : 'neutral';
    // Which way the army faces: towards neighbouring land held by its enemies.
    const foes = mine || pairs(a.owner) ? enemies : new Set(g.wars.flatMap(w => (w.attackers.includes(a.owner) ? w.defenders : w.defenders.includes(a.owner) ? w.attackers : [])));
    let fx = 0, fy = 0;
    for (const nb of g.provinces[a.province]?.neighbors ?? []) {
      const q = g.provinces[nb], qp = pos.get(nb);
      if (!q || !qp) continue;
      const holder = q.controller || q.owner;
      if (foes.has(holder)) { const d = Math.hypot(qp.x - p.x, qp.y - p.y) || 1; fx += (qp.x - p.x) / d; fy += (qp.y - p.y) / d; }
    }
    const fl = Math.hypot(fx, fy);
    const facing: [number, number] | null = fl > 0.01 ? [fx / fl, fy / fl] : null;
    const units = (a.formations ?? []).map(f => ({ name: f.name, type: f.type, strength: a.strength * f.share }));
    markers.push({
      id: a.id, x: p.x, y: p.y, stack, mine, selected: a.id === selectedArmy, affiliation,
      important: mine || enemies.has(a.owner) || a.owner === focusNation || (inWar.has(a.owner) && g.provinces[a.province]?.owner !== a.owner),
      color: g.nations[a.owner]?.color ?? '#555',
      echelon: echelon(a.strength),
      mechanized: (g.nations[a.owner]?.militaryQuality ?? 0) >= 1.15,
      units: a.id === detailArmy ? units : undefined, facing, known: !a.formations?.some(f => f.type === 'unknown'), strength: a.strength,
      label: `${a.estimated ? '~' : ''}${a.strength >= 1000 ? `${(a.strength / 1000).toFixed(1)}M` : `${Math.round(a.strength)}K`}`,
      title: `${g.nations[a.owner]?.name ?? a.owner} ${a.name}: ${Math.round(a.strength)}k troops, morale ${Math.round(a.morale * 100)}%`,
    });
    if (a.target && mine) {
      const r = routeFor(g, pos, a.province, a.path?.length ? a.path : [a.target], a.id, 'move');
      if (r) routes.push(r);
    }
  }
  return { markers, routes };
}

// ---------------------------------------------------------------------------------------------
// War view: front lines and attack arrows
// ---------------------------------------------------------------------------------------------

export interface FrontLine { segments: number[]; color: string; }
export interface AttackArrow { x1: number; y1: number; x2: number; y2: number; color: string; width: number; }

const ringCache = new Map<string, number[][][]>();
const keyCache = new Map<string, Set<string>>();
function ringsOf(id: string, d: string): number[][][] {
  let r = ringCache.get(id);
  if (!r) {
    r = d.split('M').filter(Boolean).map(part => {
      const nums = part.match(/-?\d+(?:\.\d+)?/g)?.map(Number) ?? [];
      const pts: number[][] = [];
      for (let i = 0; i + 1 < nums.length; i += 2) pts.push([nums[i], nums[i + 1]]);
      return pts;
    });
    ringCache.set(id, r);
  }
  return r;
}
function keysOf(id: string, d: string): Set<string> {
  let k = keyCache.get(id);
  if (!k) { k = new Set(ringsOf(id, d).flat().map(p => `${p[0]},${p[1]}`)); keyCache.set(id, k); }
  return k;
}

/** Border segments between neighbouring provinces held by sides at war with each other. */
export function computeFronts(g: GameState, map: MapData, atWar: (a: string, b: string) => boolean): FrontLine[] {
  const dById = new Map(map.provinces.map(p => [p.id, p.d]));
  const me = g.playerNation;
  const mine: number[] = [], other: number[] = [];
  for (const p of Object.values(g.provinces)) {
    for (const nb of p.neighbors) {
      if (nb < p.id) continue;
      const q = g.provinces[nb];
      if (!q || !atWar(p.controller, q.controller)) continue;
      const da = dById.get(p.id), db = dById.get(q.id);
      if (!da || !db) continue;
      const other_keys = keysOf(q.id, db);
      const out = (p.controller === me || q.controller === me || atWar(me, p.controller) || atWar(me, q.controller)) ? mine : other;
      for (const ring of ringsOf(p.id, da)) {
        for (let i = 0; i < ring.length; i++) {
          const a = ring[i], b = ring[(i + 1) % ring.length];
          if (other_keys.has(`${a[0]},${a[1]}`) && other_keys.has(`${b[0]},${b[1]}`)) out.push(a[0], a[1], b[0], b[1]);
        }
      }
    }
  }
  const lines: FrontLine[] = [];
  if (other.length) lines.push({ segments: other, color: '#f0a040' });
  if (mine.length) lines.push({ segments: mine, color: '#ff4a3a' });
  return lines;
}

/** One arrow per army on the move in a war: from its province to the next step (or its target). */
export function computeAttackArrows(g: GameState, map: MapData, onlyPlayerWars: boolean,
                                    atWar: (a: string, b: string) => boolean, allied: (a: string, b: string) => boolean): AttackArrow[] {
  const pos = new Map(map.provinces.map(p => [p.id, p]));
  const me = g.playerNation;
  const fighting = new Set(g.wars.flatMap(w => [...w.attackers, ...w.defenders]));
  const out: AttackArrow[] = [];
  for (const a of g.armies) {
    if (!a.target || !fighting.has(a.owner)) continue;
    const mineSide = a.owner === me || allied(me, a.owner);
    const enemy = atWar(me, a.owner);
    if (onlyPlayerWars && !mineSide && !enemy) continue;
    const from = pos.get(a.province);
    const step = a.path?.length ? a.path[Math.min(a.path.length - 1, 1)] : a.target;
    const to = pos.get(step) ?? pos.get(a.target);
    if (!from || !to || from === to) continue;
    out.push({ x1: from.x, y1: from.y, x2: to.x, y2: to.y, color: mineSide ? '#5aa0ff' : enemy ? '#ff5a4a' : '#f0a040',
      width: Math.max(3, Math.min(11, Math.sqrt(a.strength) * 0.55)) });
  }
  return out;
}


/** Fits the map's Natural Earth projection from provinces whose lon/lat and x/y are both known, so sea points can be placed. */
export function fitProjection(provinces: { x: number; y: number; lon: number; lat: number }[]) {
  const raw = (lon: number, lat: number) => {
    const l = (lon * Math.PI) / 180, p = (lat * Math.PI) / 180, p2 = p * p, p4 = p2 * p2;
    return [l * (0.8707 - 0.131979 * p2 + p4 * (-0.013791 + p4 * (0.003971 * p2 - 0.001529 * p4))),
            p * (1.007226 + p2 * (0.015085 + p4 * (-0.044475 + 0.028874 * p2 - 0.005916 * p4)))];
  };
  const pts = provinces.filter((_, i) => i % 7 === 0).map(p => ({ r: raw(p.lon, p.lat), x: p.x, y: p.y }));
  const n = pts.length || 1;
  const mrx = pts.reduce((s, p) => s + p.r[0], 0) / n, mx = pts.reduce((s, p) => s + p.x, 0) / n;
  const k = pts.reduce((s, p) => s + (p.r[0] - mrx) * (p.x - mx), 0) / Math.max(1e-9, pts.reduce((s, p) => s + (p.r[0] - mrx) ** 2, 0));
  const tx = mx - k * mrx;
  const ty = pts.reduce((s, p) => s + p.y + k * p.r[1], 0) / n;
  return (lon: number, lat: number) => { const r = raw(lon, lat); return { x: tx + k * r[0], y: ty - k * r[1] }; };
}
