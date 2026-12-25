import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiService, errorText } from '../api.service';
import { GameStore, fmtMoney, fmtPop, fmtTroops, setMoneyEra } from '../game.store';
import { SavedGame, Scenario } from '../models';
import { WorldMapComponent } from '../map/world-map.component';
import { computeNationLabels } from '../map/map-view';

@Component({
  selector: 'wl-start-screen',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [WorldMapComponent, FormsModule],
  template: `
    <div class="layout">
      @if (store.map(); as map) {
        <wl-world-map class="map" [data]="map" [fills]="fills()" [labels]="labels()"
                      [highlightNation]="picked()" (provinceClick)="pickProvince($event)" (hover)="hovered.set($event)" />
      }
      <aside class="card">
        <header>
          <div class="brand"><h1>Worldline</h1>
            <button type="button" class="gear" title="Settings: API keys and models" (click)="store.settingsOpen.set(true)">⚙ Settings</button>
          </div>
          <p class="tag">Rewrite the world, one month at a time.</p>
        </header>

        @if (error()) { <p class="error">{{ error() }}</p> }

        @if (scenarios().length > 1) {
          <h2 class="pick">Choose an era</h2>
          <nav class="eras">
            @for (x of scenarios(); track x.id) {
              <button type="button" [class.on]="x.id === scenario()?.id" (click)="choose(x)">
                <strong>{{ x.startYear }}</strong><span>{{ x.name || (x.era === 'medieval' ? 'The Age of Kings' : 'The modern world') }}</span>
              </button>
            }
          </nav>
        }

        @if (scenario(); as s) {
          <section>
            <h2>{{ s.name }} · {{ s.startYear }}</h2>
            <p class="muted">{{ s.description }} Click a {{ s.era === 'medieval' ? 'realm' : 'country' }} on the map or search below.</p>
            <input class="search" type="search" [placeholder]="s.era === 'medieval' ? 'Search realms…' : 'Search nations…'" [ngModel]="query()" (ngModelChange)="query.set($event)" />
            @if (query()) {
              <ul class="results">
                @for (n of results(); track n.code) {
                  <li><button type="button" (click)="picked.set(n.code); query.set('')">
                    <span class="swatch" [style.background]="n.color"></span>{{ n.name }}
                  </button></li>
                }
              </ul>
            }
          </section>

          @if (pickedNation(); as n) {
            <section class="nation">
              <div class="title"><span class="swatch big" [style.background]="n.color"></span><h3>{{ n.name }}</h3></div>
              <p class="muted">{{ words(n.government) }}{{ n.religion ? ' · ' + words(n.religion) : '' }}{{ n.overlord ? ' · vassal of ' + (nameOf(n.overlord)) : '' }}</p>
              @if (n.description) { <p class="desc">{{ n.description }}</p> }
              <dl>
                @if (n.ruler) { <dt>Ruler</dt><dd>{{ n.ruler }}{{ n.rulerTitle ? ', ' + n.rulerTitle : '' }}</dd> }
                @if (n.dynasty) { <dt>House</dt><dd>{{ n.dynasty }}</dd> }
                <dt>{{ s.era === 'medieval' ? 'Wealth' : 'GDP' }}</dt><dd>{{ money(n.gdp) }}</dd>
                <dt>Population</dt><dd>{{ pop(n.population) }}</dd>
                <dt>{{ s.era === 'medieval' ? 'Men under arms' : 'Active forces' }}</dt><dd>{{ troops(n.military) }}</dd>
                <dt>Provinces</dt><dd>{{ provinceCount()[n.code] ?? 0 }}</dd>
              </dl>
              <label class="field">AI game master
                <select [ngModel]="store.provider()" (ngModelChange)="store.provider.set($event)">
                  @for (p of store.providers(); track p.id) {
                    <option [value]="p.id" [disabled]="!p.available">{{ p.displayName }}{{ p.available ? '' : ' — not configured' }}</option>
                  }
                </select>
              </label>
              <label class="field">Your name
                <input type="text" maxlength="60" [placeholder]="'Leave empty to play as the current ' + (s.era === 'medieval' ? 'ruler' : 'leader')" [ngModel]="store.playerName()" (ngModelChange)="store.playerName.set($event)" />
              </label>
              <label class="field">Difficulty
                <select [ngModel]="store.difficulty()" (ngModelChange)="store.difficulty.set($event)">
                  <option value="easy">Easy: forgiving world, generous game master</option>
                  <option value="normal">Normal: a fair fight</option>
                  <option value="hard">Hard: aggressive rivals, strict game master</option>
                  <option value="brutal">Brutal: the world is out to get you</option>
                </select>
              </label>
              <label class="field">Realism
                <select [ngModel]="store.realism()" (ngModelChange)="store.realism.set($event)">
                  <option value="grounded">Grounded: only what could really happen</option>
                  <option value="cinematic">Cinematic: bold moves work, at a price</option>
                  <option value="unhinged">Anything goes: wonder weapons, wild schemes, chaos</option>
                </select>
              </label>
              <button class="primary" type="button" [disabled]="busy()" (click)="start(s, n.code)">
                {{ busy() ? 'Creating world…' : 'Lead ' + n.name }}
              </button>
            </section>
          } @else {
            <p class="hint">{{ hovered() ? hoverName() : 'Hover the map to explore. Click to choose your nation.' }}</p>
          }
        }

        @if (saves().length) {
          <section>
            <h2>Continue</h2>
            <ul class="saves">
              @for (g of saves(); track g.id) {
                <li>
                  <button type="button" class="save" (click)="store.open(g.id)" [disabled]="stale(g)"
                          [title]="stale(g) ? 'Made on an older map; cannot be loaded' : ''">
                    <strong>{{ g.nationName }}</strong><span>{{ g.date }} · turn {{ g.turn }} · {{ g.provider }}{{ stale(g) ? ' · old map' : '' }}</span>
                  </button>
                  <button type="button" class="del" title="Delete save" (click)="remove(g)">✕</button>
                </li>
              }
            </ul>
          </section>
        }
      </aside>
    </div>
  `,
  styles: `
    :host { display: block; height: 100vh; }
    .layout { display: grid; grid-template-columns: 1fr 380px; height: 100%; }
    .map { height: 100%; }
    .card { background: #10161f; border-left: 1px solid #2a3342; padding: 24px; overflow-y: auto; display: flex; flex-direction: column; gap: 18px; }
    h1 { font-family: Georgia, serif; font-size: 34px; margin: 0; letter-spacing: 0.04em; color: #f4e7c5; }
    .brand { display: flex; justify-content: space-between; align-items: center; }
    .gear { font-size: 13px; padding: 5px 10px !important; }
    .tag { margin: 4px 0 0; color: #a89f8a; font-style: italic; }
    h2 { font-size: 13px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 0 0 8px; }
    h3 { margin: 0; font-size: 22px; font-family: Georgia, serif; }
    .muted { color: #a89f8a; margin: 0 0 10px; font-size: 14px; }
    .hint { color: #a89f8a; font-size: 14px; }
    .error { background: #4a1f24; border: 1px solid #a04048; padding: 10px; border-radius: 8px; margin: 0; }
    .search { width: 100%; }
    .pick { margin: 4px 0 6px; font-size: 12px; letter-spacing: .08em; text-transform: uppercase; color: #a89f8a; font-weight: 600; }
    .eras { display: grid; grid-template-columns: 1fr 1fr; gap: 8px; }
    .eras button { display: flex; flex-direction: column; align-items: flex-start; gap: 2px; background: #151d2a; border: 1px solid #2a3342; color: inherit; padding: 10px 12px; border-radius: 8px; cursor: pointer; }
    .eras button strong { font-family: Georgia, serif; font-size: 20px; color: #f4e7c5; }
    .eras button span { font-size: 12px; color: #a89f8a; }
    .eras button.on { border-color: #c9a45c; background: #221d14; }
    .desc { font-size: 13px; line-height: 1.45; color: #d6ccb6; margin: 0 0 8px; }
    .results { list-style: none; margin: 6px 0 0; padding: 0; max-height: 220px; overflow-y: auto; }
    .results button { width: 100%; text-align: left; background: none; border: none; color: inherit; padding: 6px 8px; border-radius: 6px; cursor: pointer; display: flex; gap: 8px; align-items: center; }
    .results button:hover { background: #19212e; }
    .swatch { width: 12px; height: 12px; border-radius: 3px; display: inline-block; flex: none; }
    .swatch.big { width: 22px; height: 22px; border-radius: 5px; }
    .nation { background: #151d2a; border: 1px solid #2a3342; border-radius: 10px; padding: 16px; }
    .title { display: flex; gap: 10px; align-items: center; margin-bottom: 4px; }
    dl { display: grid; grid-template-columns: auto 1fr; gap: 4px 12px; margin: 10px 0 14px; font-size: 14px; }
    dt { color: #a89f8a; } dd { margin: 0; text-align: right; font-variant-numeric: tabular-nums; }
    .field { display: flex; flex-direction: column; gap: 4px; font-size: 13px; color: #a89f8a; margin-bottom: 12px; }
    .primary { width: 100%; }
    .saves { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 6px; }
    .saves li { display: flex; gap: 6px; }
    .save { flex: 1; text-align: left; display: flex; flex-direction: column; gap: 2px; background: #151d2a; border: 1px solid #2a3342; color: inherit; padding: 8px 12px; border-radius: 8px; cursor: pointer; }
    .save:hover { border-color: #8a7340; }
    .save span { font-size: 12px; color: #a89f8a; }
    .del { background: none; border: 1px solid #2a3342; color: #a89f8a; border-radius: 8px; cursor: pointer; padding: 0 10px; }
    .del:hover { color: #ff8a8a; border-color: #a04048; }
    @media (max-width: 900px) {
      .layout { grid-template-columns: 1fr; grid-template-rows: 50vh auto; overflow-y: auto; height: 100vh; }
      .card { border-left: none; border-top: 1px solid #2a3342; }
    }
  `,
})
export class StartScreenComponent {
  readonly store = inject(GameStore);
  private api = inject(ApiService);

  readonly scenarios = signal<Scenario[]>([]);
  readonly saves = signal<SavedGame[]>([]);
  readonly picked = signal<string | null>(null);
  readonly hovered = signal<string | null>(null);
  readonly query = signal('');
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);

  readonly chosen = signal<string | null>(null);
  readonly scenario = computed(() => this.scenarios().find(s => s.id === this.chosen()) ?? this.scenarios()[0] ?? null);
  private readonly nationsByCode = computed(() => Object.fromEntries((this.scenario()?.nations ?? []).map(n => [n.code, n])));
  readonly pickedNation = computed(() => (this.picked() ? this.nationsByCode()[this.picked()!] : null));
  readonly results = computed(() => {
    const q = this.query().toLowerCase();
    return (this.scenario()?.nations ?? []).filter(n => n.name.toLowerCase().includes(q) || n.code.toLowerCase() === q).slice(0, 12);
  });
  readonly fills = computed(() => {
    const map = this.store.map(), nations = this.nationsByCode();
    if (!map) return {};
    return Object.fromEntries(map.provinces.map(p => [p.id, nations[p.c]?.color ?? (p.c ? '#555' : '#5b5144')]));
  });
  readonly labels = computed(() => {
    const map = this.store.map();
    if (!map) return [];
    const owner = new Map(map.provinces.map(p => [p.id, p.c]));
    const names = Object.fromEntries((this.scenario()?.nations ?? []).map(n => [n.code, n.name]));
    const capitals = Object.fromEntries((this.scenario()?.nations ?? []).map(n => [n.code, n.capitalProvince]));
    return computeNationLabels(map, id => owner.get(id)!, names, capitals);
  });
  readonly provinceCount = computed(() => {
    const counts: Record<string, number> = {};
    for (const p of this.store.map()?.provinces ?? []) counts[p.c] = (counts[p.c] ?? 0) + 1;
    return counts;
  });
  readonly hoverName = computed(() => {
    const id = this.hovered();
    const p = id ? this.store.map()?.provinces.find(x => x.id === id) : null;
    return p ? `${p.n} — ${this.nationsByCode()[p.c]?.name ?? (p.c || 'native lands, unclaimed')}` : '';
  });

  money = fmtMoney; pop = fmtPop; troops = fmtTroops;

  constructor() { void this.init(); }

  private async init() {
    try {
      await this.store.loadMap();
      const all = (await this.api.scenarios()).sort((a, b) => a.startYear - b.startYear);
      this.scenarios.set(all);
      const last = localStorage.getItem('wl-scenario');
      const first = all.find(x => x.id === last) ?? all.find(x => x.era !== 'medieval') ?? all[0];
      if (first) await this.choose(first);
      this.saves.set(await this.api.games());
      const firstAvailable = this.store.providers().find(p => p.available && p.id === this.store.provider()) ?? this.store.providers().find(p => p.available);
      if (firstAvailable) this.store.provider.set(firstAvailable.id);
    } catch (e) {
      this.error.set(errorText(e));
    }
  }

  pickProvince(id: string) {
    const p = this.store.map()?.provinces.find(x => x.id === id);
    if (p && p.c && this.nationsByCode()[p.c]) this.picked.set(p.c);
  }

  async choose(s: Scenario) {
    this.chosen.set(s.id);
    this.picked.set(null);
    setMoneyEra(s.era ?? 'modern');
    try { localStorage.setItem('wl-scenario', s.id); } catch { /* storage blocked */ }
    await this.store.loadMap(s.mapFile ?? 'world.json');
  }

  stale(g: SavedGame) {
    const s = this.scenarios().find(x => x.id === (g.scenarioId || 'modern')) ?? this.scenarios().find(x => (x.era ?? 'modern') === (g.era ?? 'modern'));
    return !s || g.mapVersion !== s.mapVersion;
  }

  nameOf(code: string) { return this.nationsByCode()[code]?.name ?? code; }
  words(s: string) { return (s ?? '').replace(/_/g, ' ').replace(/^./, c => c.toUpperCase()); }

  async start(s: Scenario, code: string) {
    this.busy.set(true);
    this.error.set(null);
    try {
      if (this.store.playerName().trim()) localStorage.setItem('wl-player-name', this.store.playerName().trim());
      const g = await this.api.create(s.id, code, this.store.provider(), this.store.difficulty(), this.store.realism(), this.store.playerName().trim());
      this.store.enter(g);
    } catch (e) {
      this.error.set(errorText(e));
    } finally {
      this.busy.set(false);
    }
  }

  async remove(g: SavedGame) {
    if (!confirm(`Delete the ${g.nationName} game (${g.date})? This cannot be undone.`)) return;
    await this.api.remove(g.id);
    this.saves.set(this.saves().filter(x => x.id !== g.id));
  }
}
