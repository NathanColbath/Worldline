import { CurrencyPanelComponent } from './currency-panel.component';
import { HoldingsComponent } from './forces.component';
import { MarketsPanelComponent } from './markets-panel.component';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { GameStore, fmtMoney } from '../game.store';
import { GOODS } from '../models';
import { FlagComponent } from '../shared/flag.component';
import { LineChartComponent } from '../shared/line-chart.component';

/** World market, the player's trade balance and trade policy. */
@Component({
  selector: 'wl-trade-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MarketsPanelComponent, HoldingsComponent, DecimalPipe, PercentPipe, FlagComponent, LineChartComponent, CurrencyPanelComponent],
  template: `
    <wl-markets-panel />
    <wl-currency-panel />
    @if (store.game()?.market; as m) {
      <h3>World market</h3>
      <wl-line-chart title="World prices (1 = start)" [series]="priceSeries()" [labels]="priceLabels()" [fmt]="idx" />
      <table class="market">
        <thead><tr><th></th><th>Price</th><th>Month</th><th class="spark-h">Last 2 years</th></tr></thead>
        <tbody>
          @for (gd of goods; track gd.id) {
            @if (m.goods[gd.id]; as gm) {
              <tr>
                <td class="good"><span class="ico">{{ gd.icon }}</span>{{ gd.name }}</td>
                <td class="num" [class.up]="gm.price > 1.15" [class.down]="gm.price < 0.85">\u00d7{{ gm.price | number: '1.2-2' }}</td>
                <td class="num chg" [class.up]="change(gm.history) > 0.005" [class.down]="change(gm.history) < -0.005">{{ change(gm.history) > 0 ? '+' : '' }}{{ change(gm.history) | percent: '1.0-0' }}</td>
                <td><svg class="spark" viewBox="0 0 100 24" preserveAspectRatio="none"><polyline [attr.points]="spark(gm.history)" [attr.stroke]="gd.color" /></svg></td>
              </tr>
            }
          }
        </tbody>
      </table>
      @if (troubled().length) {
        <ul class="straits">
          @for (c of troubled(); track c.id) {
            <li [class]="c.status">\u25C6 {{ c.name }}: <b>{{ c.status }}</b>{{ c.closedBy ? ' by ' + store.nationName(c.closedBy) : '' }}</li>
          }
        </ul>
      }

      @if (mine(); as t) {
        <h3>Your trade</h3>
        <div class="stats">
          <div><span>Exports</span><strong>{{ money(t.exportValue) }}</strong><em>/ month</em></div>
          <div><span>Imports</span><strong>{{ money(t.importValue) }}</strong><em>/ month</em></div>
          <div><span>Trade revenue</span><strong>{{ money(t.revenue) }}</strong><em>levies + tariffs</em></div>
          <div><span>Price effect</span><strong [class.neg]="t.priceEffect < 0">{{ t.priceEffect > 0 ? '+' : '' }}{{ t.priceEffect | number: '1.1-1' }}%</strong><em>on growth</em></div>
        </div>

        <table class="goods">
          <thead><tr><th></th><th title="Production per month">Make</th><th title="Consumption per month">Use</th><th title="Exports (+) or imports (-)">Trade</th><th>Needs met</th><th title="Ban exports">Ban</th></tr></thead>
          <tbody>
            @for (gd of goods; track gd.id) {
              @if (t.goods[gd.id]; as b) {
                <tr>
                  <td class="good"><span class="ico">{{ gd.icon }}</span>{{ gd.name }}</td>
                  <td class="num">{{ b.prod | number: '1.1-1' }}</td>
                  <td class="num">{{ b.cons | number: '1.1-1' }}</td>
                  <td class="num" [class.up]="b.exports > 0.05" [class.down]="b.imports > 0.05">{{ b.exports > 0.05 ? '+' + (b.exports | number: '1.1-1') : b.imports > 0.05 ? '-' + (b.imports | number: '1.1-1') : '\u2014' }}</td>
                  <td><div class="meter" [title]="(b.fulfilment | percent) ?? ''"><i [style.width.%]="b.fulfilment * 100" [class.bad]="b.fulfilment < 0.9" [class.ok]="b.fulfilment >= 0.99"></i></div></td>
                  <td><input type="checkbox" [checked]="t.exportBans.includes(gd.id)" (change)="ban(gd.id, $any($event.target).checked)" [disabled]="store.busy()" /></td>
                </tr>
              }
            }
          </tbody>
        </table>
        <div class="pick">
          @for (gd of goods; track gd.id) { <button type="button" [class.sel]="chartGood() === gd.id" (click)="chartGood.set(gd.id)">{{ gd.icon }}</button> }
        </div>
        <wl-line-chart [title]="chartTitle()" [series]="mySeries()" [labels]="myLabels()" [fmt]="units" [zero]="true" />
        <p class="muted small">Units are {{ store.medieval() ? 'millions of ducats' : '$bn' }} a month at starting prices. Shortages of food hit stability; energy, tech and metals slow growth and factories; arms weaken army supply.</p>

        <h3>Policy</h3>
        <label class="slider">Import tariff <b>{{ tariff() | percent }}</b>
          <input type="range" min="0" max="0.4" step="0.01" [value]="tariff()" (input)="tariffDraft.set(+$any($event.target).value)" (change)="setTariff()" />
        </label>
        <p class="muted small">Tariffs raise revenue and cut imports a little, but slow growth and annoy your suppliers.</p>

        <div class="reserve">
          <span>Strategic reserve</span>
          <select [value]="reserveGood()" (change)="reserveGood.set($any($event.target).value)">
            @for (gd of goods; track gd.id) { <option [value]="gd.id">{{ gd.name }}</option> }
          </select>
          <select [value]="reserveMonths()" (change)="reserveMonths.set(+$any($event.target).value)">
            @for (n of [0, 1, 3, 6, 12]; track n) { <option [value]="n">{{ n ? n + ' months' : 'none' }}</option> }
          </select>
          <button type="button" (click)="setReserve()" [disabled]="store.busy()">Set</button>
        </div>
        @if (reserves().length) {
          <ul class="stocks">
            @for (r of reserves(); track r.id) {
              <li><span class="ico">{{ r.icon }}</span>{{ r.name }}: <b>{{ r.have | number: '1.1-1' }}</b> / {{ r.goal | number: '1.1-1' }}
                <span class="muted">({{ r.months | number: '1.1-1' }} months of use)</span></li>
            }
          </ul>
        }

        @if (myStraits().length) {
          <h3>Straits you control</h3>
          @for (c of myStraits(); track c.id) {
            <div class="row">\u25C6 {{ c.name }} <span class="muted">{{ c.status }}</span>
              @if (c.closedBy === me()) { <button type="button" class="tiny" (click)="strait(c.id, false)">Reopen</button> }
              @else { <button type="button" class="tiny danger" (click)="strait(c.id, true)" title="Blocks shipping for everyone except your allies. Angers major economies.">Close</button> }
            </div>
          }
        }

        <wl-holdings />
        <h3>Trade agreements</h3>
        @for (d of agreements(); track d.other) {
          <div class="row deal"><wl-flag [svg]="store.flagOf(d.other)" style="--flag-w: 18px" /> {{ store.nationName(d.other) }}
            <span class="muted small">size {{ d.size | number: '1.1-1' }}</span>
            <b>{{ money(d.flow) }}/mo</b>
            @if (d.before !== null) { <em [class.up]="d.flow > d.before" [class.down]="d.flow < d.before">{{ sinceSigning(d.flow, d.before) }} since signing</em> }
          </div>
        } @empty { <p class="muted small">No trade agreements. Sign one in talks: bigger agreements open markets further, boosting trade with that partner and your growth.</p> }

        <h3>Partners</h3>
        <div class="partners">
          <div>
            <h4>Exports to</h4>
            @for (p of t.topExports; track p.nation) {
              <div class="row"><wl-flag [svg]="store.flagOf(p.nation)" style="--flag-w: 18px" /> {{ store.nationName(p.nation) }} <span class="ico sm">{{ icon(p.good) }}</span><b>{{ money(p.value) }}</b></div>
            } @empty { <p class="muted small">None.</p> }
          </div>
          <div>
            <h4>Imports from</h4>
            @for (p of t.topImports; track p.nation) {
              <div class="row"><wl-flag [svg]="store.flagOf(p.nation)" style="--flag-w: 18px" /> {{ store.nationName(p.nation) }} <span class="ico sm">{{ icon(p.good) }}</span><b>{{ money(p.value) }}</b></div>
            } @empty { <p class="muted small">None.</p> }
          </div>
        </div>
        <button type="button" class="map-btn" (click)="store.mapMode.set('trade')">Show trade flows on the map</button>
      }
    } @else {
      <p class="muted">The world market opens after the first month.</p>
    }
  `,
  styles: `
    .pick { display: flex; gap: 3px; margin-top: 10px; } .pick button { padding: 2px 7px !important; } .pick .sel { border-color: #c9a35b !important; background: #2a2412 !important; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 16px 0 8px; }
    h4 { font-size: 11px; color: #a89f8a; margin: 0 0 4px; font-weight: 600; }
    table { width: 100%; border-collapse: collapse; font-size: 12.5px; }
    th { font-size: 10px; color: #847c6a; font-weight: 600; text-align: right; padding: 2px 4px; }
    td { padding: 3px 4px; border-top: 1px solid #1b2431; }
    .good { white-space: nowrap; } .ico { margin-right: 5px; } .ico.sm { font-size: 11px; margin: 0 4px; }
    .num { text-align: right; font-variant-numeric: tabular-nums; }
    .up { color: #6fd08f; } .down { color: #ef8a7a; }
    .spark-h { text-align: left; }
    .spark { width: 100%; height: 20px; } .spark polyline { fill: none; stroke-width: 1.6; vector-effect: non-scaling-stroke; }
    .straits { list-style: none; padding: 0; margin: 6px 0 0; font-size: 12px; }
    .straits .closed { color: #ff8a7a; } .straits .contested { color: #f0c060; }
    .stats { display: grid; grid-template-columns: 1fr 1fr; gap: 6px; }
    .stats div { background: #151d2a; border-radius: 8px; padding: 6px 8px; display: flex; flex-direction: column; }
    .stats span { font-size: 10px; color: #847c6a; text-transform: uppercase; letter-spacing: 0.06em; }
    .stats strong { font-size: 15px; } .stats em { font-size: 10px; color: #847c6a; font-style: normal; } .neg { color: #ef8a7a; }
    .meter { height: 6px; background: #1c2533; border-radius: 3px; overflow: hidden; min-width: 50px; }
    .meter i { display: block; height: 100%; background: #c8a24b; } .meter i.bad { background: #c8453b; } .meter i.ok { background: #3fa66b; }
    .muted { color: #968e7b; } .small { font-size: 11px; }
    .slider { display: flex; flex-direction: column; gap: 4px; font-size: 13px; } .slider input { width: 100%; }
    .reserve { display: flex; gap: 6px; align-items: center; font-size: 13px; margin-top: 8px; flex-wrap: wrap; }
    .stocks { list-style: none; padding: 0; margin: 6px 0; font-size: 12px; }
    .row { display: flex; gap: 6px; align-items: center; font-size: 12.5px; padding: 2px 0; } .row b { margin-left: auto; }
    .deal { display: flex; gap: 6px; align-items: baseline; } .deal b { margin-left: auto; } .deal em { font-style: normal; font-size: 12px; color: #9aa6bb; } .deal em.up { color: #6fbf73; } .deal em.down { color: #d9776b; }
    .partners { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; }
    .tiny { font-size: 11px; padding: 2px 9px !important; margin-left: auto; } .danger { border-color: #a04048 !important; color: #ffb0a8 !important; }
    .map-btn { width: 100%; margin-top: 12px; }
  `,
})
export class TradePanelComponent {
  readonly store = inject(GameStore);
  readonly goods = GOODS;
  readonly money = fmtMoney;
  readonly tariffDraft = signal<number | null>(null);
  readonly reserveGood = signal('energy');
  readonly reserveMonths = signal(3);
  readonly chartGood = signal('energy');
  readonly idx = (v: number) => (v == null ? '\u2014' : '\u00d7' + v.toFixed(2));
  readonly units = (v: number) => (v == null ? '\u2014' : v.toFixed(1));
  readonly priceSeries = computed(() => {
    const m = this.store.game()?.market;
    return m ? GOODS.map(gd => ({ name: gd.name, color: gd.color, values: m.goods[gd.id]?.history ?? [] })) : [];
  });
  readonly priceLabels = computed(() => {
    const g = this.store.game();
    const n = Math.max(0, ...this.priceSeries().map(s => s.values.length));
    const hist = g?.history ?? [];
    return Array.from({ length: n }, (_, i) => hist[hist.length - n + i]?.date ?? `month ${i + 1}`);
  });
  readonly chartTitle = computed(() => `Your ${GOODS.find(x => x.id === this.chartGood())?.name.toLowerCase()}: made vs used`);
  readonly mySeries = computed(() => {
    const s = this.store.game()?.series ?? [];
    const gd = GOODS.find(x => x.id === this.chartGood())!;
    return [{ name: 'Made', color: gd.color, values: s.map(x => x.prod[gd.id] ?? 0) }, { name: 'Used', color: '#d6ccb6', values: s.map(x => x.cons[gd.id] ?? 0) }];
  });
  readonly myLabels = computed(() => (this.store.game()?.series ?? []).map(x => x.date));

  readonly me = computed(() => this.store.game()?.playerNation ?? '');
  readonly agreements = computed(() => {
    const g = this.store.game(), me = this.me();
    return (g?.treaties ?? []).filter(t => t.type === 'trade' && (t.a === me || t.b === me))
      .map(t => ({ other: t.a === me ? t.b : t.a, size: t.value, flow: t.flow ?? 0, before: (t.flowAtStart ?? -1) >= 0 && t.startTurn > 0 ? t.flowAtStart! : null }))
      .sort((a, b) => b.flow - a.flow);
  });
  sinceSigning(now: number, before: number) {
    if (before <= 0) return now > 0 ? 'new trade' : 'no change';
    const pct = (now / before - 1) * 100;
    return `${pct >= 0 ? '+' : ''}${pct.toFixed(0)}%`;
  }
  readonly mine = computed(() => this.store.player()?.trade ?? null);
  readonly tariff = computed(() => this.tariffDraft() ?? this.mine()?.tariff ?? 0);
  readonly troubled = computed(() => (this.store.game()?.market?.chokepoints ?? []).filter(c => c.status !== 'open'));
  readonly myStraits = computed(() => {
    const g = this.store.game();
    return (g?.market?.chokepoints ?? []).filter(c => g?.provinces[c.province]?.controller === g?.playerNation);
  });
  readonly reserves = computed(() => {
    const t = this.mine();
    if (!t) return [];
    return GOODS.filter(gd => (t.targets?.[gd.id] ?? 0) > 0 || (t.stock?.[gd.id] ?? 0) > 0.05).map(gd => {
      const have = t.stock?.[gd.id] ?? 0, goal = t.targets?.[gd.id] ?? 0, use = t.goods[gd.id]?.cons ?? 0;
      return { ...gd, have, goal, months: use > 0 ? have / use : 0 };
    });
  });

  change(h: number[]) { return h.length < 2 ? 0 : h[h.length - 1] / h[h.length - 2] - 1; }
  spark(h: number[]) {
    const pts = h.slice(-24);
    if (pts.length < 2) return '0,12 100,12';
    const lo = Math.min(0.8, ...pts), hi = Math.max(1.2, ...pts);
    return pts.map((v, i) => `${(i / (pts.length - 1)) * 100},${22 - ((v - lo) / (hi - lo)) * 20}`).join(' ');
  }
  icon(good: string) { return GOODS.find(x => x.id === good)?.icon ?? ''; }

  setTariff() {
    const v = this.tariffDraft();
    if (v == null) return;
    void this.store.command({ type: 'set_tariff', amount: v }).then(() => this.tariffDraft.set(null));
  }
  ban(good: string, on: boolean) { void this.store.command({ type: 'export_ban', text: good, amount: on ? 1 : 0 }); }
  setReserve() { void this.store.command({ type: 'stockpile', text: this.reserveGood(), amount: this.reserveMonths() }); }
  strait(id: string, close: boolean) {
    if (close && !confirm('Close this strait to shipping? Every nation that is not your ally loses the route, and major economies will resent it.')) return;
    void this.store.command({ type: 'close_strait', text: id, amount: close ? 1 : 0 });
  }
}
