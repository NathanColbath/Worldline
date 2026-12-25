/**
 * The close-up war view. Zoomed in, an army stops being one symbol: its divisions deploy in a line across the front,
 * facing the enemy, and zoomed further each division shows its battalions behind it. Enemy units are drawn only as
 * well as the player's intelligence knows them ("?" for an unidentified formation).
 * Also the short-lived map animations after a month: battles, coups and borders changing hands.
 */

export interface DeployUnit { name: string; type: string; strength: number; }
export interface DeployMarker {
  id: string; affiliation: 'friend' | 'hostile' | 'neutral'; color: string; mine: boolean; selected: boolean;
  units?: DeployUnit[]; facing?: [number, number] | null; known?: boolean; strength?: number;
}
export interface DeployHit { id: string; x: number; y: number; r: number; }

/** Zoom (view scale) at which armies deploy into divisions, and divisions into battalions. */
export const DEPLOY_K = 6;
export const BATTALION_K = 14;

const FILL = { friend: '#80c8ff', hostile: '#ff8080', neutral: '#aaffaa' } as const;
const INK = '#14110c';

function shortName(n: string) {
  const s = n.replace(/\bDivision\b/i, 'Div').replace(/\bBrigade\b/i, 'Bde').replace(/\bMechani[sz]ed\b/i, 'Mech').replace(/\bInfantry\b/i, 'Inf')
    .replace(/\bArmoured\b|\bArmored\b|\bArmour\b|\bArmor\b/i, 'Armd').replace(/\bArtillery\b/i, 'Arty').replace(/\bAirborne\b/i, 'Abn').replace(/\bMarines?\b/i, 'Mar');
  return s.length > 15 ? s.slice(0, 14) + '\u2026' : s;
}

/** Frame plus branch glyph, APP-6 style. size = half-width of a friendly frame in px. */
export function drawSymbol(ctx: CanvasRenderingContext2D, x: number, y: number, size: number, aff: 'friend' | 'hostile' | 'neutral',
                           type: string, echelon: string, opts: { selected?: boolean; mine?: boolean; color?: string; label?: string; sub?: string } = {}) {
  ctx.save();
  ctx.translate(x, y);
  const w = size, h = size * 0.68, d = size;
  ctx.beginPath();
  if (aff === 'friend') ctx.rect(-w, -h, w * 2, h * 2);
  else if (aff === 'hostile') { ctx.moveTo(0, -d); ctx.lineTo(d, 0); ctx.lineTo(0, d); ctx.lineTo(-d, 0); ctx.closePath(); }
  else ctx.rect(-h * 1.15, -h * 1.15, h * 2.3, h * 2.3);
  ctx.fillStyle = FILL[aff]; ctx.fill();
  ctx.lineWidth = opts.selected ? 2.2 : opts.mine ? 1.4 : 1;
  ctx.strokeStyle = opts.selected ? '#ffd34d' : opts.mine ? '#fff7d6' : INK; ctx.stroke();
  // Branch glyph inside the frame (kept inside the smaller hostile diamond).
  const gx = aff === 'hostile' ? w * 0.5 : w, gy = aff === 'hostile' ? w * 0.5 : h;
  ctx.strokeStyle = INK; ctx.fillStyle = INK; ctx.lineWidth = Math.max(0.8, size / 9);
  const t = type.toLowerCase();
  const cross = () => { ctx.beginPath(); ctx.moveTo(-gx, -gy); ctx.lineTo(gx, gy); ctx.moveTo(-gx, gy); ctx.lineTo(gx, -gy); ctx.stroke(); };
  const oval = () => { ctx.beginPath(); ctx.ellipse(0, 0, gx * 0.62, gy * 0.48, 0, 0, Math.PI * 2); ctx.stroke(); };
  if (t === 'unknown') {
    ctx.font = `700 ${size * 1.05}px Georgia, serif`; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText('?', 0, size * 0.05);
  } else if (t === 'armour' || t === 'knights') oval();
  else if (t === 'mechanized') { cross(); oval(); }
  else if (t === 'artillery' || t === 'bombards') { ctx.beginPath(); ctx.arc(0, 0, size * 0.22, 0, Math.PI * 2); ctx.fill(); }
  else if (t === 'horse_archers') { ctx.beginPath(); ctx.moveTo(-gx, gy); ctx.lineTo(gx, -gy); ctx.stroke(); }
  else if (t === 'air') { ctx.beginPath(); ctx.ellipse(-gx * 0.3, 0, gx * 0.3, gy * 0.3, 0, 0, Math.PI * 2); ctx.ellipse(gx * 0.3, 0, gx * 0.3, gy * 0.3, 0, 0, Math.PI * 2); ctx.stroke(); }
  else {
    cross();
    if (t === 'airborne') { ctx.beginPath(); ctx.arc(-gx * 0.25, gy * 0.7, gx * 0.25, Math.PI, 0); ctx.arc(gx * 0.25, gy * 0.7, gx * 0.25, Math.PI, 0); ctx.stroke(); }
    if (t === 'marines') { ctx.beginPath(); ctx.moveTo(-gx * 0.5, gy * 0.75); ctx.quadraticCurveTo(0, gy * 0.35, gx * 0.5, gy * 0.75); ctx.stroke(); }
    if (t === 'archers' || t === 'crossbowmen') { ctx.beginPath(); ctx.arc(0, gy * 0.2, gx * 0.35, Math.PI * 1.1, Math.PI * 1.9); ctx.stroke(); }
  }
  // Owner colour bar under the frame.
  const by = aff === 'hostile' ? d + 1.5 : h + 1.5;
  if (opts.color) { ctx.fillStyle = opts.color; ctx.fillRect(-w, by, w * 2, Math.max(1.5, size / 6)); }
  // Echelon above, labels below.
  ctx.textAlign = 'center'; ctx.textBaseline = 'alphabetic'; ctx.lineJoin = 'round';
  const top = aff === 'hostile' ? -d - 2 : -h - 2;
  ctx.font = `700 ${Math.max(6, size * 0.62)}px system-ui, sans-serif`;
  ctx.lineWidth = 2; ctx.strokeStyle = 'rgba(10,8,6,0.75)'; ctx.fillStyle = '#fff6dd';
  ctx.strokeText(echelon, 0, top); ctx.fillText(echelon, 0, top);
  if (opts.label) {
    const ly = by + Math.max(1.5, size / 6) + Math.max(8, size * 0.85);
    ctx.font = `600 ${Math.max(8, size * 0.78)}px system-ui, sans-serif`;
    ctx.strokeText(opts.label, 0, ly); ctx.fillText(opts.label, 0, ly);
    if (opts.sub) {
      ctx.font = `500 ${Math.max(7, size * 0.66)}px system-ui, sans-serif`; ctx.fillStyle = '#e9dcb8';
      ctx.strokeText(opts.sub, 0, ly + Math.max(8, size * 0.8)); ctx.fillText(opts.sub, 0, ly + Math.max(8, size * 0.8));
    }
  }
  ctx.restore();
}

/** Draws one army deployed across its front. Returns hit areas for clicking. */
export function drawDeployment(ctx: CanvasRenderingContext2D, m: DeployMarker, x: number, y: number, battalions: boolean): DeployHit[] {
  const hits: DeployHit[] = [];
  const units = (m.units ?? []).filter(u => u.strength > 0.05);
  if (!units.length) return hits;
  const [fx, fy] = m.facing ?? [0, 0];
  const facing = Math.hypot(fx, fy) > 0.01;
  // Perpendicular to the facing: the front runs across it.
  const px = facing ? -fy : 1, py = facing ? fx : 0;
  const spacing = battalions ? 62 : 40;
  const lead = facing ? (battalions ? 26 : 18) : 0;
  const ax = x + fx * lead, ay = y + fy * lead;
  const n = units.length;
  const pts = units.map((_, i) => {
    const o = (i - (n - 1) / 2) * spacing;
    return { x: ax + px * o, y: ay + py * o };
  });
  // The army's line: a dashed trace in the owner's colour joining its divisions, with a short facing tick.
  if (n > 1) {
    ctx.save();
    ctx.setLineDash([5, 4]); ctx.lineWidth = 2.2; ctx.strokeStyle = 'rgba(10,8,6,0.55)';
    ctx.beginPath(); ctx.moveTo(pts[0].x, pts[0].y); ctx.lineTo(pts[n - 1].x, pts[n - 1].y); ctx.stroke();
    ctx.lineWidth = 1.3; ctx.strokeStyle = m.color;
    ctx.beginPath(); ctx.moveTo(pts[0].x, pts[0].y); ctx.lineTo(pts[n - 1].x, pts[n - 1].y); ctx.stroke();
    ctx.restore();
  }
  if (facing) {
    ctx.save(); ctx.strokeStyle = m.affiliation === 'hostile' ? '#ff8f80' : '#9fd6ff'; ctx.lineWidth = 2; ctx.fillStyle = ctx.strokeStyle;
    const tx = ax + fx * 22, ty = ay + fy * 22;
    ctx.beginPath(); ctx.moveTo(ax + fx * 10, ay + fy * 10); ctx.lineTo(tx, ty); ctx.stroke();
    ctx.beginPath(); ctx.moveTo(tx + fx * 6, ty + fy * 6); ctx.lineTo(tx + px * 4, ty + py * 4); ctx.lineTo(tx - px * 4, ty - py * 4); ctx.closePath(); ctx.fill();
    ctx.restore();
  }
  units.forEach((u, i) => {
    const p = pts[i];
    if (battalions) {
      // Battalions in rows of three behind the division, away from the enemy.
      const count = Math.max(2, Math.min(9, Math.round(u.strength / 0.9)));
      for (let b = 0; b < count; b++) {
        const r = Math.floor(b / 3), c = b % 3 - (Math.min(3, count - r * 3) - 1) / 2;
        const backX = facing ? -fx : 0, backY = facing ? -fy : 1;
        const bx = p.x + px * c * 17 + backX * (30 + r * 17);
        const by = p.y + py * c * 17 + backY * (30 + r * 17);
        drawSymbol(ctx, bx, by, 6, m.affiliation, m.known === false ? 'unknown' : u.type, 'II', { color: m.color });
      }
    }
    const label = m.known === false ? 'Unidentified' : shortName(u.name);
    const sub = `${u.strength >= 10 ? Math.round(u.strength) : u.strength.toFixed(1)}k${m.known === false ? '?' : ''}`;
    drawSymbol(ctx, p.x, p.y, battalions ? 11 : 9.5, m.affiliation, m.known === false ? 'unknown' : u.type, u.strength > 25 ? 'XXX' : 'XX',
      { selected: m.selected, mine: m.mine, color: m.color, label, sub });
    hits.push({ id: m.id, x: p.x, y: p.y, r: 14 });
  });
  return hits;
}

// ------------------------------------------------------------------------------------------------
// Short animations after a month: battles flash, coups pulse, borders ripple.
// ------------------------------------------------------------------------------------------------

export interface MapFx { x: number; y: number; kind: 'battle' | 'coup' | 'border' | 'capture'; color?: string; delay?: number; }
export const FX_MS = 9000;

export function drawEffects(ctx: CanvasRenderingContext2D, fx: MapFx[], age: number, at: (x: number, y: number) => { x: number; y: number }, w: number, h: number) {
  for (const f of fx) {
    const t = age - (f.delay ?? 0);
    if (t < 0 || t > FX_MS) continue;
    const s = at(f.x, f.y);
    if (s.x < -60 || s.y < -60 || s.x > w + 60 || s.y > h + 60) continue;
    const fade = 1 - t / FX_MS;
    ctx.save();
    if (f.kind === 'battle') {
      // Repeating shell bursts and an expanding ring.
      for (let i = 0; i < 3; i++) {
        const ph = ((t / 900) + i / 3) % 1;
        ctx.beginPath(); ctx.arc(s.x, s.y, 6 + ph * 26, 0, Math.PI * 2);
        ctx.strokeStyle = `rgba(255, ${150 - ph * 100}, 60, ${(1 - ph) * 0.8 * fade})`; ctx.lineWidth = 2.5 * (1 - ph) + 0.5; ctx.stroke();
      }
      const flick = 0.5 + 0.5 * Math.sin(t / 70);
      const g = ctx.createRadialGradient(s.x, s.y, 0, s.x, s.y, 14);
      g.addColorStop(0, `rgba(255, 240, 180, ${0.85 * flick * fade})`); g.addColorStop(1, 'rgba(255, 90, 30, 0)');
      ctx.fillStyle = g; ctx.beginPath(); ctx.arc(s.x, s.y, 14, 0, Math.PI * 2); ctx.fill();
    } else if (f.kind === 'coup') {
      const pulse = 0.5 + 0.5 * Math.sin(t / 220);
      ctx.beginPath(); ctx.arc(s.x, s.y, 18 + pulse * 10, 0, Math.PI * 2);
      ctx.strokeStyle = `rgba(200, 30, 40, ${0.9 * fade})`; ctx.lineWidth = 3; ctx.stroke();
      ctx.translate(s.x, s.y); ctx.rotate(t / 2000);
      ctx.fillStyle = `rgba(230, 50, 50, ${0.85 * fade})`;
      ctx.beginPath();
      for (let i = 0; i < 10; i++) { const r = i % 2 ? 5 : 12; const a = (Math.PI / 5) * i - Math.PI / 2; ctx.lineTo(Math.cos(a) * r, Math.sin(a) * r); }
      ctx.closePath(); ctx.fill();
    } else {
      // Border changes and captures: a ripple in the new owner's colour.
      for (let i = 0; i < 2; i++) {
        const ph = ((t / 1400) + i / 2) % 1;
        ctx.beginPath(); ctx.arc(s.x, s.y, 4 + ph * 34, 0, Math.PI * 2);
        ctx.strokeStyle = hexA(f.color ?? '#f4d27a', (1 - ph) * 0.85 * fade); ctx.lineWidth = 3 * (1 - ph) + 0.6; ctx.stroke();
      }
      if (f.kind === 'capture') {
        ctx.fillStyle = hexA('#f4e7c5', fade); ctx.font = '700 15px Georgia, serif'; ctx.textAlign = 'center'; ctx.fillText('\u2691', s.x, s.y + 5);
      }
    }
    ctx.restore();
  }
}

function hexA(hex: string, a: number) {
  const m = /^#?([0-9a-f]{2})([0-9a-f]{2})([0-9a-f]{2})/i.exec(hex);
  if (!m) return `rgba(244, 210, 122, ${a})`;
  return `rgba(${parseInt(m[1], 16)}, ${parseInt(m[2], 16)}, ${parseInt(m[3], 16)}, ${a})`;
}
