import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { GameStore } from '../game.store';
import { Character } from '../models';
import { FlagComponent } from '../shared/flag.component';
import { PortraitComponent } from '../shared/portrait.component';
import { InstitutionsComponent } from './institutions.component';
import { FactionsComponent } from './opinion-panel.component';

const CIVIL = ['head_of_state', 'head_of_government', 'foreign', 'finance', 'defence', 'intelligence', 'opposition'];

/** A person's portrait badge, record and memories. */
@Component({
  selector: 'wl-person',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PortraitComponent],
  template: `
    <div class="person" [class.open]="open()" (click)="open.set(!open())">
      <wl-portrait class="badge-p" [c]="c()" [size]="46" />
      <div class="info">
        <div class="name">{{ c().name }} <span class="age">{{ c().age }}</span>@if (isYou()) { <span class="you">You</span> }</div>
        <div class="title">{{ c().title }}{{ armyName() ? ' \u00b7 ' + armyName() : '' }}</div>
        <div class="traits">@for (t of c().traits; track t) { <span>{{ t }}</span> }</div>
        <div class="bars">
          <label>Skill <i><b [style.width.%]="c().skill * 10"></b></i></label>
          <label>Loyalty <i><b class="loy" [style.width.%]="c().loyalty" [class.low]="c().loyalty < 40"></b></i></label>
        </div>
        @if (talkable()) {
          <button type="button" class="talk" (click)="$event.stopPropagation(); store.talkTo({ characterId: c().id })" title="Speak to {{ c().name }} directly">&#128172; Talk</button>
        }
        @if (c().battles) { <div class="record">Battles {{ c().battles }} \u00b7 victories {{ c().victories }}</div> }
        @if (open()) {
          <ul class="memories">
            @for (m of memories(); track $index) { <li><span>{{ m.date }}</span> {{ m.text }}</li> }
            @empty { <li class="none">No memories yet.</li> }
          </ul>
        } @else if (memories().length) {
          <div class="last">\u201c{{ memories()[0].text }}\u201d</div>
        }
      </div>
    </div>
  `,
  styles: `
    .person { display: flex; gap: 10px; padding: 8px; border-radius: 8px; background: #151d2a; border: 1px solid #29313f; cursor: pointer; }
    .person.open { border-color: #c9a35b; }
    .badge-p { flex: none; margin-top: -2px; }
    .badge { flex: none; width: 40px; height: 40px; border-radius: 50%; display: grid; place-items: center; font: 700 14px Georgia, serif; color: #f4e7c5; border: 2px solid rgba(244,231,197,0.4); }
    .info { flex: 1; min-width: 0; }
    .you { margin-left: 6px; font-size: 10px; padding: 1px 6px; border-radius: 8px; background: #c9a35b; color: #1a2236; font-weight: 700; }
    .name { font-weight: 600; font-size: 14px; } .age { color: #847c6a; font-weight: 400; font-size: 12px; }
    .title { font-size: 12px; color: #a89f8a; }
    .traits { display: flex; flex-wrap: wrap; gap: 3px; margin: 4px 0; }
    .traits span { font-size: 10px; padding: 1px 6px; border-radius: 8px; background: #2a3342; color: #ddd3bd; }
    .bars { display: flex; gap: 10px; }
    .bars label { flex: 1; font-size: 10px; color: #847c6a; display: flex; flex-direction: column; gap: 2px; }
    .bars i { height: 4px; background: #1c2533; border-radius: 2px; overflow: hidden; display: block; }
    .bars b { display: block; height: 100%; background: #c9a35b; } .bars b.loy { background: #3fa66b; } .bars b.low { background: #c8453b; }
    .info { position: relative; }
    .talk { position: absolute; top: 0; right: 0; font-size: 11px; padding: 2px 8px !important; }
    .record { font-size: 11px; color: #ddd3bd; margin-top: 3px; }
    .last { font-size: 12px; color: #c4baa4; font-style: italic; margin-top: 4px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .memories { list-style: none; padding: 0; margin: 6px 0 0; font-size: 12px; color: #ddd3bd; display: flex; flex-direction: column; gap: 3px; }
    .memories span { color: #c9a35b; font-size: 11px; margin-right: 4px; } .none { color: #847c6a; }
  `,
})
export class PersonComponent {
  readonly store = inject(GameStore);
  /** Anyone alive and in office, except the player's own leader (that is you). */
  readonly talkable = computed(() => {
    const c = this.c(), g = this.store.game();
    if (!g || !c.alive || !c.active) return false;
    const me = this.store.player();
    return !(c.nation === g.playerNation && (c.id === g.playerCharacterId || c.name === me?.leader));
  });
  readonly c = input.required<Character>();
  readonly isYou = computed(() => !!this.store.game()?.playerCharacterId && this.store.game()?.playerCharacterId === this.c().id);
  readonly open = signal(false);
  readonly initials = computed(() => this.c().name.split(' ').map(p => p[0]).slice(0, 2).join(''));
  readonly memories = computed(() => [...this.c().memories].reverse());
  readonly armyName = computed(() => this.c().armyId ? this.store.game()?.armies.find(a => a.id === this.c().armyId)?.name ?? '' : '');
}

/** Government and high command of a nation. */
@Component({
  selector: 'wl-government-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PersonComponent, FlagComponent, InstitutionsComponent, FactionsComponent],
  template: `
    @if (nation(); as n) {
      <div class="head">
        <wl-flag [svg]="n.flag" [alt]="n.name + ' flag'" style="--flag-w: 54px" />
        <div>
          <h2>{{ n.name }}</h2>
          <p class="gov">{{ (n.government || "").replaceAll("_", " ") }}</p>
            <button type="button" class="tiny" (click)="store.redesignFlag(n.code)" title="Ask the AI to design a new flag in the background">Redesign flag</button>
        </div>
      </div>
      @if (n.code !== store.game()?.playerNation) {
        <button type="button" class="tiny" (click)="store.selectedNation.set(store.game()!.playerNation)">Show my government</button>
      }

      @if (k(); as k) {
        <p class="inst">{{ k.parliament ? (k.legislature || 'Parliament') + ' sits' : k.legislature ? k.legislature + ' (no parties)' : 'No legislature' }} · {{ k.elections ? 'elections held' : 'no elections' }}</p>
      }

      <h3>Government</h3>
      @for (c of civil(); track c.id) {
        <div class="row">
          <wl-person [c]="c" />
          @if (officeOf(c.role); as o) { <p class="portfolio">{{ portfolioLabel(o.portfolio) }}: {{ portfolioEffect(o.portfolio) }}</p> }
          @if (mine() && c.role !== 'head_of_state' && c.role !== 'opposition') {
            <div class="acts">
              <button type="button" class="tiny" (click)="replace(c)" title="Dismiss and appoint a successor">Replace</button>
              @if (officeOf(c.role); as o) { <button type="button" class="tiny" (click)="removeOffice(o.title)">Abolish office</button> }
            </div>
          }
        </div>
      }
      @for (o of vacant(); track o.id) { <p class="muted small">{{ o.title }}: vacant, filled next month.</p> }

      @if (k() && mine()) {
        <h3>Factions</h3>
        <wl-factions />
      }
      @if (k()) {
        <h3>Institutions</h3>
        <wl-institutions [code]="n.code" [mine]="mine()" />
      }

      @if (mine()) {
        <h3>Create a position</h3>
        <div class="regime">
          <input type="text" placeholder="Title, e.g. Minister of Propaganda" [value]="newTitle()" (input)="newTitle.set($any($event.target).value)" />
          <select [value]="newPortfolio()" (change)="newPortfolio.set($any($event.target).value)" title="What the office does">
            <option value="">Portfolio: guess from title</option>
            @for (p of portfolios; track p.id) { <option [value]="p.id">{{ p.label }}</option> }
          </select>
        </div>
        <p class="hint">{{ newPortfolio() ? portfolioEffect(newPortfolio()) : 'Picked from the title’s words, or Special (the game master decides).' }} Each office costs a little each month, and more than four start to weigh on stability.</p>
        <button type="button" class="tiny" [disabled]="!newTitle().trim() || createdCount() >= 8" (click)="createOffice()">Create office ({{ createdCount() }}/8)</button>
      }

      @if (mine() && k(); as k) {
        <h3>Reshape the state</h3>
        <div class="btns">
          @if (k.parliament) { <button type="button" class="tiny" (click)="inst('parliament=off', 'Dissolve ' + (k.legislature || 'parliament') + '? Approval and stability will fall.')">Dissolve {{ k.legislature || 'parliament' }}</button> }
          @else { <button type="button" class="tiny" (click)="inst('parliament=on')">Recall a parliament</button> }
          @if (k.elections) { <button type="button" class="tiny" (click)="inst('elections=off', 'Suspend elections?')">Suspend elections</button> }
          @else { <button type="button" class="tiny" (click)="inst('elections=on')">Restore elections</button> }
          @for (o of offices; track o.id) {
            @if (k.abolished.includes(o.id)) { <button type="button" class="tiny" (click)="inst('restore=' + o.id)">Restore {{ o.label }}</button> }
            @else if (o.id !== 'opposition') { <button type="button" class="tiny" (click)="inst('abolish=' + o.id, 'Abolish the office of ' + o.label + '? Its holder leaves office.')">Abolish {{ o.label }}</button> }
          }
        </div>
        <div class="regime">
          <input type="text" placeholder="New form of government, e.g. Absolute monarchy" [value]="regime()" (input)="regime.set($any($event.target).value)" />
          <button type="button" class="tiny" [disabled]="!regime().trim()" (click)="changeRegime()">Proclaim</button>
        </div>
        <div class="regime">
          <input type="text" [placeholder]="'Your title (now ' + myTitle() + ')'" [value]="title()" (input)="title.set($any($event.target).value)" />
          <button type="button" class="tiny" [disabled]="!title().trim()" (click)="retitle()">Take title</button>
        </div>
      }

      <h3>High command</h3>
      @for (c of command(); track c.id) {
        <div class="row"><wl-person [c]="c" />
          @if (mine()) { <div class="acts"><button type="button" class="tiny" (click)="replace(c)">Replace</button></div> }
        </div>
      }

      <h3>Generals ({{ generals().length }})</h3>
      @if (mine()) { <button type="button" class="tiny promote" (click)="promote()">Promote a new general</button> }
      @for (c of generals(); track c.id) { <wl-person [c]="c" /> }

      @if (fallen().length) {
        <h3>Departed</h3>
        <ul class="fallen">@for (c of fallen(); track c.id) { <li>{{ c.name }}, {{ c.title }} \u2014 {{ c.memories[c.memories.length - 1]?.text }}</li> }</ul>
      }
    }
  `,
  styles: `
    .head { display: flex; gap: 12px; align-items: center; margin-bottom: 8px; }
    h2 { margin: 0; font-family: Georgia, serif; font-size: 21px; }
    .gov { margin: 2px 0 4px; color: #a89f8a; font-size: 13px; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 16px 0 8px; }
    .row { display: flex; flex-direction: column; gap: 4px; margin-bottom: 6px; }
    wl-person { display: block; margin-bottom: 6px; }
    .acts { display: flex; justify-content: flex-end; margin-top: -4px; }
    .tiny { font-size: 11px; padding: 3px 9px !important; }
    .promote { margin-bottom: 8px; }
    .fallen { font-size: 12px; color: #a89f8a; padding-left: 16px; }
    .inst { margin: 0 0 4px; font-size: 12px; color: #c4baa4; }
    .btns { display: flex; flex-wrap: wrap; gap: 5px; }
    .regime { display: flex; gap: 6px; margin-top: 6px; } .regime input { flex: 1; min-width: 0; } .regime select { max-width: 45%; }
    .portfolio { margin: -4px 0 2px 4px; font-size: 11px; color: #c9a35b; }
    .hint { font-size: 11px; color: #847c6a; margin: 4px 0 6px; } .muted.small { font-size: 12px; color: #847c6a; margin: 2px 0; }
  `,
})
export class GovernmentPanelComponent {
  readonly store = inject(GameStore);
  readonly code = input<string | null>(null);

  readonly nation = computed(() => {
    const g = this.store.game();
    const c = this.code() ?? g?.playerNation;
    return g && c ? g.nations[c] ?? null : null;
  });
  readonly mine = computed(() => this.nation()?.code === this.store.game()?.playerNation);
  /** Modern institutions (1400 realms keep their courts). */
  readonly k = computed(() => this.store.medieval() ? null : this.nation()?.constitution ?? null);
  readonly offices = [
    { id: 'head_of_government', label: 'head of government' }, { id: 'foreign', label: 'foreign minister' }, { id: 'finance', label: 'finance minister' },
    { id: 'defence', label: 'defence minister' }, { id: 'intelligence', label: 'intelligence chief' }, { id: 'opposition', label: 'opposition' },
  ];
  readonly regime = signal('');
  readonly newTitle = signal('');
  readonly newPortfolio = signal('');
  readonly portfolios = [
    { id: 'economy', label: 'Economy', effect: 'raises productivity, so growth' },
    { id: 'revenue', label: 'Revenue', effect: 'collects more tax each month' },
    { id: 'security', label: 'Internal security', effect: 'suppresses unrest and plots, at some cost to approval' },
    { id: 'propaganda', label: 'Propaganda', effect: 'raises approval and war support' },
    { id: 'welfare', label: 'Welfare', effect: 'raises stability (costs double)' },
    { id: 'military', label: 'Military', effect: 'trains troops: better quality and manpower' },
    { id: 'science', label: 'Science', effect: 'speeds research' },
    { id: 'diplomacy', label: 'Diplomacy', effect: 'improves relations abroad' },
    { id: 'special', label: 'Special', effect: 'no fixed effect; the game master decides what it does' },
  ];
  private readonly created = computed(() => this.nation()?.constitution?.offices ?? []);
  readonly createdCount = computed(() => this.created().length);
  officeOf(role: string) { return this.created().find(o => o.id === role) ?? null; }
  portfolioLabel(id: string) { return this.portfolios.find(p => p.id === id)?.label ?? id; }
  portfolioEffect(id: string) { return this.portfolios.find(p => p.id === id)?.effect ?? ''; }
  readonly vacant = computed(() => this.created().filter(o => !this.everyone().some(c => c.role === o.id)));
  createOffice() {
    const t = this.newTitle().trim().replaceAll(';', ' ').replaceAll(',', ' ');
    if (!t) return;
    void this.store.command({ type: 'set_institutions', text: `create=${t}${this.newPortfolio() ? ':' + this.newPortfolio() : ''}` });
    this.newTitle.set(''); this.newPortfolio.set('');
  }
  removeOffice(title: string) {
    if (!confirm(`Abolish the office of ${title}? Its holder leaves government.`)) return;
    void this.store.command({ type: 'set_institutions', text: `remove=${title}` });
  }
  readonly title = signal('');
  readonly myTitle = computed(() => this.everyone().find(c => c.id === this.store.game()?.playerCharacterId)?.title ?? 'leader');
  inst(text: string, ask?: string) {
    if (ask && !confirm(ask)) return;
    void this.store.command({ type: 'set_institutions', text });
  }
  changeRegime() {
    const v = this.regime().trim();
    if (!v || !confirm(`Proclaim ${v}? Parliament, elections and offices will change to match.`)) return;
    void this.store.command({ type: 'set_government', text: v });
    this.regime.set('');
  }
  retitle() {
    const g = this.store.game(), v = this.title().trim();
    const role = this.everyone().find(c => c.id === g?.playerCharacterId)?.role ?? 'head_of_state';
    if (!v) return;
    void this.store.command({ type: 'set_institutions', text: `title:${role}=${v}` });
    this.title.set('');
  }
  private readonly everyone = computed(() => this.nation() ? this.store.cast(this.nation()!.code) : []);
  private rank(role: string) { const i = CIVIL.indexOf(role); return i >= 0 ? i : CIVIL.length - 1.5; }
  readonly civil = computed(() => this.everyone().filter(c => CIVIL.includes(c.role) || c.role.startsWith('office_')).sort((a, b) => this.rank(a.role) - this.rank(b.role)));
  readonly command = computed(() => this.everyone().filter(c => c.role === 'chief_of_staff' || c.role === 'admiral'));
  readonly generals = computed(() => this.everyone().filter(c => c.role === 'general').sort((a, b) => b.skill - a.skill));
  readonly fallen = computed(() => (this.store.game()?.characters ?? []).filter(c => c.nation === this.nation()?.code && (!c.alive || !c.active)).slice(-8).reverse());

  replace(c: Character) {
    if (!confirm(`Dismiss ${c.title} ${c.name}? They will remember it.`)) return;
    void this.store.command({ type: 'dismiss', target: c.id });
  }
  promote() { void this.store.command({ type: 'appoint', target: 'general', text: '' }); }
}
