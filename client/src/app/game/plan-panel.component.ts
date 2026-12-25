import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { GameStore, fmtTroops } from '../game.store';

const CODENAMES = ['Thunderbolt', 'Iron Tide', 'Northern Star', 'Granite', 'Sea Lion', 'Overlord', 'Red Dawn', 'Anvil', 'Trident',
  'Long Spear', 'Black Sea', 'Falcon', 'Winter Storm', 'Bastion', 'Lighthouse', 'Crossbow', 'Phoenix', 'Typhoon'];

/** Operation planning: pick armies, click a target, review route/odds/warnings, then launch. */
@Component({
  selector: 'wl-plan-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, DecimalPipe, PercentPipe],
  template: `
    <section class="plan">
      <header>
        <span class="tag">Operation planning</span>
        <button type="button" class="x" (click)="store.cancelPlan()" title="Cancel">✕</button>
      </header>
      <p class="armies">{{ armyNames() }}</p>

      @if (store.plan(); as p) {
        <h3>Target: {{ p.targetName }}</h3>
        <p class="meta">{{ store.nationName(p.controller) }}{{ p.controller !== p.owner ? ' (occupying ' + store.nationName(p.owner) + ')' : '' }}
          · <span class="cap">{{ p.terrain }}</span>{{ p.fort ? ' · fort ' + p.fort : '' }}</p>

        <div class="odds">
          <div class="odds-bar"><i [style.width.%]="p.odds * 100" [class.low]="p.odds < 0.4" [class.mid]="p.odds >= 0.4 && p.odds < 0.65"></i></div>
          <div class="odds-row"><span>Chance to win the first battle</span><b>{{ p.defenceStrength > 0 ? (p.odds | percent) : 'Unopposed' }}</b></div>
        </div>
        <div class="grid">
          <div><span>Our strike power</span><b>{{ p.attackStrength | number: '1.0-0' }}</b></div>
          <div><span>Defence in target</span><b>{{ p.defenceStrength | number: '1.0-0' }}</b></div>
          <div><span>Arrival</span><b>{{ p.arrivalMonths }} month{{ p.arrivalMonths === 1 ? '' : 's' }}</b></div>
          <div><span>Siege after</span><b>{{ p.siegeMonths ? p.siegeMonths + ' mo' : 'None' }}</b></div>
          <div><span>Enemy nearby</span><b>{{ troops(p.nearbyDefence) }}</b></div>
        </div>

        <ul class="routes">
          @for (a of p.armies; track a.id) {
            <li [class.bad]="!a.reachable">
              <b>{{ a.name }}</b> {{ troops(a.strength) }}
              <span>{{ a.reachable ? a.path.length + ' provinces · ' + a.months + ' mo' + (a.amphibious ? ' · ⚓ amphibious' : '') : 'no route' }}</span>
            </li>
          }
        </ul>
        @if (p.warnings.length) {
          <ul class="warn">@for (w of p.warnings; track $index) { <li>{{ w }}</li> }</ul>
        }
        <p class="summary">{{ p.summary }}</p>
        @if (p.supplyForecast !== undefined) {
          <p class="supply-f" [class.bad]="p.supplyForecast < 0.5">Supply at target: <b>{{ p.supplyForecast >= 0.8 ? 'good' : p.supplyForecast >= 0.5 ? 'strained' : p.supplyForecast > 0 ? 'low' : 'none' }}</b> ({{ (p.supplyForecast * 100).toFixed(0) }}%)</p>
        }

        <label class="name">Kind
          <select [ngModel]="kind()" (ngModelChange)="kind.set($event)">
            <option value="offensive">Offensive: take the province</option>
            <option value="siege">Siege: invest the fortress</option>
            <option value="landing">Landing: assault from the sea</option>
            <option value="raid">{{ store.medieval() ? 'Chevauchée' : 'Raid' }}: plunder it and come home</option>
            <option value="defend">Defend: hold it against all comers</option>
            <option value="withdraw">Withdraw: fall back to it</option>
          </select>
        </label>
        <label class="name">Operation name <input [ngModel]="name()" (ngModelChange)="name.set($event)" /></label>
        <div class="acts">
          <button type="button" class="primary" [disabled]="!canLaunch() || store.busy()" (click)="store.executePlan(name(), kind())">Launch operation</button>
          <button type="button" (click)="store.plan.set(null)">Pick another target</button>
        </div>
      } @else {
        <p class="hint">Click the province to attack or move to. You'll see the route, timing and odds before anything happens.</p>
      }
    </section>
  `,
  styles: `
    .supply-f { font-size: 12px; color: #9fd0a8; margin: 0 0 8px; } .supply-f.bad { color: #ff9a8a; }
    .plan { width: 330px; background: rgba(16, 24, 42, 0.96); border: 1px solid #c9a35b; border-radius: 10px; padding: 12px 14px; box-shadow: 0 12px 40px rgba(0,0,0,0.5); }
    header { display: flex; justify-content: space-between; align-items: center; }
    .tag { font-size: 11px; text-transform: uppercase; letter-spacing: 0.14em; color: #c9a35b; font-weight: 700; }
    .x { background: none !important; border: none !important; color: #a89f8a !important; }
    .armies { margin: 4px 0 8px; font-size: 13px; color: #ddd3bd; }
    h3 { margin: 6px 0 2px; font-family: Georgia, serif; font-size: 19px; }
    .meta { margin: 0 0 10px; font-size: 12px; color: #a89f8a; } .cap { text-transform: capitalize; }
    .odds-bar { height: 10px; border-radius: 5px; background: #2a1f2a; overflow: hidden; }
    .odds-bar i { display: block; height: 100%; background: #3fa66b; } .odds-bar i.mid { background: #c9a35b; } .odds-bar i.low { background: #c8453b; }
    .odds-row { display: flex; justify-content: space-between; font-size: 12px; margin: 4px 0 8px; } .odds-row b { font-size: 15px; }
    .grid { display: grid; grid-template-columns: 1fr 1fr; gap: 6px; margin-bottom: 8px; }
    .grid div { background: #19212e; border-radius: 6px; padding: 5px 8px; display: flex; flex-direction: column; font-size: 11px; color: #a89f8a; }
    .grid b { color: #ece3cf; font-size: 14px; }
    .routes { list-style: none; padding: 0; margin: 0 0 6px; font-size: 12px; }
    .routes li { display: flex; gap: 6px; align-items: baseline; padding: 3px 0; border-bottom: 1px solid #2a3342; }
    .routes li span { margin-left: auto; color: #a89f8a; } .routes li.bad { color: #ff9a8a; }
    .warn { margin: 6px 0; padding: 8px 10px 8px 26px; background: #2b2216; border-radius: 6px; font-size: 12px; color: #f0d79a; }
    .summary { font-size: 13px; font-style: italic; color: #ddd3bd; margin: 6px 0 8px; }
    .name { display: flex; flex-direction: column; gap: 3px; font-size: 11px; color: #a89f8a; margin-bottom: 8px; }
    .acts { display: flex; gap: 6px; flex-wrap: wrap; }
    .hint { font-size: 13px; color: #ddd3bd; }
  `,
})
export class PlanPanelComponent {
  readonly store = inject(GameStore);
  readonly kind = signal('offensive');
  readonly name = signal(CODENAMES[Math.floor(Math.random() * CODENAMES.length)]);
  troops = fmtTroops;

  readonly armyNames = computed(() => {
    const ids = this.store.planArmies();
    return this.store.myArmies().filter(a => ids.includes(a.id)).map(a => `${a.name} (${fmtTroops(a.strength)})`).join(', ');
  });
  readonly canLaunch = computed(() => (this.store.plan()?.armies ?? []).some(a => a.reachable));
}
