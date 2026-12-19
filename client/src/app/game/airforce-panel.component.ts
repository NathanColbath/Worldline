import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { GameStore, fmtMoney } from '../game.store';
import { Squadron } from '../models';
import { AircraftSilhouetteComponent } from '../shared/aircraft-silhouette.component';

const MISSIONS = [
  { id: 'air_superiority', label: 'Air superiority', help: 'Hunt enemy fighters: wins the air war.' },
  { id: 'patrol', label: 'Patrol', help: 'Defend our skies; counts toward the air war.' },
  { id: 'strike', label: 'Strike', help: 'Available for strikes on targets within range.' },
  { id: 'support', label: 'Close support', help: 'Back our troops in battle; also flies strikes.' },
  { id: 'reserve', label: 'Reserve', help: 'Rest, repair and replace losses faster.' },
];

/** Squadrons, airbases and aircraft types. */
@Component({
  selector: 'wl-airforce-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, AircraftSilhouetteComponent],
  template: `
    @if (store.player(); as me) {
      <div class="sum">
        <div><span>Squadrons</span><b>{{ squadrons().length }}</b></div>
        <div><span>Aircraft</span><b>{{ aircraft() }}</b></div>
        <div><span>Air war</span><b [class.good]="(me.air?.edge ?? 1) > 1.02" [class.bad]="(me.air?.edge ?? 1) < 0.98">{{ edge(me.air?.edge ?? 1) }}</b></div>
        <div><span>Kills / losses</span><b>{{ kills() }} / {{ losses() }}</b></div>
      </div>

      @for (base of byBase(); track base.id) {
        <h3>{{ base.name }} <span class="lvl">airbase {{ base.level }}</span></h3>
        @for (s of base.squadrons; track s.id) {
          <div class="sq">
            <wl-aircraft class="pic" [frame]="frameOf(s)" [modules]="modulesOf(s)" />
            <div class="info">
              <strong>{{ s.name }}</strong>
              <span class="muted">{{ store.aircraftName(s.designId) }} \u00b7 {{ s.aircraft }}/{{ size(s) }} aircraft \u00b7 exp {{ s.experience | number: '1.0-0' }} \u00b7 {{ s.kills }} kills, {{ s.losses }} lost</span>
              <div class="ready"><i [style.width.%]="s.readiness * 100" [class.low]="s.readiness < 0.5"></i></div>
              <div class="ctl">
                <select [value]="s.mission" (change)="mission(s, $any($event.target).value)">
                  @for (m of missions; track m.id) { <option [value]="m.id" [title]="m.help" [selected]="m.id === s.mission">{{ m.label }}</option> }
                </select>
                <select (change)="rebase(s, $any($event.target).value); $any($event.target).value = ''">
                  <option value="">Rebase\u2026</option>
                  @for (b of bases(); track b.id) { @if (b.id !== s.base) { <option [value]="b.id">{{ b.name }} (lvl {{ b.airbase }})</option> } }
                </select>
                <button type="button" class="tiny" (click)="disband(s)" title="Stand down">\u2715</button>
              </div>
            </div>
          </div>
        }
      } @empty { <p class="muted small">No squadrons. Build an airbase (Province tab) and order one below.</p> }

      <h3>Order a squadron</h3>
      <div class="order">
        <select [value]="design()" (change)="design.set($any($event.target).value)">
          @for (d of designs(); track d.id) { <option [value]="d.id" [selected]="d.id === design()">{{ d.name }} ({{ money(d.cost) }}, {{ d.months }} mo, base {{ d.base }})</option> }
        </select>
        <select [value]="base()" (change)="base.set($any($event.target).value)">
          @for (b of bases(); track b.id) { <option [value]="b.id">{{ b.name }} (lvl {{ b.airbase }})</option> }
        </select>
        <button type="button" (click)="order()" [disabled]="store.busy() || !base()">Order</button>
      </div>
      @if (deliveries().length) { <p class="muted small">Forming: @for (p of deliveries(); track p.id) { <span>{{ p.label }} at {{ store.provinceName(p.province) }} ({{ p.months - p.progress }} mo). </span> }</p> }

      <h3>Aircraft types <button type="button" class="tiny" (click)="store.aircraftDesignerOpen.set(true)">+ Design an aircraft</button></h3>
      @for (d of designs(); track d.id) {
        <div class="type">
          <wl-aircraft [frame]="d.frame" [modules]="d.modules" />
          <div class="tinfo">
            <strong>{{ d.name }}</strong>@if (d.owner) { <span class="own">yours</span> }
            <span class="muted small">{{ money(d.cost) }} per squadron of {{ d.size }} \u00b7 range {{ d.range | number: '1.0-0' }} km \u00b7 base {{ d.base }}</span>
            <span class="small">Air {{ d.air | number: '1.0-1' }} \u00b7 Ground {{ d.ground | number: '1.0-1' }} \u00b7 Survival {{ d.survival | number: '1.0-1' }}{{ d.stealth ? ' \u00b7 Stealth ' + d.stealth : '' }}</span>
            @if (d.owner) { <button type="button" class="tiny" (click)="store.deleteAircraft(d.id)">Delete</button> }
          </div>
        </div>
      }
    }
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #9aa6bd; margin: 14px 0 6px; display: flex; align-items: center; gap: 8px; }
    .lvl { font-size: 10px; color: #7d889e; letter-spacing: 0.04em; text-transform: none; }
    .sum { display: grid; grid-template-columns: repeat(4, 1fr); gap: 5px; }
    .sum div { background: #16213a; border-radius: 8px; padding: 5px 7px; display: flex; flex-direction: column; }
    .sum span { font-size: 9.5px; color: #7d889e; text-transform: uppercase; letter-spacing: 0.05em; } .sum b { font-size: 14px; }
    .good { color: #8fdca8; } .bad { color: #ef8a7a; }
    .sq { display: grid; grid-template-columns: 64px 1fr; gap: 8px; align-items: center; padding: 5px 0; border-top: 1px solid #1d2840; }
    .info { display: flex; flex-direction: column; gap: 3px; min-width: 0; } .info strong { font-size: 12.5px; } .info .muted { font-size: 11px; }
    .ready { height: 5px; background: #1d2a44; border-radius: 3px; overflow: hidden; } .ready i { display: block; height: 100%; background: #3fa66b; } .ready i.low { background: #c8453b; }
    .ctl { display: flex; gap: 4px; } .ctl select { flex: 1; min-width: 0; font-size: 11.5px; }
    .order { display: flex; gap: 4px; } .order select { flex: 1; min-width: 0; font-size: 12px; }
    .type { display: grid; grid-template-columns: 80px 1fr; gap: 8px; align-items: center; padding: 4px 0; border-top: 1px solid #1d2840; }
    .tinfo { display: flex; flex-direction: column; gap: 1px; } .tinfo strong { font-size: 12.5px; }
    .own { font-size: 10px; background: #2a2412; color: #e6c779; padding: 0 6px; border-radius: 8px; width: fit-content; }
    .tiny { font-size: 11px; padding: 2px 8px !important; width: fit-content; text-transform: none; letter-spacing: 0; }
    .muted { color: #8994a9; } .small { font-size: 11px; }
  `,
})
export class AirForcePanelComponent {
  readonly store = inject(GameStore);
  readonly money = fmtMoney;
  readonly missions = MISSIONS;
  readonly design = signal('A-MULTI');
  readonly base = signal('');

  readonly squadrons = computed(() => (this.store.game()?.squadrons ?? []).filter(s => s.owner === this.store.game()?.playerNation));
  readonly aircraft = computed(() => this.squadrons().reduce((n, s) => n + s.aircraft, 0));
  readonly kills = computed(() => this.squadrons().reduce((n, s) => n + s.kills, 0));
  readonly losses = computed(() => this.squadrons().reduce((n, s) => n + s.losses, 0));
  readonly designs = computed(() => (this.store.game()?.aircraftDesigns ?? []).filter(d => d.owner === '' || d.owner === this.store.game()?.playerNation));
  readonly bases = computed(() => {
    const g = this.store.game();
    return g ? Object.values(g.provinces).filter(p => p.controller === g.playerNation && (p.airbase ?? 0) > 0).sort((a, b) => (b.airbase ?? 0) - (a.airbase ?? 0)) : [];
  });
  readonly byBase = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    const map = new Map<string, Squadron[]>();
    for (const s of this.squadrons()) map.set(s.base, [...(map.get(s.base) ?? []), s]);
    return [...map.entries()].map(([id, squadrons]) => ({ id, name: g.provinces[id]?.name ?? id, level: g.provinces[id]?.airbase ?? 0, squadrons }));
  });
  readonly deliveries = computed(() => (this.store.game()?.projects ?? []).filter(p => p.kind === 'squadron' && p.nation === this.store.game()?.playerNation));

  private designOf(s: Squadron) { return this.store.game()?.aircraftDesigns?.find(d => d.id === s.designId); }
  frameOf(s: Squadron) { return this.designOf(s)?.frame ?? 'multirole'; }
  modulesOf(s: Squadron) { return this.designOf(s)?.modules ?? []; }
  size(s: Squadron) { return this.designOf(s)?.size ?? s.aircraft; }
  edge(e: number) { return e === 1 ? 'even' : `${e > 1 ? '+' : ''}${((e - 1) * 100).toFixed(0)}%`; }
  mission(s: Squadron, m: string) { void this.store.command({ type: 'squadron_mission', army: s.id, text: m }); }
  rebase(s: Squadron, province: string) { if (province) void this.store.command({ type: 'rebase_squadron', army: s.id, province }); }
  disband(s: Squadron) { if (confirm(`Stand down ${s.name}?`)) void this.store.command({ type: 'disband_squadron', army: s.id }); }
  order() { void this.store.command({ type: 'build_squadron', province: this.base() || this.bases()[0]?.id, text: this.design() }); }
}
