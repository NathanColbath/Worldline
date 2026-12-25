import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { GameStore, fmtMoney } from '../game.store';
import { PolicyDef } from '../models';
import { FlagComponent } from '../shared/flag.component';
import { DecimalPipe } from '@angular/common';

// Mirrors the server's ideological stances (Domain/Politics.cs).
const STANCE: Record<string, Record<string, number>> = {
  conscription: { nationalist: 1, right: 0.6, centre_right: 0.2, centre: -0.3, centre_left: -0.4, left: -0.6, green: -0.8 },
  professional_army: { centre_right: 0.6, centre: 0.5, right: 0.4, centre_left: 0.2 },
  war_economy: { nationalist: 0.9, right: 0.4, centre: -0.4, centre_left: -0.5, left: -0.6, green: -0.9 },
  naval_expansion: { nationalist: 0.8, right: 0.6, centre_right: 0.4, green: -0.5, left: -0.4 },
  industrial_subsidies: { centre_left: 0.6, left: 0.5, nationalist: 0.6, centre: -0.4, centre_right: -0.2 },
  research_program: { centre: 0.7, centre_left: 0.6, green: 0.6, centre_right: 0.5, left: 0.3, right: 0.2 },
  stimulus: { left: 0.9, centre_left: 0.8, green: 0.5, centre: 0.1, centre_right: -0.6, right: -0.5 },
  austerity: { centre_right: 0.8, right: 0.6, centre: 0.4, centre_left: -0.6, left: -1, green: -0.5, nationalist: -0.3 },
  anti_corruption: { centre: 0.8, green: 0.7, centre_left: 0.6, left: 0.5, centre_right: 0.3 },
  free_trade: { centre: 1, centre_right: 0.7, centre_left: 0.2, left: -0.6, nationalist: -0.8, green: -0.2 },
  protectionism: { nationalist: 0.9, left: 0.5, right: 0.4, centre: -0.8, centre_right: -0.4 },
  rationing: { left: 0.2, green: 0.2, centre: -0.5, centre_right: -0.7, right: -0.6 },
  green_transition: { green: 1, centre_left: 0.7, left: 0.5, centre: 0.3, centre_right: -0.2, right: -0.6, nationalist: -0.5 },
  reserve_mandate: { nationalist: 0.5, centre_right: 0.3, centre: 0.2 },
  state_media: { nationalist: 0.7, right: 0.2, centre: -0.9, centre_left: -0.9, left: -0.7, green: -0.9, centre_right: -0.5 },
  open_immigration: { green: 0.8, left: 0.7, centre_left: 0.6, centre: 0.5, centre_right: -0.3, right: -0.8, nationalist: -1 },
  nuclear_program: { nationalist: 0.9, right: 0.5, centre_right: 0.1, centre: -0.5, centre_left: -0.6, left: -0.8, green: -1 },
};

const EFFECT_LABEL: Record<string, string> = {
  'manpower*': 'Reserves', 'power*': 'Army strength', 'upkeep_army*': 'Army upkeep', 'prod:arms*': 'Arms output', 'prod:goods*': 'Goods output',
  'prod:tech*': 'Tech output', 'prod:manufactured*': 'Factory output', 'cons:food*': 'Food needs', 'cons:energy*': 'Energy needs', 'cons:goods*': 'Goods needs',
  'trade_weight*': 'Trade ties', 'revenue*': 'Tax take', 'interest*': 'Interest', 'ship_time*': 'Ship build time',
  stability: 'Stability', growth: 'Growth', warsupport: 'War support', peace_stability: 'Stability in peacetime', pop_growth: 'Population growth',
  tariff_max: 'Tariff cap', tariff_min: 'Tariff floor', deterrence: 'Deterrence',
};

/** National policies: what is in force, what could be, and the world's record of changes. */
@Component({
  selector: 'wl-policy-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FlagComponent, DecimalPipe],
  template: `
    @if (store.player(); as me) {
      @if (me.politics; as pol) {
        <h3>Politics</h3>
        <div class="approval">
          <div><span>Approval</span><b [class.bad]="pol.approval < 35">{{ pol.approval | number: '1.0-0' }}%</b></div>
          @if (pol.parties.length && me.constitution?.elections !== false) { <div><span>Next election</span><b>{{ electionIn(pol.nextElection) }}</b></div> }
          @else if (pol.parties.length) { <div><span>Elections</span><b>Suspended</b></div> }
        </div>
        @if (pol.parties.length) {
          <svg class="hemi" viewBox="0 0 200 108" role="img" aria-label="Parliament seats">
            @for (s of seats(); track $index) { <circle [attr.cx]="s.x" [attr.cy]="s.y" r="3.2" [attr.fill]="s.color" [attr.opacity]="s.gov ? 1 : 0.45" /> }
          </svg>
          <div class="parties">@for (p of pol.parties; track p.id) {
            <span [class.gov]="p.inGovernment"><i [style.background]="p.color"></i>{{ p.name }} {{ p.seats | number: '1.0-0' }}%{{ p.inGovernment ? ' \u2605' : '' }}</span>
          }</div>
          <p class="muted small">\u2605 governing coalition. Policies need 50% of parliament; you can force one through by decree at a cost.</p>
        } @else { <p class="muted small">{{ me.constitution?.legislature ? 'The ' + me.constitution?.legislature + ' advises but cannot block you' : 'No parliament' }}: policies pass by decree.</p> }
      }
      <h3>In force</h3>
      @for (p of active(); track p.id) {
        <div class="pol on">
          <div class="top"><strong>{{ p.name }}</strong><span class="cat">{{ p.category }}</span>
            <button type="button" class="tiny" (click)="repeal(p)" [disabled]="store.busy()">Repeal</button></div>
          <div class="fx">@for (e of effects(p); track e.k) { <span [class.good]="e.good" [class.bad]="!e.good">{{ e.text }}</span> }</div>
          <div class="muted small">Since {{ since(p.id) }} \u00b7 costs {{ money(upkeep(p)) }} a month</div>
        </div>
      } @empty { <p class="muted small">No national policies yet. Enact one below.</p> }
      @if (me.lastBudget.policies) { <p class="muted small">Policy upkeep: {{ money(me.lastBudget.policies) }} a month.</p> }

      <h3>Available</h3>
      <div class="cats">@for (c of categories; track c) { <button type="button" [class.sel]="cat() === c" (click)="cat.set(c)">{{ c }}</button> }</div>
      @for (p of available(); track p.id) {
        <div class="pol">
          <div class="top"><strong>{{ p.name }}</strong>
            @if (support(p) < 50) {
              <span class="sup bad" title="Parliamentary support">{{ support(p) | number: '1.0-0' }}%</span>
              <button type="button" class="tiny" (click)="decree(p)" [disabled]="store.busy()" title="Override parliament: approval -8, stability -3">Decree</button>
            } @else {
              <span class="sup" title="Parliamentary support">{{ support(p) | number: '1.0-0' }}%</span>
              <button type="button" class="tiny go" (click)="enact(p)" [disabled]="store.busy()">Enact</button>
            }</div>
          <p class="desc">{{ p.description }}</p>
          <div class="fx">@for (e of effects(p); track e.k) { <span [class.good]="e.good" [class.bad]="!e.good">{{ e.text }}</span> }
            @if (p.upkeep) { <span class="cost">{{ p.upkeep > 0 ? money(upkeep(p)) + '/mo' : 'saves ' + money(-upkeep(p)) + '/mo' }}</span> }</div>
          @if (conflict(p); as c) { <div class="muted small">Replaces {{ c }}</div> }
        </div>
      }

      <h3>Policy record</h3>
      <div class="cats">
        <button type="button" [class.sel]="scope() === 'mine'" (click)="scope.set('mine')">Yours</button>
        <button type="button" [class.sel]="scope() === 'world'" (click)="scope.set('world')">World</button>
      </div>
      <ul class="log">
        @for (e of log(); track $index) {
          <li>
            <span class="date">{{ e.date }}</span>
            <wl-flag [svg]="store.flagOf(e.nation)" style="--flag-w: 16px" />
            <span><b>{{ store.nationName(e.nation) }}</b> {{ describe(e) }}</span>
          </li>
        } @empty { <li class="muted small">Nothing recorded yet.</li> }
      </ul>
    }
  `,
  styles: `
    .approval { display: grid; grid-template-columns: 1fr 1fr; gap: 5px; } .approval div { background: #151d2a; border-radius: 8px; padding: 5px 8px; display: flex; flex-direction: column; }
    .approval span { font-size: 10px; color: #847c6a; text-transform: uppercase; letter-spacing: 0.05em; } .approval b { font-size: 16px; } .approval .bad { color: #ef8a7a; }
    .hemi { width: 100%; max-width: 280px; display: block; margin: 6px auto 0; }
    .parties { display: flex; flex-wrap: wrap; gap: 3px 10px; font-size: 11.5px; color: #c4baa4; }
    .parties span { display: flex; align-items: center; gap: 4px; } .parties i { width: 9px; height: 9px; border-radius: 50%; display: inline-block; } .parties .gov { color: #f4e7c5; }
    .sup { margin-left: auto; font-size: 11px; color: #8fdca8; } .sup.bad { color: #ef8a7a; } .sup + .tiny { margin-left: 6px; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 16px 0 8px; }
    .pol { background: #151d2a; border: 1px solid #29313f; border-radius: 8px; padding: 8px 10px; margin-bottom: 6px; }
    .pol.on { border-color: #3f6a52; background: #142a20; }
    .top { display: flex; align-items: center; gap: 8px; } .top strong { font-size: 13.5px; }
    .cat { font-size: 10px; color: #a89f8a; background: #2a3342; padding: 1px 6px; border-radius: 8px; }
    .tiny { margin-left: auto; font-size: 11px; padding: 2px 10px !important; } .go { background: #2b4a35 !important; border-color: #3fa66b !important; }
    .desc { font-size: 12px; color: #c4baa4; margin: 4px 0; }
    .fx { display: flex; flex-wrap: wrap; gap: 4px; margin-top: 4px; }
    .fx span { font-size: 10.5px; padding: 1px 7px; border-radius: 8px; background: #1b2431; }
    .fx .good { color: #8fdca8; } .fx .bad { color: #f0a090; } .fx .cost { color: #e6c779; }
    .cats { display: flex; flex-wrap: wrap; gap: 4px; margin-bottom: 8px; }
    .cats button { font-size: 11px; padding: 3px 10px !important; border-radius: 12px !important; } .cats .sel { background: #39404f !important; color: #fff !important; }
    .muted { color: #968e7b; } .small { font-size: 11px; }
    .log { list-style: none; padding: 0; margin: 0; max-height: 300px; overflow-y: auto; }
    .log li { display: flex; gap: 6px; align-items: flex-start; font-size: 12px; padding: 4px 0; border-top: 1px solid #1b2431; }
    .date { color: #c9a35b; font-size: 11px; white-space: nowrap; min-width: 74px; }
  `,
})
export class PolicyPanelComponent {
  readonly store = inject(GameStore);
  readonly money = fmtMoney;
  readonly categories = ['Military', 'Economy', 'Trade', 'Society'];
  readonly cat = signal('Military');
  readonly scope = signal<'mine' | 'world'>('mine');

  constructor() { void this.store.loadCatalogue(); }

  private readonly defs = computed(() => this.store.catalogue()?.policies ?? []);
  private readonly mine = computed(() => this.store.player()?.policies ?? []);
  readonly active = computed(() => this.defs().filter(p => this.mine().includes(p.id)));
  readonly available = computed(() => this.defs().filter(p => p.category === this.cat() && !this.mine().includes(p.id)));
  readonly log = computed(() => {
    const g = this.store.game();
    const all = [...(g?.policyLog ?? [])].reverse();
    return (this.scope() === 'mine' ? all.filter(e => e.nation === g?.playerNation) : all).slice(0, 60);
  });

  effects(p: PolicyDef) {
    return Object.entries(p.effects).map(([k, v]) => {
      const label = EFFECT_LABEL[k] ?? k;
      if (k.endsWith('*')) {
        const pct = Math.round((v - 1) * 100);
        const lowerIsGood = k.startsWith('cons:') || k === 'upkeep_army*' || k === 'interest*' || k === 'ship_time*';
        return { k, text: `${label} ${pct > 0 ? '+' : ''}${pct}%`, good: lowerIsGood ? pct < 0 : pct > 0 };
      }
      if (k === 'tariff_max' || k === 'tariff_min') return { k, text: `${label} ${(v * 100).toFixed(0)}%`, good: true };
      if (k === 'deterrence') return { k, text: 'Deters attackers', good: true };
      if (k === 'pop_growth') return { k, text: `${label} +${(v * 100).toFixed(1)}%/yr`, good: true };
      return { k, text: `${label} ${v > 0 ? '+' : ''}${v}`, good: v > 0 };
    });
  }
  upkeep(p: PolicyDef) { return ((this.store.player()?.gdp ?? 0) / 12) * p.upkeep; }
  since(id: string) {
    const t = this.store.player()?.policySince?.[id];
    const e = this.store.game()?.policyLog?.slice().reverse().find(x => x.policy === id && x.nation === this.store.game()?.playerNation && x.action === 'enacted');
    return e?.date ?? (t != null ? `turn ${t}` : '\u2014');
  }
  conflict(p: PolicyDef) {
    const names = p.conflicts.filter(c => this.mine().includes(c)).map(c => this.defs().find(d => d.id === c)?.name ?? c);
    return names.length ? names.join(', ') : null;
  }
  describe(e: { policy: string; action: string; detail: string }) {
    const def = this.defs().find(d => d.id === e.policy);
    if (def) return `${e.action} ${def.name}${e.detail && e.detail !== 'government decision' ? ' (' + e.detail + ')' : ''}`;
    return e.detail || `${e.action} ${e.policy}`;
  }
  enact(p: PolicyDef) { void this.store.command({ type: 'enact_policy', text: p.id }); }
  decree(p: PolicyDef) { if (confirm(`Force ${p.name} through by decree? Approval -8, stability -3.`)) void this.store.command({ type: 'enact_policy', text: p.id, amount: 1 }); }
  electionIn(turn: number) { const m = turn - (this.store.game()?.turn ?? 0); return m <= 0 ? 'this month' : m === 1 ? 'next month' : `${m} months`; }
  /** Parliament support for a policy, mirroring the server's rule. */
  support(p: PolicyDef) {
    const parties = this.store.player()?.politics?.parties ?? [];
    if (!parties.length) return 100;
    return parties.reduce((sum, x) => {
      const s = STANCE[p.id]?.[x.ideology] ?? 0;
      const share = x.inGovernment ? Math.min(1, Math.max(0, 0.75 + s * 0.4)) : Math.min(1, Math.max(0, 0.25 + s * 0.7));
      return sum + x.seats * share;
    }, 0);
  }
  /** Seats laid out as a hemicycle, government parties first. */
  readonly seats = computed(() => {
    const parties = [...(this.store.player()?.politics?.parties ?? [])].sort((a, b) => Number(b.inGovernment) - Number(a.inGovernment));
    const total = 101, rows = [17, 21, 25, 38];
    const spots: { x: number; y: number; a: number }[] = [];
    rows.forEach((n, r) => { const radius = 40 + r * 14; for (let i = 0; i < n; i++) { const a = Math.PI - (Math.PI * i) / (n - 1); spots.push({ x: 100 + radius * Math.cos(a), y: 100 - radius * Math.sin(a), a }); } });
    spots.sort((p, q) => q.a - p.a);
    const out: { x: number; y: number; color: string; gov: boolean }[] = [];
    let k = 0;
    for (const p of parties) { const n = Math.round((p.seats / 100) * total); for (let i = 0; i < n && k < spots.length; i++, k++) out.push({ x: spots[k].x, y: spots[k].y, color: p.color, gov: p.inGovernment }); }
    return out;
  });
  repeal(p: PolicyDef) { void this.store.command({ type: 'repeal_policy', text: p.id }); }
}
