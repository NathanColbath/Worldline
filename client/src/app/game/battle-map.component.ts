import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { GameStore, fmtTroops } from '../game.store';
import { BattleRecord } from '../models';
import { UnitSymbolComponent } from '../map/unit-symbol.component';

const TERRAIN_ICON: Record<string, string> = {
  plains: '〰', forest: '🌲', hills: '⛰', mountains: '🏔', desert: '🏜', jungle: '🌴', tundra: '❄',
};

/** A tactical map of one battle: the province, where the attack came from, both sides and the result. */
@Component({
  selector: 'wl-battle-map',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [UnitSymbolComponent, DecimalPipe],
  template: `
    <div class="backdrop" (click)="closed.emit()"></div>
    <article class="battle" role="dialog" [attr.aria-label]="'Battle of ' + where()">
      <header>
        <div>
          <span class="tag">{{ b().amphibious ? 'Amphibious assault' : 'Field battle' }} · {{ dateOf() }}</span>
          <h2>Battle of {{ where() }}</h2>
        </div>
        <button type="button" class="x" (click)="closed.emit()" aria-label="Close">✕</button>
      </header>

      @if (view(); as v) {
        <div class="map-box">
          <svg [attr.viewBox]="v.box" preserveAspectRatio="xMidYMid meet">
            <defs>
              <marker id="bm-head" viewBox="0 0 10 10" refX="7" refY="5" markerWidth="4" markerHeight="4" orient="auto">
                <path d="M0,0 L10,5 L0,10 z" fill="#ff6b4a" />
              </marker>
              <radialGradient id="bm-sea" cx="50%" cy="50%" r="70%"><stop offset="0%" stop-color="#1d3a5c" /><stop offset="100%" stop-color="#0e1f35" /></radialGradient>
            </defs>
            <rect x="-5000" y="-5000" width="12000" height="12000" fill="url(#bm-sea)" />
            @for (p of v.provinces; track p.id) {
              <path [attr.d]="p.d" [attr.fill]="p.fill" [class.focus]="p.id === b().province" [class.origin]="p.id === b().from" />
            }
            @for (c of v.borders; track c) { <path class="border" [attr.d]="c" /> }
            <path class="attack" [attr.d]="v.arrow" marker-end="url(#bm-head)" [style.stroke-width]="v.u * 3.2" />
            <g [attr.transform]="'translate(' + v.tx + ',' + v.ty + ') scale(' + v.u * 1.1 + ')'">
              <circle class="clash" r="15" /><text class="boom" y="5">💥</text>
            </g>
            <g wlUnit [unit]="v.attacker" [attr.transform]="'translate(' + v.ax + ',' + v.ay + ') scale(' + v.u * 1.6 + ')'" />
            <g wlUnit [unit]="v.defender" [attr.transform]="'translate(' + (v.tx + v.u * 26) + ',' + (v.ty - v.u * 6) + ') scale(' + v.u * 1.6 + ')'" />
            <text class="pname" [attr.x]="v.tx" [attr.y]="v.ty + v.u * 30" [attr.font-size]="v.u * 11">{{ where() }}</text>
            @if (b().from !== b().province) {
              <text class="pname dim" [attr.x]="v.ax" [attr.y]="v.ay + v.u * 26" [attr.font-size]="v.u * 9">{{ fromName() }}</text>
            }
          </svg>
          <div class="result" [class.atk]="b().attackerWon">
            {{ b().attackerWon ? store.nationName(b().attacker) + ' victory' : defenderNames() + ' hold' }}
          </div>
        </div>
      }

      <section class="sides">
        <div class="side">
          <h3><span class="sw" [style.background]="color(b().attacker)"></span>{{ store.nationName(b().attacker) }}</h3>
          <p class="sub">Attacker · {{ b().attackerArmy }}</p>
          <div class="force"><span>Troops</span><b>{{ troops(b().attackerBefore) }}</b></div>
          <div class="force"><span>Losses</span><b class="loss">−{{ troops(b().attackerLoss) }}</b></div>
          <div class="bar"><i [style.width.%]="lossPct(b().attackerLoss, b().attackerBefore)"></i></div>
          <div class="force"><span>Combat power</span><b>{{ b().attackerPower | number: '1.0-0' }}</b></div>
        </div>
        <div class="vs">
          <div class="power">
            <i class="a" [style.width.%]="share()"></i><i class="d" [style.width.%]="100 - share()"></i>
          </div>
          <span>{{ share() | number: '1.0-0' }}% : {{ 100 - share() | number: '1.0-0' }}%</span>
          <div class="ground">
            <span>{{ terrainIcon() }} {{ b().terrain }}</span>
            @if (b().fort) { <span>🏰 fort {{ b().fort }}</span> }
            @if (b().amphibious) { <span>⚓ from the sea</span> }
          </div>
        </div>
        <div class="side">
          <h3><span class="sw" [style.background]="color(b().defenders[0])"></span>{{ defenderNames() }}</h3>
          <p class="sub">Defender</p>
          <div class="force"><span>Troops</span><b>{{ troops(b().defenderBefore) }}</b></div>
          <div class="force"><span>Losses</span><b class="loss">−{{ troops(b().defenderLoss) }}</b></div>
          <div class="bar"><i [style.width.%]="lossPct(b().defenderLoss, b().defenderBefore)"></i></div>
          <div class="force"><span>Combat power</span><b>{{ b().defenderPower | number: '1.0-0' }}</b></div>
        </div>
      </section>
      @if (b().notes.length) {
        <ul class="notes">@for (n of b().notes; track $index) { <li>{{ n }}</li> }</ul>
      }
    </article>
  `,
  styles: `
    .backdrop { position: fixed; inset: 0; background: rgba(5, 8, 14, 0.72); z-index: 24; }
    .battle { position: fixed; z-index: 25; top: 50%; left: 50%; transform: translate(-50%, -50%); width: min(820px, 96vw); max-height: 94vh;
      overflow-y: auto; background: #10182a; border: 1px solid #3a2a2a; border-radius: 12px; box-shadow: 0 24px 70px rgba(0,0,0,0.6); }
    header { display: flex; justify-content: space-between; align-items: flex-start; padding: 14px 18px 8px; }
    .tag { font-size: 11px; text-transform: uppercase; letter-spacing: 0.14em; color: #e8796c; }
    h2 { margin: 2px 0 0; font-family: Georgia, serif; font-size: 26px; color: #f4e7c5; }
    .x { background: none !important; border: none !important; color: #a89f8a !important; font-size: 18px; }
    .map-box { position: relative; height: 330px; margin: 0 18px; border-radius: 8px; overflow: hidden; border: 1px solid #2a3342; }
    svg { width: 100%; height: 100%; display: block; }
    svg path { stroke: rgba(20, 22, 30, 0.35); stroke-width: 0.6px; vector-effect: non-scaling-stroke; }
    svg path.focus { stroke: #ffd34d; stroke-width: 2.2px; }
    svg path.origin { stroke: #ff9a7a; stroke-width: 1.4px; stroke-dasharray: 4 3; }
    svg .border { fill: none; stroke: rgba(22, 20, 30, 0.85); stroke-width: 1.4px; }
    svg .attack { fill: none; stroke: #ff6b4a; stroke-linecap: round; stroke-dasharray: 6 3; animation: dash 0.9s linear infinite; }
    @keyframes dash { to { stroke-dashoffset: -18; } }
    .clash { fill: rgba(255, 110, 60, 0.35); animation: pulse 1.4s ease-out infinite; transform-box: fill-box; transform-origin: center; }
    @keyframes pulse { from { transform: scale(0.5); opacity: 1; } to { transform: scale(1.7); opacity: 0; } }
    .boom { font-size: 14px; text-anchor: middle; }
    .pname { fill: #fff; text-anchor: middle; font-family: Georgia, serif; font-weight: 700; paint-order: stroke; stroke: rgba(0,0,0,0.6); stroke-width: 0.6px; }
    .pname.dim { fill: rgba(255,255,255,0.7); font-weight: 400; }
    .result { position: absolute; left: 50%; bottom: 12px; transform: translateX(-50%); padding: 6px 16px; border-radius: 20px;
      font: 700 14px Georgia, serif; letter-spacing: 0.06em; background: #1f3b56; border: 1px solid #7fb2d6; color: #fff; text-transform: uppercase; }
    .result.atk { background: #5a1f1a; border-color: #ff8a6a; }
    .sides { display: grid; grid-template-columns: 1fr 200px 1fr; gap: 14px; padding: 14px 18px; }
    .side h3 { margin: 0; display: flex; gap: 8px; align-items: center; font-size: 16px; }
    .sw { width: 14px; height: 14px; border-radius: 3px; display: inline-block; }
    .sub { margin: 2px 0 8px; color: #a89f8a; font-size: 12px; }
    .force { display: flex; justify-content: space-between; font-size: 13px; margin: 3px 0; } .loss { color: #ff8a7a; }
    .bar { height: 5px; background: #1c2533; border-radius: 3px; overflow: hidden; margin: 4px 0 6px; } .bar i { display: block; height: 100%; background: #c8453b; }
    .vs { text-align: center; font-size: 12px; color: #a89f8a; display: flex; flex-direction: column; gap: 6px; justify-content: center; }
    .power { display: flex; height: 10px; border-radius: 5px; overflow: hidden; } .power .a { background: #e8796c; } .power .d { background: #7fb2d6; }
    .ground { display: flex; flex-direction: column; gap: 3px; text-transform: capitalize; color: #ddd3bd; }
    .notes { margin: 0 18px 16px; padding: 10px 14px 10px 30px; background: #151d2a; border-radius: 8px; font-size: 13px; color: #ddd3bd; }
  `,
})
export class BattleMapComponent {
  readonly store = inject(GameStore);
  readonly b = input.required<BattleRecord>();
  readonly closed = output<void>();
  troops = fmtTroops;

  readonly where = computed(() => this.store.provinceName(this.b().province));
  readonly fromName = computed(() => this.store.provinceName(this.b().from));
  readonly defenderNames = computed(() => this.b().defenders.map(d => this.store.nationName(d)).join(' & '));
  readonly share = computed(() => (100 * this.b().attackerPower) / Math.max(1, this.b().attackerPower + this.b().defenderPower));
  readonly terrainIcon = computed(() => TERRAIN_ICON[this.b().terrain] ?? '');
  readonly dateOf = computed(() => this.store.game()?.history.find(h => h.turn === this.b().turn)?.date ?? '');

  color(code: string) { return this.store.game()?.nations[code]?.color ?? '#777'; }
  lossPct(loss: number, before: number) { return Math.min(100, (100 * loss) / Math.max(before, 1)); }

  readonly view = computed(() => {
    const map = this.store.map(), g = this.store.game(), b = this.b();
    if (!map || !g) return null;
    const pos = new Map(map.provinces.map(p => [p.id, p]));
    const target = pos.get(b.province), from = pos.get(b.from) ?? target;
    if (!target || !from) return null;
    const ring = [b.province, b.from, ...(g.provinces[b.province]?.neighbors ?? [])].map(id => pos.get(id)).filter(p => !!p);
    const xs = ring.map(p => p!.x), ys = ring.map(p => p!.y);
    let x0 = Math.min(...xs), x1 = Math.max(...xs), y0 = Math.min(...ys), y1 = Math.max(...ys);
    const pad = Math.max(18, (x1 - x0) * 0.35, (y1 - y0) * 0.35);
    x0 -= pad; x1 += pad; y0 -= pad; y1 += pad;
    // Keep a wide aspect so the box fills the panel.
    const w = Math.max(x1 - x0, (y1 - y0) * 2.3), h = Math.max(y1 - y0, w / 2.3);
    const cx = (x0 + x1) / 2, cy = (y0 + y1) / 2;
    const bx0 = cx - w / 2, by0 = cy - h / 2;
    const u = w / 760; // map units per screen pixel inside the panel (approx.)
    const provinces = map.provinces
      .filter(p => p.x > bx0 - w * 0.4 && p.x < bx0 + w * 1.4 && p.y > by0 - h * 0.4 && p.y < by0 + h * 1.4)
      .map(p => ({ id: p.id, d: p.d, fill: g.nations[g.provinces[p.id]?.controller ?? p.c]?.color ?? '#555' }));
    const owners = new Set(provinces.map(p => g.provinces[p.id]?.owner));
    const borders = map.countries.filter(c => owners.has(c.c)).map(c => c.d);
    // Attack arrow: from the origin, bowed slightly, stopping short of the target marker.
    const dx = target.x - from.x, dy = target.y - from.y, len = Math.hypot(dx, dy) || 1;
    const ax = from.x, ay = from.y;
    const ex = target.x - (dx / len) * u * 16, ey = target.y - (dy / len) * u * 16;
    const mx = (ax + ex) / 2 - (dy / len) * len * 0.18, my = (ay + ey) / 2 + (dx / len) * len * 0.18;
    const me = g.playerNation;
    const aff = (code: string): 'friend' | 'hostile' | 'neutral' =>
      code === me || this.store.allied(me, code) ? 'friend' : this.store.atWar(me, code) ? 'hostile' : 'neutral';
    const echelon = (k: number) => (k < 20 ? 'XX' : k < 60 ? 'XXX' : k < 250 ? 'XXXX' : 'XXXXX');
    return {
      box: `${bx0} ${by0} ${w} ${h}`, provinces, borders, u,
      arrow: `M${ax},${ay} Q${mx},${my} ${ex},${ey}`,
      ax, ay, tx: target.x, ty: target.y,
      attacker: { affiliation: aff(b.attacker), echelon: echelon(b.attackerBefore), mechanized: (g.nations[b.attacker]?.militaryQuality ?? 0) >= 1.15,
        color: this.color(b.attacker), label: fmtTroops(b.attackerBefore - b.attackerLoss) },
      defender: { affiliation: aff(b.defenders[0]), echelon: echelon(b.defenderBefore), mechanized: (g.nations[b.defenders[0]]?.militaryQuality ?? 0) >= 1.15,
        color: this.color(b.defenders[0]), label: fmtTroops(b.defenderBefore - b.defenderLoss) },
    };
  });
}
