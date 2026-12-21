import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { GameStore, fmtMoney } from '../game.store';
import { Character, Conversation, Deal } from '../models';
import { FlagComponent } from '../shared/flag.component';

const DEAL_ICONS: Record<string, string> = {
  trade_deal: '\u2696', form_alliance: '\u{1F91D}', non_aggression: '\u{1F54A}', military_access: '\u{1F6E3}',
  transfer_money: '\u{1F4B0}', lift_sanctions: '\u{1F513}', make_peace: '\u{1F3F3}', promise: '\u270D', order: '\u{1F396}',
};

/** Direct talks: a list of conversations and the open chat with one person. */
@Component({
  selector: 'wl-talks-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, FlagComponent],
  template: `
    <section class="panel">
      <aside class="list">
        <header>
          <strong>Talks</strong>
          <button type="button" class="summit-btn" (click)="startSummit()" title="Bring several nations to one table">+ Summit</button>
          <button type="button" class="x" (click)="close()" title="Close">\u2715</button>
        </header>
        <div class="new">
          <input type="search" placeholder="Talk to a nation or person\u2026" [ngModel]="query()" (ngModelChange)="query.set($event)" />
          @if (query().trim().length > 1) {
            <ul class="results">
              @for (r of results(); track r.key) {
                <li (click)="pick(r)"><wl-flag [svg]="flag(r.nation)" style="--flag-w: 18px" /><span>{{ r.label }}</span><em>{{ r.sub }}</em></li>
              } @empty { <li class="none">No match.</li> }
            </ul>
          }
        </div>
        <ul class="convs">
          @for (c of store.conversations(); track c.id) {
            <li [class.on]="c.id === store.talkOpen()" [class.unread]="c.unread" (click)="store.openConversation(c.id)">
              @if (c.summit) {
                <div class="badge sm summit-badge" title="Summit">\u{1F3DB}</div>
                <div class="meta">
                  <div class="who">{{ c.subject }} @if (c.unread) { <b class="dot"></b> }</div>
                  <div class="sub">@for (p of delegates(c); track p.id) { <wl-flag [svg]="flag(p.nation)" style="--flag-w: 14px" /> }</div>
                </div>
              } @else {
                <div class="badge sm" [style.background]="hue(personOf(c))">{{ initials(personOf(c)?.name) }}</div>
                <div class="meta">
                  <div class="who">{{ personOf(c)?.name ?? '?' }} @if (c.unread) { <b class="dot"></b> }</div>
                  <div class="sub"><wl-flag [svg]="flag(c.nation)" style="--flag-w: 14px" /> {{ c.subject }}</div>
                </div>
              }
              @if (openDeals(c) > 0) { <span class="pending" title="Deals awaiting your signature">{{ openDeals(c) }}</span> }
            </li>
          } @empty { <li class="none">No conversations yet. Search above, or use Talk on anyone in the People tab.</li> }
        </ul>
      </aside>

      <div class="chat">
        @if (store.talkOpen() === 'summit') {
          <div class="convene">
            <h3>Convene a summit</h3>
            <p class="muted">Invite two to eight nations. Their foreign ministers (or leaders) attend; you can invite anyone else once it starts.</p>
            <input type="text" placeholder="Subject (optional), e.g. Baltic security" [ngModel]="summitSubject()" (ngModelChange)="summitSubject.set($event)" />
            <div class="picked">
              @for (code of summitNations(); track code) {
                <span class="tag"><wl-flag [svg]="flag(code)" style="--flag-w: 16px" /> {{ store.nationName(code) }}
                  <button type="button" (click)="toggleNation(code)" title="Remove">\u2715</button></span>
              } @empty { <span class="muted">No nations yet.</span> }
            </div>
            <input type="search" placeholder="Add a nation\u2026" [ngModel]="nationQuery()" (ngModelChange)="nationQuery.set($event)" />
            <ul class="picker">
              @for (n of nationChoices(); track n.code) {
                <li (click)="toggleNation(n.code); nationQuery.set('')"><wl-flag [svg]="n.flag" style="--flag-w: 18px" /> {{ n.name }}
                  <em [class.neg]="store.opinion(me(), n.code) < 0">{{ store.opinion(me(), n.code) }}</em></li>
              }
            </ul>
            <div class="row-end">
              <button type="button" class="ghost" (click)="store.talkOpen.set('')">Cancel</button>
              <button type="button" class="sign" [disabled]="summitNations().length < 2 || store.busy()"
                      (click)="store.conveneSummit(summitNations(), summitSubject())">Convene summit</button>
            </div>
          </div>
        } @else if (conv()?.summit || person()) {
          @if (conv()?.summit) {
            <header class="who-head">
              <div class="badge summit-badge">\u{1F3DB}</div>
              <div class="id"><div class="name">{{ conv()!.subject }}</div><div class="title">Summit \u00b7 click a delegate to give them the floor</div></div>
            </header>
            <div class="delegates">
              @for (p of delegates(conv()!); track p.id) {
                <div class="delegate" [title]="p.title + ' of ' + store.nationName(p.nation) + ' \u2014 click to let them speak'">
                  <button type="button" class="floor" (click)="store.giveFloor(p.id)" [disabled]="store.talking()">
                    <span class="badge xs" [style.background]="hue(p)">{{ initials(p.name) }}</span>
                    <wl-flag [svg]="flag(p.nation)" style="--flag-w: 16px" />
                    <span class="dname">{{ p.name }}</span>
                    @if (p.nation !== me()) { <em [class.neg]="store.opinion(me(), p.nation) < 0">{{ store.opinion(me(), p.nation) }}</em> }
                  </button>
                  <button type="button" class="kick" (click)="store.changeGuests(conv()!.id, { remove: p.id })" title="Ask them to leave">\u2715</button>
                </div>
              }
              <div class="invite">
                <input type="search" placeholder="+ Invite\u2026" [ngModel]="inviteQuery()" (ngModelChange)="inviteQuery.set($event)" />
                @if (inviteQuery().trim().length > 1) {
                  <ul class="results">
                    @for (r of inviteResults(); track r.key) {
                      <li (click)="invite(r.add)"><wl-flag [svg]="flag(r.nation)" style="--flag-w: 18px" /><span>{{ r.label }}</span><em>{{ r.sub }}</em></li>
                    } @empty { <li class="none">No match.</li> }
                  </ul>
                }
              </div>
            </div>
          } @else if (person(); as p) {
          <header class="who-head">
            <div class="badge" [style.background]="hue(p)">{{ initials(p.name) }}</div>
            <div class="id">
              <div class="name">{{ p.name }}</div>
              <div class="title"><wl-flag [svg]="flag(p.nation)" style="--flag-w: 16px" /> {{ p.title }} \u00b7 {{ store.nationName(p.nation) }}</div>
            </div>
            @if (p.nation !== me()) {
              <div class="rel" [class.neg]="opinion() < 0" title="Their opinion of you">{{ opinion() > 0 ? '+' : '' }}{{ opinion() }}</div>
            } @else {
              <div class="rel" [class.neg]="p.loyalty < 40" title="Loyalty">{{ p.loyalty }}</div>
            }
          </header>
          <div class="traits">
            @for (t of p.traits; track t) { <span>{{ t }}</span> }
            @if (!canSign(p)) { <span class="warn">{{ p.nation === me() ? (isStaff(p) ? 'Your officer: can draft orders' : 'Your own official') : 'Cannot sign treaties' }}</span> }
          </div>
          }

          <div class="lines" #scroller>
            @if (!conv()) {
              <p class="hint">Start the conversation. Ask about their intentions, propose a deal, offer aid, make a threat, or ask for advice.
                What is said here is remembered, and the game master hears about it at the end of the month.</p>
            }
            @for (l of conv()?.lines ?? []; track $index) {
              @if (l.role === 'note') { <div class="note">{{ l.text }}</div> }
              @else {
                <div class="msg" [class.mine]="l.role === 'player'">
                  @if (conv()?.summit && l.role === 'them') {
                    <div class="spk"><span class="badge xs" [style.background]="hue(store.character(l.speakerId ?? ''))">{{ initials(l.speaker) }}</span>
                      <wl-flag [svg]="flag(store.character(l.speakerId ?? '')?.nation ?? '')" style="--flag-w: 14px" /></div>
                  }
                  <div class="bubble">{{ l.text }}</div>
                  <div class="stamp">{{ l.role === 'player' ? 'You' : l.speaker }} \u00b7 {{ l.date }}</div>
                </div>
              }
            }
            @if (store.talking()) { <div class="msg"><div class="bubble typing"><i></i><i></i><i></i></div></div> }
            @for (d of offered(); track d.id) {
              <div class="deal">
                <span class="ico">{{ icon(d) }}</span>
                <div class="what">
                  <strong>{{ describe(d) }}</strong>
                  @if (d.summary && d.summary !== describe(d)) { <small>{{ d.summary }}</small> }
                </div>
                <button type="button" class="sign" (click)="settle(d, 'sign')" [disabled]="store.busy()">{{ d.type === 'order' ? 'Issue order' : 'Sign' }}</button>
                <button type="button" class="ghost" (click)="settle(d, 'decline')" [disabled]="store.busy()">{{ d.type === 'order' ? 'Cancel' : 'Decline' }}</button>
              </div>
            }
          </div>

          <form class="compose" (submit)="send($event)">
            <textarea rows="2" [(ngModel)]="text" name="text" [placeholder]="conv()?.summit ? 'Address the summit (name a delegate to ask them directly)\u2026' : 'Say something to ' + (person()?.name ?? '') + '\u2026'"
                      (keydown.enter)="enter($event)" [disabled]="store.talking()"></textarea>
            <button type="submit" [disabled]="store.talking() || !text.trim()">Send</button>
          </form>
          @if (suggestions().length && !(conv()?.lines?.length)) {
            <div class="sugg">@for (s of suggestions(); track s) { <button type="button" class="chip" (click)="text = s">{{ s }}</button> }</div>
          }
        } @else {
          <div class="empty">
            <p>Speak to foreign leaders, envoys, your own ministers and generals.</p>
            <p class="muted">Leaders, heads of government and foreign ministers can agree treaties, which you then sign here. Everyone remembers what you said.</p>
          </div>
        }
      </div>
    </section>
  `,
  styles: `
    .panel { display: grid; grid-template-columns: 220px 1fr; width: min(640px, calc(100vw - 740px)); min-width: 520px; height: 100%; background: rgba(12, 18, 31, 0.97);
      border: 1px solid #26344f; border-radius: 12px; overflow: hidden; box-shadow: 0 10px 40px rgba(0,0,0,0.5); }
    .list { border-right: 1px solid #1f2b44; display: flex; flex-direction: column; min-height: 0; }
    .list header { display: flex; align-items: center; justify-content: space-between; padding: 10px 12px 6px; font-family: Georgia, serif; font-size: 17px; }
    .summit-btn { margin-left: auto; margin-right: 6px; font-size: 11px; padding: 3px 9px !important; }
    .summit-badge { background: #3b2f12 !important; font-size: 18px !important; }
    .badge.xs { width: 22px; height: 22px; font-size: 9px; border-width: 1px; }
    .delegates { display: flex; flex-wrap: wrap; gap: 6px; padding: 4px 14px 8px; border-bottom: 1px solid #1f2b44; align-items: center; }
    .delegate { display: flex; align-items: center; background: #16213a; border: 1px solid #26344f; border-radius: 16px; }
    .floor { display: flex; gap: 5px; align-items: center; background: none !important; border: none !important; padding: 3px 4px 3px 4px !important; color: #e0e1dd !important; cursor: pointer; font-size: 12px; }
    .floor:hover .dname { text-decoration: underline; }
    .floor em { font-style: normal; font-size: 11px; color: #3fa66b; } .floor em.neg { color: #e0705f; }
    .kick { background: none !important; border: none !important; color: #7d889e !important; padding: 0 8px 0 2px !important; cursor: pointer; font-size: 11px; }
    .invite { position: relative; } .invite input { width: 120px; font-size: 12px; }
    .invite .results { top: 30px; left: 0; right: auto; width: 240px; }
    .spk { display: flex; gap: 4px; align-items: center; margin-bottom: 2px; }
    .convene { padding: 14px 16px; display: flex; flex-direction: column; gap: 8px; overflow-y: auto; }
    .convene h3 { margin: 0; font-family: Georgia, serif; font-weight: 400; font-size: 19px; }
    .picked { display: flex; flex-wrap: wrap; gap: 5px; min-height: 26px; align-items: center; }
    .tag { display: flex; gap: 5px; align-items: center; background: #1f2c48; border-radius: 14px; padding: 3px 4px 3px 8px; font-size: 12px; }
    .tag button { background: none !important; border: none !important; color: #9aa6bd !important; padding: 0 4px !important; cursor: pointer; }
    .picker { list-style: none; margin: 0; padding: 0; max-height: 300px; overflow-y: auto; }
    .picker li { display: flex; gap: 7px; align-items: center; padding: 5px 6px; border-radius: 6px; cursor: pointer; font-size: 13px; }
    .picker li:hover { background: #16213a; } .picker em { margin-left: auto; font-style: normal; color: #3fa66b; font-size: 12px; } .picker em.neg { color: #e0705f; }
    .row-end { display: flex; justify-content: flex-end; gap: 8px; }
    .x { background: none !important; border: none !important; color: #9aa6bd !important; cursor: pointer; }
    .new { padding: 0 10px 8px; position: relative; }
    .new input { width: 100%; box-sizing: border-box; }
    .results { position: absolute; left: 10px; right: 10px; top: 34px; z-index: 3; list-style: none; margin: 0; padding: 4px; background: #16213a; border: 1px solid #2c3d5e; border-radius: 8px; max-height: 260px; overflow: auto; }
    .results li { display: flex; gap: 6px; align-items: center; padding: 5px 6px; border-radius: 6px; cursor: pointer; font-size: 13px; }
    .results li:hover { background: #22304d; } .results em { margin-left: auto; color: #7d889e; font-size: 11px; font-style: normal; }
    .convs { list-style: none; margin: 0; padding: 0 6px 8px; overflow-y: auto; flex: 1; }
    .convs li { display: flex; gap: 8px; align-items: center; padding: 7px 6px; border-radius: 8px; cursor: pointer; }
    .convs li:hover { background: #16213a; } .convs li.on { background: #1f2c48; }
    .convs li.unread .who { color: #f4e7c5; font-weight: 700; }
    .meta { min-width: 0; flex: 1; } .who { font-size: 13px; display: flex; gap: 5px; align-items: center; }
    .sub { font-size: 11px; color: #8994a9; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; display: flex; gap: 4px; align-items: center; }
    .dot { width: 7px; height: 7px; border-radius: 50%; background: #d9b45b; display: inline-block; }
    .pending { background: #d9b45b; color: #12100b; border-radius: 9px; padding: 0 6px; font-size: 11px; font-weight: 700; }
    .none { color: #7d889e; font-size: 12px; padding: 8px; cursor: default !important; }
    .badge { flex: none; width: 42px; height: 42px; border-radius: 50%; display: grid; place-items: center; font: 700 15px Georgia, serif; color: #f4e7c5; border: 2px solid rgba(244,231,197,0.4); }
    .badge.sm { width: 30px; height: 30px; font-size: 11px; }
    .chat { display: flex; flex-direction: column; min-height: 0; }
    .who-head { display: flex; gap: 10px; align-items: center; padding: 10px 14px 4px; }
    .id { flex: 1; min-width: 0; } .name { font-family: Georgia, serif; font-size: 17px; }
    .title { font-size: 12px; color: #9aa6bd; display: flex; gap: 5px; align-items: center; }
    .rel { font: 700 15px ui-monospace, monospace; color: #3fa66b; background: #142a1f; padding: 3px 8px; border-radius: 8px; } .rel.neg { color: #e0705f; background: #2e1517; }
    .traits { display: flex; flex-wrap: wrap; gap: 4px; padding: 2px 14px 8px; border-bottom: 1px solid #1f2b44; }
    .traits span { font-size: 10px; padding: 1px 7px; border-radius: 8px; background: #26344f; color: #cfd6e4; } .traits .warn { background: #3b2f12; color: #e6c779; }
    .lines { flex: 1; overflow-y: auto; padding: 12px 14px; display: flex; flex-direction: column; gap: 8px; }
    .hint { color: #8994a9; font-size: 13px; line-height: 1.5; }
    .msg { display: flex; flex-direction: column; align-items: flex-start; max-width: 85%; }
    .msg.mine { align-self: flex-end; align-items: flex-end; }
    .bubble { background: #1b2740; border: 1px solid #2a3a5a; padding: 8px 11px; border-radius: 12px 12px 12px 3px; font-size: 14px; line-height: 1.45; white-space: pre-wrap; }
    .msg.mine .bubble { background: #2b3d24; border-color: #3f5a33; border-radius: 12px 12px 3px 12px; }
    .stamp { font-size: 10px; color: #6f7a90; margin-top: 2px; }
    .note { align-self: center; font-size: 11px; color: #9aa6bd; background: #141d30; padding: 2px 10px; border-radius: 10px; }
    .typing { display: flex; gap: 4px; padding: 11px 14px; }
    .typing i { width: 6px; height: 6px; border-radius: 50%; background: #9aa6bd; animation: blink 1.2s infinite; }
    .typing i:nth-child(2) { animation-delay: 0.2s; } .typing i:nth-child(3) { animation-delay: 0.4s; }
    @keyframes blink { 0%, 80%, 100% { opacity: 0.25; } 40% { opacity: 1; } }
    .deal { display: flex; gap: 10px; align-items: center; background: #2a2412; border: 1px solid #d9b45b; border-radius: 10px; padding: 8px 10px; }
    .deal .ico { font-size: 20px; } .what { flex: 1; display: flex; flex-direction: column; font-size: 13px; } .what small { color: #c9b98a; }
    .sign { background: #d9b45b !important; color: #12100b !important; border: none !important; font-weight: 700; }
    .ghost { background: none !important; border: 1px solid #5a4a22 !important; color: #e6c779 !important; }
    .compose { display: flex; gap: 8px; padding: 10px 14px; border-top: 1px solid #1f2b44; }
    .compose textarea { flex: 1; resize: none; font: inherit; font-size: 14px; }
    .sugg { display: flex; flex-wrap: wrap; gap: 5px; padding: 0 14px 10px; }
    .chip { font-size: 11px; padding: 3px 9px !important; border-radius: 12px !important; }
    .empty { margin: auto; max-width: 340px; text-align: center; color: #cfd6e4; font-size: 14px; } .muted { color: #8994a9; font-size: 12px; }
  `,
})
export class TalksPanelComponent {
  readonly store = inject(GameStore);
  readonly query = signal('');
  readonly summitNations = signal<string[]>([]);
  readonly summitSubject = signal('');
  readonly nationQuery = signal('');
  readonly inviteQuery = signal('');
  text = '';
  private readonly scroller = viewChild<ElementRef<HTMLElement>>('scroller');

  readonly me = computed(() => this.store.game()?.playerNation ?? '');
  readonly conv = computed<Conversation | null>(() => {
    const id = this.store.talkOpen();
    return id && id !== 'new' && id !== 'summit' ? this.store.conversations().find(c => c.id === id) ?? null : null;
  });
  readonly person = computed<Character | null>(() => {
    const c = this.conv();
    if (c) return this.personOf(c);
    const d = this.store.talkDraft();
    return d?.characterId ? this.store.character(d.characterId) ?? null : null;
  });
  readonly opinion = computed(() => { const p = this.person(); return p ? this.store.opinion(this.me(), p.nation) : 0; });
  readonly offered = computed(() => this.conv()?.deals.filter(d => d.status === 'offered') ?? []);

  readonly suggestions = computed(() => {
    const p = this.person(), g = this.store.game();
    if (this.conv()?.summit) return ['What does each of you want from this meeting?', 'I propose we all sign a non-aggression pact.', 'Let us agree trade terms between our nations.'];
    if (!p || !g) return [];
    if (p.nation === g.playerNation && p.role === 'chief_of_staff')
      return ['What is the situation at the front?', 'What do you recommend?', 'Do what you recommend.', 'Take over the war and go on the offensive.', 'Raise 50k troops.'];
    if (p.nation === g.playerNation && p.role === 'admiral') return ['How is the navy doing?', 'Can we win at sea?', 'Take over the navy.'];
    if (p.nation === g.playerNation) return ['What is your assessment of the situation?', 'What do you advise?', 'Well done. Keep it up.'];
    const atWar = this.store.atWar(g.playerNation, p.nation);
    if (atWar) return ['Are you ready to talk about peace?', 'Surrender now and we will be generous.', 'What would it take to end this war?'];
    return ['What are your government\u2019s priorities?', 'Would you sign a trade agreement with us?', 'We should form an alliance.', 'Would you agree to a non-aggression pact?'];
  });

  readonly results = computed(() => {
    const q = this.query().trim().toLowerCase();
    const g = this.store.game();
    if (!g || q.length < 2) return [];
    const nations = Object.values(g.nations).filter(n => n.alive && n.code !== g.playerNation && n.name.toLowerCase().includes(q))
      .slice(0, 6).map(n => ({ key: 'n' + n.code, nation: n.code, label: n.name, sub: 'spokesperson', target: { nation: n.code } }));
    const people = g.characters.filter(c => c.alive && c.active && (c.name.toLowerCase().includes(q) || c.title.toLowerCase().includes(q)))
      .slice(0, 8).map(c => ({ key: 'c' + c.id, nation: c.nation, label: c.name, sub: c.title, target: { characterId: c.id } }));
    return [...nations, ...people];
  });

  constructor() {
    // Keep the latest line in view.
    effect(() => {
      this.conv()?.lines.length;
      this.store.talking();
      queueMicrotask(() => { const el = this.scroller()?.nativeElement; if (el) el.scrollTop = el.scrollHeight; });
    });
  }

  /** Nations offered in the convene form: neighbours and big powers first when there is no search. */
  readonly nationChoices = computed(() => {
    const g = this.store.game();
    if (!g) return [];
    const q = this.nationQuery().trim().toLowerCase();
    const picked = new Set(this.summitNations());
    return Object.values(g.nations)
      .filter(n => n.alive && n.code !== g.playerNation && !picked.has(n.code) && (!q || n.name.toLowerCase().includes(q)))
      .sort((a, b) => b.gdp - a.gdp).slice(0, q ? 12 : 10);
  });
  readonly inviteResults = computed(() => {
    const g = this.store.game(), c = this.conv();
    const q = this.inviteQuery().trim().toLowerCase();
    if (!g || !c || q.length < 2) return [];
    const at = new Set(c.participants ?? []);
    const nations = Object.values(g.nations).filter(n => n.alive && n.code !== g.playerNation && n.name.toLowerCase().includes(q))
      .slice(0, 5).map(n => ({ key: 'n' + n.code, nation: n.code, label: n.name, sub: 'spokesperson', add: n.code }));
    const people = g.characters.filter(x => x.alive && x.active && !at.has(x.id) && x.name.toLowerCase().includes(q))
      .slice(0, 6).map(x => ({ key: 'c' + x.id, nation: x.nation, label: x.name, sub: x.title, add: x.id }));
    return [...nations, ...people];
  });

  delegates(c: Conversation): Character[] {
    return (c.participants ?? []).map(id => this.store.character(id)).filter((x): x is Character => !!x);
  }
  startSummit() {
    this.store.talkDraft.set(null);
    this.summitNations.set([]);
    this.summitSubject.set('');
    this.store.talkOpen.set('summit');
  }
  toggleNation(code: string) {
    const list = this.summitNations();
    this.summitNations.set(list.includes(code) ? list.filter(x => x !== code) : list.length >= 8 ? list : [...list, code]);
  }
  invite(add: string) {
    const c = this.conv();
    this.inviteQuery.set('');
    if (c) void this.store.changeGuests(c.id, { add });
  }

  personOf(c: Conversation) { return this.store.character(c.characterId) ?? null; }
  flag(code: string) { return this.store.game()?.nations[code]?.flag; }
  hue(p: Character | null | undefined) { return `hsl(${p?.hue ?? 210}, 35%, 32%)`; }
  initials(name?: string) { return (name ?? '?').split(' ').map(x => x[0]).slice(0, 2).join(''); }
  isStaff(p: Character) { return ['chief_of_staff', 'defence', 'admiral', 'general', 'intelligence'].includes(p.role); }
  canSign(p: Character) { return p.nation !== this.me() && ['head_of_state', 'head_of_government', 'foreign'].includes(p.role); }
  openDeals(c: Conversation) { return c.deals.filter(d => d.status === 'offered').length; }
  icon(d: Deal) { return DEAL_ICONS[d.type] ?? '\u270D'; }

  describe(d: Deal) {
    const n = (c: string) => this.store.nationName(c);
    switch (d.type) {
      case 'trade_deal': return `Trade agreement with ${n(d.giver === this.me() ? d.receiver : d.giver)}`;
      case 'form_alliance': return `Defensive alliance with ${n(d.giver === this.me() ? d.receiver : d.giver)}`;
      case 'non_aggression': return `Non-aggression pact with ${n(d.giver === this.me() ? d.receiver : d.giver)}`;
      case 'military_access': return `${n(d.giver)} grants military access to ${n(d.receiver)}`;
      case 'transfer_money': return `${n(d.giver)} pays ${fmtMoney(d.amount)} to ${n(d.receiver)}`;
      case 'lift_sanctions': return `${n(d.giver)} lifts sanctions on ${n(d.receiver)}`;
      case 'make_peace': return `Peace with ${n(d.giver === this.me() ? d.receiver : d.giver)}`;
      case 'order': return d.summary || 'Order';
      default: return d.summary || 'Promise';
    }
  }

  pick(r: { target: { nation?: string; characterId?: string } }) {
    this.query.set('');
    this.store.talkTo(r.target);
  }
  settle(d: Deal, verb: 'sign' | 'decline') {
    const c = this.conv();
    if (c) void this.store.settleDeal(c.id, d.id, verb);
  }
  enter(e: Event) {
    const k = e as KeyboardEvent;
    if (k.shiftKey) return;
    e.preventDefault();
    this.send(e);
  }
  send(e: Event) {
    e.preventDefault();
    const t = this.text.trim();
    if (!t) return;
    this.text = '';
    void this.store.say(t);
  }
  close() { this.store.talkOpen.set(null); this.store.talkDraft.set(null); }
}
