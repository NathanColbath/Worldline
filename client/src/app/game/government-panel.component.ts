import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { GameStore } from '../game.store';
import { Character } from '../models';
import { FlagComponent } from '../shared/flag.component';

const CIVIL = ['head_of_state', 'head_of_government', 'foreign', 'finance', 'defence', 'intelligence', 'opposition'];

/** A person's portrait badge, record and memories. */
@Component({
  selector: 'wl-person',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="person" [class.open]="open()" (click)="open.set(!open())">
      <div class="badge" [style.background]="'hsl(' + c().hue + ', 35%, 32%)'">{{ initials() }}</div>
      <div class="info">
        <div class="name">{{ c().name }} <span class="age">{{ c().age }}</span></div>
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
    .person { display: flex; gap: 10px; padding: 8px; border-radius: 8px; background: #16213a; border: 1px solid #243250; cursor: pointer; }
    .person.open { border-color: #d9b45b; }
    .badge { flex: none; width: 40px; height: 40px; border-radius: 50%; display: grid; place-items: center; font: 700 14px Georgia, serif; color: #f4e7c5; border: 2px solid rgba(244,231,197,0.4); }
    .info { flex: 1; min-width: 0; }
    .name { font-weight: 600; font-size: 14px; } .age { color: #7d889e; font-weight: 400; font-size: 12px; }
    .title { font-size: 12px; color: #9aa6bd; }
    .traits { display: flex; flex-wrap: wrap; gap: 3px; margin: 4px 0; }
    .traits span { font-size: 10px; padding: 1px 6px; border-radius: 8px; background: #26344f; color: #cfd6e4; }
    .bars { display: flex; gap: 10px; }
    .bars label { flex: 1; font-size: 10px; color: #7d889e; display: flex; flex-direction: column; gap: 2px; }
    .bars i { height: 4px; background: #1d2a44; border-radius: 2px; overflow: hidden; display: block; }
    .bars b { display: block; height: 100%; background: #d9b45b; } .bars b.loy { background: #3fa66b; } .bars b.low { background: #c8453b; }
    .info { position: relative; }
    .talk { position: absolute; top: 0; right: 0; font-size: 11px; padding: 2px 8px !important; }
    .record { font-size: 11px; color: #cfd6e4; margin-top: 3px; }
    .last { font-size: 12px; color: #b8c0d0; font-style: italic; margin-top: 4px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .memories { list-style: none; padding: 0; margin: 6px 0 0; font-size: 12px; color: #cfd6e4; display: flex; flex-direction: column; gap: 3px; }
    .memories span { color: #d9b45b; font-size: 11px; margin-right: 4px; } .none { color: #7d889e; }
  `,
})
export class PersonComponent {
  readonly store = inject(GameStore);
  /** Anyone alive and in office, except the player's own leader (that is you). */
  readonly talkable = computed(() => {
    const c = this.c(), g = this.store.game();
    if (!g || !c.alive || !c.active) return false;
    const me = this.store.player();
    return !(c.nation === g.playerNation && (c.name === me?.leader || c.role === 'head_of_government'));
  });
  readonly c = input.required<Character>();
  readonly open = signal(false);
  readonly initials = computed(() => this.c().name.split(' ').map(p => p[0]).slice(0, 2).join(''));
  readonly memories = computed(() => [...this.c().memories].reverse());
  readonly armyName = computed(() => this.c().armyId ? this.store.game()?.armies.find(a => a.id === this.c().armyId)?.name ?? '' : '');
}

/** Government and high command of a nation. */
@Component({
  selector: 'wl-government-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PersonComponent, FlagComponent],
  template: `
    @if (nation(); as n) {
      <div class="head">
        <wl-flag [svg]="n.flag" [alt]="n.name + ' flag'" style="--flag-w: 54px" />
        <div>
          <h2>{{ n.name }}</h2>
          <p class="gov">{{ n.government }}</p>
            <button type="button" class="tiny" (click)="store.redesignFlag(n.code)" title="Ask the AI to design a new flag in the background">Redesign flag</button>
        </div>
      </div>
      @if (n.code !== store.game()?.playerNation) {
        <button type="button" class="tiny" (click)="store.selectedNation.set(store.game()!.playerNation)">Show my government</button>
      }

      <h3>Government</h3>
      @for (c of civil(); track c.id) {
        <div class="row">
          <wl-person [c]="c" />
          @if (mine() && c.role !== 'head_of_state' && c.role !== 'opposition') {
            <div class="acts">
              <button type="button" class="tiny" (click)="replace(c)" title="Dismiss and appoint a successor">Replace</button>
            </div>
          }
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
    .gov { margin: 2px 0 4px; color: #9aa6bd; font-size: 13px; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #9aa6bd; margin: 16px 0 8px; }
    .row { display: flex; flex-direction: column; gap: 4px; margin-bottom: 6px; }
    wl-person { display: block; margin-bottom: 6px; }
    .acts { display: flex; justify-content: flex-end; margin-top: -4px; }
    .tiny { font-size: 11px; padding: 3px 9px !important; }
    .promote { margin-bottom: 8px; }
    .fallen { font-size: 12px; color: #9aa6bd; padding-left: 16px; }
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
  private readonly everyone = computed(() => this.nation() ? this.store.cast(this.nation()!.code) : []);
  readonly civil = computed(() => this.everyone().filter(c => CIVIL.includes(c.role)).sort((a, b) => CIVIL.indexOf(a.role) - CIVIL.indexOf(b.role)));
  readonly command = computed(() => this.everyone().filter(c => c.role === 'chief_of_staff' || c.role === 'admiral'));
  readonly generals = computed(() => this.everyone().filter(c => c.role === 'general').sort((a, b) => b.skill - a.skill));
  readonly fallen = computed(() => (this.store.game()?.characters ?? []).filter(c => c.nation === this.nation()?.code && (!c.alive || !c.active)).slice(-8).reverse());

  replace(c: Character) {
    if (!confirm(`Dismiss ${c.title} ${c.name}? They will remember it.`)) return;
    void this.store.command({ type: 'dismiss', target: c.id });
  }
  promote() { void this.store.command({ type: 'appoint', target: 'general', text: '' }); }
}
