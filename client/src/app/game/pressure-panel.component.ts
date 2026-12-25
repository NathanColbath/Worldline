import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { GameStore, fmtMoney } from '../game.store';
import { Treaty, Ultimatum } from '../models';

const MEASURES = [
  { id: 'trade', label: 'Trade embargo', effect: 'No trade between you. Both lose it; they lose growth.' },
  { id: 'finance', label: 'Financial', effect: 'Freeze assets, no loans or investment. Their markets and growth suffer.' },
  { id: 'arms', label: 'Arms embargo', effect: 'No arms sales. Their forces slowly degrade.' },
  { id: 'travel', label: 'Travel bans', effect: 'No flights; their elite are cut off. Stability falls.' },
];
const ALL = MEASURES.map(m => m.id);

/** Sanctions and ultimatums against one nation (or, for your own, everything in force). */
@Component({
  selector: 'wl-pressure-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (mine()) {
      <h3>Sanctions and ultimatums</h3>
      @if (!imposed().length && !against().length && !ultimatums().length) { <p class="muted small">None in force. Pick a nation to sanction it or send an ultimatum.</p> }
      @for (t of imposed(); track t.b) { <div class="line"><span>You sanction <b>{{ name(t.b) }}</b></span><em>{{ list(t) }}</em></div> }
      @for (t of against(); track t.a) { <div class="line neg"><span><b>{{ name(t.a) }}</b> sanctions you</span><em>{{ list(t) }}</em></div> }
      @for (u of ultimatums(); track u.id) { <div class="line" [class.neg]="u.to === me()"><span>{{ u.from === me() ? 'Your ultimatum to ' + name(u.to) : name(u.from) + '\\'s ultimatum to you' }}</span><em>{{ status(u) }}</em></div> }
      <p class="muted small">Credibility {{ credibility() }} / 100: how seriously your threats are taken. It rises when you make good on them and falls when you back down.</p>
    } @else {
      <h3>Sanctions</h3>
      <div class="measures">
        @for (m of measures; track m.id) {
          <label [title]="m.effect"><input type="checkbox" [checked]="active().includes(m.id) || pick().includes(m.id)" [disabled]="active().includes(m.id)" (change)="toggle(m.id)" />
            {{ m.label }}@if (active().includes(m.id)) { <i>in force</i> }</label>
        }
      </div>
      <div class="btns">
        <button type="button" class="tiny" [disabled]="!pick().length" (click)="impose()">{{ active().length ? 'Widen sanctions' : 'Impose sanctions' }}</button>
        @if (active().length) {
          <button type="button" class="tiny" (click)="coalition()" title="Ask your allies and friends to join; each decides for itself">Rally allies to join</button>
          <button type="button" class="tiny" (click)="lift()">Lift all</button>
        }
      </div>
      @if (theirs()) { <p class="muted small neg">{{ name(code()) }} sanctions you: {{ list(theirs()!) }}.</p> }
      @if (joined().length) { <p class="muted small">Also sanctioned by {{ joined().join(', ') }}.</p> }

      <h3>Ultimatum</h3>
      @if (pendingTo(); as u) {
        <p class="small">Pending: {{ u.summary }} · answer due in {{ deadline(u) }}, or {{ u.consequence === 'none' ? 'nothing stated' : u.consequence }}.</p>
      } @else {
        <div class="demands">
          <label><input type="checkbox" [checked]="d().pay" (change)="set('pay', !d().pay)" /> Pay</label>
          @if (d().pay) { <input type="number" min="0.1" step="1" [value]="payAmount()" (input)="payAmount.set(+$any($event.target).value)" /> <span class="muted small">{{ money(payAmount()) }}</span> }
          <label><input type="checkbox" [checked]="d().cede" (change)="set('cede', !d().cede)" /> Hand over a province</label>
          @if (d().cede) {
            <select [value]="cedeProv()" (change)="cedeProv.set($any($event.target).value)">
              <option value="">Choose…</option>
              @for (p of theirProvinces(); track p.id) { <option [value]="p.id">{{ p.name }}{{ p.border ? ' (border)' : '' }}</option> }
            </select>
          }
          @if (theySanctionMe()) { <label><input type="checkbox" [checked]="d().lift" (change)="set('lift', !d().lift)" /> Lift their sanctions on you</label> }
          @if (theirAllies().length) {
            <label><input type="checkbox" [checked]="d().breakAlliance" (change)="set('breakAlliance', !d().breakAlliance)" /> Break an alliance</label>
            @if (d().breakAlliance) {
              <select [value]="allyPick()" (change)="allyPick.set($any($event.target).value)">
                <option value="">With…</option>
                @for (a of theirAllies(); track a) { <option [value]="a">{{ name(a) }}</option> }
              </select>
            }
          }
          <label><input type="checkbox" [checked]="d().access" (change)="set('access', !d().access)" /> Open their borders to your armies</label>
          @if (atWar()) { <label><input type="checkbox" [checked]="d().peace" (change)="set('peace', !d().peace)" /> Make peace</label> }
          @if (borders()) { <label><input type="checkbox" [checked]="d().withdraw" (change)="set('withdraw', !d().withdraw)" /> Pull troops back from your border</label> }
          <input type="text" placeholder="Anything else, in words (optional)" [value]="custom()" (input)="custom.set($any($event.target).value)" />
        </div>
        <div class="row">
          <select [value]="consequence()" (change)="consequence.set($any($event.target).value)" title="What happens if they refuse">
            <option value="war">Or war</option><option value="sanctions">Or sanctions</option><option value="none">No stated threat</option>
          </select>
          <select [value]="months()" (change)="months.set(+$any($event.target).value)" title="Time to answer">
            @for (m of [1, 2, 3, 6]; track m) { <option [value]="m">{{ m }} month{{ m > 1 ? 's' : '' }}</option> }
          </select>
          <button type="button" class="tiny danger" [disabled]="!spec()" (click)="send()">Send ultimatum</button>
        </div>
        <p class="muted small">They weigh your strength and allies against theirs, how much you ask, your credibility ({{ credibility() }}) and their leader's temper. If they refuse, you decide whether to make good on the threat.</p>
      }
      @for (u of pastTo(); track u.id) { <p class="muted small">{{ status(u) }}: {{ u.summary }}{{ u.outcome ? ' — ' + u.outcome : '' }}</p> }
    }
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 16px 0 8px; }
    .muted { color: #847c6a; } .small { font-size: 12px; } .neg { color: #e08a80; }
    .measures, .demands { display: flex; flex-direction: column; gap: 4px; font-size: 12px; }
    .measures label, .demands label { display: flex; align-items: center; gap: 6px; cursor: pointer; }
    .measures i { font-style: normal; font-size: 10px; color: #c9a35b; margin-left: 4px; }
    .demands input[type=number] { width: 90px; margin-left: 22px; } .demands select { margin-left: 22px; } .demands input[type=text] { margin-top: 4px; }
    .btns, .row { display: flex; gap: 6px; flex-wrap: wrap; margin-top: 8px; } .row select { flex: 1; min-width: 0; }
    .line { display: flex; justify-content: space-between; gap: 8px; font-size: 12px; padding: 3px 0; border-bottom: 1px solid #232b38; }
    .line em { color: #a89f8a; font-style: normal; text-align: right; }
    .tiny { font-size: 11px; padding: 3px 9px !important; } .danger { border-color: #8a3a33 !important; }
  `,
})
export class PressurePanelComponent {
  readonly store = inject(GameStore);
  readonly code = input.required<string>();
  readonly measures = MEASURES;
  readonly pick = signal<string[]>([]);
  readonly d = signal({ pay: false, cede: false, lift: false, breakAlliance: false, access: false, peace: false, withdraw: false });
  readonly payAmount = signal(10);
  readonly cedeProv = signal('');
  readonly allyPick = signal('');
  readonly custom = signal('');
  readonly consequence = signal('war');
  readonly months = signal(2);

  readonly me = computed(() => this.store.game()?.playerNation ?? '');
  readonly mine = computed(() => this.code() === this.me());
  name(c: string) { return this.store.nationName(c); }
  money(v: number) { return fmtMoney(v); }
  private treaties = computed(() => (this.store.game()?.treaties ?? []).filter(t => t.type === 'sanctions'));
  measuresOf(t: Treaty) { return t.measures?.length ? t.measures : ALL; }
  list(t: Treaty) { return this.measuresOf(t).map(m => MEASURES.find(x => x.id === m)?.label.toLowerCase() ?? m).join(', '); }
  readonly imposed = computed(() => this.treaties().filter(t => t.a === this.me()));
  readonly against = computed(() => this.treaties().filter(t => t.b === this.me()));
  private readonly allUlt = computed<Ultimatum[]>(() => this.store.game()?.ultimatums ?? []);
  readonly ultimatums = computed(() => this.allUlt().filter(u => (u.from === this.me() || u.to === this.me()) && u.status === 'pending'));
  readonly credibility = computed(() => Math.round(this.store.game()?.credibility?.[this.me()] ?? 60));
  readonly mineOn = computed(() => this.treaties().find(t => t.a === this.me() && t.b === this.code()) ?? null);
  readonly active = computed(() => this.mineOn() ? this.measuresOf(this.mineOn()!) : []);
  readonly theirs = computed(() => this.treaties().find(t => t.a === this.code() && t.b === this.me()) ?? null);
  readonly theySanctionMe = computed(() => !!this.theirs());
  readonly joined = computed(() => this.treaties().filter(t => t.b === this.code() && t.a !== this.me()).map(t => this.name(t.a)));
  readonly pendingTo = computed(() => this.allUlt().find(u => u.from === this.me() && u.to === this.code() && u.status === 'pending') ?? null);
  readonly pastTo = computed(() => this.allUlt().filter(u => u.from === this.me() && u.to === this.code() && u.status !== 'pending').slice(-3).reverse());
  readonly borders = computed(() => this.theirProvinces().some(p => p.border));
  readonly atWar = computed(() => this.store.atWar(this.me(), this.code()));
  readonly theirAllies = computed(() => (this.store.game()?.treaties ?? []).filter(t => t.type === 'alliance' && (t.a === this.code() || t.b === this.code()))
    .map(t => (t.a === this.code() ? t.b : t.a)).filter(c => c !== this.me()));
  readonly theirProvinces = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    const me = this.me();
    return Object.values(g.provinces).filter(p => p.owner === this.code() && !p.isCapital)
      .map(p => ({ id: p.id, name: p.name, border: p.neighbors.some(n => g.provinces[n]?.owner === me) }))
      .sort((a, b) => +b.border - +a.border || a.name.localeCompare(b.name));
  });

  toggle(m: string) { this.pick.update(l => l.includes(m) ? l.filter(x => x !== m) : [...l, m]); }
  impose() {
    const ms = this.pick();
    void this.store.command({ type: 'sanction', target: this.code(), text: ms.length === ALL.length ? '' : ms.join(',') });
    this.pick.set([]);
  }
  coalition() { void this.store.command({ type: 'call_sanctions', target: this.code() }); }
  lift() { if (confirm(`Lift all your sanctions on ${this.name(this.code())}?`)) void this.store.command({ type: 'lift_sanctions', target: this.code() }); }
  set(k: keyof ReturnType<typeof this.d>, v: boolean) { this.d.update(x => ({ ...x, [k]: v })); }

  readonly spec = computed(() => {
    const d = this.d(), out: string[] = [];
    if (d.pay && this.payAmount() > 0) out.push(`pay=${this.payAmount()}`);
    if (d.cede && this.cedeProv()) out.push(`cede=${this.cedeProv()}`);
    if (d.lift) out.push('lift_sanctions');
    if (d.breakAlliance && this.allyPick()) out.push(`break_alliance=${this.allyPick()}`);
    if (d.access) out.push('access');
    if (d.peace) out.push('peace');
    if (d.withdraw) out.push('withdraw');
    const c = this.custom().trim().replaceAll(';', ',');
    if (c) out.push(`custom=${c}`);
    return out.join('; ');
  });
  send() {
    const s = this.spec();
    if (!s || !confirm(`Send this ultimatum to ${this.name(this.code())}? Opinion of you falls whatever they answer.`)) return;
    void this.store.command({ type: 'ultimatum', target: this.code(), text: s, province: this.consequence(), amount: this.months() });
    this.d.set({ pay: false, cede: false, lift: false, breakAlliance: false, access: false, peace: false, withdraw: false });
    this.custom.set(''); this.cedeProv.set(''); this.allyPick.set('');
  }
  deadline(u: Ultimatum) {
    const g = this.store.game();
    if (!g) return '';
    const months = u.deadline - g.turn;
    return months <= 0 ? 'now' : `${months} month${months > 1 ? 's' : ''}`;
  }
  status(u: Ultimatum) {
    return ({ pending: `answer due in ${this.deadline(u)}`, accepted: 'Accepted', rejected: 'Refused', enforced: 'Refused; threat carried out', backed_down: 'Refused; threat not carried out', lapsed: 'Lapsed' } as Record<string, string>)[u.status] ?? u.status;
  }
}
