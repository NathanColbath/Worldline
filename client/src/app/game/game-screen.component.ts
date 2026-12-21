import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { GameStore, fmtMoney } from '../game.store';
import { GOODS, MapMode, RESOURCE_ICONS } from '../models';
import { MapBase, MapBattle, MapChoke, MapFlow, MapHub, MapIcon, MapPin, MapRoute, MapShip, MapSite, WorldMapComponent } from '../map/world-map.component';
import { ShipDesignerComponent } from './ship-designer.component';
import { ChoiceCardComponent } from './choice-card.component';
import { YearReviewComponent } from './year-review.component';
import { AircraftDesignerComponent } from './aircraft-designer.component';
import { computeArmies, computeAttackArrows, computeFills, computeFronts, computeNationLabels, fitProjection, routeFor } from '../map/map-view';
import { SidePanelComponent } from './side-panel.component';
import { computeFlights, computeRoads, computeTowns, computeVoyages } from '../map/traffic';
import { ReportModalComponent } from './report-modal.component';
import { PlanPanelComponent } from './plan-panel.component';
import { BattleMapComponent } from './battle-map.component';
import { DateControlComponent } from './date-control.component';
import { EventCardComponent } from './event-card.component';
import { ActionsPanelComponent } from './actions-panel.component';
import { ArmyCardComponent } from './army-card.component';
import { TalksPanelComponent } from './talks-panel.component';
import { FlagComponent } from '../shared/flag.component';

@Component({
  selector: 'wl-game-screen',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [WorldMapComponent, SidePanelComponent, ReportModalComponent, PlanPanelComponent, BattleMapComponent,
    DateControlComponent, EventCardComponent, ActionsPanelComponent, ArmyCardComponent, TalksPanelComponent, ShipDesignerComponent, ChoiceCardComponent, YearReviewComponent, AircraftDesignerComponent, FlagComponent, FormsModule],
  template: `
    @if (store.game(); as g) {
      <header class="top">
        <button type="button" class="ghost" (click)="store.leave()" title="Back to menu">&#9776;</button>
        <wl-flag [svg]="store.player()?.flag" [alt]="(store.player()?.name ?? '') + ' flag'" style="--flag-w: 30px" />
        <strong class="nation">{{ store.player()?.name }}</strong>
        <span class="pill">{{ store.medieval() ? 'Wealth' : 'GDP' }} {{ money(store.player()?.gdp ?? 0) }}</span>
        <span class="pill">Treasury {{ money(store.player()?.treasury ?? 0) }}</span>
        <span class="pill" [class.bad]="(store.player()?.stability ?? 0) < 35">Stability {{ (store.player()?.stability ?? 0).toFixed(0) }}</span>
        <span class="spacer"></span>
        <div class="modes">
          @for (m of modes; track m.id) {
            <button type="button" [class.on]="store.mapMode() === m.id" (click)="store.mapMode.set(m.id)">{{ m.label }}</button>
          }
        </div>
        <button type="button" class="ghost talks-btn" title="Talks: speak to leaders, envoys and your own people" (click)="toggleTalks()">
          &#128172; Talks @if (store.unreadTalks() + store.pendingDeals()) { <b>{{ store.unreadTalks() + store.pendingDeals() }}</b> }
        </button>
        <button type="button" class="ghost" title="Month in review (the Gazette)" (click)="store.openGazette()" [disabled]="!g.history.length">&#128240;</button>
        <button type="button" class="ghost" title="Settings: API keys and models" (click)="store.settingsOpen.set(true)">&#9881;</button>
      </header>

      <main [style.--side-w.px]="store.sideWidth()">
        <div class="resizer" [style.right.px]="store.sideWidth() - 3" (pointerdown)="resizeSide($event)" title="Drag to resize the panel"></div>
        <div class="map-wrap">
          @if (store.map(); as map) {
            <wl-world-map #worldMap [data]="map" [fills]="view().fills" [patterns]="view().patterns" [labels]="labels()"
                          [markers]="armies().markers" [routes]="routes()" [pins]="pins()" (pinClick)="openPin($event)"
                          [battles]="battles()" (battleClick)="openBattle($event)" [fronts]="fronts()" [attacks]="attacks()" [flows]="flows()" [chokes]="chokes()" [ships]="ships()" [sites]="sites()" [icons]="icons()" [hubs]="hubs()" [bases]="bases()" [towns]="towns()" [roads]="roads()" [movers]="movers()" (fleetClick)="onFleet($event)"
                          [selectedProvince]="store.selectedProvince()" [highlightNation]="store.selectedNation()"
                          [targeting]="!!store.selectedArmy() || store.planning()"
                          (provinceClick)="store.selectProvince($event)" (markerClick)="onArmy($event)" (hover)="hovered.set($event)" />
          }

          @if (store.talkOpen() !== null) {
            <wl-talks-panel class="actions" />
          } @else if (store.actionsOpen()) {
            <wl-actions-panel class="actions" />
          } @else {
            <button type="button" class="actions-tab" (click)="store.actionsOpen.set(true)">
              Actions @if (store.orders().length) { <b>{{ store.orders().length }}</b> }
            </button>
          }

          <wl-date-control class="clock" />
          @if (store.planning()) { <wl-plan-panel class="planner" /> }
          @else if (store.inspectedArmy()) { <wl-army-card class="planner" /> }
          @if (store.mapMode() === 'war') {
            <div class="legend"><span><i style="background:#3f74c9"></i>Your side</span><span><i style="background:#c4473c"></i>Enemies</span>
              <span><i style="background:#ff4a3a; height:3px"></i>Your fronts</span><span><i style="background:#f0a040; height:3px"></i>Other fronts</span></div>
          }
          @if (store.mapMode() === 'trade') {
            <div class="legend right"><span>Main good:</span>@for (gd of goods; track gd.id) { <span><i [style.background]="gd.color" style="height:3px"></i>{{ gd.name }}</span> }
              <span><i style="background:#4fd08a; transform: rotate(45deg); width: 8px; height: 8px"></i>Strait</span></div>
          }
          @if (store.mapMode() === 'resources') {
            <div class="legend right">@for (r of resourceLegend; track r.id) { <span>{{ r.icon }} {{ r.name }}</span> }<span class="muted">Zoom in for icons</span></div>
          }
          @if (store.mapMode() === 'supply') {
            <div class="legend right"><span><i style="background:#48a062"></i>Full supply</span><span><i style="background:#c8a850"></i>Strained</span>
              <span><i style="background:#963c34"></i>Thin</span><span><i style="background:#5a3030"></i>Out of reach</span>
              <span class="muted">Depots (Province tab) extend your reach</span></div>
          }
          @if (store.pendingChoice() && !store.turning()) { <wl-choice-card class="decision" /> }
          @else if (store.currentEvent()) { <wl-event-card class="card" /> }

          @if (store.selectedArmy()) {
            <div class="banner">Click a destination for {{ armyName() }} &middot; <button type="button" class="link" (click)="store.selectedArmy.set(null)">cancel</button></div>
          }
          @if (hoverText() && !store.currentEvent()) { <div class="hover">{{ hoverText() }}</div> }
          @if (store.toast()) { <div class="toast">{{ store.toast() }}</div> }
          @if (store.error()) {
            <div class="error">{{ store.error() }}
              @if (store.error()!.includes('Settings')) { <button type="button" class="link" (click)="store.settingsOpen.set(true)">open settings</button> &middot; }
              <button type="button" class="link" (click)="store.error.set(null)">dismiss</button></div>
          }
        </div>
        <wl-side-panel class="side" />
      </main>

      @if (store.gazette(); as r) { <wl-report-modal [report]="r" /> }
      @if (store.designerOpen()) { <wl-ship-designer /> }
      @if (store.aircraftDesignerOpen()) { <wl-aircraft-designer /> }
      @if (store.yearReview() !== null) { <wl-year-review /> }
      @if (store.openBattle(); as b) { <wl-battle-map [b]="b" (closed)="store.openBattle.set(null)" /> }
    }
  `,
  styles: `
    :host { display: grid; grid-template-rows: auto 1fr; height: 100vh; }
    .top { display: flex; align-items: center; gap: 10px; padding: 6px 12px; background: #0b111d; border-bottom: 1px solid #1f2b44; }
    .nation { font-family: Georgia, serif; font-size: 18px; }
    .swatch { width: 16px; height: 16px; border-radius: 4px; }
    .pill { font-size: 12px; padding: 3px 9px; border-radius: 12px; background: #1b263b; font-variant-numeric: tabular-nums; }
    .pill.bad { background: #5a2027; }
    .spacer { flex: 1; }
    .modes { display: flex; gap: 2px; background: #1b263b; border-radius: 8px; padding: 2px; }
    .modes button { background: none !important; border: none !important; color: #9aa6bd !important; padding: 5px 10px !important; border-radius: 6px !important; font-size: 12px; }
    .modes button.on { background: #2c3d5e !important; color: #fff !important; }
    .talks-btn b { background: #d9b45b; color: #12100b; border-radius: 10px; padding: 0 6px; font-size: 11px; margin-left: 4px; }
    .ghost { background: none; border: 1px solid #26344f; color: #e0e1dd; border-radius: 6px; padding: 4px 10px; cursor: pointer; }
    main { display: grid; grid-template-columns: 1fr var(--side-w, 380px); min-height: 0; position: relative; }
    .resizer { position: absolute; top: 0; bottom: 0; width: 6px; cursor: ew-resize; z-index: 9; touch-action: none; }
    .resizer:hover, .resizer:active { background: rgba(217, 180, 91, 0.45); }
    .map-wrap { position: relative; min-height: 0; overflow: hidden; }
    wl-world-map { position: absolute; inset: 0; }
    .side { min-height: 0; }
    .actions { position: absolute; left: 12px; top: 12px; bottom: 12px; z-index: 4; }
    .actions-tab { position: absolute; left: 12px; bottom: 12px; z-index: 4; display: flex; gap: 8px; align-items: center; }
    .actions-tab b { background: #d9b45b; color: #12100b; border-radius: 10px; padding: 0 7px; font-size: 12px; }
    .clock { position: absolute; right: 12px; top: 12px; z-index: 5; }
    .planner { position: absolute; right: 12px; top: 104px; z-index: 5; }
    .decision { position: absolute; left: 50%; top: 50%; transform: translate(-50%, -50%); z-index: 8; }
    .card { position: absolute; left: 50%; bottom: 16px; transform: translateX(-50%); z-index: 6; }
    .banner { position: absolute; top: 12px; left: 50%; transform: translateX(-50%); background: #3b2f12; border: 1px solid #d9b45b; padding: 6px 14px; border-radius: 8px; font-size: 13px; z-index: 5; }
    .hover { position: absolute; left: 50%; top: 12px; transform: translateX(-50%); background: rgba(15, 23, 38, 0.9); padding: 5px 10px; border-radius: 6px; font-size: 13px; pointer-events: none; }
    .toast { position: absolute; left: 50%; top: 52px; transform: translateX(-50%); background: #1f3b2c; border: 1px solid #3fa66b; padding: 8px 14px; border-radius: 8px; font-size: 13px; z-index: 7; }
    .error { position: absolute; left: 50%; top: 52px; transform: translateX(-50%); background: #3a1a1f; border: 1px solid #a04048; color: #ffd0d0; padding: 8px 14px; border-radius: 8px; font-size: 13px; z-index: 7; max-width: 70%; }
    .link { background: none; border: none; color: #8fb6ff; cursor: pointer; padding: 0; text-decoration: underline; }
    .legend { position: absolute; left: 50%; bottom: 14px; transform: translateX(-50%); display: flex; gap: 12px; background: rgba(13,20,34,0.9);
      padding: 6px 12px; border-radius: 10px; font-size: 12px; z-index: 3; }
    .legend span { display: flex; align-items: center; gap: 5px; } .legend .muted { color: #8994a9; }
    .legend { flex-wrap: wrap; max-width: 70%; justify-content: center; }
    .legend.right { left: auto; right: 60px; transform: none; max-width: 52%; } .legend i { width: 14px; height: 10px; border-radius: 2px; display: inline-block; }
    @media (max-width: 1100px) { .actions { width: 300px; } }
    @media (max-width: 900px) {
      .resizer { display: none; }
      main { grid-template-columns: 1fr; grid-template-rows: 60vh auto; overflow-y: auto; }
      .modes, .pill { display: none; }
      .actions { top: auto; height: 50%; }
    }
  `,
})
export class GameScreenComponent {
  readonly store = inject(GameStore);
  readonly hovered = signal<string | null>(null);
  private readonly worldMap = viewChild<WorldMapComponent>('worldMap');
  readonly modes: { id: MapMode; label: string }[] = [
    { id: 'political', label: 'Political' }, { id: 'war', label: 'War' }, { id: 'diplomacy', label: 'Diplomacy' }, { id: 'economy', label: 'Economy' },
    { id: 'trade', label: 'Trade' }, { id: 'supply', label: 'Supply' }, { id: 'resources', label: 'Resources' },
    { id: 'unrest', label: 'Unrest' }, { id: 'terrain', label: 'Terrain' },
  ];
  money = fmtMoney;
  readonly goods = GOODS;
  readonly resourceLegend = Object.entries(RESOURCE_ICONS).map(([id, icon]) => ({ id, icon, name: id.replace('_', ' ') }));

  /** Places sea zones on the map using the projection fitted from province coordinates. */
  private readonly project = computed(() => {
    const g = this.store.game(), map = this.store.map();
    if (!g || !map) return null;
    return fitProjection(map.provinces.filter(p => g.provinces[p.id]).map(p => ({ x: p.x, y: p.y, lon: g.provinces[p.id].lon, lat: g.provinces[p.id].lat })));
  });
  /** Fleets: yours and your allies', your enemies', and in War mode everyone at war. Grouped per nation and sea. */
  readonly ships = computed<MapShip[]>(() => {
    const g = this.store.game(), proj = this.project(), zones = this.store.catalogue()?.zones;
    if (!g?.fleets || !proj || !zones) return [];
    const me = g.playerNation;
    const war = this.store.mapMode() === 'war';
    const groups = new Map<string, MapShip>();
    const perZone = new Map<string, number>();
    for (const f of g.fleets) {
      const side = f.owner === me ? 'self' : this.store.allied(me, f.owner) ? 'ally' : this.store.atWar(me, f.owner) ? 'enemy' : 'other';
      const atWar = g.wars.some(w => w.attackers.includes(f.owner) || w.defenders.includes(f.owner));
      if (side === 'other' && !(war && atWar)) continue;
      if (side === 'ally' && !war && this.store.mapMode() !== 'political') continue;
      const key = f.owner + '|' + f.zone;
      const count = f.groups.reduce((s, x) => s + x.count, 0);
      const existing = groups.get(key);
      if (existing) { existing.count += count; continue; }
      const z = zones.find(x => x.id === f.zone);
      if (!z) continue;
      const slot = perZone.get(f.zone) ?? 0; perZone.set(f.zone, slot + 1);
      const p = proj(z.lon + (slot % 3) * 6 - 6, z.lat - Math.floor(slot / 3) * 5 + (slot ? 2 : 0));
      groups.set(key, { id: f.id, x: p.x, y: p.y, side, label: f.owner === me ? f.name.replace(' Fleet', '') : this.store.nationName(f.owner), count });
    }
    return [...groups.values()];
  });
  readonly sites = computed<MapSite[]>(() => {
    const g = this.store.game(), map = this.store.map();
    if (!g?.projects || !map) return [];
    const pos = new Map(map.provinces.map(p => [p.id, p]));
    const glyph = (k: string, good: string) => k === 'ship' ? '\u2693' : k === 'fort' ? '\u{1F3F0}' : k === 'depot' ? '\u{1F4E6}' : k === 'shipyard' ? '\u2693'
      : good ? (GOODS.find(x => x.id === good)?.icon ?? '\u{1F3D7}') : '\u{1F3D7}';
    const seen = new Set<string>();
    return g.projects.filter(pr => { const k = pr.province + pr.nation; if (seen.has(k)) return false; seen.add(k); return true; })
      .map(pr => { const p = pos.get(pr.province); return p ? { id: pr.id, x: p.x, y: p.y, progress: pr.progress / pr.months, glyph: glyph(pr.kind, pr.good), mine: pr.nation === g.playerNation } : null; })
      .filter((x): x is MapSite => !!x);
  });
  readonly icons = computed<MapIcon[]>(() => {
    const g = this.store.game(), map = this.store.map();
    if (!g || !map || this.store.mapMode() !== 'resources') return [];
    return map.provinces.map(p => ({ p, r: g.provinces[p.id]?.resource })).filter(x => x.r && x.r !== 'none' && RESOURCE_ICONS[x.r])
      .map(x => ({ x: x.p.x, y: x.p.y, glyph: RESOURCE_ICONS[x.r!] }));
  });
  /** The world's economic centres (top provinces by output), plus ports and airbases of you and your allies (and enemies in War mode). */
  readonly hubs = computed<MapHub[]>(() => {
    const g = this.store.game(), map = this.store.map();
    const mode = this.store.mapMode();
    if (!g || !map || !['political', 'economy', 'trade', 'war', 'supply'].includes(mode)) return [];
    const pos = new Map(map.provinces.map(p => [p.id, p]));
    const me = g.playerNation;
    const provinces = Object.values(g.provinces);
    const ranked = [...provinces].sort((a, b) => b.gdp - a.gdp);
    const top = ranked[0]?.gdp ?? 1;
    const out: MapHub[] = [];
    const fmt = (v: number) => fmtMoney(v);
    const short = (name: string) => name.split(' ')[0].split(',')[0].split('(')[0];
    const hubs = new Set([...ranked.slice(0, mode === 'economy' ? 120 : 60), ...ranked.filter(p => p.owner === me).slice(0, 4)]);
    for (const p of hubs) {
      const m = pos.get(p.id);
      if (m) out.push({ x: m.x, y: m.y, kind: 'hub', size: Math.sqrt(p.gdp / top), label: short(p.name) + ' ' + fmt(p.gdp), mine: p.owner === me });
    }
    const show = (owner: string) => owner === me || this.store.allied(me, owner) || (mode === 'war' && this.store.atWar(me, owner));
    for (const p of provinces) {
      const m = pos.get(p.id);
      if (!m || !show(p.controller)) continue;
      if ((p.shipyard ?? 0) > 0) out.push({ x: m.x, y: m.y, kind: 'port', size: p.shipyard ?? 1, label: '', mine: p.controller === me });
      if ((p.airbase ?? 0) > 0) out.push({ x: m.x, y: m.y, kind: 'airbase', size: p.airbase ?? 1, label: '', mine: p.controller === me });
      if (mode === 'economy' && p.industry >= 7) out.push({ x: m.x, y: m.y, kind: 'industry', size: 1, label: '', mine: p.controller === me });
    }
    return out;
  });

  onFleet(id: string) {
    const g = this.store.game();
    const f = g?.fleets?.find(x => x.id === id);
    if (!f) return;
    if (f.owner === g!.playerNation) { this.store.selectedFleet.set(id); this.store.openMilitary('navy'); }
    else this.store.selectNation(f.owner);
  }

  /** Military bases abroad, in the owner's colour. */
  readonly bases = computed<MapBase[]>(() => {
    const g = this.store.game(), map = this.store.map();
    if (!g?.bases?.length || !map || this.store.mapMode() === 'terrain') return [];
    const pos = new Map(map.provinces.map(p => [p.id, p]));
    const kinds: Record<string, string> = { naval: 'naval base', air: 'air base', land: 'base' };
    return g.bases.filter(b => b.status === 'active').map(b => {
      const p = pos.get(b.province), o = g.nations[b.owner];
      return p && o ? { x: p.x, y: p.y, color: o.color, label: `${o.name} ${kinds[b.kind] ?? 'base'}`, kind: b.kind, mine: b.owner === g.playerNation } : null;
    }).filter((x): x is MapBase => !!x);
  });

  /** Modern map detail: towns, roads and rail, and live air and sea traffic that follows wars, sanctions and trade. */
  readonly towns = computed(() => { const map = this.store.map(); return map && !this.store.medieval() ? computeTowns(map) : []; });
  readonly roads = computed(() => {
    const g = this.store.game(), map = this.store.map();
    return g && map && !this.store.medieval() ? computeRoads(g, map) : [];
  });
  readonly movers = computed(() => {
    const g = this.store.game();
    if (!g || this.store.medieval()) return [];
    return [...computeVoyages(g), ...computeFlights(g)];
  });

  /** Trade mode: the biggest flows as arcs between capitals, coloured by their main good. */
  readonly flows = computed<MapFlow[]>(() => {
    const g = this.store.game(), map = this.store.map();
    if (!g?.market || !map || this.store.mapMode() !== 'trade') return [];
    const pos = new Map(map.provinces.map(p => [p.id, p]));
    const where = (code: string) => { const c = g.nations[code]?.capitalProvince; return c ? pos.get(c) : undefined; };
    const all = g.market.flows;
    const top = all[0]?.value ?? 1;
    const focus = this.store.selectedNation();
    // A selected foreign nation shows its own flows; otherwise the world's 40 biggest plus your own.
    const list = focus && focus !== g.playerNation
      ? all.filter(f => f.from === focus || f.to === focus)
      : [...all.slice(0, 40), ...all.slice(40).filter(f => f.from === g.playerNation || f.to === g.playerNation)];
    return list.map(f => {
      const a = where(f.from), b = where(f.to);
      if (!a || !b) return null;
      return { x1: a.x, y1: a.y, x2: b.x, y2: b.y, color: GOODS.find(x => x.id === f.good)?.color ?? '#ccc', width: 1 + 6 * Math.sqrt(f.value / top) };
    }).filter((f): f is MapFlow => !!f);
  });
  readonly chokes = computed<MapChoke[]>(() => {
    const g = this.store.game(), map = this.store.map();
    const mode = this.store.mapMode();
    if (!g?.market || !map) return [];
    const pos = new Map(map.provinces.map(p => [p.id, p]));
    return g.market.chokepoints
      .filter(c => mode === 'trade' || c.status !== 'open')
      .map(c => { const p = pos.get(c.province); return p ? { id: c.id, x: p.x, y: p.y, name: c.name, status: c.status } : null; })
      .filter((c): c is MapChoke => !!c);
  });

  constructor() {
    void this.store.loadCatalogue();
    // Fly the map to each timeline moment as the player steps through the month.
    effect(() => {
      const e = this.store.currentEvent();
      const map = untracked(() => this.store.map());
      if (!e?.province || !map) return;
      const p = map.provinces.find(x => x.id === e.province);
      if (!p) return;
      untracked(() => {
        this.worldMap()?.focus(p.x, p.y, e.kind === 'battle' ? 6 : 4.5);
        this.store.selectedProvince.set(e.province);
      });
    });
  }

  /** Pins for this month's timeline moments; the current one pulses. */
  readonly pins = computed<MapPin[]>(() => {
    const map = this.store.map();
    if (!map) return [];
    const pos = new Map(map.provinces.map(p => [p.id, p]));
    const cur = this.store.currentEvent()?.id;
    return this.store.timeline()
      .filter(t => t.province && t.kind !== 'battle' && t.kind !== 'summary')
      .map(t => ({ t, p: pos.get(t.province!) }))
      .filter(x => !!x.p)
      .map(({ t, p }) => ({ id: t.id, x: p!.x, y: p!.y, kind: t.kind === 'yours' ? 'political' : t.kind, title: t.title, fresh: t.id === cur }));
  });

  openPin(id: string) {
    const i = this.store.timeline().findIndex(t => t.id === id);
    if (i >= 0) this.store.cursor.set(i);
  }

  /** Marching routes of our armies plus the route preview of an operation being planned. */
  readonly routes = computed<MapRoute[]>(() => {
    const g = this.store.game(), map = this.store.map(), plan = this.store.plan();
    const base = this.armies().routes;
    if (!g || !map || !plan) return base;
    const pos = new Map(map.provinces.map(p => [p.id, p]));
    const planned = plan.armies.filter(a => a.reachable).map(a => {
      const army = g.armies.find(x => x.id === a.id);
      return army ? routeFor(g, pos, army.province, a.path, 'plan-' + a.id, 'plan') : null;
    }).filter((r): r is MapRoute => !!r);
    return [...base.filter(r => !plan.armies.some(a => a.id === r.id)), ...planned];
  });

  /** Battles of the last month, as clickable markers. */
  readonly battles = computed<MapBattle[]>(() => {
    const g = this.store.game(), map = this.store.map();
    const last = g?.history[g.history.length - 1];
    if (!g || !map || !last) return [];
    const pos = new Map(map.provinces.map(p => [p.id, p]));
    return (last.battleRecords ?? []).map(b => {
      const p = pos.get(b.province);
      return p ? { id: b.id, x: p.x, y: p.y, attackerWon: b.attackerWon, title: `Battle of ${p.n}` } : null;
    }).filter((b): b is MapBattle => !!b);
  });

  openBattle(id: string) {
    const i = this.store.timeline().findIndex(t => t.id === id);
    if (i >= 0) { this.store.cursor.set(i); return; }
    const g = this.store.game();
    const b = g?.history[g.history.length - 1]?.battleRecords?.find(x => x.id === id);
    if (b) this.store.openBattle.set(b);
  }

  readonly view = computed(() => {
    const g = this.store.game();
    if (!g) return { fills: {}, patterns: [] };
    const me = g.playerNation;
    return computeFills(g, this.store.mapMode(), (a, b) => this.store.opinion(a, b),
      code => code === me ? 'self' : this.store.atWar(me, code) ? 'enemy' : this.store.allied(me, code) ? 'ally' : 'other');
  });
  readonly labels = computed(() => {
    const g = this.store.game(), map = this.store.map();
    if (!g || !map) return [];
    const names = Object.fromEntries(Object.values(g.nations).map(n => [n.code, n.name]));
    const capitals = Object.fromEntries(Object.values(g.nations).map(n => [n.code, n.capitalProvince]));
    const known = g.era === 'medieval' ? new Set(g.nations[g.playerNation]?.realm?.known ?? []) : null;
    const owner = (id: string) => { const p = g.provinces[id]; return !p || (known && p.region && !known.has(p.region)) ? '' : p.owner; };
    return computeNationLabels(map, owner, names, capitals, id => g.provinces[id]?.neighbors ?? []);
  });
  readonly armies = computed(() => {
    const g = this.store.game(), map = this.store.map();
    return g && map ? computeArmies(g, map, this.store.selectedArmy(), this.store.selectedNation()) : { markers: [], routes: [] };
  });
  readonly hoverText = computed(() => {
    const g = this.store.game(), id = this.hovered();
    const p = g && id ? g.provinces[id] : null;
    if (!p) return '';
    const occ = p.controller !== p.owner ? ` (occupied by ${this.store.nationName(p.controller)})` : '';
    return `${p.name} \u2014 ${this.store.nationName(p.owner)}${occ} \u00b7 unrest ${p.unrest.toFixed(0)}`;
  });
  /** Front lines: always for your own wars, every war in War mode. */
  readonly fronts = computed(() => {
    const g = this.store.game(), map = this.store.map();
    if (!g || !map || !g.wars.length) return [];
    const all = computeFronts(g, map, (a, b) => this.store.atWar(a, b));
    return this.store.mapMode() === 'war' ? all : all.filter(f => f.color === '#ff4a3a');
  });
  readonly attacks = computed(() => {
    const g = this.store.game(), map = this.store.map();
    if (!g || !map || !g.wars.length) return [];
    return computeAttackArrows(g, map, this.store.mapMode() !== 'war', (a, b) => this.store.atWar(a, b), (a, b) => this.store.allied(a, b));
  });

  readonly armyName = computed(() => this.store.myArmies().find(a => a.id === this.store.selectedArmy())?.name ?? 'army');

  /** Drag the side panel's left edge; the width is remembered. */
  resizeSide(e: PointerEvent) {
    e.preventDefault();
    const startX = e.clientX, startW = this.store.sideWidth();
    const move = (ev: PointerEvent) => this.store.sideWidth.set(Math.round(Math.min(Math.max(320, startW + startX - ev.clientX), window.innerWidth - 420)));
    const up = () => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', up);
      localStorage.setItem('wl.sideWidth', String(this.store.sideWidth()));
    };
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', up);
  }

  toggleTalks() {
    if (this.store.talkOpen() !== null) { this.store.talkOpen.set(null); return; }
    const first = this.store.conversations().find(c => c.unread) ?? this.store.conversations()[0];
    if (first) this.store.openConversation(first.id); else this.store.talkOpen.set('');
  }

  onArmy(id: string) {
    const g = this.store.game();
    const army = g?.armies.find(a => a.id === id);
    if (!g || !army) return;
    if (this.store.selectedArmy() && army.owner !== g.playerNation) { this.store.selectProvince(army.province); return; }
    this.store.inspectedArmy.set(this.store.inspectedArmy() === id ? null : id);
  }
}
