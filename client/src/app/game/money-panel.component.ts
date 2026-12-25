import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { fmtMoney, GameStore } from '../game.store';
import { Corporation } from '../models';

/** Tiny line of a series, scaled to fit. */
function spark(values: number[], w = 220, h = 40) {
  if (values.length < 2) return '';
  const lo = Math.min(...values), hi = Math.max(...values), span = hi - lo || 1;
  return values.map((v, i) => `${(i / (values.length - 1)) * w},${h - ((v - lo) / span) * (h - 4) - 2}`).join(' ');
}

/** Money: the central bank, the bond market and any bailout, the sovereign wealth fund, the stock market, and the big companies. */
@Component({
  selector: 'wl-money-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe],
  template: `
    @if (me(); as n) {
      @if (n.bank; as b) {
        <h3>Central bank</h3>
        <div class="row2">
          <div class="big"><span class="wr-label">Policy rate</span><b>{{ b.policyRate | number: '1.0-2' }}%</b></div>
          <div class="big"><span class="wr-label">Inflation</span><b [class.bad]="n.currency?.inflation! > 5">{{ n.currency?.inflation | number: '1.1-1' }}%</b></div>
          <div class="big"><span class="wr-label">Real rate</span><b>{{ b.policyRate - (n.currency?.inflation ?? 0) | number: '1.1-1' }}%</b></div>
        </div>
        <p class="hint">{{ b.independent ? 'The bank is independent: it raises rates to fight inflation and cuts them in slumps. Markets trust it.' : 'You run the bank. Low rates boost growth now and inflation later; high rates do the opposite.' }}</p>
        @if (!b.independent) {
          <label class="slider">Set the rate: <b>{{ rate() | number: '1.0-2' }}%</b>
            <input type="range" min="0" max="25" step="0.25" [value]="rate()" (input)="rate.set(+$any($event.target).value)" (change)="setRate()" /></label>
        }
        <button type="button" class="tiny" (click)="toggleBank(b.independent)">{{ b.independent ? 'Take control of the central bank' : 'Restore its independence' }}</button>

        <h3>Bond market</h3>
        <div class="row2">
          <div class="big"><span class="wr-label">10-year yield</span><b [class.bad]="b.yield > 8">{{ b.yield | number: '1.1-1' }}%</b></div>
          <div class="big"><span class="wr-label">Rating</span><b [class.bad]="junk()">{{ n.finance?.rating }}</b></div>
          <div class="big"><span class="wr-label">Avg. on debt</span><b>{{ b.debtRate | number: '1.1-2' }}%</b></div>
        </div>
        <svg class="spark" viewBox="0 0 220 40" preserveAspectRatio="none"><polyline [attr.points]="yields()" /></svg>
        <div class="meter"><span>Bond panic</span><i><b [style.width.%]="b.panic * 100" [class.hot]="b.panic > 0.4"></b></i><em>{{ b.panic * 100 | number: '1.0-0' }}</em></div>
        <p class="hint">Debt, deficits and a junk rating make investors nervous. Above 60, a debt crisis forces a choice: bailout, printing money, cuts or default.</p>
        @if (b.bailout; as bo) {
          <div class="bailout" [class.broken]="bo.broken">
            <b>{{ bo.broken ? 'Bailout suspended' : 'In a bailout programme' }}</b> \u00b7 {{ money(bo.amount) }} \u00b7 {{ bo.monthsLeft }} months left
            <ul>@for (c of bo.conditions; track c) { <li>{{ c }}</li> }</ul>
          </div>
        } @else if (b.panic > 0.25 || junk()) {
          <button type="button" class="tiny" (click)="cmd('request_bailout')">Ask the international lender for a bailout</button>
        }

        <h3>Sovereign wealth fund</h3>
        <div class="row2">
          <div class="big"><span class="wr-label">Fund</span><b>{{ money(b.fund) }}</b></div>
          <div class="big"><span class="wr-label">Last month</span><b [class.bad]="b.fundReturn < 0" [class.good]="b.fundReturn > 0">{{ b.fundReturn >= 0 ? '+' : '' }}{{ money(b.fundReturn) }}</b></div>
        </div>
        <div class="acts">
          <input type="number" min="0" step="0.5" [value]="amount()" (input)="amount.set(+$any($event.target).value)" />
          <button type="button" class="tiny" (click)="cmd('fund_deposit', amount())">Deposit</button>
          <button type="button" class="tiny" (click)="cmd('fund_withdraw', amount())">Withdraw</button>
        </div>
        <p class="hint">Savings earn the world market's return. A rainy-day fund for wars and crises.</p>

        <h3>Stock market</h3>
        <div class="row2">
          <div class="big"><span class="wr-label">Index</span><b>{{ n.finance?.index | number: '1.0-0' }}</b></div>
          <div class="big"><span class="wr-label">Confidence</span><b>{{ (n.finance?.confidence ?? 0) * 100 | number: '1.0-0' }}</b></div>
        </div>
        <div class="meter"><span>Speculative froth</span><i><b [style.width.%]="b.froth * 100" [class.hot]="b.froth > 0.35"></b></i><em>{{ b.froth * 100 | number: '1.0-0' }}</em></div>
        <p class="hint">Cheap money and good times inflate a bubble. The bigger it gets, the likelier a crash.</p>
      }

      <h3>Big companies</h3>
      @for (c of corps(); track c.id) {
        <div class="corp" [class.state]="c.stateOwned">
          <div class="ctop"><b>{{ c.name }}</b><span class="sector">{{ sector(c.sector) }}</span>@if (c.stateOwned) { <span class="st">state</span> }</div>
          <div class="cline">{{ money(c.value) }} \u00b7 influence {{ c.influence | number: '1.0-0' }}
            <span class="mood"><i><b [style.left.%]="(c.mood + 100) / 2"></b></i>{{ c.mood > 25 ? 'friendly' : c.mood < -25 ? 'hostile' : 'wary' }}</span></div>
          @if (c.log.length) { <div class="clog">{{ c.log[c.log.length - 1].date }}: {{ c.log[c.log.length - 1].text }}</div> }
          @if (!c.stateOwned) {
            <div class="acts">
              <button type="button" class="tiny" (click)="corp('court_corp', c)" title="Contracts and favours: improves its mood">Court</button>
              <button type="button" class="tiny" (click)="corp('break_up_corp', c, 'Break up ' + c.name + '? Its owners will be furious.')">Break up</button>
              <button type="button" class="tiny" (click)="corp('nationalize_corp', c, 'Nationalise ' + c.name + '? Investors will flee.')">Nationalise</button>
            </div>
          }
        </div>
      } @empty { <p class="hint">No big companies are based here.</p> }
    }
  `,
  styles: `
    .row2 { display: grid; grid-template-columns: repeat(3, 1fr); gap: 6px; }
    .big { padding: 6px 8px; background: var(--panel); border: 1px solid var(--line); border-radius: 5px; display: flex; flex-direction: column; }
    .big b { font: 600 18px var(--serif); color: var(--parchment); } .big b.bad { color: #ef8a7a; } .big b.good { color: #7fcf97; }
    .hint { font-size: 11.5px; color: var(--faint); margin: 5px 0; }
    .slider { display: flex; flex-direction: column; font-size: 12px; color: var(--text-2); margin: 6px 0; }
    .tiny { font-size: 11px; padding: 3px 9px !important; }
    .spark { width: 100%; height: 40px; margin-top: 6px; } .spark polyline { fill: none; stroke: var(--brass); stroke-width: 1.5; vector-effect: non-scaling-stroke; }
    .meter { display: grid; grid-template-columns: 110px 1fr 30px; gap: 6px; align-items: center; font-size: 11.5px; color: var(--muted); margin-top: 6px; }
    .meter i { height: 6px; border-radius: 3px; background: #0d131c; border: 1px solid var(--line); overflow: hidden; }
    .meter i b { display: block; height: 100%; background: var(--brass); } .meter i b.hot { background: #c8453b; } .meter em { font-style: normal; text-align: right; }
    .bailout { margin-top: 6px; padding: 7px 9px; border-radius: 4px; border: 1px solid #8a7340; background: rgba(201,163,91,0.08); font-size: 12px; }
    .bailout.broken { border-color: #a04048; background: rgba(160,64,72,0.12); } .bailout ul { margin: 4px 0 0; padding-left: 18px; }
    .acts { display: flex; gap: 5px; align-items: center; margin-top: 5px; flex-wrap: wrap; } .acts input { width: 80px; }
    .corp { padding: 8px; margin-bottom: 6px; border-radius: 5px; background: var(--panel); border: 1px solid var(--line); }
    .corp.state { border-style: dashed; }
    .ctop { display: flex; gap: 6px; align-items: center; } .ctop b { font-family: var(--serif); font-size: 14px; }
    .sector { font: 700 9.5px var(--sans); letter-spacing: 0.1em; text-transform: uppercase; color: var(--brass); margin-left: auto; }
    .st { font-size: 10px; padding: 1px 6px; border-radius: 8px; background: #33415c; }
    .cline { font-size: 12px; color: var(--text-2); display: flex; gap: 8px; align-items: center; margin-top: 2px; }
    .mood { margin-left: auto; display: flex; gap: 5px; align-items: center; font-size: 11px; color: var(--muted); }
    .mood i { position: relative; width: 60px; height: 5px; border-radius: 3px; background: linear-gradient(90deg, #8e2a22, #4a4438 50%, #2f6b46); }
    .mood i b { position: absolute; top: -3px; width: 3px; height: 11px; background: var(--parchment); transform: translateX(-50%); }
    .clog { font-size: 11px; color: var(--faint); font-style: italic; margin-top: 2px; }
  `,
})
export class MoneyPanelComponent {
  readonly store = inject(GameStore);
  readonly me = computed(() => this.store.player());
  readonly rate = signal(0);
  readonly amount = signal(1);
  readonly yields = computed(() => spark(this.me()?.bank?.yieldHistory ?? []));
  readonly junk = computed(() => ['BB', 'B', 'CCC', 'D'].includes(this.me()?.finance?.rating ?? ''));
  readonly corps = computed(() => (this.store.game()?.corporations ?? []).filter(c => c.nation === this.store.game()?.playerNation).sort((a, b) => b.value - a.value));

  constructor() { queueMicrotask(() => this.rate.set(this.me()?.bank?.policyRate ?? 3)); }

  money(v: number) { return fmtMoney(v); }
  sector(s: string) { return s === 'arms' ? 'defence' : s === 'tech' ? 'technology' : s; }
  cmd(type: string, amount?: number) { void this.store.command({ type, amount }); }
  setRate() { void this.store.command({ type: 'set_rate', amount: this.rate() }); }
  toggleBank(independent: boolean) {
    if (independent && !confirm('Take control of the central bank? You will set interest rates yourself, and markets will trust you less.')) return;
    void this.store.command({ type: 'central_bank', text: independent ? 'control' : 'independent' });
  }
  corp(type: string, c: Corporation, ask?: string) {
    if (ask && !confirm(ask)) return;
    void this.store.command({ type, target: c.id });
  }
}
