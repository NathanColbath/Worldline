import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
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
        <button type="button" class="detail" (click)="store.focusArmy.set(a.id)" title="Open a detailed view of its divisions, battalions and the enemy facing it">⌖ Detailed view</button>
        <div class="stats">
          <div><span>Troops</span><b>{{ troops(a.strength) }}</b></div>
          <div><span>Morale</span><b>{{ a.morale | percent }}</b></div>
          <div><span>Experience</span><b>{{ a.experience | number: '1.0-0' }}</b></div>
        </div>
        @if (a.lentBy) { <p class="lent">{{ a.lentBy === store.game()?.playerNation ? 'Lent to ' + store.nationName(a.owner) + ': they command it, you pay for it.' : 'Expeditionary force from ' + store.nationName(a.lentBy) + ', under your command.' }}</p> }
        @if (operation(); as op) { <p class="op">{{ op.name }} · {{ op.progress }}</p> }
        @if (a.stance) { <p class="op">Standing order: <b>{{ stanceLabel(a.stance) }}</b></p> }
        <div class="supply" [class]="'supply s-' + (a.supplyState ?? 'supplied').replace(' ', '-')">
          <span>Supply</span>
          <div class="meter"><i [style.width.%]="(a.supply ?? 1) * 100"></i></div>
          <b>{{ a.encircled ? 'ENCIRCLED' : (a.supplyState ?? 'supplied') }}</b>
          @if (a.attrition) { <em>−{{ a.attrition | number: '1.0-1' }}k last month</em> }
        </div>

        <div class="mix">@for (t of mix(); track t.type) { <i [style.width.%]="t.share * 100" [style.background]="color(t.type)" [title]="label(t.type) + ' ' + (t.share * 100).toFixed(0) + '%'"></i> }</div>
        <ul class="formations">
          @for (f of a.formations; track f.name) {
            <li>
              @if (mine() && a.formations.length > 1) { <input type="checkbox" class="chk" [checked]="splitPick().includes(f.name)" (change)="togglePick(f.name)" [title]="'Pick ' + f.name + ' to split off'" /> }
              <span class="dot" [style.background]="color(f.type)"></span><span class="fn">{{ f.name }}</span><b>{{ troops(f.share * a.strength) }}</b>
            </li>
          }
        </ul>

        <h4>Commander</h4>
        @if (commander(); as c) { <wl-person [c]="c" /> } @else { <p class="muted">No commander. The army fights without leadership bonuses.</p> }
        @if (lentMine()) { <div class="row"><button type="button" (click)="recall(a.id)">Recall from {{ store.nationName(a.owner) }}</button></div> }

        @if (mine()) {
          <div class="row split">
            <button type="button" class="tiny" [disabled]="a.strength < 1" (click)="split(a.id)" title="Divide every formation evenly into two armies">Split in half</button>
            <button type="button" class="tiny" [disabled]="!splitPick().length || splitPick().length >= a.formations.length" (click)="split(a.id, splitPick())"
              title="Tick formations above, then form them into a new army">Split off ticked ({{ splitPick().length }})</button>
          </div>
          @for (o of mergeable(); track o.id) {
            <div class="row split"><button type="button" class="tiny" (click)="merge(a.id, o.id)">Merge {{ o.name }} ({{ troops(o.strength) }}) into this army</button></div>
          }
        }

        @if (mine()) {
          <div class="row">
            <select [ngModel]="pick()" (ngModelChange)="pick.set($event)">
              <option value="">Change commander\u2026</option>
              @for (c of candidates(); track c.id) { <option [value]="c.id" [disabled]="(c.rank ?? 4) < 4">{{ c.title }} {{ c.name }} \u2014 skill {{ c.skill }}, {{ c.traits.join('/') }}{{ c.armyId ? ' (commands ' + armyOf(c.armyId) + ')' : '' }}</option> }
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
          <h4>Standing order</h4>
          <div class="row stances">
            @for (s of stances; track s.id) {
              <button type="button" class="tiny" [class.on]="(a.stance ?? '') === s.id" [title]="s.hint" (click)="stance(a.id, s.id)">{{ s.label }}</button>
            }
          </div>
          @if (a.lentBy) {
            <div class="row"><button type="button" (click)="recall(a.id)">Send home to {{ store.nationName(a.lentBy) }}</button></div>
          } @else if (friends().length) {
            <h4>Expeditionary force</h4>
            <div class="row">
              <select [ngModel]="lendTo()" (ngModelChange)="lendTo.set($event)">
                <option value="">Put this army under a friend's command…</option>
                @for (f of friends(); track f.code) { <option [value]="f.code">{{ f.name }}{{ f.atWar ? ' (at war)' : '' }}</option> }
              </select>
              <button type="button" [disabled]="!lendTo()" (click)="lend(a.id)">Lend</button>
            </div>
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
    .detail { width: 100%; margin: 6px 0 2px; font-size: 12px; padding: 5px 9px !important; color: var(--brass-hi) !important; }
    .supply { display: flex; align-items: center; gap: 8px; font-size: 12px; margin: 6px 0; }
    .supply span { color: #847c6a; font-size: 10px; text-transform: uppercase; letter-spacing: 0.06em; }
    .supply .meter { flex: 1; height: 6px; background: #1c2533; border-radius: 3px; overflow: hidden; }
    .supply .meter i { display: block; height: 100%; background: #3fa66b; }
    .supply.s-strained .meter i { background: #c8a24b; } .supply.s-low .meter i, .supply.s-cut-off .meter i { background: #c8453b; }
    .supply.s-low b, .supply.s-cut-off b { color: #ff8a7a; } .supply em { color: #ef8a7a; font-style: normal; }
    .card { width: 340px; max-height: calc(100vh - 160px); overflow-y: auto; background: rgba(15, 22, 38, 0.97); border: 1px solid #3a4252; border-radius: 12px; padding: 12px 14px; box-shadow: 0 12px 36px rgba(0,0,0,0.5); }
    header { display: flex; gap: 10px; align-items: center; }
    h3 { margin: 0; font-family: Georgia, serif; font-size: 18px; } .sub { font-size: 12px; color: #a89f8a; }
    .x { margin-left: auto; background: none !important; border: none !important; color: #a89f8a !important; }
    .stats { display: grid; grid-template-columns: repeat(3, 1fr); gap: 6px; margin: 10px 0; }
    .stats div { background: #19212e; border-radius: 6px; padding: 5px 8px; display: flex; flex-direction: column; font-size: 11px; color: #a89f8a; }
    .stats b { color: #ece3cf; font-size: 15px; }
    .mix { display: flex; height: 10px; border-radius: 5px; overflow: hidden; margin-bottom: 8px; } .mix i { display: block; height: 100%; }
    .formations { list-style: none; padding: 0; margin: 0 0 6px; font-size: 12px; }
    .formations li { display: flex; align-items: center; gap: 6px; padding: 3px 0; border-bottom: 1px solid #232b38; }
    .fn { flex: 1; } .dot { width: 9px; height: 9px; border-radius: 2px; flex: none; }
    h4 { font-size: 11px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 12px 0 6px; }
    .chk { margin: 0; accent-color: #c9a35b; } .split { flex-wrap: wrap; }
    .row { display: flex; gap: 6px; margin-top: 6px; } .row select { flex: 1; min-width: 0; } .row input { width: 70px; }
    .acts { margin-top: 12px; } .acts button { flex: 1; }
    .hint, .muted { font-size: 11px; color: #847c6a; margin: 4px 0 0; }
    .lent, .op { font-size: 12px; margin: 4px 0; padding: 5px 8px; border-radius: 6px; background: #19212e; color: #ddd3bd; }
    .lent { border-left: 3px solid #c9a35b; } .op { border-left: 3px solid #6b9aa8; }
    .stances { flex-wrap: wrap; } .stances button.on { background: #c9a35b; color: #1a2236; border-color: #c9a35b; }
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
  readonly lentMine = computed(() => !!this.army()?.lentBy && this.army()?.lentBy === this.store.game()?.playerNation);
  readonly operation = computed(() => this.store.game()?.operations?.find(o => o.id === this.army()?.operationId) ?? null);
  readonly lendTo = signal('');
  /** Formations ticked to split off. */
  readonly splitPick = signal<string[]>([]);
  private readonly clearPick = effect(() => { this.store.inspectedArmy(); untracked(() => this.splitPick.set([])); });
  togglePick(name: string) { this.splitPick.update(l => l.includes(name) ? l.filter(x => x !== name) : [...l, name]); }
  /** My other armies standing in the same province, under the same command. */
  readonly mergeable = computed(() => {
    const a = this.army(), g = this.store.game();
    if (!a || !g) return [];
    return g.armies.filter(o => o.id !== a.id && o.owner === a.owner && o.province === a.province && (o.lentBy ?? null) === (a.lentBy ?? null));
  });
  split(army: string, formations?: string[]) {
    void this.store.command({ type: 'split_army', army, text: formations?.join(', ') ?? '' });
    this.splitPick.set([]);
  }
  merge(army: string, other: string) { void this.store.command({ type: 'merge_armies', army, target: other }); }
  readonly stances = [
    { id: '', label: 'Free', hint: 'The high command (or your orders) moves it.' },
    { id: 'hold', label: 'Hold', hint: 'Garrison where it stands: +20% defence, never moved automatically.' },
    { id: 'defend', label: 'Defend', hint: 'Only fights on your own soil.' },
    { id: 'raid', label: 'Raid', hint: 'Plunders nearby enemy country while at war; comes home when supplies run low.' },
  ];
  readonly friends = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    const me = g.playerNation;
    const allied = new Set(g.treaties.filter(t => t.type === 'alliance' && (t.a === me || t.b === me)).map(t => (t.a === me ? t.b : t.a)));
    const atWar = new Set(g.wars.flatMap(w => [...w.attackers, ...w.defenders]));
    return Object.values(g.nations).filter(n => n.alive && n.code !== me && (allied.has(n.code) || this.store.opinion(me, n.code) > 10))
      .map(n => ({ code: n.code, name: n.name, atWar: atWar.has(n.code) }))
      .sort((a, b) => Number(b.atWar) - Number(a.atWar) || a.name.localeCompare(b.name));
  });
  stanceLabel(s: string) { return this.stances.find(x => x.id === s)?.label ?? s; }
  stance(army: string, text: string) { void this.store.command({ type: 'set_stance', army, text: text || 'free' }); }
  lend(army: string) { void this.store.command({ type: 'lend_army', army, target: this.lendTo() }); this.lendTo.set(''); }
  recall(army: string) { void this.store.command({ type: 'recall_army', army }); }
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
