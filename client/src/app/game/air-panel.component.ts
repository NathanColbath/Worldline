import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { GameStore, fmtMoney } from '../game.store';

/** Air force, missiles, air defence and the nuclear arsenal. Top of the Military tab. */
@Component({
  selector: 'wl-air-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe],
  template: `
    @if (store.player()?.air; as a) {
      <h3>Missiles and air defence</h3>
      <div class="stats">
        <div><span>Fighters</span><b>{{ a.fighters | number: '1.0-1' }}</b><em>wings</em></div>
        <div><span>Strike</span><b>{{ a.strike | number: '1.0-1' }}</b><em>wings</em></div>
        <div><span>Drones</span><b>{{ a.drones | number: '1.0-1' }}</b><em>wings</em></div>
        <div><span>Missiles</span><b>{{ a.missiles | number: '1.0-0' }}</b><em>salvos</em></div>
        <div><span>Air defence</span><b>{{ a.airDefense | number: '1.0-0' }}</b><em>/ 100</em></div>
        <div><span>Air war</span><b [class.good]="a.edge > 1.02" [class.bad]="a.edge < 0.98">{{ edge(a.edge) }}</b><em>{{ a.edge === 1 ? 'at peace' : 'combat bonus' }}</em></div>
      </div>
      <div class="buy">
        <select [value]="kind()" (change)="kind.set($any($event.target).value)">
          @for (k of kinds(); track k.id) { <option [value]="k.id" [title]="k.help">{{ k.name }} ({{ money(k.cost) }}, {{ k.months }} mo)</option> }
        </select>
        <input type="number" min="1" max="20" [value]="count()" (input)="count.set(+$any($event.target).value)" />
        <button type="button" (click)="buy()" [disabled]="store.busy()">Order</button>
      </div>
      @if (deliveries().length) {
        <p class="muted small">On order: @for (p of deliveries(); track p.id) { <span>{{ p.label }} ({{ p.months - p.progress }} mo) </span> }</p>
      }
      <p class="muted small">To strike, select an enemy province and use the strike buttons in the Province tab.</p>

      <h3>Nuclear forces</h3>
      @if (a.warheads > 0) {
        <div class="nuke">
          <div><span>Warheads</span><b>{{ a.warheads }}</b></div>
          <div><span>Alert</span>
            <select [value]="a.alert" (change)="alert(+$any($event.target).value)">
              <option [value]="0" [selected]="a.alert === 0">Normal</option><option [value]="1" [selected]="a.alert === 1">Raised</option><option [value]="2" [selected]="a.alert === 2">High</option><option [value]="3" [selected]="a.alert === 3">Maximum</option>
            </select></div>
        </div>
        <p class="muted small">A raised alert drains enemies' will to fight and alarms everyone. Threats and strikes are under each nation in the Diplomacy and Province tabs.</p>
      } @else if (store.player()?.policies?.includes('nuclear_program')) {
        <p class="small">Weapons programme: <b>{{ a.nuclearProgress | number: '1.0-0' }}%</b> to a first test.</p>
      } @else {
        <p class="muted small">No nuclear weapons. The Nuclear weapons programme policy can change that, at a diplomatic price.</p>
      }
    }
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 12px 0 8px; }
    .stats { display: grid; grid-template-columns: repeat(3, 1fr); gap: 5px; }
    .stats div, .nuke div { background: #151d2a; border-radius: 8px; padding: 5px 8px; display: flex; flex-direction: column; }
    .stats span, .nuke span { font-size: 10px; color: #847c6a; text-transform: uppercase; letter-spacing: 0.05em; }
    .stats b, .nuke b { font-size: 15px; } .stats em { font-size: 10px; color: #847c6a; font-style: normal; }
    .good { color: #8fdca8; } .bad { color: #ef8a7a; }
    .buy { display: flex; gap: 5px; margin: 8px 0 4px; } .buy select { flex: 1; min-width: 0; } .buy input { width: 50px; }
    .nuke { display: grid; grid-template-columns: 1fr 1fr; gap: 5px; }
    .muted { color: #968e7b; } .small { font-size: 11.5px; }
  `,
})
export class AirPanelComponent {
  readonly store = inject(GameStore);
  readonly money = fmtMoney;
  readonly kind = signal('drones');
  readonly count = signal(2);

  constructor() { void this.store.loadCatalogue(); }

  readonly kinds = computed(() => this.store.catalogue()?.airKinds ?? []);
  readonly deliveries = computed(() => (this.store.game()?.projects ?? []).filter(p => p.kind === 'air' && p.nation === this.store.game()?.playerNation));
  edge(e: number) { return e === 1 ? 'even' : `${e > 1 ? '+' : ''}${((e - 1) * 100).toFixed(0)}%`; }
  buy() { void this.store.command({ type: 'buy_air', text: this.kind(), amount: this.count() }); }
  alert(level: number) { void this.store.command({ type: 'nuclear_alert', amount: level }); }
}
