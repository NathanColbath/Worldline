import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { ApiService } from '../api.service';
import { fmtMoney, GameStore } from '../game.store';

/**
 * The war effort: exhaustion, prisoners, occupation and partisans, war crimes and the tribunal, peace conferences;
 * and the war machine: ammunition and fuel, rail, cyber, drones, satellites, contractors and proxy wars.
 */
@Component({
  selector: 'wl-war-effort',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe],
  template: `
    @if (me(); as n) {
      @if (n.forces; as f) {
        <h3>Wars</h3>
        @for (w of wars(); track w.id) {
          <div class="war">
            <div class="wtop"><b>{{ w.name }}</b><span [class.bad]="score(w) < 0" [class.good]="score(w) > 0">score {{ score(w) > 0 ? '+' : '' }}{{ score(w) | number: '1.0-0' }}</span></div>
            <div class="ex">
              <span>Your exhaustion</span><i><b [style.width.%]="f.exhaustion" [class.hot]="f.exhaustion > 50"></b></i><em>{{ f.exhaustion | number: '1.0-0' }}</em>
              @for (e of enemies(w); track e.code) {
                <span>{{ e.name }}</span><i><b class="foe" [style.width.%]="e.exhaustion"></b></i><em>{{ e.exhaustion | number: '1.0-0' }}{{ e.estimated ? '?' : '' }}</em>
              }
            </div>
            <div class="pow">Prisoners: you hold {{ (w.prisoners?.[n.code] ?? 0) | number: '1.0-1' }}k \u00b7 they hold {{ heldFromUs(w) | number: '1.0-1' }}k
              @if (enemies(w)[0]; as e) { <button type="button" class="tiny" (click)="cmd('exchange_prisoners', e.code)">Propose an exchange</button> }</div>
          </div>
        } @empty { <p class="hint">At peace. Exhaustion fades: {{ f.exhaustion | number: '1.0-0' }}.</p> }

        @if (wars().length) {
          <h3>Peace conference</h3>
          <div class="peace">
            <select [value]="peaceWith()" (change)="peaceWith.set($any($event.target).value)">
              @for (e of allEnemies(); track e.code) { <option [value]="e.code" [selected]="peaceWith() === e.code">{{ e.name }}</option> }
            </select>
            @if (occupiedOf(peaceWith()).length) {
              <div class="lbl">Provinces to annex (you hold these)</div>
              <div class="provs">@for (p of occupiedOf(peaceWith()); track p.id) {
                <label><input type="checkbox" [checked]="cede().includes(p.id)" (change)="toggleCede(p.id)" /> {{ p.name }}</label>
              }</div>
            }
            <label class="lbl">Reparations: <b>{{ money(reparations()) }}</b>
              <input type="range" min="0" [max]="maxRep()" step="0.5" [value]="reparations()" (input)="reparations.set(+$any($event.target).value)" /></label>
            <label class="chk"><input type="checkbox" [checked]="swap()" (change)="swap.set(!swap())" /> Send all prisoners home</label>
            @if (odds(); as o) {
              <div class="odds"><span>Chance they accept</span><i><b [style.width.%]="o.chance * 100" [class.hot]="o.chance < 0.3"></b></i><em>{{ o.chance * 100 | number: '1.0-0' }}%</em></div>
              <p class="hint">{{ o.why }}</p>
            }
            <button type="button" class="primary" (click)="propose()" [disabled]="store.busy() || !peaceWith()">Propose these terms</button>
          </div>
        }

        <h3>Occupation and conduct</h3>
        <div class="toggles">
          <span>Occupied land</span>
          <button type="button" class="tiny" [class.on]="f.occupation === 'lenient'" (click)="cmd('occupation_policy', '', 'lenient')">Lenient</button>
          <button type="button" class="tiny" [class.on]="f.occupation === 'harsh'" (click)="cmd('occupation_policy', '', 'harsh')">Harsh</button>
          <span>Prisoners</span>
          <button type="button" class="tiny" [class.on]="f.prisoners === 'geneva'" (click)="cmd('prisoner_policy', '', 'geneva')">Geneva</button>
          <button type="button" class="tiny" [class.on]="f.prisoners === 'harsh'" (click)="cmd('prisoner_policy', '', 'harsh')">Harsh</button>
        </div>
        <p class="hint">Harsh rule suppresses for a while, then breeds partisans, and counts as war crimes.</p>
        @for (r of partisans(); track r.id) {
          <div class="res"><span>{{ r.name }}</span><i><b [style.width.%]="r.level" [class.hot]="r.level > 40"></b></i><em>{{ r.level | number: '1.0-0' }}</em></div>
        }
        @if (puppetable().length) {
          <div class="acts">@for (t of puppetable(); track t.code) { <button type="button" class="tiny" (click)="puppet(t.code, t.name)">Install a government in {{ t.name }}</button> }</div>
        }
        <div class="crimes" [class.hot]="f.warCrimes > 25">War crimes record: <b>{{ f.warCrimes | number: '1.0-0' }}</b>{{ f.indicted ? ' \u00b7 indicted by the international tribunal' : f.warCrimes > 25 ? ' \u00b7 the tribunal is taking an interest' : '' }}</div>

        <h3>War machine</h3>
        <div class="stock"><span>Ammunition</span><i><b [style.width.%]="f.ammo / 12 * 100" [class.hot]="f.ammo < 1.5"></b></i><em>{{ f.ammo | number: '1.1-1' }} mo</em>
          <span class="lines">{{ f.ammoLines }} lines</span><button type="button" class="tiny" (click)="cmd('build_production', '', 'ammo', 1)">+ Line</button></div>
        <div class="stock"><span>Fuel</span><i><b [style.width.%]="f.fuel / 12 * 100" [class.hot]="f.fuel < 1.5"></b></i><em>{{ f.fuel | number: '1.1-1' }} mo</em>
          <span class="lines">{{ f.fuelLines }} lines</span><button type="button" class="tiny" (click)="cmd('build_production', '', 'fuel', 1)">+ Line</button></div>
        <p class="hint">Months of wartime stock. War eats them; production lines refill them. Below a month, armies fight weaker.</p>
        <div class="grid">
          <div class="cap"><span class="wr-label">Military rail</span><b>{{ f.rail }}/3</b><button type="button" class="tiny" (click)="cmd('build_rail')" [disabled]="f.rail >= 3">Extend</button></div>
          <div class="cap"><span class="wr-label">Drones</span><b>{{ f.drones * 100 | number: '1.0-0' }}</b><button type="button" class="tiny" (click)="cmd('buy_drones', '', '', 1)">Buy 100</button></div>
          <div class="cap"><span class="wr-label">Satellites</span><b>{{ f.satellites | number: '1.0-0' }}</b><button type="button" class="tiny" (click)="cmd('launch_satellites', '', '', 2)">Launch 2</button></div>
          <div class="cap"><span class="wr-label">Anti-satellite</span><b>{{ f.asat | number: '1.0-0' }}</b><button type="button" class="tiny" (click)="cmd('build_asat')">Build</button></div>
          <div class="cap"><span class="wr-label">Cyber attack</span><b>{{ f.cyberOffense | number: '1.0-0' }}</b><button type="button" class="tiny" (click)="cmd('cyber_invest', '', 'offense')">Invest</button></div>
          <div class="cap"><span class="wr-label">Cyber defence</span><b>{{ f.cyberDefense | number: '1.0-0' }}</b><button type="button" class="tiny" (click)="cmd('cyber_invest', '', 'defense')">Invest</button></div>
        </div>
        <div class="ops">
          <select #ct><option value="">Cyber target\u2026</option>@for (t of targets(); track t.code) { <option [value]="t.code">{{ t.name }}</option> }</select>
          <select #ck><option value="grid">power grid</option><option value="banks">banks</option><option value="military">military logistics</option><option value="elections">elections</option><option value="ports">ports</option></select>
          <button type="button" class="tiny" (click)="ct.value && cmd('cyber_attack', ct.value, ck.value)">Hack</button>
        </div>
        @if (enemyArmies().length && f.drones >= 0.5) {
          <div class="ops"><select #da>@for (a of enemyArmies(); track a.id) { <option [value]="a.id">{{ a.name }} ({{ store.nationName(a.owner) }})</option> }</select>
            <button type="button" class="tiny" (click)="droneStrike(da.value)">Drone strike</button></div>
        }
        @if (f.asat >= 1) {
          <div class="ops"><select #at><option value="">Shoot down satellites of\u2026</option>@for (t of spacePowers(); track t.code) { <option [value]="t.code">{{ t.name }}</option> }</select>
            <button type="button" class="tiny" (click)="at.value && asat(at.value)">Fire</button></div>
        }

        <h3>Private military companies</h3>
        @for (p of pmcs(); track p.id) {
          <div class="pmc"><b>{{ p.name }}</b><span>{{ store.nationName(p.home) }} \u00b7 quality {{ p.quality }} \u00b7 {{ p.brutality > 50 ? 'brutal' : p.brutality > 30 ? 'rough' : 'disciplined' }} \u00b7 {{ money(p.price * 1) }}/k a month \u00b7 {{ p.available | number: '1.0-0' }}k free</span>
            <button type="button" class="tiny" (click)="hire(p.id)" [disabled]="p.available < 1">Hire 5k</button></div>
        }
        <p class="hint">Contractors deploy to your capital (or where you back a side) and are paid monthly. Unpaid, they leave.</p>

        <h3>Proxy wars</h3>
        @for (px of proxies(); track px.id) {
          <div class="px" [class.exposed]="px.exposed">{{ px.sponsor === n.code ? 'You arm' : store.nationName(px.sponsor) + ' arms' }} the {{ px.side }} in {{ store.nationName(px.target) }} \u00b7 {{ money(px.budget) }}/month{{ px.exposed ? ' \u00b7 exposed' : '' }}
            @if (px.sponsor === n.code) { <button type="button" class="tiny" (click)="cmd('end_proxy', px.target)">Stop</button> }</div>
        } @empty { <p class="hint">No proxy wars you know of.</p> }
        <div class="ops">
          <select #pt><option value="">Back a side in\u2026</option>@for (t of targets(); track t.code) { <option [value]="t.code">{{ t.name }}</option> }</select>
          <select #ps><option value="rebels">the rebels</option><option value="government">the government</option></select>
          <button type="button" class="tiny" (click)="pt.value && proxy(pt.value, ps.value)">Start</button>
        </div>
      }
    }
  `,
  styles: `
    .hint { font-size: 11.5px; color: var(--faint); margin: 4px 0 6px; }
    .tiny { font-size: 11px; padding: 3px 9px !important; } .tiny.on { border-color: var(--brass) !important; color: var(--brass-hi) !important; }
    .war { padding: 8px; margin-bottom: 6px; border-radius: 5px; background: var(--panel); border: 1px solid var(--line); font-size: 12px; }
    .wtop { display: flex; justify-content: space-between; } .wtop b { font: 600 14px var(--serif); }
    .bad { color: #ef8a7a; } .good { color: #7fcf97; }
    .ex, .odds, .res, .stock { display: grid; gap: 4px 6px; align-items: center; font-size: 11.5px; color: var(--muted); margin-top: 5px; }
    .ex { grid-template-columns: 110px 1fr 30px; } .odds { grid-template-columns: 120px 1fr 36px; } .res { grid-template-columns: 1fr 100px 26px; }
    .stock { grid-template-columns: 76px 1fr 46px 46px auto; }
    i { height: 6px; border-radius: 3px; background: #0d131c; border: 1px solid var(--line); overflow: hidden; display: block; }
    i b { display: block; height: 100%; background: var(--brass); } i b.hot { background: #c8453b; } i b.foe { background: #a04048; }
    em { font-style: normal; text-align: right; color: var(--text-2); }
    .pow { margin-top: 5px; display: flex; gap: 6px; align-items: center; flex-wrap: wrap; }
    .peace { display: flex; flex-direction: column; gap: 6px; padding: 8px; border-radius: 5px; background: var(--ink-2); border: 1px solid var(--brass-lo); }
    .lbl { font-size: 11.5px; color: var(--muted); display: flex; flex-direction: column; }
    .provs { display: flex; flex-wrap: wrap; gap: 2px 10px; font-size: 12px; max-height: 110px; overflow-y: auto; }
    .chk { font-size: 12px; }
    .toggles { display: grid; grid-template-columns: 80px auto auto; gap: 5px; align-items: center; font-size: 12px; color: var(--muted); }
    .acts, .ops { display: flex; gap: 5px; flex-wrap: wrap; margin-top: 5px; align-items: center; } .ops select { flex: 1; min-width: 0; font-size: 12px; }
    .crimes { margin-top: 6px; font-size: 12px; } .crimes.hot { color: #ef8a7a; }
    .lines { font-size: 10.5px; }
    .grid { display: grid; grid-template-columns: 1fr 1fr; gap: 5px; margin-top: 6px; }
    .cap { display: grid; grid-template-columns: 1fr auto; gap: 2px 6px; align-items: center; padding: 5px 7px; border-radius: 4px; background: var(--panel); border: 1px solid var(--line); }
    .cap .wr-label { grid-column: 1 / -1; } .cap b { font: 600 15px var(--serif); color: var(--parchment); }
    .pmc { display: grid; grid-template-columns: 1fr auto; gap: 2px 6px; padding: 6px 8px; margin-bottom: 4px; border-radius: 4px; background: var(--panel); border: 1px solid var(--line); font-size: 12px; }
    .pmc b { font-family: var(--serif); } .pmc span { grid-column: 1; color: var(--muted); font-size: 11px; } .pmc button { grid-row: 1 / 3; grid-column: 2; align-self: center; }
    .px { font-size: 12px; padding: 5px 0; border-bottom: 1px solid rgba(58,66,82,0.4); display: flex; gap: 6px; align-items: center; justify-content: space-between; }
    .px.exposed { color: #efb0a0; }
  `,
})
export class WarEffortComponent {
  readonly store = inject(GameStore);
  private readonly api = inject(ApiService);
  readonly me = computed(() => this.store.player());
  readonly wars = computed(() => { const g = this.store.game(); return (g?.wars ?? []).filter(w => w.attackers.includes(g!.playerNation) || w.defenders.includes(g!.playerNation)); });
  readonly peaceWith = signal('');
  readonly cede = signal<string[]>([]);
  readonly reparations = signal(0);
  readonly swap = signal(true);
  readonly odds = signal<{ chance: number; why: string } | null>(null);

  constructor() {
    effect(() => { const e = this.allEnemies(); if (e.length && !e.some(x => x.code === this.peaceWith())) this.peaceWith.set(e[0].code); });
    let timer: ReturnType<typeof setTimeout> | undefined;
    effect(() => {
      const g = this.store.game(), t = this.peaceWith(), text = this.terms();
      clearTimeout(timer);
      if (!g || !t) { this.odds.set(null); return; }
      timer = setTimeout(() => void this.api.peacePreview(g.id, t, text).then(o => this.odds.set(o)).catch(() => this.odds.set(null)), 300);
    });
  }

  money(v: number) { return fmtMoney(v); }
  score(w: { attackers: string[]; warScore: number }) { return w.attackers.includes(this.store.game()!.playerNation) ? w.warScore : -w.warScore; }
  enemies(w: { attackers: string[]; defenders: string[] }) {
    const g = this.store.game()!, me = g.playerNation;
    return (w.attackers.includes(me) ? w.defenders : w.attackers).map(c => ({ code: c, name: g.nations[c]?.name ?? c, exhaustion: g.nations[c]?.forces?.exhaustion ?? 0, estimated: !!g.nations[c]?.estimated }));
  }
  heldFromUs(w: { prisoners?: Record<string, number> }) { const me = this.store.game()!.playerNation; return Object.entries(w.prisoners ?? {}).filter(([k]) => k !== me).reduce((s, [, v]) => s + v, 0); }
  readonly allEnemies = computed(() => { const seen = new Map<string, { code: string; name: string }>(); for (const w of this.wars()) for (const e of this.enemies(w)) seen.set(e.code, e); return [...seen.values()]; });
  occupiedOf(code: string) { const g = this.store.game(); return g ? Object.values(g.provinces).filter(p => p.owner === code && p.controller === g.playerNation).map(p => ({ id: p.id, name: p.name })) : []; }
  toggleCede(id: string) { this.cede.update(c => c.includes(id) ? c.filter(x => x !== id) : [...c, id]); }
  readonly maxRep = computed(() => Math.max(1, Math.round((this.store.game()?.nations[this.peaceWith()]?.gdp ?? 100) * 0.05)));
  readonly terms = computed(() => [this.cede().length ? `cede=${this.cede().join(',')}` : '', this.reparations() > 0 ? `reparations=${this.reparations()}` : '', this.swap() ? 'prisoners' : ''].filter(Boolean).join('; '));
  propose() { if (confirm('Propose these peace terms?')) void this.store.command({ type: 'peace_conference', target: this.peaceWith(), text: this.terms() }).then(() => this.cede.set([])); }

  readonly partisans = computed(() => { const g = this.store.game(); return g ? Object.entries(g.resistance ?? {}).filter(([id]) => g.provinces[id]?.controller === g.playerNation).map(([id, level]) => ({ id, name: g.provinces[id]?.name ?? id, level })).sort((a, b) => b.level - a.level).slice(0, 8) : []; });
  readonly puppetable = computed(() => { const g = this.store.game(); return g ? this.allEnemies().filter(e => { const cap = g.nations[e.code]?.capitalProvince; return cap && g.provinces[cap]?.controller === g.playerNation; }) : []; });
  readonly targets = computed(() => { const g = this.store.game(); return g ? Object.values(g.nations).filter(n => n.alive && n.code !== g.playerNation).sort((a, b) => b.gdp - a.gdp).slice(0, 60).map(n => ({ code: n.code, name: n.name })) : []; });
  readonly spacePowers = computed(() => { const g = this.store.game(); return g ? Object.values(g.nations).filter(n => n.alive && n.code !== g.playerNation && (n.forces?.satellites ?? 0) >= 1).map(n => ({ code: n.code, name: n.name })) : []; });
  readonly enemyArmies = computed(() => { const g = this.store.game(); const foes = new Set(this.allEnemies().map(e => e.code)); return g ? g.armies.filter(a => foes.has(a.owner)).sort((a, b) => b.strength - a.strength).slice(0, 20) : []; });
  readonly pmcs = computed(() => this.store.game()?.pmcs ?? []);
  readonly proxies = computed(() => { const g = this.store.game(); return (g?.proxies ?? []).filter(p => p.active && (p.sponsor === g!.playerNation || p.exposed)); });

  cmd(type: string, target = '', text = '', amount?: number) { void this.store.command({ type, target, text, amount }); }
  puppet(code: string, name: string) { if (confirm(`Install a friendly government in ${name}? The war with them ends; the world will call it a puppet.`)) this.cmd('install_puppet', code); }
  droneStrike(army: string) { void this.store.command({ type: 'drone_strike', army }); }
  asat(code: string) { if (confirm('Shoot down their satellites? The debris endangers everyone\u2019s, and the world will be alarmed.')) this.cmd('asat_strike', code); }
  hire(id: string) { void this.store.command({ type: 'hire_pmc', target: id, amount: 5 }); }
  proxy(code: string, side: string) { if (confirm(side === 'rebels' ? 'Secretly arm the rebels? If exposed, relations collapse.' : 'Back the government with weapons and advisers?')) this.cmd('proxy_war', code, side); }
}
