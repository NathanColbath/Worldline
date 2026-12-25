import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { GameStore } from '../game.store';
import { Briefing } from '../models';

const AREAS = [
  { id: 'army', label: 'Army', icon: '\u2694' }, { id: 'navy', label: 'Navy', icon: '\u2693' }, { id: 'air', label: 'Air', icon: '\u2708' },
  { id: 'intel', label: 'Intelligence', icon: '\u{1F575}' }, { id: 'strategic', label: 'Strategic', icon: '\u2622' },
];

/** The high command: briefings from the chiefs, the war on autopilot, and what they did with it. */
@Component({
  selector: 'wl-command-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (store.player(); as me) {
      @if (chief(); as c) {
        <div class="chief">
          <div class="badge" [style.background]="'hsl(' + c.hue + ', 35%, 32%)'">{{ initials(c.name) }}</div>
          <div><strong>{{ c.name }}</strong><span>{{ c.title }} \u00b7 skill {{ c.skill }} \u00b7 loyalty {{ c.loyalty }}</span></div>
          <button type="button" (click)="store.talkTo({ characterId: c.id })">\u{1F4AC} Talk</button>
        </div>
      }
      <h3>Delegation</h3>
      <div class="deleg">
        @for (a of ['army', 'navy', 'air']; track a) {
          <label class="toggle" [class.on]="on(a)">
            <input type="checkbox" [checked]="on(a)" (change)="set(a, $any($event.target).checked)" [disabled]="store.busy()" />
            <span>{{ a === 'army' ? 'Army' : a === 'navy' ? 'Navy' : 'Air force' }}</span>
            <em>{{ on(a) ? 'high command' : 'you' }}</em>
          </label>
        }
      </div>
      <div class="posture">
        <span>Posture</span>
        @for (p of postures; track p.id) {
          <button type="button" [class.sel]="(me.command?.posture ?? 'balanced') === p.id" (click)="posture(p.id)" [title]="p.help">{{ p.label }}</button>
        }
      </div>
      <p class="muted small">Delegated forces are planned by your chiefs every month: they pick objectives, sail fleets, fly strikes and pull back starving armies. You can still give orders; they take over again next month.</p>

      <h3>Briefings <button type="button" class="tiny" (click)="store.loadBriefings()">Refresh</button></h3>
      <div class="filters">
        <button type="button" [class.sel]="area() === ''" (click)="area.set('')">All</button>
        @for (a of areas; track a.id) { <button type="button" [class.sel]="area() === a.id" (click)="area.set(a.id)">{{ a.icon }} {{ a.label }}</button> }
      </div>
      @for (b of shown(); track $index) {
        <article class="brief" [class]="'brief ' + b.level">
          <header><span class="ic">{{ icon(b.area) }}</span><strong>{{ b.title }}</strong></header>
          <p>{{ b.text }}</p>
          <footer>
            <span class="who">{{ b.officer }}</span>
            @if (b.province) { <button type="button" class="link" (click)="store.selectProvince(b.province)">map</button> }
            @if (b.suggest) { <button type="button" class="tiny act" (click)="act(b)" [disabled]="store.busy()">{{ b.suggestLabel }}</button> }
          </footer>
        </article>
      } @empty { <p class="muted small">No briefings yet. Press Refresh.</p> }

      <h3>Command log</h3>
      <ul class="log">
        @for (l of log(); track $index) {
          <li><span class="when">{{ l.date }}</span><span class="ic">{{ icon(l.area) }}</span><span><b>{{ l.officer }}:</b> {{ l.text }}</span></li>
        } @empty { <li class="muted small">The high command has not acted on its own yet.</li> }
      </ul>
    }
  `,
  styles: `
    .chief { display: flex; gap: 10px; align-items: center; background: #151d2a; border: 1px solid #c9a35b; border-radius: 10px; padding: 8px 10px; }
    .chief .badge { width: 40px; height: 40px; border-radius: 50%; display: grid; place-items: center; font: 700 14px Georgia, serif; color: #f4e7c5; border: 2px solid rgba(244,231,197,0.4); flex: none; }
    .chief div:nth-child(2) { display: flex; flex-direction: column; flex: 1; } .chief span { font-size: 11px; color: #a89f8a; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 16px 0 8px; display: flex; align-items: center; gap: 8px; }
    .deleg { display: grid; grid-template-columns: repeat(3, 1fr); gap: 5px; }
    .toggle { display: flex; flex-direction: column; align-items: flex-start; gap: 2px; background: #151d2a; border: 1px solid #29313f; border-radius: 8px; padding: 6px 8px; cursor: pointer; font-size: 12.5px; }
    .toggle.on { border-color: #c9a35b; background: #2a2412; } .toggle input { margin: 0; } .toggle em { font-size: 10.5px; color: #a89f8a; font-style: normal; }
    .posture { display: flex; gap: 4px; align-items: center; margin: 8px 0 4px; font-size: 12px; } .posture span { color: #a89f8a; margin-right: 4px; }
    .posture button, .filters button { font-size: 11.5px; padding: 3px 9px !important; border-radius: 12px !important; }
    .posture .sel, .filters .sel { background: #39404f !important; border-color: #c9a35b !important; color: #fff !important; }
    .filters { display: flex; flex-wrap: wrap; gap: 4px; margin-bottom: 8px; }
    .brief { background: #151d2a; border-left: 3px solid #4a5a7a; border-radius: 6px; padding: 7px 10px; margin-bottom: 6px; }
    .brief.good { border-left-color: #3fa66b; } .brief.warn { border-left-color: #c9a35b; } .brief.danger { border-left-color: #c8453b; background: #24161b; }
    .brief header { display: flex; gap: 6px; align-items: baseline; } .brief strong { font-size: 13px; }
    .brief p { font-size: 12.5px; color: #ddd3bd; margin: 4px 0; line-height: 1.4; }
    .brief footer { display: flex; gap: 8px; align-items: center; font-size: 11px; } .who { color: #a89f8a; font-style: italic; }
    .act { margin-left: auto; background: #2a2412 !important; border-color: #c9a35b !important; }
    .tiny { font-size: 11px; padding: 2px 9px !important; text-transform: none; letter-spacing: 0; }
    .link { background: none !important; border: none !important; color: #e0c27a !important; padding: 0 !important; text-decoration: underline; cursor: pointer; font-size: 11px; }
    .log { list-style: none; padding: 0; margin: 0; max-height: 280px; overflow-y: auto; }
    .log li { display: flex; gap: 6px; font-size: 12px; padding: 4px 0; border-top: 1px solid #1b2431; } .when { color: #c9a35b; font-size: 11px; min-width: 74px; }
    .ic { width: 16px; text-align: center; }
    .muted { color: #968e7b; } .small { font-size: 11.5px; }
  `,
})
export class CommandPanelComponent {
  readonly store = inject(GameStore);
  readonly areas = AREAS;
  readonly area = signal('');
  readonly postures = [
    { id: 'defensive', label: 'Defensive', help: 'Hold the line, retake our land, strike only nearby; no deep offensives or missile raids.' },
    { id: 'balanced', label: 'Balanced', help: 'Take good opportunities; keep a reserve at home.' },
    { id: 'aggressive', label: 'Aggressive', help: 'Commit everything, drive for enemy capitals, strike hard.' },
  ];

  constructor() { void this.store.loadBriefings(); }

  readonly shown = computed(() => this.store.briefings().filter(b => !this.area() || b.area === this.area()));
  readonly chief = computed(() => this.store.cast(this.store.game()?.playerNation ?? '').find(c => c.role === 'chief_of_staff') ?? null);
  initials(n: string) { return n.split(' ').map(x => x[0]).slice(0, 2).join(''); }
  readonly log = computed(() => [...(this.store.player()?.command?.log ?? [])].reverse().slice(0, 40));

  on(area: string) { const c = this.store.player()?.command; return !!c && (area === 'army' ? c.army : area === 'navy' ? c.navy : c.air); }
  icon(area: string) { return AREAS.find(a => a.id === area)?.icon ?? '\u2022'; }
  async set(area: string, value: boolean) { await this.store.command({ type: 'set_command', text: area, target: value ? 'on' : 'off' }); }
  async posture(p: string) { await this.store.command({ type: 'set_command', text: 'posture', target: p }); }
  async act(b: Briefing) { if (b.suggest) { await this.store.command(b.suggest); void this.store.loadBriefings(); } }
}
