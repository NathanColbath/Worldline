import { AfterViewInit, ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, viewChild } from '@angular/core';
import { fmtTroops, GameStore } from '../game.store';
import { Army } from '../models';
import { drawSymbol } from '../map/frontline';
import { PortraitComponent } from '../shared/portrait.component';

const TYPE_LABEL: Record<string, string> = {
  infantry: 'Infantry', mechanized: 'Mechanised', armour: 'Armour', artillery: 'Artillery', airborne: 'Airborne', marines: 'Marines', air: 'Air wing',
  levy: 'Levy', men_at_arms: 'Men-at-arms', knights: 'Knights', archers: 'Archers', crossbowmen: 'Crossbowmen', horse_archers: 'Horse archers', bombards: 'Bombards', unknown: 'Unidentified',
};
const battalionsOf = (k: number) => Math.max(2, Math.min(12, Math.round(k / 0.9)));

/**
 * Detailed view of one army: its divisions in line along the front with their battalions behind them, and the enemy
 * across the line in neighbouring provinces, drawn as precisely as intelligence allows. A panel, not a map layer.
 */
@Component({
  selector: 'wl-deployment',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PortraitComponent],
  template: `
    @if (army(); as a) {
      <div class="veil" (click)="close()"></div>
      <section class="engraved panel">
        <header>
          <div>
            <span class="wr-label">Detailed view \u00b7 {{ store.provinceName(a.province) }}</span>
            <h2>{{ a.name }}</h2>
            <p class="sub">{{ store.nationName(a.owner) }} \u00b7 {{ troops(a.strength) }} \u00b7 {{ a.formations.length }} formations \u00b7 {{ totalBattalions() }} battalions
              {{ a.supplyState ? '\u00b7 ' + a.supplyState : '' }}</p>
          </div>
          @if (commander(); as c) {
            <div class="cmd"><wl-portrait [c]="c" [size]="40" /><div><b>{{ c.name }}</b><span>{{ c.title }}</span></div></div>
          }
          <button type="button" class="x" (click)="close()" title="Close">\u2715</button>
        </header>
        <canvas #cv></canvas>
        <div class="cols">
          <div>
            <h4>Order of battle</h4>
            <table>
              <tr><th>Formation</th><th>Type</th><th>Troops</th><th>Bns</th><th>Commander</th></tr>
              @for (f of rows(); track $index) {
                <tr><td>{{ f.name }}</td><td>{{ f.type }}</td><td>{{ f.troops }}</td><td>{{ f.battalions }}</td><td class="m">{{ f.commander }}</td></tr>
              }
            </table>
          </div>
          <div>
            <h4>Facing them</h4>
            @for (e of enemies(); track e.army.id) {
              <div class="enemy">
                <b>{{ e.army.name }}</b>&nbsp;<span class="m">{{ store.nationName(e.army.owner) }} \u00b7 {{ store.provinceName(e.army.province) }}</span>
                <div>{{ e.army.estimated ? '~' : '' }}{{ troops(e.army.strength) }} \u00b7 {{ e.known ? e.army.formations.length + ' formations' : 'make-up unknown' }}
                  <span class="q" [attr.data-q]="e.quality">{{ e.quality }} intel</span></div>
              </div>
            } @empty { <p class="m">{{ atWar() ? 'No enemy forces seen in neighbouring provinces. Fog of war may hide some.' : 'Not at war: no enemy in contact.' }}</p> }
          </div>
        </div>
      </section>
    }
  `,
  styles: `
    .veil { position: fixed; inset: 0; z-index: 30; background: rgba(4, 6, 9, 0.55); }
    .panel { position: fixed; z-index: 31; left: 50%; top: 50%; transform: translate(-50%, -50%); width: min(900px, 94vw); max-height: 92vh; overflow-y: auto; padding: 14px 18px; animation: wr-in 0.2s ease-out; }
    header { display: flex; gap: 16px; align-items: center; }
    header > div:first-child { flex: 1; min-width: 0; }
    h2 { margin: 2px 0 0; font-size: 22px; color: var(--parchment); }
    .sub { margin: 2px 0 0; font-size: 12px; color: var(--muted); }
    .cmd { display: flex; gap: 8px; align-items: center; } .cmd div { display: flex; flex-direction: column; font-size: 13px; } .cmd span { font-size: 11px; color: var(--muted); }
    .x { background: none !important; border: none !important; box-shadow: none !important; color: var(--muted) !important; font-size: 18px; align-self: flex-start; }
    canvas { display: block; width: 100%; height: 380px; margin: 10px 0; border-radius: 4px; border: 1px solid var(--line-2); }
    .cols { display: grid; grid-template-columns: 1.4fr 1fr; gap: 18px; }
    h4 { margin: 0 0 6px; font-family: var(--serif); font-variant: small-caps; letter-spacing: 0.1em; color: var(--brass); }
    table { width: 100%; border-collapse: collapse; font-size: 12px; }
    th { text-align: left; font: 600 10px var(--sans); letter-spacing: 0.1em; text-transform: uppercase; color: var(--faint); padding: 3px 4px; border-bottom: 1px solid var(--line); }
    td { padding: 3px 4px; border-bottom: 1px solid rgba(58,66,82,0.4); }
    .m { color: var(--muted); }
    .enemy { padding: 6px 8px; margin-bottom: 5px; border-left: 3px solid #a04048; background: rgba(110, 30, 20, 0.12); border-radius: 3px; font-size: 12.5px; }
    .q { font: 700 9.5px var(--sans); letter-spacing: 0.1em; text-transform: uppercase; margin-left: 6px; color: var(--brass); }
    .q[data-q='poor'] { color: #ef8a7a; } .q[data-q='good'] { color: #7fcf97; }
    @media (max-width: 760px) { .cols { grid-template-columns: 1fr; } }
  `,
})
export class DeploymentComponent implements AfterViewInit {
  readonly store = inject(GameStore);
  private readonly cv = viewChild<ElementRef<HTMLCanvasElement>>('cv');

  readonly army = computed(() => { const id = this.store.focusArmy(); return id ? this.store.game()?.armies.find(a => a.id === id) ?? null : null; });
  readonly commander = computed(() => { const a = this.army(); return a?.commanderId ? this.store.game()?.characters.find(c => c.id === a.commanderId) ?? null : null; });
  readonly foes = computed(() => {
    const g = this.store.game(), a = this.army();
    if (!g || !a) return new Set<string>();
    return new Set(g.wars.flatMap(w => (w.attackers.includes(a.owner) ? w.defenders : w.defenders.includes(a.owner) ? w.attackers : [])));
  });
  readonly atWar = computed(() => this.foes().size > 0);
  /** Hostile armies in this province or next to it (already filtered by the fog of war). */
  readonly enemies = computed(() => {
    const g = this.store.game(), a = this.army();
    if (!g || !a) return [];
    const near = new Set([a.province, ...(g.provinces[a.province]?.neighbors ?? [])]);
    return g.armies.filter(x => this.foes().has(x.owner) && near.has(x.province)).map(x => {
      const iv = g.intel?.[x.owner];
      return { army: x, known: !x.formations.some(f => f.type === 'unknown'), quality: x.owner === g.playerNation ? 'good' : iv?.quality ?? 'good' };
    }).sort((p, q) => q.army.strength - p.army.strength).slice(0, 6);
  });
  readonly rows = computed(() => {
    const a = this.army(), g = this.store.game();
    if (!a || !g) return [];
    return a.formations.map(f => {
      const k = a.strength * f.share;
      return { name: f.name, type: TYPE_LABEL[f.type] ?? f.type, troops: fmtTroops(k), battalions: battalionsOf(k),
        commander: f.commanderId ? g.characters.find(c => c.id === f.commanderId)?.name ?? '' : '' };
    });
  });
  readonly totalBattalions = computed(() => this.rows().reduce((s, r) => s + r.battalions, 0));

  constructor() {
    effect(() => { this.army(); this.enemies(); queueMicrotask(() => this.draw()); });
  }
  ngAfterViewInit() { this.draw(); }

  troops(k: number) { return fmtTroops(k); }
  close() { this.store.focusArmy.set(null); }

  private draw() {
    const c = this.cv()?.nativeElement, a = this.army(), g = this.store.game();
    if (!c || !a || !g) return;
    const dpr = Math.min(2, window.devicePixelRatio || 1);
    const w = c.clientWidth || 860, h = c.clientHeight || 380;
    c.width = w * dpr; c.height = h * dpr;
    const ctx = c.getContext('2d')!;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    // Ground: friendly side below, enemy side above, the front between.
    const front = h * 0.38;
    const sky = ctx.createLinearGradient(0, 0, 0, h);
    sky.addColorStop(0, '#3a2a22'); sky.addColorStop(0.38, '#4a3d2c'); sky.addColorStop(0.39, '#3d4a32'); sky.addColorStop(1, '#2c3826');
    ctx.fillStyle = sky; ctx.fillRect(0, 0, w, h);
    ctx.globalAlpha = 0.12; ctx.strokeStyle = '#000';
    for (let y = 8; y < h; y += 14) { ctx.beginPath(); ctx.moveTo(0, y); ctx.bezierCurveTo(w * 0.3, y + 6, w * 0.6, y - 6, w, y + 2); ctx.stroke(); }
    ctx.globalAlpha = 1;
    // The front line.
    ctx.save();
    ctx.strokeStyle = 'rgba(0,0,0,0.6)'; ctx.lineWidth = 6; ctx.beginPath(); ctx.moveTo(0, front); ctx.lineTo(w, front); ctx.stroke();
    ctx.strokeStyle = this.atWar() ? '#d0473a' : '#8a7340'; ctx.lineWidth = 3; ctx.stroke();
    ctx.setLineDash([3, 7]); ctx.strokeStyle = '#f4e7c5'; ctx.lineWidth = 1.2; ctx.stroke();
    ctx.restore();
    ctx.font = '600 10px system-ui'; ctx.fillStyle = 'rgba(244,231,197,0.75)'; ctx.textAlign = 'left';
    ctx.fillText(this.atWar() ? 'FRONT LINE' : 'BORDER', 10, front - 6);
    ctx.fillText(g.nations[a.owner]?.name?.toUpperCase() ?? '', 10, h - 8);

    // Enemy armies across the line.
    const foes = this.enemies();
    const laneW = w / Math.max(1, foes.length);
    foes.forEach((e, i) => {
      const cx = laneW * (i + 0.5);
      const units = e.known ? e.army.formations.map(f => ({ type: f.type, k: e.army.strength * f.share })) : [{ type: 'unknown', k: e.army.strength }];
      const shown = units.slice(0, 8);
      const step = Math.min(42, (laneW - 20) / Math.max(1, shown.length));
      shown.forEach((u, j) => {
        const x = cx + (j - (shown.length - 1) / 2) * step;
        drawSymbol(ctx, x, front - 40, 10, 'hostile', u.type, u.k > 25 ? 'XXX' : 'XX', { color: g.nations[e.army.owner]?.color });
      });
      ctx.textAlign = 'center'; ctx.font = '600 11px system-ui'; ctx.fillStyle = '#ffd6cf';
      ctx.fillText(`${e.army.name} \u00b7 ${e.army.estimated ? '~' : ''}${fmtTroops(e.army.strength)}`, cx, front - 74);
      ctx.font = '10px system-ui'; ctx.fillStyle = 'rgba(244,231,197,0.6)';
      ctx.fillText(this.store.provinceName(e.army.province), cx, front - 88);
    });
    if (!foes.length) {
      ctx.textAlign = 'center'; ctx.font = 'italic 13px Georgia'; ctx.fillStyle = 'rgba(244,231,197,0.55)';
      ctx.fillText(this.atWar() ? 'No enemy in sight' : 'No enemy in contact', w / 2, front - 40);
    }

    // Our divisions on the line, battalions in rows of three behind each.
    const units = a.formations.map(f => ({ name: f.name, type: f.type, k: a.strength * f.share }));
    const n = Math.max(1, units.length);
    const colW = w / n;
    const mine = a.owner === g.playerNation;
    const aff = mine || g.treaties.some(t => t.type === 'alliance' && ((t.a === g.playerNation && t.b === a.owner) || (t.b === g.playerNation && t.a === a.owner))) ? 'friend' : this.foes().has(g.playerNation) ? 'hostile' : 'neutral';
    units.forEach((u, i) => {
      const x = colW * (i + 0.5);
      const y = front + 36;
      drawSymbol(ctx, x, y, Math.min(13, colW / 5), aff, u.type, u.k > 25 ? 'XXX' : 'XX', { mine, color: g.nations[a.owner]?.color });
      const bn = battalionsOf(u.k);
      const sz = Math.min(6.5, colW / 12);
      const gap = sz * 2.7;
      for (let b = 0; b < bn; b++) {
        const r = Math.floor(b / 3), col = b % 3 - 1;
        drawSymbol(ctx, x + col * gap, y + 46 + r * (sz * 2.9), sz, aff, u.type, 'II', { color: g.nations[a.owner]?.color });
      }
      ctx.textAlign = 'center'; ctx.font = `600 ${colW < 70 ? 9 : 10.5}px system-ui`; ctx.fillStyle = '#f4e7c5';
      const maxChars = Math.max(6, Math.floor(colW / 6.2));
      let label = u.name.replace(/\bDivision\b/, 'Div').replace(/\bBrigade\b/, 'Bde').replace(/\bInfantry\b/, 'Inf').replace(/\bMechani[sz]ed\b/, 'Mech')
        .replace(/\bArmoured\b|\bArmored\b/, 'Armd').replace(/\bArtillery\b/, 'Arty').replace(/\bAirborne\b/, 'Abn').replace(/\bMarine\b/, 'Mar');
      if (label.length > maxChars) label = label.slice(0, maxChars - 1) + '\u2026';
      ctx.fillText(label, x, y + 30);
      ctx.font = '10px system-ui'; ctx.fillStyle = 'rgba(244,231,197,0.7)';
      ctx.fillText(`${fmtTroops(u.k)} \u00b7 ${bn} bns`, x, y + 42 + Math.ceil(bn / 3) * sz * 2.9 + 8);
    });
  }
}
