import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { GameStore } from '../game.store';

/** The clock on the map: previous event, date, next major event (or advance the month). */
@Component({
  selector: 'wl-date-control',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'onKey($event)' },
  template: `
    <div class="clock" [class.busy]="store.turning()">
      <button type="button" class="nav" (click)="store.prev()" [disabled]="store.turning() || (store.cursor() <= 0 && !canReplay())"
              title="Previous event (Left arrow)">&#8249;</button>
      <div class="date">
        @if (store.turning()) {
          <span class="spin"></span><span>Simulating {{ store.game()?.dateLabel }}{{ store.jumpProgress() ? ' (' + (store.jumpProgress()!.done + 1) + '/' + store.jumpProgress()!.total + ')' : '' }}...</span>
        } @else {
          <span class="day">{{ store.dateLabel() }}</span>
          @if (store.cursor() >= 0) {
            <span class="progress"><i [style.width.%]="progress()"></i></span>
          }
        }
      </div>
      <button type="button" class="nav next" [class.advance]="advancing()" (click)="store.next()" [disabled]="store.turning()"
              [title]="advancing() ? 'Advance to the next month (Right arrow or Space)' : 'Next major event (Right arrow or Space)'">
        {{ advancing() ? '\u00bb\u00bb' : '\u203a' }}
      </button>
    </div>
    <div class="jump">
      @if (store.turning() && store.jumpProgress()) {
        <button type="button" class="stop" (click)="store.intervene()" title="Stop after this month">\u25A0 Intervene</button>
      } @else {
        <label>Play
          <select [value]="store.jumpLength()" (change)="store.jumpLength.set(+$any($event.target).value)" [disabled]="store.turning()">
            <option value="1">1 month</option><option value="3">3 months</option><option value="6">6 months</option><option value="12">1 year</option>
            <option value="0">until something happens</option>
          </select></label>
      }
    </div>
    @if (teasers().length && !store.turning() && store.cursor() < 0) {
      <div class="teaser engraved">
        <span class="wr-label">Next month</span>
        @for (t of teasers(); track $index) { <p>{{ t }}</p> }
      </div>
    }
    @if (store.cursor() >= 0 && !store.turning()) {
      <div class="sub">Event {{ store.cursor() + 1 }} of {{ store.timeline().length }} &middot;
        <button type="button" class="link" (click)="skip()">skip to end</button></div>
    } @else if (!store.turning() && store.orders().length) {
      <div class="sub">{{ store.orders().length }} action{{ store.orders().length === 1 ? '' : 's' }} ready &middot; press &raquo;&raquo; to play the month</div>
    }
  `,
  styles: `
    :host { display: flex; flex-direction: column; align-items: flex-end; gap: 4px; }
    .clock { display: flex; align-items: center; gap: 6px; padding: 6px; border-radius: 40px;
      background: var(--grain), linear-gradient(180deg, #1b2230, #0f141d); border: 1px solid var(--brass-lo);
      box-shadow: inset 0 0 0 3px #0d121a, inset 0 0 0 4px rgba(201,163,91,0.35), 0 10px 26px rgba(0,0,0,0.55); }
    .nav { width: 42px; height: 42px; border-radius: 50% !important; font-size: 22px; line-height: 1; padding: 0 !important; }
    .nav.advance { background: radial-gradient(circle at 35% 30%, #f0d590, #b88a2f 60%, #7c5a1e) !important; border-color: #f0d590 !important; color: #1a1206 !important;
      font-weight: 700; font-size: 18px; animation: wr-glow 2.6s ease-in-out infinite; }
    .date { min-width: 200px; text-align: center; display: flex; flex-direction: column; align-items: center; gap: 4px; padding: 0 6px; }
    .day { font: 600 19px var(--serif); color: var(--parchment); letter-spacing: 0.02em; }
    .progress { width: 100%; height: 3px; background: #2a3342; border-radius: 2px; overflow: hidden; }
    .progress i { display: block; height: 100%; background: #c9a35b; transition: width 0.3s; }
    .busy .date { flex-direction: row; gap: 8px; color: #c9a35b; font-size: 14px; }
    .spin { width: 14px; height: 14px; border: 2px solid #2a3342; border-top-color: #c9a35b; border-radius: 50%; animation: spin 0.9s linear infinite; }
    @keyframes spin { to { transform: rotate(360deg); } }
    .jump { font-size: 12px; color: #c9d1e0; background: rgba(13, 20, 34, 0.85); padding: 3px 8px; border-radius: 10px; }
    .jump select { font-size: 12px; padding: 1px 4px; margin-left: 4px; }
    .stop { background: #6a1f24 !important; border-color: #c8453b !important; color: #ffd0d0 !important; font-size: 12px; padding: 3px 10px !important; }
    .sub { font-size: 12px; color: #c9d1e0; background: rgba(13, 20, 34, 0.8); padding: 3px 10px; border-radius: 10px; }
    .teaser { max-width: 300px; padding: 8px 12px; animation: wr-in 0.4s ease-out; }
    .teaser p { margin: 3px 0 0; font: italic 13px/1.35 var(--serif); color: var(--parchment); }
    .teaser p::before { content: '▸  '; color: var(--brass); font-style: normal; }
    .link { background: none; border: none; color: #e0c27a; cursor: pointer; padding: 0; text-decoration: underline; font-size: 12px; }
  `,
})
export class DateControlComponent {
  readonly store = inject(GameStore);
  readonly advancing = computed(() => this.store.cursor() < 0 || this.store.atEnd());
  readonly canReplay = computed(() => this.store.cursor() === -1 && this.store.timeline().length > 0);
  readonly teasers = computed(() => this.store.game()?.cliffhangers ?? []);
  readonly progress = computed(() => (100 * (this.store.cursor() + 1)) / Math.max(1, this.store.timeline().length));

  skip() { this.store.cursor.set(this.store.timeline().length - 1); }

  onKey(e: KeyboardEvent) {
    const t = e.target as HTMLElement;
    if (t?.closest?.('input, textarea, select, [contenteditable]')) return;
    if (e.key === 'ArrowRight' || e.key === ' ') { e.preventDefault(); this.store.next(); }
    else if (e.key === 'ArrowLeft') { e.preventDefault(); this.store.prev(); }
    else if (e.key === 'Escape') this.store.closeTimeline();
  }
}
