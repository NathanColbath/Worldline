import type { GameState, MapData } from '../models';
import { AIRPORTS, LANES, LANE_NODES, PORTS, TOWNS, project } from './geo';

/** A town drawn on the map beyond the map file's own cities. */
export interface MapTown { n: string; x: number; y: number; tier: 2 | 3; }
/** A road or rail line between two settlements, in map units. */
export interface MapRoad { x1: number; y1: number; x2: number; y2: number; kind: 'motorway' | 'road' | 'rail'; cut: boolean; }
/** Something that moves along a fixed path: a flight or a voyage. Path points are map units; `jump` marks a dateline wrap. */
export interface MapMover { kind: 'plane' | 'ship' | 'tanker'; pts: Float32Array; jump: Uint8Array; period: number; offset: number; }

const R = 6371;
const rad = Math.PI / 180;
function km(lon1: number, lat1: number, lon2: number, lat2: number) {
  const a = Math.sin((lat2 - lat1) * rad / 2) ** 2 + Math.cos(lat1 * rad) * Math.cos(lat2 * rad) * Math.sin((lon2 - lon1) * rad / 2) ** 2;
  return 2 * R * Math.asin(Math.min(1, Math.sqrt(a)));
}
function hash(s: string) { let h = 2166136261; for (let i = 0; i < s.length; i++) h = Math.imul(h ^ s.charCodeAt(i), 16777619); return (h >>> 0) / 4294967296; }

/** Packs lon/lat points into map units, flagging where the line wraps around the dateline. */
function pack(lonlat: [number, number][]): { pts: Float32Array; jump: Uint8Array } {
  const pts = new Float32Array(lonlat.length * 2), jump = new Uint8Array(lonlat.length);
  let px = NaN;
  lonlat.forEach(([lon, lat], i) => {
    const [x, y] = project(((lon + 540) % 360) - 180, lat);
    pts[i * 2] = x; pts[i * 2 + 1] = y;
    if (i > 0 && Math.abs(x - px) > 1000) jump[i] = 1;
    px = x;
  });
  return { pts, jump };
}

/** Points along the great circle between two places (for flights). */
function greatCircle(lon1: number, lat1: number, lon2: number, lat2: number, n: number): [number, number][] {
  const p1 = [Math.cos(lat1 * rad) * Math.cos(lon1 * rad), Math.cos(lat1 * rad) * Math.sin(lon1 * rad), Math.sin(lat1 * rad)];
  const p2 = [Math.cos(lat2 * rad) * Math.cos(lon2 * rad), Math.cos(lat2 * rad) * Math.sin(lon2 * rad), Math.sin(lat2 * rad)];
  const d = Math.acos(Math.min(1, p1[0] * p2[0] + p1[1] * p2[1] + p1[2] * p2[2]));
  const out: [number, number][] = [];
  for (let i = 0; i <= n; i++) {
    const t = i / n, a = Math.sin((1 - t) * d) / Math.sin(d), b = Math.sin(t * d) / Math.sin(d);
    const x = a * p1[0] + b * p2[0], y = a * p1[1] + b * p2[1], z = a * p1[2] + b * p2[2];
    out.push([Math.atan2(y, x) / rad, Math.atan2(z, Math.hypot(x, y)) / rad]);
  }
  return out;
}

// ------------------------------------------------------------------ towns and roads (geometry fixed per map)

interface Node { x: number; y: number; tier: number; province: string; }
const geometryCache = new WeakMap<MapData, { towns: MapTown[]; nodes: Node[]; links: { a: number; b: number; kind: MapRoad['kind'] }[] }>();

function nearestProvince(map: MapData, x: number, y: number) {
  let best = '', bd = Infinity;
  for (const p of map.provinces) { const d = (p.x - x) ** 2 + (p.y - y) ** 2; if (d < bd) { bd = d; best = p.id; } }
  return best;
}

function geometry(map: MapData) {
  let g = geometryCache.get(map);
  if (g) return g;
  const land = new Path2D();
  for (const c of map.countries) land.addPath(new Path2D(c.d));
  const ctx = document.createElement('canvas').getContext('2d')!;
  const onLand = (x: number, y: number) => ctx.isPointInPath(land, x, y);

  const known = new Set((map.cities ?? []).map(c => c.n));
  const towns: MapTown[] = [];
  const nodes: Node[] = (map.cities ?? []).map(c => ({ x: c.x, y: c.y, tier: c.cap ? 1 : 2, province: (c as { p?: string }).p ?? nearestProvince(map, c.x, c.y) }));
  for (const [n, lon, lat, tier] of TOWNS) {
    if (known.has(n)) continue;
    const [x, y] = project(lon, lat);
    if (!onLand(x, y)) continue;
    towns.push({ n, x, y, tier });
    nodes.push({ x, y, tier, province: nearestProvince(map, x, y) });
  }
  // Link each settlement to its nearest neighbours over land; big cities also get rail lines.
  const links: { a: number; b: number; kind: MapRoad['kind'] }[] = [];
  const seen = new Set<string>();
  const overLand = (a: Node, b: Node) => {
    for (let i = 1; i < 8; i++) { const t = i / 8; if (!onLand(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t)) return false; }
    return true;
  };
  const link = (maxD: number, k: number, ok: (n: Node) => boolean, kind: (a: Node, b: Node) => MapRoad['kind']) => {
    nodes.forEach((a, i) => {
      if (!ok(a)) return;
      const near = nodes.map((b, j) => ({ j, d: Math.hypot(b.x - a.x, b.y - a.y) })).filter(o => o.j !== i && o.d < maxD && ok(nodes[o.j])).sort((p, q) => p.d - q.d).slice(0, k);
      for (const { j } of near) {
        const b = nodes[j], kd = kind(a, b), key = `${Math.min(i, j)}-${Math.max(i, j)}-${kd === 'rail' ? 'r' : 'h'}`;
        if (seen.has(key) || !overLand(a, b)) continue;
        seen.add(key); links.push({ a: i, b: j, kind: kd });
      }
    });
  };
  link(55, 3, () => true, (a, b) => (a.tier <= 2 && b.tier <= 2 ? 'motorway' : 'road'));
  link(95, 2, n => n.tier <= 2, () => 'rail');
  g = { towns, nodes, links };
  geometryCache.set(map, g);
  return g;
}

export function computeTowns(map: MapData): MapTown[] { return geometry(map).towns; }

export function computeRoads(g: GameState, map: MapData): MapRoad[] {
  const { nodes, links } = geometry(map);
  const occupied = (id: string) => { const p = g.provinces[id]; return !!p && p.controller !== p.owner; };
  return links.map(l => {
    const a = nodes[l.a], b = nodes[l.b];
    return { x1: a.x, y1: a.y, x2: b.x, y2: b.y, kind: l.kind, cut: occupied(a.province) || occupied(b.province) };
  });
}

// ------------------------------------------------------------------ air and sea traffic (depends on the world's state)

const GLOBAL_HUBS = new Set(['Atlanta', 'New York', 'Los Angeles', 'London', 'Paris', 'Frankfurt', 'Dubai', 'Istanbul', 'Singapore', 'Hong Kong',
  'Tokyo', 'Beijing', 'Delhi', 'São Paulo', 'Johannesburg', 'Sydney', 'Doha', 'Seoul']);

function blocked(g: GameState, a: string, b: string) {
  if (a === b) return false;
  if (g.wars.some(w => (w.attackers.includes(a) && w.defenders.includes(b)) || (w.attackers.includes(b) && w.defenders.includes(a)))) return true;
  return g.treaties.some(t => t.type === 'sanctions' && ((t.a === a && t.b === b) || (t.a === b && t.b === a)));
}
const atWar = (g: GameState, c: string) => g.wars.some(w => w.attackers.includes(c) || w.defenders.includes(c));
const alive = (g: GameState, c: string) => !!g.nations[c]?.alive;

export function computeFlights(g: GameState): MapMover[] {
  const hubs = AIRPORTS.filter(a => alive(g, a[3]));
  const pairs = new Map<string, [number, number]>();
  hubs.forEach((a, i) => {
    const byDist = hubs.map((b, j) => ({ j, d: km(a[1], a[2], b[1], b[2]) })).filter(o => o.j !== i).sort((p, q) => p.d - q.d);
    const picks = [...byDist.slice(0, 4), ...(GLOBAL_HUBS.has(a[0]) ? byDist.filter(o => GLOBAL_HUBS.has(hubs[o.j][0]) && o.d < 14000) : [])];
    for (const { j } of picks) { const key = i < j ? `${i}-${j}` : `${j}-${i}`; if (!pairs.has(key)) pairs.set(key, i < j ? [i, j] : [j, i]); }
  });
  const out: MapMover[] = [];
  for (const [key, [i, j]] of pairs) {
    const a = hubs[i], b = hubs[j];
    if (blocked(g, a[3], b[3])) continue;
    // A country at war keeps only half its flights; airspace over the front is closed.
    if ((atWar(g, a[3]) || atWar(g, b[3])) && hash(key) < 0.5) continue;
    const d = km(a[1], a[2], b[1], b[2]);
    const path = pack(greatCircle(a[1], a[2], b[1], b[2], Math.max(8, Math.round(d / 250))));
    const period = 14000 + d * 3.2;
    const both = GLOBAL_HUBS.has(a[0]) && GLOBAL_HUBS.has(b[0]);
    out.push({ kind: 'plane', ...path, period, offset: hash(key + 'o') });
    if (both || d < 2500) out.push({ kind: 'plane', ...reverse(path), period, offset: hash(key + 'r') });
  }
  return out;
}

function reverse(p: { pts: Float32Array; jump: Uint8Array }) {
  const n = p.jump.length, pts = new Float32Array(n * 2), jump = new Uint8Array(n);
  for (let i = 0; i < n; i++) { pts[i * 2] = p.pts[(n - 1 - i) * 2]; pts[i * 2 + 1] = p.pts[(n - 1 - i) * 2 + 1]; }
  for (let i = 1; i < n; i++) jump[i] = p.jump[n - i];
  return { pts, jump };
}

export function computeVoyages(g: GameState): MapMover[] {
  const flows = g.market?.flows ?? [];
  if (!flows.length) return [];
  const closed = new Set((g.market?.chokepoints ?? []).filter(c => c.status === 'closed').map(c => c.id));
  const nodes = LANE_NODES.filter(n => !n[3] || !closed.has(n[3]));
  const idx = new Map(nodes.map((n, i) => [n[0], i]));
  const adj: [number, number][][] = nodes.map(() => []);
  for (const [a, b] of LANES) {
    const i = idx.get(a), j = idx.get(b);
    if (i === undefined || j === undefined) continue;
    const d = km(nodes[i][1], nodes[i][2], nodes[j][1], nodes[j][2]);
    adj[i].push([j, d]); adj[j].push([i, d]);
  }
  const nearest = (lon: number, lat: number) => {
    let best = -1, bd = Infinity;
    nodes.forEach((n, i) => { const d = km(lon, lat, n[1], n[2]); if (d < bd && adj[i].length) { bd = d; best = i; } });
    return best;
  };
  const route = (s: number, t: number): number[] | null => {
    const dist = new Float64Array(nodes.length).fill(Infinity), prev = new Int32Array(nodes.length).fill(-1), done = new Uint8Array(nodes.length);
    dist[s] = 0;
    for (;;) {
      let u = -1;
      for (let i = 0; i < nodes.length; i++) if (!done[i] && dist[i] < Infinity && (u < 0 || dist[i] < dist[u])) u = i;
      if (u < 0) return null;
      if (u === t) break;
      done[u] = 1;
      for (const [v, w] of adj[u]) if (dist[u] + w < dist[v]) { dist[v] = dist[u] + w; prev[v] = u; }
    }
    const path: number[] = [];
    for (let u = t; u >= 0; u = prev[u]) path.unshift(u);
    return path;
  };
  const portsOf = new Map<string, [string, number, number, string][]>();
  for (const p of PORTS) if (alive(g, p[3])) { const l = portsOf.get(p[3]) ?? []; l.push(p); portsOf.set(p[3], l); }

  const out: MapMover[] = [];
  const top = flows.slice(0, 70);
  top.forEach((f, rank) => {
    if (blocked(g, f.from, f.to)) return;
    const pa = portsOf.get(f.from), pb = portsOf.get(f.to);
    if (!pa || !pb) return;
    const a = pa[Math.floor(hash(f.from + f.to) * pa.length)], b = pb[Math.floor(hash(f.to + f.from) * pb.length)];
    if (a === b) return;
    const s = nearest(a[1], a[2]), t = nearest(b[1], b[2]);
    if (s < 0 || t < 0) return;
    const lane = s === t ? [s] : route(s, t);
    if (!lane) return;
    // Lon/lat polyline, unwrapped across the dateline, then densified so ships move at an even pace.
    const raw: [number, number][] = [[a[1], a[2]], ...lane.map(i => [nodes[i][1], nodes[i][2]] as [number, number]), [b[1], b[2]]];
    for (let i = 1; i < raw.length; i++) { while (raw[i][0] - raw[i - 1][0] > 180) raw[i][0] -= 360; while (raw[i][0] - raw[i - 1][0] < -180) raw[i][0] += 360; }
    const dense: [number, number][] = [raw[0]];
    let total = 0;
    for (let i = 1; i < raw.length; i++) {
      const d = km(raw[i - 1][0], raw[i - 1][1], raw[i][0], raw[i][1]);
      total += d;
      const steps = Math.max(1, Math.round(d / 120));
      for (let k = 1; k <= steps; k++) dense.push([raw[i - 1][0] + (raw[i][0] - raw[i - 1][0]) * k / steps, raw[i - 1][1] + (raw[i][1] - raw[i - 1][1]) * k / steps]);
    }
    const path = pack(dense);
    const kind = f.good === 'energy' ? 'tanker' : 'ship';
    const ships = rank < 15 ? 3 : rank < 40 ? 2 : 1;
    for (let k = 0; k < ships; k++) {
      const fwd = k % 2 === 0;
      out.push({ kind, ...(fwd ? path : reverse(path)), period: 40000 + total * 9, offset: (hash(f.from + f.to + k) + k / ships) % 1 });
    }
  });
  return out;
}

// ------------------------------------------------------------------ drawing

/** Where a mover is at time `now`: map position, heading, and the index it has reached. */
function at(m: MapMover, now: number): { x: number; y: number; dx: number; dy: number; i: number } | null {
  const n = m.jump.length;
  if (n < 2) return null;
  const f = (((now / m.period) + m.offset) % 1) * (n - 1);
  const i = Math.floor(f), t = f - i;
  if (m.jump[i + 1]) return { x: m.pts[i * 2], y: m.pts[i * 2 + 1], dx: 0, dy: 0, i };
  const x0 = m.pts[i * 2], y0 = m.pts[i * 2 + 1], x1 = m.pts[i * 2 + 2], y1 = m.pts[i * 2 + 3];
  return { x: x0 + (x1 - x0) * t, y: y0 + (y1 - y0) * t, dx: x1 - x0, dy: y1 - y0, i };
}

/**
 * Draws every mover in screen space. `toScreen` maps map units to CSS pixels; `zoom` is CSS pixels per map unit.
 * Zoomed out, only a share of the traffic is drawn so the map stays readable.
 */
export function drawTraffic(ctx: CanvasRenderingContext2D, movers: MapMover[], now: number, toScreen: (x: number, y: number) => { x: number; y: number },
                            w: number, h: number, zoom: number) {
  const share = zoom < 0.8 ? 0.35 : zoom < 1.4 ? 0.65 : 1;
  const size = Math.min(1.6, 0.75 + zoom * 0.25);
  for (let k = 0; k < movers.length; k++) {
    if (share < 1 && (k * 0.618) % 1 > share) continue;
    const m = movers[k];
    const p = at(m, now);
    if (!p) continue;
    const s = toScreen(p.x, p.y);
    if (s.x < -20 || s.y < -20 || s.x > w + 20 || s.y > h + 20) continue;
    const ang = Math.atan2(p.dy, p.dx);
    if (m.kind === 'plane') {
      // Contrail: a fading line back along the route.
      const back = Math.max(0, p.i - 2);
      if (!m.jump[p.i] && !m.jump[p.i - 1 >= 0 ? p.i - 1 : 0] && zoom >= 0.9) {
        const b = toScreen(m.pts[back * 2], m.pts[back * 2 + 1]);
        const gr = ctx.createLinearGradient(b.x, b.y, s.x, s.y);
        gr.addColorStop(0, 'rgba(255,255,255,0)'); gr.addColorStop(1, 'rgba(255,255,255,0.35)');
        ctx.strokeStyle = gr; ctx.lineWidth = 1; ctx.beginPath(); ctx.moveTo(b.x, b.y); ctx.lineTo(s.x, s.y); ctx.stroke();
      }
      ctx.save(); ctx.translate(s.x, s.y); ctx.rotate(ang); ctx.scale(size, size);
      ctx.beginPath();
      ctx.moveTo(4.5, 0); ctx.lineTo(1, 0.9); ctx.lineTo(-0.6, 4); ctx.lineTo(-1.6, 4); ctx.lineTo(-0.6, 0.9); ctx.lineTo(-3, 0.8); ctx.lineTo(-3.8, 2);
      ctx.lineTo(-4.4, 2); ctx.lineTo(-4, 0); ctx.lineTo(-4.4, -2); ctx.lineTo(-3.8, -2); ctx.lineTo(-3, -0.8); ctx.lineTo(-0.6, -0.9); ctx.lineTo(-1.6, -4);
      ctx.lineTo(-0.6, -4); ctx.lineTo(1, -0.9); ctx.closePath();
      ctx.fillStyle = 'rgba(245,245,240,0.92)'; ctx.fill();
      ctx.strokeStyle = 'rgba(0,0,0,0.45)'; ctx.lineWidth = 0.5; ctx.stroke();
      ctx.restore();
    } else {
      ctx.save(); ctx.translate(s.x, s.y); ctx.rotate(ang); ctx.scale(size, size);
      // Wake.
      ctx.strokeStyle = 'rgba(200,225,255,0.28)'; ctx.lineWidth = 0.8;
      ctx.beginPath(); ctx.moveTo(-3.5, 0); ctx.lineTo(-9, 1.8); ctx.moveTo(-3.5, 0); ctx.lineTo(-9, -1.8); ctx.stroke();
      ctx.beginPath(); ctx.moveTo(4, 0); ctx.lineTo(2.4, 1.3); ctx.lineTo(-3.5, 1.3); ctx.lineTo(-3.5, -1.3); ctx.lineTo(2.4, -1.3); ctx.closePath();
      ctx.fillStyle = m.kind === 'tanker' ? '#c9a46a' : '#e6dccb'; ctx.fill();
      ctx.strokeStyle = 'rgba(0,0,0,0.5)'; ctx.lineWidth = 0.5; ctx.stroke();
      ctx.restore();
    }
  }
}
