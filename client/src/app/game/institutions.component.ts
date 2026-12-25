import { DecimalPipe } from '@angular/common';
import { PortraitComponent } from '../shared/portrait.component';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { ApiService } from '../api.service';
import { fmtMoney, GameStore } from '../game.store';
import { Body, InstitutionCatalogue, InstitutionTemplate } from '../models';

const KIND_ICON: Record<string, string> = {
  council: '\u{1F3DB}', guild: '\u2696', court: '\u2696', assembly: '\u{1F465}', board: '\u{1F4CA}', agency: '\u{1F5C2}', militia: '\u{1F6E1}', custom: '\u2726',
};
const LOG_ICON: Record<string, string> = {
  founded: '\u2605', decision: '\u25B6', vote: '\u2611', directive: '\u270E', refused: '\u2716', demand: '\u2757', change: '\u21BB',
};
/** Keeps user text from breaking the ;-separated settings the server reads. */
const clean = (s: string) => s.replaceAll(';', ',').replaceAll('=', '-').replace(/\s+/g, ' ').trim();

/** A nation's institutions: a card for each, its own panel when opened, and a form to found new ones. */
@Component({
  selector: 'wl-institutions',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (open(); as b) {
      <div class="panel">
        <button type="button" class="link" (click)="openId.set(null)">\u2190 All institutions</button>
        <div class="title">
          <span class="icon">{{ icon(b.kind) }}</span>
          <div>
            <h4>{{ b.name }}</h4>
            <p class="sub">{{ b.kind }} \u00b7 {{ b.seats }} {{ b.seats === 1 ? 'seat' : 'seats' }} \u00b7 decides by {{ votingLabel(b) }}
              @if (b.status !== 'active') { \u00b7 <b class="susp">suspended</b> }</p>
          </div>
        </div>
        @if (b.purpose) { <p class="purpose">{{ b.purpose }}</p> }

        @if (chair(b); as c) {
          <div class="chair">
            <wl-portrait [c]="c" [size]="38" />
            <div class="who"><b>{{ c.name }}</b><span>{{ b.chairTitle }} \u00b7 skill {{ c.skill }} \u00b7 loyalty {{ c.loyalty }}</span></div>
            <button type="button" class="tiny" (click)="store.talkTo({ characterId: c.id })" title="Speak to {{ c.name }}">&#128172; Talk</button>
          </div>
        } @else { <p class="muted">No one presides yet; a chair is chosen next month.</p> }

        <div class="meters">
          <label>Influence <i><b [style.width.%]="b.influence"></b></i><span>{{ b.influence | number: '1.0-0' }}</span></label>
          <label>Public trust <i><b class="trust" [style.width.%]="b.trust" [class.low]="b.trust < 30"></b></i><span>{{ b.trust | number: '1.0-0' }}</span></label>
          <label>Independence <i><b class="ind" [style.width.%]="b.independence"></b></i><span>{{ b.independence }}</span></label>
        </div>

        <h5>Members</h5>
        <div class="seats" [title]="b.loyal + ' loyal, ' + b.independent + ' independent, ' + b.opposed + ' opposed'">
          <span class="loyal" [style.flex]="b.loyal"></span><span class="indep" [style.flex]="b.independent"></span><span class="opp" [style.flex]="b.opposed"></span>
        </div>
        <p class="legend"><i class="loyal"></i>{{ b.loyal }} loyal <i class="indep"></i>{{ b.independent }} independent <i class="opp"></i>{{ b.opposed }} opposed
          @if (b.voting !== 'chair') { \u00b7 needs {{ needed(b) }} }</p>

        <h5>Powers</h5>
        <ul class="powers">
          @for (p of b.powers; track p) {
            <li [class.binding]="p === 'veto_policy' || p === 'war_consent'">
              <b>{{ powerLabel(p) }}</b> {{ powerEffect(p) }}
              @if (mine() && b.powers.length > 1) { <button type="button" class="x" (click)="change(b, 'remove_power=' + p, 'Strip the ' + b.name + ' of ' + powerLabel(p) + '?')" title="Remove this power">\u00d7</button> }
            </li>
          }
        </ul>
        @if (mine() && b.powers.length < (cat()?.maxPowers ?? 5)) {
          <div class="row">
            <select #np><option value="">Add a power\u2026</option>
              @for (p of addablePowers(b); track p.id) { <option [value]="p.id">{{ p.label }}</option> }
            </select>
            <button type="button" class="tiny" (click)="np.value && change(b, 'add_power=' + np.value)">Add</button>
          </div>
        }

        <h5>Rules</h5>
        <ol class="rules">
          @for (r of b.rules; track $index) {
            <li>{{ r }} @if (mine()) { <button type="button" class="x" (click)="change(b, 'drop_rule=' + ($index + 1))" title="Drop this rule">\u00d7</button> }</li>
          } @empty { <li class="muted">No written rules: the game master decides how it works.</li> }
        </ol>
        @if (mine() && b.rules.length < (cat()?.maxRules ?? 8)) {
          <div class="row">
            <input #nr type="text" placeholder="New rule, e.g. Members serve four-year terms" (keydown.enter)="addRule(b, nr)" />
            <button type="button" class="tiny" (click)="addRule(b, nr)">Add rule</button>
          </div>
        }

        <h5>Budget</h5>
        <p class="budget">{{ money(b.budget) }} a month \u00b7 full strength needs about {{ money(recommended(b)) }}</p>
        @if (mine()) {
          <div class="btns">
            <button type="button" class="tiny" (click)="change(b, 'budget=' + (b.budget * 0.5).toFixed(3))">Halve</button>
            <button type="button" class="tiny" (click)="change(b, 'budget=' + recommended(b).toFixed(3))">Fund fully</button>
            <button type="button" class="tiny" (click)="change(b, 'budget=' + (b.budget * 1.5).toFixed(3))">+50%</button>
          </div>
        }

        @if (mine() && b.status === 'active') {
          <h5>Instruct the {{ b.name }}</h5>
          @if (b.directive) { <p class="pending">Pending: \u201c{{ b.directive }}\u201d</p> }
          <textarea #dir rows="2" [placeholder]="'e.g. Audit the defence ministry\u2019s contracts'"></textarea>
          <div class="btns"><button type="button" class="tiny" (click)="instruct(b, dir)">Send instruction</button></div>
          <p class="hint">It acts on it, or refuses, during the month. Loyal members and a loyal chair make it likelier to comply.</p>
        }

        @if (mine()) {
          <h5>Control</h5>
          <div class="btns">
            <button type="button" class="tiny" (click)="change(b, 'pack=' + packSize(b), 'Pack the ' + b.name + ' with ' + packSize(b) + ' loyalists? Public trust and approval will fall.')">Pack with loyalists (+{{ packSize(b) }})</button>
            @if (b.opposed > 0) { <button type="button" class="tiny" (click)="change(b, 'purge=' + b.opposed, 'Expel all ' + b.opposed + ' opponents from the ' + b.name + '? Unrest rises; trust and approval fall.')">Purge opponents ({{ b.opposed }})</button> }
            @if (b.independence > 10) { <button type="button" class="tiny" (click)="change(b, 'independence=' + Math.max(0, b.independence - 20), 'Bring the ' + b.name + ' under tighter control?')">Tighten control</button> }
            @if (b.independence < 100) { <button type="button" class="tiny" (click)="change(b, 'independence=' + Math.min(100, b.independence + 20))">Grant more independence</button> }
            @if (b.status === 'active') { <button type="button" class="tiny" (click)="change(b, 'suspend', 'Suspend the ' + b.name + '? It stops working and loses trust.')">Suspend</button> }
            @else { <button type="button" class="tiny" (click)="change(b, 'restore')">Restore</button> }
            <button type="button" class="tiny danger" (click)="dissolve(b)">Dissolve</button>
          </div>
        }

        <h5>Record</h5>
        <ul class="log">
          @for (e of logOf(b); track $index) { <li [attr.data-kind]="e.kind"><span class="li">{{ logIcon(e.kind) }}</span><span class="d">{{ e.date }}</span> {{ e.text }}</li> }
        </ul>
      </div>
    } @else {
      @for (b of bodies(); track b.id) {
        <button type="button" class="card" (click)="openId.set(b.id)">
          <span class="icon">{{ icon(b.kind) }}</span>
          <span class="body">
            <span class="name">{{ b.name }} @if (b.status !== 'active') { <b class="susp">suspended</b> } @if (b.directive) { <b class="dot" title="Instruction pending">\u270E</b> }</span>
            <span class="seats mini"><span class="loyal" [style.flex]="b.loyal"></span><span class="indep" [style.flex]="b.independent"></span><span class="opp" [style.flex]="b.opposed"></span></span>
            <span class="chips">@for (p of b.powers; track p) { <i [class.binding]="p === 'veto_policy' || p === 'war_consent'">{{ powerLabel(p) }}</i> }</span>
            <span class="stats">{{ b.seats }} seats \u00b7 influence {{ b.influence | number: '1.0-0' }} \u00b7 trust {{ b.trust | number: '1.0-0' }}</span>
          </span>
        </button>
      } @empty {
        <p class="muted">{{ mine() ? 'No institutions yet. Found a council, guild, court, assembly or board below.' : 'No institutions of its own.' }}</p>
      }

      @if (mine()) {
        @if (!form()) {
          <button type="button" class="tiny found" [disabled]="bodies().length >= (cat()?.maxBodies ?? 8)" (click)="startForm(null)">+ Found an institution ({{ bodies().length }}/{{ cat()?.maxBodies ?? 8 }})</button>
        } @else {
          <div class="form">
            <div class="tpls">
              @for (t of cat()?.templates ?? []; track t.id) { <button type="button" class="tpl" [class.on]="tplId() === t.id" (click)="startForm(t)">{{ t.label }}</button> }
              <button type="button" class="tpl" [class.on]="tplId() === 'custom'" (click)="startForm(null)">Custom</button>
            </div>
            <label>Name <input type="text" [value]="fName()" (input)="fName.set($any($event.target).value)" placeholder="e.g. Council of Elders" /></label>
            <label>Head's title <input type="text" [value]="fChair()" (input)="fChair.set($any($event.target).value)" placeholder="e.g. Speaker" /></label>
            <label>Purpose <input type="text" [value]="fPurpose()" (input)="fPurpose.set($any($event.target).value)" placeholder="What it is for" /></label>
            <div class="lbl">Powers ({{ fPowers().length }}/{{ cat()?.maxPowers ?? 5 }})</div>
            <div class="pick">
              @for (p of cat()?.powers ?? []; track p.id) {
                <button type="button" class="pw" [class.on]="fPowers().includes(p.id)" [class.binding]="p.id === 'veto_policy' || p.id === 'war_consent'" [title]="p.effect" (click)="togglePower(p.id)">{{ p.label }}</button>
              }
            </div>
            <div class="two">
              <label>Seats <input type="number" min="1" max="800" [value]="fSeats()" (input)="fSeats.set(+$any($event.target).value)" /></label>
              <label>Decides by
                <select [value]="fVoting()" (change)="fVoting.set($any($event.target).value)">
                  @for (v of cat()?.votings ?? []; track v) { <option [value]="v" [selected]="v === fVoting()">{{ v === 'chair' ? 'its chair alone' : v }}</option> }
                </select>
              </label>
            </div>
            <label>Independence {{ fIndep() }} <input type="range" min="0" max="100" step="5" [value]="fIndep()" (input)="fIndep.set(+$any($event.target).value)" /></label>
            <p class="hint">Low: it does what you say. High: it is trusted and checks you, and its members follow the public mood.</p>
            <label>Rules, one per line <textarea rows="3" [value]="fRules()" (input)="fRules.set($any($event.target).value)" placeholder="Meets monthly in public session"></textarea></label>
            <div class="btns">
              <button type="button" class="tiny" [disabled]="!fName().trim() || !fPowers().length" (click)="found()">Found it</button>
              <button type="button" class="tiny" (click)="form.set(false)">Cancel</button>
            </div>
          </div>
        }
      }
    }
  `,
  styles: `
    :host { display: block; }
    .card { display: flex; gap: 10px; width: 100%; text-align: left; padding: 8px; margin-bottom: 6px; border-radius: 8px; background: #151d2a; border: 1px solid #29313f; color: inherit; cursor: pointer; font: inherit; }
    .card:hover { border-color: #c9a35b; }
    .icon { flex: none; width: 34px; height: 34px; border-radius: 8px; display: grid; place-items: center; background: #2a3342; font-size: 17px; }
    .body { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 4px; }
    .name { font-weight: 600; font-size: 14px; }
    .susp { font-size: 10px; padding: 1px 6px; border-radius: 8px; background: #7a2630; color: #f3d6d6; font-weight: 600; margin-left: 4px; }
    .dot { color: #c9a35b; margin-left: 4px; }
    .chips { display: flex; flex-wrap: wrap; gap: 3px; }
    .chips i { font-style: normal; font-size: 10px; padding: 1px 6px; border-radius: 8px; background: #2a3342; color: #ddd3bd; }
    .chips i.binding, .powers li.binding b, .pw.binding.on { color: #f0c96b; }
    .stats { font-size: 11px; color: #a89f8a; }
    .seats { display: flex; gap: 2px; height: 10px; border-radius: 3px; overflow: hidden; }
    .seats.mini { height: 5px; }
    .seats span { min-width: 0; }
    .loyal { background: #3fa66b; } .indep { background: #6f86b5; } .opp { background: #c8453b; }
    .legend { font-size: 11px; color: #c4baa4; margin: 4px 0 0; display: flex; align-items: center; gap: 4px; flex-wrap: wrap; }
    .legend i { width: 8px; height: 8px; border-radius: 2px; display: inline-block; margin-left: 4px; }
    .panel { display: flex; flex-direction: column; gap: 4px; }
    .link { background: none !important; border: none !important; color: #c9a35b; padding: 0 !important; font-size: 12px; cursor: pointer; text-align: left; align-self: flex-start; }
    .title { display: flex; gap: 10px; align-items: center; margin-top: 4px; }
    h4 { margin: 0; font-family: Georgia, serif; font-size: 18px; }
    .sub { margin: 0; font-size: 12px; color: #a89f8a; }
    .purpose { margin: 4px 0; font-size: 13px; color: #ddd3bd; font-style: italic; }
    h5 { font-size: 11px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 12px 0 4px; }
    .chair { display: flex; gap: 8px; align-items: center; padding: 6px 8px; border-radius: 8px; background: #151d2a; border: 1px solid #29313f; margin-top: 6px; }
    .badge { flex: none; width: 32px; height: 32px; border-radius: 50%; display: grid; place-items: center; font: 700 12px Georgia, serif; color: #f4e7c5; }
    .who { flex: 1; display: flex; flex-direction: column; font-size: 13px; } .who span { font-size: 11px; color: #a89f8a; }
    .meters { display: flex; flex-direction: column; gap: 4px; margin-top: 8px; }
    .meters label { display: grid; grid-template-columns: 92px 1fr 28px; align-items: center; gap: 6px; font-size: 11px; color: #a89f8a; }
    .meters i { height: 5px; background: #1c2533; border-radius: 3px; overflow: hidden; display: block; }
    .meters b { display: block; height: 100%; background: #c9a35b; } .meters b.trust { background: #3fa66b; } .meters b.trust.low { background: #c8453b; } .meters b.ind { background: #6f86b5; }
    .meters span { text-align: right; color: #ddd3bd; }
    .powers { list-style: none; padding: 0; margin: 0; display: flex; flex-direction: column; gap: 3px; }
    .powers li { font-size: 12px; color: #c4baa4; background: #10161f; border-radius: 6px; padding: 5px 8px; position: relative; padding-right: 24px; }
    .powers b { color: #e6ebf3; margin-right: 4px; }
    .rules { margin: 0; padding-left: 20px; font-size: 12.5px; color: #ddd3bd; display: flex; flex-direction: column; gap: 3px; }
    .rules li { position: relative; padding-right: 20px; }
    .x { position: absolute; right: 4px; top: 2px; background: none !important; border: none !important; color: #a89f8a; cursor: pointer; padding: 0 4px !important; font-size: 14px; line-height: 1; }
    .x:hover { color: #f08a80; }
    .row { display: flex; gap: 6px; margin-top: 4px; } .row input, .row select { flex: 1; min-width: 0; }
    .btns { display: flex; flex-wrap: wrap; gap: 5px; margin-top: 4px; }
    .tiny { font-size: 11px; padding: 3px 9px !important; }
    .danger { border-color: #7a2630 !important; color: #f3b3ad !important; }
    .budget { font-size: 12px; color: #ddd3bd; margin: 0; }
    .pending { font-size: 12px; color: #c9a35b; margin: 0 0 4px; }
    textarea { width: 100%; box-sizing: border-box; resize: vertical; font: inherit; font-size: 13px; }
    .hint { font-size: 11px; color: #847c6a; margin: 2px 0 0; }
    .muted { color: #847c6a; font-size: 12px; }
    .log { list-style: none; padding: 0; margin: 0; display: flex; flex-direction: column; gap: 3px; font-size: 12px; color: #ddd3bd; }
    .log .li { display: inline-block; width: 14px; color: #a89f8a; }
    .log .d { color: #c9a35b; font-size: 11px; margin-right: 3px; }
    .log [data-kind='refused'] .li, .log [data-kind='demand'] .li { color: #f08a80; }
    .found { margin-top: 4px; }
    .form { display: flex; flex-direction: column; gap: 6px; padding: 8px; border-radius: 8px; background: #121b2e; border: 1px solid #29313f; margin-top: 4px; }
    .form label { display: flex; flex-direction: column; gap: 2px; font-size: 11px; color: #a89f8a; }
    .lbl { font-size: 11px; color: #a89f8a; }
    .tpls, .pick { display: flex; flex-wrap: wrap; gap: 4px; }
    .tpl, .pw { font-size: 11px; padding: 3px 8px !important; border-radius: 12px !important; }
    .tpl.on, .pw.on { background: #c9a35b !important; color: #1a2236 !important; border-color: #c9a35b !important; }
    .two { display: grid; grid-template-columns: 1fr 1fr; gap: 6px; }
  `,
  imports: [DecimalPipe, PortraitComponent],
})
export class InstitutionsComponent {
  readonly store = inject(GameStore);
  private readonly api = inject(ApiService);
  readonly code = input.required<string>();
  readonly mine = input(false);
  readonly Math = Math;

  readonly cat = signal<InstitutionCatalogue | null>(null);
  readonly openId = signal<string | null>(null);
  readonly form = signal(false);
  readonly tplId = signal('custom');
  readonly fName = signal(''); readonly fChair = signal(''); readonly fPurpose = signal('');
  readonly fPowers = signal<string[]>([]); readonly fSeats = signal(9); readonly fVoting = signal('majority');
  readonly fIndep = signal(40); readonly fRules = signal('');

  constructor() {
    void this.api.institutionsCatalogue().then(c => this.cat.set(c)).catch(() => undefined);
  }

  readonly nation = computed(() => this.store.game()?.nations[this.code()] ?? null);
  readonly bodies = computed(() => this.nation()?.bodies ?? []);
  readonly open = computed(() => this.bodies().find(b => b.id === this.openId()) ?? null);

  icon(kind: string) { return KIND_ICON[kind] ?? KIND_ICON['custom']; }
  logIcon(kind: string) { return LOG_ICON[kind] ?? '\u2022'; }
  initials(name: string) { return name.split(' ').map(p => p[0]).slice(0, 2).join(''); }
  money(v: number) { return fmtMoney(v); }
  powerLabel(id: string) { return this.cat()?.powers.find(p => p.id === id)?.label ?? id.replaceAll('_', ' '); }
  powerEffect(id: string) { return this.cat()?.powers.find(p => p.id === id)?.effect ?? ''; }
  addablePowers(b: Body) { return (this.cat()?.powers ?? []).filter(p => !b.powers.includes(p.id)); }
  votingLabel(b: Body) { return b.voting === 'chair' ? 'its chair alone' : b.voting; }
  needed(b: Body) {
    const n = b.voting === 'unanimity' ? b.seats : b.voting === 'supermajority' ? Math.ceil(b.seats * 2 / 3) : Math.floor(b.seats / 2) + 1;
    return `${n} of ${b.seats} to pass`;
  }
  recommended(b: Body) { return Math.max(0.01, (this.nation()?.gdp ?? 0) * 0.00003 * (1 + b.powers.length)); }
  packSize(b: Body) { return Math.max(1, Math.round(b.seats / 5)); }
  chair(b: Body) { return this.store.game()?.characters.find(c => c.nation === this.code() && c.role === b.id && c.alive && c.active) ?? null; }
  logOf(b: Body) { return [...b.log].reverse(); }

  change(b: Body, text: string, ask?: string) {
    if (ask && !confirm(ask)) return;
    void this.store.command({ type: 'change_institution', target: b.id, text });
  }
  addRule(b: Body, el: HTMLInputElement) {
    const v = clean(el.value);
    if (!v) return;
    this.change(b, 'rule=' + v);
    el.value = '';
  }
  instruct(b: Body, el: HTMLTextAreaElement) {
    const v = el.value.trim();
    if (!v) return;
    void this.store.command({ type: 'direct_institution', target: b.id, text: v });
    el.value = '';
  }
  dissolve(b: Body) {
    if (!confirm(`Dissolve the ${b.name}? Its chair leaves office${b.trust > 50 ? ', and a trusted body\u2019s end costs approval' : ''}.`)) return;
    this.openId.set(null);
    void this.store.command({ type: 'dissolve_institution', target: b.id });
  }

  startForm(t: InstitutionTemplate | null) {
    this.form.set(true);
    this.tplId.set(t?.id ?? 'custom');
    this.fName.set(t?.name ?? ''); this.fChair.set(t?.chair ?? ''); this.fPurpose.set(t?.purpose ?? '');
    this.fPowers.set(t ? [...t.powers] : []); this.fSeats.set(t?.seats ?? 9); this.fVoting.set(t?.voting ?? 'majority');
    this.fIndep.set(t?.independence ?? 40); this.fRules.set((t?.rules ?? []).join('\n'));
  }
  togglePower(id: string) {
    const max = this.cat()?.maxPowers ?? 5;
    this.fPowers.update(ps => ps.includes(id) ? ps.filter(p => p !== id) : ps.length >= max ? ps : [...ps, id]);
  }
  found() {
    const name = clean(this.fName());
    if (!name || !this.fPowers().length) return;
    const kind = this.tplId() === 'war_council' ? 'council' : this.tplId() === 'custom' ? 'custom' : this.tplId();
    const parts = [
      `kind=${kind}`, `powers=${this.fPowers().join(',')}`, `seats=${Math.max(1, Math.round(this.fSeats() || 1))}`,
      `voting=${this.fVoting()}`, `independence=${this.fIndep()}`,
    ];
    if (clean(this.fChair())) parts.push(`chair=${clean(this.fChair())}`);
    if (clean(this.fPurpose())) parts.push(`purpose=${clean(this.fPurpose())}`);
    for (const r of this.fRules().split('\n').map(clean).filter(Boolean)) parts.push(`rule=${r}`);
    void this.store.command({ type: 'create_institution', target: name, text: parts.join('; ') });
    this.form.set(false);
  }
}
