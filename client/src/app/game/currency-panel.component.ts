import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { GameStore, fmtMoney, moneyDisplay, setMoneyDisplay } from '../game.store';

/** Your currency: its name and rate, how it is managed, inflation, and the levers. */
@Component({
  selector: 'wl-currency-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe],
  template: `
    @if (cur(); as c) {
      <h3>Currency</h3>
      <div class="cards">
        <div><span>{{ c.name }}</span><strong>{{ c.symbol }} {{ c.code }}</strong><em>{{ c.rate | number: rateFmt(c.rate) }} per 2027 $</em></div>
        <div><span>Regime</span><strong>{{ regime() }}</strong><em>{{ c.regime === 'float' ? 'the market sets the rate' : c.regime === 'peg' ? 'reserves defend the rate' : 'one money, one central bank' }}</em></div>
        <div><span>Inflation</span><strong [class.neg]="c.inflation > 6">{{ c.inflation | number: '1.1-1' }}%</strong><em>{{ c.inflation > 12 ? 'eroding stability' : c.inflation > 6 ? 'hurting approval' : 'under control' }}</em></div>
        <div><span>Export edge</span><strong [class.neg]="c.edge < 0">{{ c.edge >= 0 ? '+' : '' }}{{ c.edge * 100 | number: '1.0-0' }}%</strong><em>{{ c.edge > 0.02 ? 'cheap money sells abroad' : c.edge < -0.02 ? 'strong money, dear exports' : 'neutral' }}</em></div>
      </div>
      <label class="show"><input type="checkbox" [checked]="display()" (change)="toggleDisplay()" /> Show all money in {{ c.name }} ({{ c.symbol }})</label>

      @if (c.regime !== 'union') {
        <div class="row">
          <input type="number" min="1" max="60" [value]="pct()" (input)="pct.set(+$any($event.target).value)" />%
          <button type="button" class="tiny" (click)="act('devalue=' + pct(), 'Devalue by ' + pct() + '%? Exports gain; prices, foreign-currency debt and anger rise.')">Devalue</button>
          <button type="button" class="tiny" (click)="act('revalue=' + pct())">Revalue</button>
        </div>
        <div class="row">
          <select [value]="pegTo()" (change)="pegTo.set($any($event.target).value)">
            <option value="">Peg to…</option><option value="USD">US dollar</option><option value="EUR">Euro</option>
            @for (o of anchors(); track o.code) { <option [value]="o.code">{{ o.name }}</option> }
          </select>
          <button type="button" class="tiny" [disabled]="!pegTo()" (click)="act('peg=' + pegTo())">Peg</button>
          @if (c.regime === 'peg') { <button type="button" class="tiny" (click)="act('peg=float')">Let it float</button> }
        </div>
        <div class="row">
          <input type="number" min="0.1" step="1" [value]="print()" (input)="print.set(+$any($event.target).value)" />
          <button type="button" class="tiny" (click)="act('print=' + print(), 'Print ' + money(print()) + '? It fills the treasury now and feeds inflation for months.')">Print money</button>
          <span class="muted small">{{ money(print()) }}</span>
        </div>
        <div class="row">
          <input type="text" placeholder="New name, e.g. Liberty Dollar" [value]="newName()" (input)="newName.set($any($event.target).value)" />
          <input type="text" class="short" placeholder="Symbol" maxlength="4" [value]="newSymbol()" (input)="newSymbol.set($any($event.target).value)" />
          <input type="text" class="short" placeholder="Code" maxlength="4" [value]="newCode()" (input)="newCode.set($any($event.target).value)" />
          <button type="button" class="tiny" [disabled]="!newName().trim() && !newSymbol().trim() && !newCode().trim()" (click)="rename()">Rename</button>
        </div>
        @if (c.code !== 'USD' || !isUsa()) { <button type="button" class="tiny" (click)="act('union=EUR', 'Adopt the euro? You give up your own rate and money printing for stability.')">Adopt the euro</button> }
      } @else {
        <p class="muted small">You share the {{ c.name }}: no devaluing, pegging or printing on your own.</p>
        <button type="button" class="tiny" (click)="act('union=leave', 'Leave the currency union? Your new money opens 20% weaker; stability and confidence fall.')">Leave the union</button>
      }
    }
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #9aa6bd; margin: 16px 0 8px; }
    .cards { display: grid; grid-template-columns: 1fr 1fr; gap: 6px; }
    .cards div { background: #16213a; border: 1px solid #243250; border-radius: 8px; padding: 6px 8px; display: flex; flex-direction: column; }
    .cards span { font-size: 11px; color: #9aa6bd; } .cards strong { font-size: 15px; } .cards em { font-size: 11px; color: #7d889e; font-style: normal; }
    .neg { color: #e08a80; } .muted { color: #7d889e; } .small { font-size: 12px; }
    .show { display: flex; gap: 6px; align-items: center; font-size: 12px; margin: 8px 0 2px; cursor: pointer; }
    .row { display: flex; gap: 6px; align-items: center; margin-top: 6px; font-size: 12px; } .row select, .row input[type=text] { flex: 1; min-width: 0; }
    .row input[type=number] { width: 72px; } .row input.short { flex: 0 0 64px; }
    .tiny { font-size: 11px; padding: 3px 9px !important; } button.tiny:last-child { margin-top: 0; }
  `,
})
export class CurrencyPanelComponent {
  readonly store = inject(GameStore);
  readonly cur = computed(() => this.store.medieval() ? null : this.store.player()?.currency ?? null);
  readonly isUsa = computed(() => this.store.game()?.playerNation === 'USA');
  readonly pct = signal(10);
  readonly print = signal(20);
  readonly pegTo = signal('');
  readonly newName = signal('');
  readonly newSymbol = signal('');
  readonly newCode = signal('');
  readonly display = signal(moneyDisplay() !== null);
  money(v: number) { return fmtMoney(v); }
  rateFmt(r: number) { return r >= 100 ? '1.0-0' : r >= 10 ? '1.1-1' : '1.2-3'; }
  regime() {
    const c = this.cur();
    return !c ? '' : c.regime === 'peg' ? `Pegged to ${c.anchor}` : c.regime === 'union' ? 'Euro area' : 'Floating';
  }
  /** Big floating currencies you could peg to. */
  readonly anchors = computed(() => {
    const g = this.store.game(), mine = this.cur()?.code;
    if (!g) return [];
    const seen = new Set<string>(['USD', 'EUR', mine ?? '']);
    return Object.values(g.nations).filter(n => n.alive && n.currency && n.currency.regime === 'float' && n.gdp > 500)
      .sort((a, b) => b.gdp - a.gdp).map(n => ({ code: n.currency!.code, name: n.currency!.name }))
      .filter(o => !seen.has(o.code) && (seen.add(o.code), true)).slice(0, 8);
  });
  act(text: string, ask?: string) {
    if (ask && !confirm(ask)) return;
    void this.store.command({ type: 'set_currency', text });
  }
  rename() {
    const parts: string[] = [];
    if (this.newName().trim()) parts.push(`name=${this.newName().trim().replaceAll(';', ' ')}`);
    if (this.newSymbol().trim()) parts.push(`symbol=${this.newSymbol().trim()}`);
    if (this.newCode().trim()) parts.push(`code=${this.newCode().trim()}`);
    void this.store.command({ type: 'set_currency', text: parts.join('; ') });
    this.newName.set(''); this.newSymbol.set(''); this.newCode.set('');
  }
  toggleDisplay() {
    const on = !this.display();
    this.display.set(on);
    setMoneyDisplay(on ? this.store.game()?.playerNation ?? null : null);
    this.store.refreshMoney();
  }
}
