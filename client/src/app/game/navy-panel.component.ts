import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { GameStore, fmtMoney } from '../game.store';
import { Fleet, ShipDesign, ShipGroup } from '../models';
import { ShipSilhouetteComponent } from '../shared/ship-silhouette.component';
import { FlagComponent } from '../shared/flag.component';

const MISSIONS = [
  { id: 'patrol', label: 'Patrol', help: 'Guard this sea.' },
  { id: 'blockade', label: 'Blockade', help: 'Cut enemy trade and landings here if you have the upper hand.' },
  { id: 'raid', label: 'Raid', help: 'Submarine war on enemy shipping: raises their trade costs.' },
  { id: 'escort', label: 'Escort', help: 'Protect your own trade against blockades.' },
];

/** Fleets in detail, sea control, shipyards, ships on the slipways and ship classes. */
@Component({
  selector: 'wl-navy-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, ShipSilhouetteComponent, FlagComponent],
  template: `
    @if (store.game(); as g) {
      <div class="sum">
        <div><span>Fleets</span><b>{{ fleets().length }}</b></div>
        <div><span>Warships</span><b>{{ shipCount() }}</b></div>
        <div><span>Sea power</span><b>{{ myPower() | number: '1.0-0' }}</b></div>
        <div><span>Upkeep</span><b>{{ money(upkeep()) }}</b></div>
      </div>

      <h3>Fleets</h3>
      @for (f of fleets(); track f.id) {
        <div class="fleet" [class.sel]="store.selectedFleet() === f.id">
          <div class="top" (click)="toggle(f.id)">
            <strong>{{ f.name }}</strong>
            <span class="zone">{{ zoneName(f.zone) }}{{ f.target ? ' \u2192 ' + zoneName(f.target) : '' }} \u00b7 {{ total(f) }} ships</span>
            <span class="chev">{{ store.selectedFleet() === f.id ? '\u25B4' : '\u25BE' }}</span>
          </div>
          <div class="ctl">
            <select [value]="f.mission" (change)="mission(f, $any($event.target).value)" title="Mission">
              @for (m of missions; track m.id) { <option [value]="m.id" [title]="m.help" [selected]="m.id === f.mission">{{ m.label }}</option> }
            </select>
            <select (change)="move(f, $any($event.target).value); $any($event.target).value = ''" title="Sail to">
              <option value="">Sail to\u2026</option>
              @for (z of zones(); track z.id) { @if (z.id !== f.zone) { <option [value]="z.id">{{ z.name }}</option> } }
            </select>
          </div>

          @if (store.selectedFleet() === f.id) {
            <div class="detail">
              <div class="row2">
                <label>Commander
                  <select [value]="f.admiralId ?? ''" (change)="admiral(f, $any($event.target).value)">
                    <option value="">\u2014 none \u2014</option>
                    @for (o of officers(); track o.id) { <option [value]="o.id" [selected]="o.id === f.admiralId">{{ o.name }} ({{ o.title }}, skill {{ o.skill }})</option> }
                  </select>
                </label>
                <span class="rec">Exp {{ f.experience | number: '1.0-0' }} \u00b7 {{ f.victories ?? 0 }} victories \u00b7 {{ f.sunk ?? 0 }} enemy sunk</span>
              </div>
              <table class="comp">
                <thead><tr><th>Class</th><th>Ships</th><th>Condition</th><th title="Anti-ship + air strike">Strike</th><th title="Air defence">AA</th><th title="Anti-submarine">ASW</th></tr></thead>
                <tbody>
                  @for (grp of f.groups; track grp.designId) {
                    @if (design(grp); as d) {
                      <tr>
                        <td>{{ d.name }}</td><td>{{ grp.count }}</td>
                        <td><div class="cond"><i [style.width.%]="grp.health * 100" [class.low]="grp.health < 0.6"></i></div></td>
                        <td>{{ (d.attack + d.air) * grp.count * grp.health | number: '1.0-0' }}</td>
                        <td>{{ d.antiAir * grp.count * grp.health | number: '1.0-0' }}</td>
                        <td>{{ d.antiSub * grp.count * grp.health | number: '1.0-0' }}</td>
                      </tr>
                      @if (grp.names?.length) { <tr class="names"><td colspan="6">{{ grp.names!.join(', ') }}</td></tr> }
                    }
                  }
                </tbody>
              </table>
              <div class="acts">
                <button type="button" class="tiny" (click)="refit(f)" [disabled]="store.busy()" title="Repair at a shipyard on this sea">Refit</button>
                <button type="button" class="tiny" (click)="rename(f)">Rename</button>
              </div>
              <div class="xfer">
                <select [value]="xClass()" (change)="xClass.set($any($event.target).value)">
                  <option value="">Ships of class\u2026</option>
                  @for (grp of f.groups; track grp.designId) { <option [value]="grp.designId">{{ store.designName(grp.designId) }} ({{ grp.count }})</option> }
                </select>
                <input type="number" min="1" [value]="xCount()" (input)="xCount.set(+$any($event.target).value)" />
                <select [value]="xTo()" (change)="xTo.set($any($event.target).value)">
                  <option value="new">to a new task force</option>
                  @for (o of sameSea(f); track o.id) { <option [value]="o.id">to the {{ o.name }}</option> }
                </select>
                <button type="button" class="tiny" (click)="transfer(f)" [disabled]="!xClass() || store.busy()">Move</button>
                <button type="button" class="tiny danger" (click)="scrap(f)" [disabled]="!xClass() || store.busy()" title="Decommission (10% scrap value)">Scrap</button>
              </div>
            </div>
          }
        </div>
      } @empty { <p class="muted small">You have no navy. Build a shipyard on your coast, then lay down ships.</p> }

      <h3>Command of the seas</h3>
      <table class="seas">
        <tbody>
          @for (z of seaControl(); track z.id) {
            <tr>
              <td>{{ z.name }}</td>
              <td class="powers">
                @for (p of z.top; track p.code) {
                  <span [class.me]="p.code === g.playerNation" [class.foe]="store.atWar(g.playerNation, p.code)"><wl-flag [svg]="store.flagOf(p.code)" style="--flag-w: 14px" /> {{ p.power | number: '1.0-0' }}</span>
                } @empty { <span class="muted">empty</span> }
              </td>
            </tr>
          }
        </tbody>
      </table>

      <h3>Shipyards</h3>
      @for (y of yards(); track y.id) {
        <div class="yard">
          <div class="top"><strong>{{ y.name }}</strong><span class="zone">level {{ y.shipyard }} \u00b7 {{ busy(y.id) }}/{{ (y.shipyard ?? 0) * 2 }} slipways</span></div>
          <div class="ctl">
            <select [value]="buildDesign()" (change)="buildDesign.set($any($event.target).value)">
              @for (d of designs(); track d.id) { <option [value]="d.id" [selected]="d.id === buildDesign()" [disabled]="d.yard > (y.shipyard ?? 0)">{{ d.name }} ({{ money(d.cost) }}{{ d.yard > (y.shipyard ?? 0) ? ', needs yard ' + d.yard : '' }})</option> }
            </select>
            <input type="number" min="1" max="6" [value]="buildCount()" (input)="buildCount.set(+$any($event.target).value)" />
            <button type="button" (click)="build(y.id)" [disabled]="store.busy()">Build</button>
          </div>
        </div>
      } @empty { <p class="muted small">No shipyards. Open a coastal province (Province tab) and build one.</p> }

      @if (slipways().length) {
        <h3>On the slipways</h3>
        @for (p of slipways(); track p.id) {
          <div class="proj"><span>{{ p.label }} <em>at {{ store.provinceName(p.province) }}</em></span>
            <div class="meter"><i [style.width.%]="(p.progress / p.months) * 100"></i></div>
            <b>{{ p.months - p.progress | number: '1.0-0' }} mo</b></div>
        }
      }

      <h3>Ship classes <button type="button" class="tiny" (click)="store.designerOpen.set(true)">+ Design a class</button></h3>
      @for (d of designs(); track d.id) {
        <div class="design">
          <wl-ship [hull]="d.hull" [modules]="d.modules" />
          <div class="dinfo">
            <strong>{{ d.name }}</strong>@if (d.owner) { <span class="own">yours</span> }
            <span class="muted small">{{ money(d.cost) }} \u00b7 {{ d.months }} mo \u00b7 yard {{ d.yard }}</span>
            <span class="small">Strike {{ d.attack + d.air | number: '1.0-0' }} \u00b7 AA {{ d.antiAir | number: '1.0-0' }} \u00b7 ASW {{ d.antiSub | number: '1.0-0' }} \u00b7 Hull {{ d.defense | number: '1.0-0' }}</span>
            @if (d.owner) { <button type="button" class="tiny" (click)="store.deleteDesign(d.id)">Delete</button> }
          </div>
        </div>
      }
    }
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 14px 0 6px; display: flex; align-items: center; gap: 8px; }
    .sum { display: grid; grid-template-columns: repeat(4, 1fr); gap: 5px; }
    .sum div { background: #151d2a; border-radius: 8px; padding: 5px 7px; display: flex; flex-direction: column; }
    .sum span { font-size: 9.5px; color: #847c6a; text-transform: uppercase; letter-spacing: 0.05em; } .sum b { font-size: 14px; }
    .fleet, .yard { background: #151d2a; border: 1px solid #29313f; border-radius: 8px; padding: 7px 9px; margin-bottom: 6px; }
    .fleet.sel { border-color: #c9a35b; }
    .top { display: flex; align-items: baseline; gap: 8px; cursor: pointer; } .top strong { font-size: 13px; } .zone { font-size: 11px; color: #a89f8a; margin-left: auto; } .chev { color: #a89f8a; }
    .ctl { display: flex; gap: 5px; align-items: center; margin-top: 5px; } .ctl select { flex: 1; min-width: 0; font-size: 12px; } .ctl input { width: 46px; }
    .detail { margin-top: 8px; border-top: 1px solid #29313f; padding-top: 6px; }
    .row2 { display: flex; flex-direction: column; gap: 3px; font-size: 11.5px; } .row2 label { display: flex; gap: 6px; align-items: center; color: #a89f8a; } .row2 select { flex: 1; font-size: 11.5px; }
    .rec { color: #ddd3bd; }
    .comp { width: 100%; border-collapse: collapse; font-size: 11.5px; margin: 6px 0; }
    .comp th { font-size: 9.5px; color: #847c6a; text-align: right; font-weight: 600; } .comp th:first-child, .comp td:first-child { text-align: left; }
    .comp td { text-align: right; padding: 2px 3px; border-top: 1px solid #1b2431; font-variant-numeric: tabular-nums; }
    .comp .names td { text-align: left; color: #968e7b; font-size: 10.5px; font-style: italic; border-top: none; padding-top: 0; }
    .cond { height: 5px; background: #1c2533; border-radius: 3px; overflow: hidden; min-width: 40px; } .cond i { display: block; height: 100%; background: #3fa66b; } .cond i.low { background: #c8453b; }
    .acts, .xfer { display: flex; gap: 4px; align-items: center; margin-top: 4px; flex-wrap: wrap; } .xfer select { flex: 1; min-width: 90px; font-size: 11.5px; } .xfer input { width: 42px; }
    .seas { width: 100%; font-size: 11.5px; border-collapse: collapse; } .seas td { padding: 3px 2px; border-top: 1px solid #1b2431; vertical-align: top; }
    .powers { display: flex; flex-wrap: wrap; gap: 3px 9px; } .powers span { display: flex; align-items: center; gap: 3px; } .powers .me { color: #8fdca8; font-weight: 600; } .powers .foe { color: #ef8a7a; }
    .proj { display: grid; grid-template-columns: 1fr 70px 40px; gap: 6px; align-items: center; font-size: 12px; margin: 3px 0; }
    .proj em { color: #968e7b; font-style: normal; } .proj b { text-align: right; font-weight: 500; color: #ddd3bd; }
    .meter { height: 6px; background: #1c2533; border-radius: 3px; overflow: hidden; } .meter i { display: block; height: 100%; background: #f2c14e; }
    .design { display: grid; grid-template-columns: 120px 1fr; gap: 8px; align-items: center; padding: 4px 0; border-top: 1px solid #1b2431; }
    .dinfo { display: flex; flex-direction: column; gap: 1px; } .dinfo strong { font-size: 13px; }
    .own { font-size: 10px; background: #2a2412; color: #e6c779; padding: 0 6px; border-radius: 8px; width: fit-content; }
    .tiny { font-size: 11px; padding: 2px 9px !important; width: fit-content; text-transform: none; letter-spacing: 0; }
    .danger { border-color: #a04048 !important; color: #ffb0a8 !important; }
    .muted { color: #968e7b; } .small { font-size: 11px; }
  `,
})
export class NavyPanelComponent {
  readonly store = inject(GameStore);
  readonly money = fmtMoney;
  readonly missions = MISSIONS;
  readonly buildDesign = signal('D-FRIGATE');
  readonly buildCount = signal(1);
  readonly xClass = signal('');
  readonly xCount = signal(1);
  readonly xTo = signal('new');

  constructor() { void this.store.loadCatalogue(); }

  readonly zones = computed(() => this.store.catalogue()?.zones ?? []);
  readonly fleets = computed(() => (this.store.game()?.fleets ?? []).filter(f => f.owner === this.store.game()?.playerNation));
  readonly shipCount = computed(() => this.fleets().reduce((n, f) => n + this.total(f), 0));
  readonly myPower = computed(() => this.fleets().reduce((n, f) => n + this.power(f), 0));
  readonly upkeep = computed(() => this.fleets().reduce((n, f) => n + f.groups.reduce((m, grp) => m + (this.design(grp)?.cost ?? 0) * grp.count * 0.004, 0), 0));
  readonly officers = computed(() => this.store.cast(this.store.game()?.playerNation ?? '').filter(c => c.role === 'admiral' || c.role === 'general' || c.role === 'chief_of_staff'));
  readonly yards = computed(() => {
    const g = this.store.game();
    return g ? Object.values(g.provinces).filter(p => p.owner === g.playerNation && (p.shipyard ?? 0) > 0) : [];
  });
  readonly designs = computed<ShipDesign[]>(() => {
    const g = this.store.game();
    return (g?.designs ?? []).filter(d => d.owner === '' || d.owner === g?.playerNation);
  });
  readonly slipways = computed(() => (this.store.game()?.projects ?? []).filter(p => p.kind === 'ship' && p.nation === this.store.game()?.playerNation));
  /** For each sea, the strongest navies present. */
  readonly seaControl = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    return this.zones().map(z => {
      const by = new Map<string, number>();
      for (const f of (g.fleets ?? []).filter(x => x.zone === z.id)) by.set(f.owner, (by.get(f.owner) ?? 0) + this.power(f));
      const top = [...by.entries()].map(([code, power]) => ({ code, power })).sort((a, b) => b.power - a.power).slice(0, 4);
      return { id: z.id, name: z.name, top };
    });
  });

  design(grp: ShipGroup) { return this.store.game()?.designs?.find(d => d.id === grp.designId); }
  total(f: Fleet) { return f.groups.reduce((n, x) => n + x.count, 0); }
  /** Rough control power, as the server reckons it. */
  power(f: Fleet) {
    return f.groups.reduce((n, grp) => {
      const d = this.design(grp);
      if (!d) return n;
      const k = grp.count * grp.health, aim = 1 + d.sensors * 0.08;
      return n + (d.attack * aim + d.air + d.antiAir * aim * 0.3 + d.antiSub * aim * 0.3 + d.defense * 0.2 + d.mines) * k;
    }, 0);
  }
  zoneName(id: string) { return this.zones().find(z => z.id === id)?.name ?? id; }
  sameSea(f: Fleet) { return this.fleets().filter(o => o.id !== f.id && o.zone === f.zone); }
  busy(province: string) { return this.slipways().filter(p => p.province === province).length; }
  toggle(id: string) { this.store.selectedFleet.set(this.store.selectedFleet() === id ? null : id); this.xClass.set(''); }
  mission(f: Fleet, m: string) { void this.store.command({ type: 'fleet_mission', army: f.id, text: m }); }
  move(f: Fleet, zone: string) { if (zone) void this.store.command({ type: 'move_fleet', army: f.id, text: zone }); }
  admiral(f: Fleet, id: string) { if (id) void this.store.command({ type: 'assign_admiral', army: f.id, text: id }); }
  refit(f: Fleet) { void this.store.command({ type: 'refit_fleet', army: f.id }); }
  rename(f: Fleet) { const n = prompt('New name for the fleet', f.name); if (n && n.trim()) void this.store.command({ type: 'rename_fleet', army: f.id, text: n.trim() }); }
  transfer(f: Fleet) { void this.store.command({ type: 'transfer_ships', army: f.id, text: this.xClass(), amount: this.xCount(), target: this.xTo() === 'new' ? '' : this.xTo() }); }
  scrap(f: Fleet) { if (confirm('Decommission these ships?')) void this.store.command({ type: 'scrap_ships', army: f.id, text: this.xClass(), amount: this.xCount() }); }
  build(province: string) { void this.store.command({ type: 'build_ship', province, text: this.buildDesign(), amount: this.buildCount() }); }
}
