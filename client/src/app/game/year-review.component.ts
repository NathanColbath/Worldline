import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';

import { GameStore, fmtMoney } from '../game.store';
import { LineChartComponent } from '../shared/line-chart.component';
import { FlagComponent } from '../shared/flag.component';

const WEIGHT: Record<string, number> = { battle: 5, military: 5, decision: 4, political: 3, diplomacy: 3, disaster: 3, economic: 2 };

/** The year in review: a newsreel of the year's numbers, turning points and decisions. */
@Component({
  selector: 'wl-year-review',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [LineChartComponent, FlagComponent],
  template: `
    <div class="backdrop" (click)="close()"></div>
    <section class="reel" role="dialog" [attr.aria-label]="year() + ' in review'">
      <header>
        <wl-flag [svg]="store.player()?.flag" style="--flag-w: 44px" />
        <div><span class="kicker">Worldline newsreel</span><h2>{{ year() }} in review</h2></div>
        <button type="button" class="x" (click)="close()">\u2715</button>
      </header>

      <div class="figures">
        @for (f of figures(); track f.label) {
          <div><span>{{ f.label }}</span><b [class.up]="f.good === true" [class.down]="f.good === false">{{ f.value }}</b><em>{{ f.note }}</em></div>
        }
      </div>

      <div class="charts">
        <wl-line-chart [title]="store.medieval() ? 'Wealth (M ducats a year)' : 'GDP ($bn a year)'" [series]="charts().gdp" [labels]="charts().labels" [fmt]="moneyFmt" />
        <wl-line-chart [title]="store.medieval() ? 'Treasury and debt (M ducats)' : 'Treasury and debt ($bn)'" [series]="charts().money" [labels]="charts().labels" [fmt]="moneyFmt" [zero]="true" />
        <wl-line-chart title="Stability" [series]="charts().stability" [labels]="charts().labels" [fmt]="numFmt" />
      </div>

      <h3>The year's headlines</h3>
      <ol class="heads">
        @for (e of headlines(); track $index) { <li><span class="when">{{ e.date }}</span><b>{{ e.title }}</b> <span class="muted">{{ e.description }}</span></li> }
        @empty { <li class="muted">A quiet year.</li> }
      </ol>

      @if (policies().length) {
        <h3>Your government's decisions</h3>
        <ul class="pol">@for (p of policies(); track $index) { <li><span class="when">{{ p.date }}</span>{{ p.text }}</li> }</ul>
      }

      <h3>The world's largest economies</h3>
      <div class="top">@for (n of top(); track n.code; let i = $index) {
        <span><b>{{ i + 1 }}</b><wl-flag [svg]="n.flag" style="--flag-w: 18px" />{{ n.name }} <em>{{ money(n.gdp) }}</em></span>
      }</div>
    </section>
  `,
  styles: `
    .backdrop { position: fixed; inset: 0; background: rgba(4,8,16,0.7); z-index: 40; }
    .reel { position: fixed; left: 50%; top: 50%; transform: translate(-50%, -50%); width: min(920px, 94vw); max-height: 92vh; overflow-y: auto; z-index: 41;
      background: #0f1727; border: 1px solid #d9b45b; border-radius: 14px; padding: 16px 20px; box-shadow: 0 20px 60px rgba(0,0,0,0.6); }
    header { display: flex; align-items: center; gap: 12px; } header h2 { margin: 0; font-family: Georgia, serif; font-weight: 400; font-size: 26px; }
    .kicker { font-size: 10px; text-transform: uppercase; letter-spacing: 0.18em; color: #d9b45b; }
    .x { margin-left: auto; background: none !important; border: none !important; color: #9aa6bd !important; font-size: 16px; cursor: pointer; }
    .figures { display: grid; grid-template-columns: repeat(auto-fill, minmax(140px, 1fr)); gap: 6px; margin: 12px 0; }
    .figures div { background: #16213a; border-radius: 8px; padding: 6px 9px; display: flex; flex-direction: column; }
    .figures span { font-size: 10px; color: #7d889e; text-transform: uppercase; letter-spacing: 0.05em; } .figures b { font-size: 17px; }
    .figures em { font-size: 10.5px; color: #8994a9; font-style: normal; } .up { color: #8fdca8; } .down { color: #ef8a7a; }
    .charts { display: grid; grid-template-columns: repeat(3, 1fr); gap: 12px; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #9aa6bd; margin: 14px 0 6px; }
    .heads { padding-left: 18px; margin: 0; font-size: 13px; } .heads li { margin: 4px 0; } .heads .muted { color: #9aa6bd; font-size: 12px; }
    .when { color: #d9b45b; font-size: 11px; margin-right: 6px; }
    .pol { list-style: none; padding: 0; margin: 0; font-size: 12.5px; } .pol li { padding: 2px 0; }
    .top { display: flex; flex-wrap: wrap; gap: 6px 14px; font-size: 12.5px; } .top span { display: flex; align-items: center; gap: 5px; } .top em { color: #8994a9; font-style: normal; }
    @media (max-width: 800px) { .charts { grid-template-columns: 1fr; } }
  `,
})
export class YearReviewComponent {
  readonly store = inject(GameStore);
  readonly money = fmtMoney;
  readonly moneyFmt = (v: number) => fmtMoney(v);
  readonly numFmt = (v: number) => (v == null ? '\u2014' : v.toFixed(0));

  readonly year = computed(() => this.store.yearReview() ?? this.store.game()?.year ?? 0);
  private inYear(date: string) { return date.endsWith(String(this.year())); }
  private readonly series = computed(() => (this.store.game()?.series ?? []).filter(s => this.inYear(s.date) || s.date === `January ${this.year() + 1}`));

  readonly charts = computed(() => {
    const s = this.series();
    return {
      labels: s.map(x => x.date),
      gdp: [{ name: 'GDP', color: '#338ced', values: s.map(x => x.gdp) }],
      money: [{ name: 'Treasury', color: '#0aac23', values: s.map(x => x.treasury) }, { name: 'Debt', color: '#e76624', values: s.map(x => x.debt) }],
      stability: [{ name: 'Stability', color: '#9887ef', values: s.map(x => x.stability) }],
    };
  });

  readonly figures = computed(() => {
    const s = this.series();
    const a = s[0], b = s[s.length - 1];
    if (!a || !b) return [];
    const pct = (x: number, y: number) => (x ? ((y - x) / x) * 100 : 0);
    const g = this.store.game()!;
    const battles = g.history.filter(r => this.inYear(r.date)).flatMap(r => r.battleRecords ?? []).filter(x => x.attacker === g.playerNation || x.defenders.includes(g.playerNation));
    const won = battles.filter(x => (x.attacker === g.playerNation) === x.attackerWon).length;
    return [
      { label: 'Economy', value: `${pct(a.gdp, b.gdp) >= 0 ? '+' : ''}${pct(a.gdp, b.gdp).toFixed(1)}%`, note: fmtMoney(b.gdp) + ' a year', good: pct(a.gdp, b.gdp) >= 0 },
      { label: 'Treasury', value: fmtMoney(b.treasury), note: `from ${fmtMoney(a.treasury)}`, good: b.treasury >= a.treasury },
      { label: 'Debt', value: fmtMoney(b.debt), note: `${b.debt > a.debt ? '+' : ''}${fmtMoney(b.debt - a.debt)}`, good: b.debt <= a.debt },
      { label: 'Stability', value: b.stability.toFixed(0), note: `from ${a.stability.toFixed(0)}`, good: b.stability >= a.stability },
      { label: 'Army', value: `${b.troops.toFixed(0)}k`, note: `${b.troops >= a.troops ? '+' : ''}${(b.troops - a.troops).toFixed(0)}k`, good: undefined },
      { label: 'Navy', value: `${b.ships} ships`, note: `${b.ships - a.ships >= 0 ? '+' : ''}${b.ships - a.ships}`, good: undefined },
      { label: 'Battles', value: `${won} won`, note: `of ${battles.length} fought`, good: battles.length ? won * 2 >= battles.length : undefined },
      { label: 'Trade', value: fmtMoney(b.exports - b.imports), note: 'monthly balance', good: b.exports >= b.imports },
    ];
  });

  readonly headlines = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    const me = g.playerNation;
    return g.history.filter(r => this.inYear(r.date))
      .flatMap(r => r.events.map(e => ({ ...e, date: r.date, score: (WEIGHT[e.kind] ?? 1) + (e.nations.includes(me) ? 4 : 0) + (e.source === 'ai' ? 1 : 0) })))
      .sort((x, y) => y.score - x.score).slice(0, 10)
      .sort((x, y) => g.history.findIndex(r => r.date === x.date) - g.history.findIndex(r => r.date === y.date));
  });

  readonly policies = computed(() => {
    const g = this.store.game();
    const decided = (g?.choices ?? []).filter(c => c.resolved && c.outcome).map(c => ({ date: '', text: `${c.title}: ${c.outcome}` }));
    const enacted = (g?.policyLog ?? []).filter(e => e.nation === g?.playerNation && this.inYear(e.date)).map(e => ({ date: e.date, text: e.detail && e.action === 'changed' ? e.detail : `${e.action} ${e.policy.replace(/_/g, ' ')}` }));
    return [...enacted, ...decided].slice(-14);
  });

  readonly top = computed(() => Object.values(this.store.game()?.nations ?? {}).filter(n => n.alive).sort((a, b) => b.gdp - a.gdp).slice(0, 8));

  close() { this.store.yearReview.set(null); }
}
