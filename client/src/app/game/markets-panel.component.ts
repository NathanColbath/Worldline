import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { GameStore, fmtMoney } from '../game.store';
import { LineChartComponent } from '../shared/line-chart.component';

const PHASE_COLOR: Record<string, string> = { boom: '#4caf7a', expansion: '#7fb069', slowdown: '#c8a24b', recession: '#d0703d', depression: '#c0504d' };
const MED_PHASE: Record<string, string> = { boom: 'Fat years', expansion: 'Good years', slowdown: 'Lean years', recession: 'Hard times', depression: 'Ruin' };

/** The world business cycle, the player's markets and credit, recessions and crises (top of the Trade tab). */
@Component({
  selector: 'wl-markets-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, LineChartComponent],
  template: `
    @if (econ(); as e) {
      <h3>{{ m() ? 'Trade and credit' : 'Economy and markets' }}</h3>
      <div class="cards">
        <div class="card"><span>World</span><b [style.color]="phaseColor(e.phase)">{{ phaseName(e.phase) }}</b><em>{{ m() ? 'confidence' : 'index' }} {{ e.index.toFixed(0) }}</em></div>
        <div class="card"><span>{{ m() ? 'Lending rate' : 'Base rate' }}</span><b>{{ e.rate.toFixed(1) }}%</b><em>{{ e.bubble > 0.4 ? (m() ? 'speculation running hot' : 'bubble warning') : ' ' }}</em></div>
        @if (fin(); as f) {
          <div class="card"><span>Your economy</span><b [style.color]="f.recession ? '#d0703d' : f.confidence > 0.2 ? '#4caf7a' : '#ece3cf'">{{ f.recession ? (m() ? 'Hard times' : 'Recession') : f.confidence > 0.3 ? (m() ? 'Thriving' : 'Booming') : f.confidence < -0.15 ? 'Weak' : 'Steady' }}</b>
            <em>{{ f.growthEffect >= 0 ? '+' : '' }}{{ f.growthEffect.toFixed(1) }} pts growth</em></div>
          <div class="card"><span>Credit</span><b [class.bad]="['B','CCC','D'].includes(f.rating)">{{ f.rating }}</b><em>borrowing at {{ (rate() * 100).toFixed(1) }}%</em></div>
          @if (!m()) { <div class="card"><span>Unemployment</span><b>{{ f.unemployment.toFixed(1) }}%</b><em>{{ f.recession ? f.recessionMonths + ' months of recession' : ' ' }}</em></div> }
          <div class="card"><span>{{ m() ? 'Merchant confidence' : 'Your index' }}</span><b>{{ f.index.toFixed(0) }}</b><em>{{ change(f.history) }}</em></div>
        }
      </div>
      <wl-line-chart [title]="m() ? 'Merchant confidence (100 = 1400)' : 'Stock indices (100 = start)'" [series]="series()" [labels]="labels()" [fmt]="idx" />

      @if (e.crises.length) {
        <h4>Crises</h4>
        @for (c of e.crises; track c.id) { <p class="crisis">{{ c.name }} <span class="muted">· {{ c.monthsLeft }} months to run</span></p> }
      }
      @if (recessions().length) {
        <h4>{{ m() ? 'Realms in hard times' : 'In recession' }}</h4>
        <p class="small">{{ recessions().join(', ') }}</p>
      }

      <h4>{{ m() ? 'Revive trade' : 'Stimulus' }}</h4>
      <div class="row">
        <input type="number" min="0" [step]="m() ? 0.01 : 10" [ngModel]="amount()" (ngModelChange)="amount.set(+$event)" [title]="m() ? 'millions of ducats' : 'USD bn'" />
        <button type="button" (click)="stimulus()">{{ m() ? 'Spend on works and largesse' : 'Launch stimulus' }}</button>
      </div>
      <p class="muted small">Spending now lifts confidence and growth for six months and adds to your debt. Leave it at 0 for 2% of output.</p>
    }
  `,
  styles: `
    h3 { margin: 0 0 8px; } h4 { font-size: 11px; text-transform: uppercase; letter-spacing: 0.1em; color: #a89f8a; margin: 12px 0 4px; }
    .cards { display: grid; grid-template-columns: repeat(3, 1fr); gap: 6px; margin-bottom: 8px; }
    .card { background: #19212e; border-radius: 6px; padding: 5px 8px; display: flex; flex-direction: column; font-size: 11px; color: #a89f8a; }
    .card b { color: #ece3cf; font-size: 15px; text-transform: capitalize; } .card b.bad { color: #ef8a7a; } .card em { font-style: normal; font-size: 10px; }
    .crisis { margin: 2px 0; font-size: 12px; border-left: 3px solid #c0504d; padding-left: 6px; }
    .row { display: flex; gap: 6px; } .row input { width: 90px; }
    .small { font-size: 12px; } .muted { color: #8b96ab; }
  `,
})
export class MarketsPanelComponent {
  readonly store = inject(GameStore);
  readonly m = this.store.medieval;
  readonly amount = signal(0);
  readonly econ = computed(() => this.store.game()?.economy ?? null);
  readonly me = computed(() => { const g = this.store.game(); return g ? g.nations[g.playerNation] : null; });
  readonly fin = computed(() => this.me()?.finance ?? null);
  readonly rate = computed(() => {
    const e = this.econ(), f = this.fin();
    if (!e || !f) return 0;
    const spread = [0, 0.3, 0.7, 1.3, 2.5, 4.5, 8, 12][Math.max(0, ['AAA', 'AA', 'A', 'BBB', 'BB', 'B', 'CCC', 'D'].indexOf(f.rating))];
    return (this.m() ? e.rate + spread * 1.2 : e.rate + spread) / 100;
  });
  readonly recessions = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    return Object.values(g.nations).filter(n => n.alive && n.finance?.recession && n.code !== g.playerNation).sort((a, b) => b.gdp - a.gdp).slice(0, 12).map(n => n.name);
  });
  readonly series = computed(() => {
    const e = this.econ(), f = this.fin();
    const out = [{ name: 'World', color: '#6f8fb8', values: (e?.history ?? []).slice(-60) }];
    if (f) out.push({ name: this.me()!.name, color: '#c9a35b', values: f.history.slice(-60) });
    return out;
  });
  readonly labels = computed(() => {
    const n = Math.max(...this.series().map(s => s.values.length), 0);
    return Array.from({ length: n }, (_, i) => (i === n - 1 ? 'now' : `${n - 1 - i}m`));
  });
  readonly idx = (v: number) => (v == null ? '—' : v.toFixed(0));
  phaseName(p: string) { return this.m() ? MED_PHASE[p] ?? p : p; }
  phaseColor(p: string) { return PHASE_COLOR[p] ?? '#ece3cf'; }
  change(h: number[]) {
    if (h.length < 13) return ' ';
    const c = (h[h.length - 1] / h[h.length - 13] - 1) * 100;
    return `${c >= 0 ? '+' : ''}${c.toFixed(0)}% in a year`;
  }
  stimulus() { void this.store.command({ type: 'stimulus', amount: this.amount() }); }
  money = fmtMoney;
}
