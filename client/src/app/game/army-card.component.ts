import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { GameStore, fmtTroops } from '../game.store';
import { FlagComponent } from '../shared/flag.component';
import { PersonComponent } from './government-panel.component';

export const TYPE_COLOR: Record<string, string> = {
  infantry: '#8fa86b', mechanized: '#6b9aa8', armour: '#a8806b', artillery: '#b5a24a', airborne: '#8f7bb8', marines: '#4a8ab5', air: '#c0c8d8',
};
const TYPE_LABEL: Record<string, string> = {
  infantry: 'Infantry', mechanized: 'Mechanised', armour: 'Armour', artillery: 'Artillery', airborne: 'Airborne', marines: 'Marines', air: 'Air wing',
};

/** Order of battle and commander of one army, with controls when it is the player's. */
@Component({
  selector: 'wl-army-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DecimalPipe, PercentPipe, FlagComponent, PersonComponent],
  template: `
    @if (army(); as a) {
      <article class="card">
        <header>
          <wl-flag [svg]="store.flagOf(a.owner)" style="--flag-w: 30px" />
          <div><h3>{{ a.name }}</h3><span class="sub">{{ store.nationName(a.owner) }} \u00b7 {{ store.provinceName(a.province) }}{{ a.target ? ' \u2192 ' + store.provinceName(a.target) : '' }}</span></div>
          <button type="button" class="x" (click)="store.inspectedArmy.set(null)">\u2715</button>
        </header>
        <div class="stats">
          <div><span>Troops</span><b>{{ troops(a.strength) }}</b></div>
          <div><span>Morale</span><b>{{ a.morale | percent }}</b></div>
          <div><span>Experience</span><b>{{ a.experience | number: '1.0-0' }}</b></div>
        </div>
        <div class="supply" [class]="'supply s-' + (a.supplyState ?? 'supplied').replace(' ', '-')">
          <span>Supply</span>
          <div class="meter"><i [style.width.%]="(a.supply ?? 1) * 100"></i></div>
          <b>{{ a.encircled ? 'ENCIRCLED' : (a.supplyState ?? 'supplied') }}</b>
          @if (a.attrition) { <em>−{{ a.attrition | number: '1.0-1' }}k last month</em> }
        </div>

        <div class="mix">@for (t of mix(); track t.type) { <i [style.width.%]="t.share * 100" [style.background]="color(t.type)" [title]="label(t.type) + ' ' + (t.share * 100).toFixed(0) + '%'"></i> }</div>
        <ul class="formations">
          @for (f of a.formations; track f.name) {
            <li><span class="dot" [style.background]="color(f.type)"></span><span class="fn">{{ f.name }}</span><b>{{ troops(f.share * a.strength) }}</b></li>
          }
        </ul>

        <h4>Commander</h4>
        @if (commander(); as c) { <wl-person [c]="c" /> } @else { <p class="muted">No commander. The army fights without leadership bonuses.</p> }

        @if (mine()) {
          <div class="row">
            <select [ngModel]="pick()" (ngModelChange)="pick.set($event)">
              <option value="">Change commander\u2026</option>
              @for (c of candidates(); track c.id) { <option [value]="c.id">{{ c.name }} \u2014 skill {{ c.skill }}, {{ c.traits.join('/') }}{{ c.armyId ? ' (commands ' + armyOf(c.armyId) + ')' : '' }}</option> }
            </select>
            <button type="button" [disabled]="!pick()" (click)="assign(a.id)">Assign</button>
          </div>
          @if (canRecruit()) {
            <h4>Reinforce in {{ store.provinceName(a.province) }}</h4>
            <div class="row">
              <select [ngModel]="type()" (ngModelChange)="type.set($event)">
                @for (t of types; track t) { <option [value]="t">{{ label(t) }}</option> }
              </select>
              <input type="number" min="1" step="5" [ngModel]="amount()" (ngModelChange)="amount.set($event)" />
              <button type="button" (click)="recruit(a.province)">Raise</button>
            </div>
            <p class="hint">Armour wins in open country, artillery and air support help everywhere, marines cut the penalty for landings.</p>
          }
          <div class="row acts">
            <button type="button" (click)="store.selectedArmy.set(a.id); store.inspectedArmy.set(null)">Move</button>
            <button type="button" class="primary" (click)="plan(a.id)">Plan operation</button>
          </div>
        }
      </article>
    }
  `,
  styles: `
    .supply { display: flex; align-items: center; gap: 8px; font-size: 12px; margin: 6px 0; }
    .supply span { color: #7d889e; font-size: 10px; text-transform: uppercase; letter-spacing: 0.06em; }
    .supply .meter { flex: 1; height: 6px; background: #1d2a44; border-radius: 3px; overflow: hidden; }
    .supply .meter i { display: block; height: 100%; background: #3fa66b; }
    .supply.s-strained .meter i { background: #c8a24b; } .supply.s-low .meter i, .supply.s-cut-off .meter i { background: #c8453b; }
    .supply.s-low b, .supply.s-cut-off b { color: #ff8a7a; } .supply em { color: #ef8a7a; font-style: normal; }
    .card { width: 340px; max-height: calc(100vh - 160px); overflow-y: auto; background: rgba(15, 22, 38, 0.97); border: 1px solid #33415c; border-radius: 12px; padding: 12px 14px; box-shadow: 0 12px 36px rgba(0,0,0,0.5); }
    header { display: flex; gap: 10px; align-items: center; }
    h3 { margin: 0; font-family: Georgia, serif; font-size: 18px; } .sub { font-size: 12px; color: #9aa6bd; }
    .x { margin-left: auto; background: none !important; border: none !important; color: #9aa6bd !important; }
    .stats { display: grid; grid-template-columns: repeat(3, 1fr); gap: 6px; margin: 10px 0; }
    .stats div { background: #1b263b; border-radius: 6px; padding: 5px 8px; display: flex; flex-direction: column; font-size: 11px; color: #9aa6bd; }
    .stats b { color: #e0e1dd; font-size: 15px; }
    .mix { display: flex; height: 10px; border-radius: 5px; overflow: hidden; margin-bottom: 8px; } .mix i { display: block; height: 100%; }
    .formations { list-style: none; padding: 0; margin: 0 0 6px; font-size: 12px; }
    .formations li { display: flex; align-items: center; gap: 6px; padding: 3px 0; border-bottom: 1px solid #1f2b44; }
    .fn { flex: 1; } .dot { width: 9px; height: 9px; border-radius: 2px; flex: none; }
    h4 { font-size: 11px; text-transform: uppercase; letter-spacing: 0.12em; color: #9aa6bd; margin: 12px 0 6px; }
    .row { display: flex; gap: 6px; margin-top: 6px; } .row select { flex: 1; min-width: 0; } .row input { width: 70px; }
    .acts { margin-top: 12px; } .acts button { flex: 1; }
    .hint, .muted { font-size: 11px; color: #7d889e; margin: 4px 0 0; }
  `,
})
export class ArmyCardComponent {
  readonly store = inject(GameStore);
  readonly types = ['infantry', 'mechanized', 'armour', 'artillery', 'airborne', 'marines', 'air'];
  readonly pick = signal('');
  readonly type = signal('infantry');
  readonly amount = signal(20);
  troops = fmtTroops;

  readonly army = computed(() => this.store.game()?.armies.find(a => a.id === this.store.inspectedArmy()) ?? null);
  readonly mine = computed(() => this.army()?.owner === this.store.game()?.playerNation);
  readonly commander = computed(() => this.store.character(this.army()?.commanderId));
  readonly mix = computed(() => {
    const totals: Record<string, number> = {};
    for (const f of this.army()?.formations ?? []) totals[f.type] = (totals[f.type] ?? 0) + f.share;
    return this.types.filter(t => totals[t]).map(t => ({ type: t, share: totals[t] }));
  });
  readonly candidates = computed(() => {
    const a = this.army();
    return a ? this.store.cast(a.owner).filter(c => (c.role === 'general' || c.role === 'chief_of_staff') && c.id !== a.commanderId).sort((x, y) => y.skill - x.skill) : [];
  });
  readonly canRecruit = computed(() => {
    const a = this.army(), g = this.store.game();
    const p = a && g ? g.provinces[a.province] : null;
    return !!p && p.owner === g!.playerNation && p.controller === g!.playerNation;
  });

  color(t: string) { return TYPE_COLOR[t] ?? '#888'; }
  label(t: string) { return TYPE_LABEL[t] ?? t; }
  armyOf(id: string) { return this.store.game()?.armies.find(a => a.id === id)?.name ?? id; }
  assign(army: string) { void this.store.command({ type: 'assign_commander', army, text: this.pick() }); this.pick.set(''); }
  recruit(province: string) { void this.store.command({ type: 'recruit', province, amount: +this.amount(), text: this.type() }); }
  plan(id: string) {
    this.store.planArmies.set([id]);
    this.store.inspectedArmy.set(null);
    this.store.startPlanning();
  }
}
