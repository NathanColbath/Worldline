import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { GameStore } from '../game.store';
import { FlagComponent } from '../shared/flag.component';

/** Spy networks, counter-intelligence and covert operations. */
@Component({
  selector: 'wl-intel-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, FlagComponent],
  template: `
    @if (store.player(); as me) {
      <h3>Intelligence service</h3>
      <div class="ci">
        <span>Counter-intelligence</span>
        <div class="meter"><i [style.width.%]="me.intel?.counterIntel ?? 0"></i></div>
        <b>{{ me.intel?.counterIntel ?? 0 | number: '1.0-0' }}</b>
        <button type="button" class="tiny" (click)="ci()" [disabled]="store.busy()" title="Spend 0.1% of GDP">Invest</button>
      </div>
      @if (chief(); as c) { <p class="muted small">Run by {{ c.name }} (skill {{ c.skill }}). Better chiefs succeed more often.</p> }

      <h3>Terror threats</h3>
      <div class="ci">
        <span>Counter-terrorism</span>
        <div class="meter"><i class="ct" [style.width.%]="me.counterTerror ?? 0"></i></div>
        <b>{{ me.counterTerror ?? 0 | number: '1.0-0' }}</b>
        <button type="button" class="tiny" (click)="ct()" [disabled]="store.busy()" title="Spend 0.1% of GDP">Invest</button>
      </div>
      @for (t of groups(); track t.id) {
        <div class="grp" [class.mine]="t.targets.includes(me.code)">
          <div class="gtop">
            <wl-flag [svg]="store.flagOf(t.base)" style="--flag-w: 16px" />
            <strong>{{ t.name }}</strong>
            <span class="kind">{{ kind(t.kind) }}</span>
          </div>
          <div class="ci">
            <span>Strength</span><div class="meter"><i class="tg" [style.width.%]="t.strength"></i></div><b>{{ t.strength | number: '1.0-0' }}</b>
            <button type="button" class="tiny" (click)="raid(t.id)" [disabled]="store.busy()" [title]="t.base === me.code ? 'Raid at home' : 'Strike abroad: angers ' + store.nationName(t.base)">{{ t.base === me.code ? 'Raid' : 'Strike' }}</button>
          </div>
          <span class="muted small">Based in {{ store.provinceName(t.baseProvince) }}, {{ store.nationName(t.base) }} \u00b7 targets {{ targetNames(t.targets) }} \u00b7 {{ t.attacks }} attacks</span>
        </div>
      } @empty { <p class="muted small">No active militant groups.</p> }

      <h3>Plan an operation</h3>
      <div class="form">
        <select [value]="target()" (change)="target.set($any($event.target).value)">
          <option value="">Target nation\u2026</option>
          @for (n of targets(); track n.code) { <option [value]="n.code">{{ n.name }} (network {{ net(n.code) | number: '1.0-0' }})</option> }
        </select>
        @if (target()) {
          <div class="row">
            <span>Network in {{ store.nationName(target()) }}</span>
            <div class="meter"><i [style.width.%]="net(target())"></i></div><b>{{ net(target()) | number: '1.0-0' }}</b>
            <button type="button" class="tiny" (click)="grow()" [disabled]="store.busy()" title="Spend 0.05% of GDP">Grow</button>
          </div>
          <div class="ops">
            @for (o of ops(); track o.id) {
              <button type="button" (click)="run(o.id)" [disabled]="net(target()) < o.need || store.busy()" [title]="o.help">
                <strong>{{ o.name }}</strong><span>{{ net(target()) < o.need ? 'needs network ' + o.need : o.help }}</span>
              </button>
            }
          </div>
          <p class="muted small">Sabotage and unrest hit their most industrial or most restless province unless you select one of theirs on the map first. Operations run at month end; failures can expose your agents.</p>
        }
      </div>

      <h3>Recent operations</h3>
      <ul class="log">
        @for (o of recent(); track o.id) {
          <li><wl-flag [svg]="store.flagOf(o.target)" style="--flag-w: 16px" />
            <span><b>{{ opName(o.op) }}</b> vs {{ store.nationName(o.target) }}: {{ o.done ? o.result : 'under way' }}</span></li>
        } @empty { <li class="muted small">None yet.</li> }
      </ul>

      <h3>Networks</h3>
      @for (n of networks(); track n.code) {
        <div class="row"><wl-flag [svg]="store.flagOf(n.code)" style="--flag-w: 16px" /><span>{{ store.nationName(n.code) }}</span>
          <div class="meter"><i [style.width.%]="n.v"></i></div><b>{{ n.v | number: '1.0-0' }}</b></div>
      } @empty { <p class="muted small">No networks abroad.</p> }
    }
  `,
  styles: `
    .grp { background: #16213a; border-radius: 8px; padding: 6px 8px; margin-bottom: 5px; } .grp.mine { border-left: 3px solid #c8453b; }
    .gtop { display: flex; gap: 6px; align-items: center; font-size: 12.5px; } .kind { margin-left: auto; font-size: 10px; color: #e6c779; }
    .meter i.ct { background: #338ced; } .meter i.tg { background: #c8453b; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #9aa6bd; margin: 16px 0 8px; }
    .ci, .row { display: grid; grid-template-columns: auto 1fr 30px auto; gap: 6px; align-items: center; font-size: 12px; margin: 3px 0; }
    .row { grid-template-columns: auto auto 1fr 30px auto; } .row:has(> button) { grid-template-columns: auto 1fr 30px auto; }
    .meter { height: 6px; background: #1d2a44; border-radius: 3px; overflow: hidden; min-width: 40px; } .meter i { display: block; height: 100%; background: #9887ef; }
    b { text-align: right; font-variant-numeric: tabular-nums; }
    .tiny { font-size: 11px; padding: 2px 8px !important; }
    .form select { width: 100%; margin-bottom: 6px; }
    .ops { display: flex; flex-direction: column; gap: 4px; margin-top: 6px; }
    .ops button { display: flex; flex-direction: column; align-items: flex-start; text-align: left; padding: 6px 9px !important; }
    .ops strong { font-size: 12.5px; } .ops span { font-size: 11px; color: #9aa6bd; }
    .log { list-style: none; padding: 0; margin: 0; } .log li { display: flex; gap: 6px; font-size: 12px; padding: 4px 0; border-top: 1px solid #1d2840; }
    .muted { color: #8994a9; } .small { font-size: 11px; }
  `,
})
export class IntelPanelComponent {
  readonly store = inject(GameStore);
  readonly target = signal('');

  constructor() { void this.store.loadCatalogue(); }

  readonly ops = computed(() => this.store.catalogue()?.spyOps ?? []);
  readonly chief = computed(() => this.store.cast(this.store.game()?.playerNation ?? '').find(c => c.role === 'intelligence') ?? null);
  readonly targets = computed(() => {
    const g = this.store.game();
    return g ? Object.values(g.nations).filter(n => n.alive && n.code !== g.playerNation).sort((a, b) => this.net(b.code) - this.net(a.code) || b.gdp - a.gdp) : [];
  });
  readonly networks = computed(() => Object.entries(this.store.player()?.intel?.networks ?? {}).map(([code, v]) => ({ code, v })).filter(x => x.v >= 1).sort((a, b) => b.v - a.v));
  readonly recent = computed(() => (this.store.game()?.spyOps ?? []).filter(o => o.nation === this.store.game()?.playerNation).slice(-10).reverse());

  readonly groups = computed(() => {
    const me = this.store.game()?.playerNation ?? '';
    return (this.store.game()?.terrorGroups ?? []).filter(t => !t.destroyed)
      .sort((a, b) => Number(b.targets.includes(me)) - Number(a.targets.includes(me)) || b.strength - a.strength).slice(0, 12);
  });
  kind(k: string) { return k === 'religious' ? 'religious extremist' : k === 'far_right' ? 'far-right' : k === 'far_left' ? 'far-left' : k; }
  targetNames(t: string[]) { return t.map(c => this.store.nationName(c)).join(', '); }
  ct() { void this.store.command({ type: 'counter_terror', amount: Math.max(0.05, (this.store.player()?.gdp ?? 0) * 0.001) }); }
  raid(id: string) { void this.store.command({ type: 'raid_group', text: id }); }
  net(code: string) { return this.store.player()?.intel?.networks?.[code] ?? 0; }
  opName(id: string) { return this.ops().find(o => o.id === id)?.name ?? id; }
  ci() { void this.store.command({ type: 'counter_intel', amount: Math.max(0.05, (this.store.player()?.gdp ?? 0) * 0.001) }); }
  grow() { void this.store.command({ type: 'build_network', target: this.target(), amount: Math.max(0.05, (this.store.player()?.gdp ?? 0) * 0.0005) }); }
  run(op: string) {
    const g = this.store.game();
    const sel = this.store.selectedProvince();
    const province = sel && g?.provinces[sel]?.controller === this.target() ? sel : '';
    void this.store.command({ type: 'spy_op', target: this.target(), text: op, province });
  }
}
