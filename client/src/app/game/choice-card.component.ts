import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { GameStore } from '../game.store';
import { FlagComponent } from '../shared/flag.component';

/** A crisis waiting for the player's decision. The month cannot be played until it is settled. */
@Component({
  selector: 'wl-choice-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FlagComponent],
  template: `
    @if (store.pendingChoice(); as c) {
      <article class="choice" role="dialog" [attr.aria-label]="c.title">
        <header>
          <span class="tag">Decision</span>
          @if (c.target) { <wl-flag [svg]="store.flagOf(c.target)" style="--flag-w: 24px" /> }
          <h3>{{ c.title }}</h3>
        </header>
        <p>{{ c.text }}</p>
        <div class="opts">
          @for (o of c.options; track o.id) {
            <button type="button" (click)="store.decide(o.id)" [disabled]="store.busy()">
              <strong>{{ o.label }}</strong><span>{{ o.detail }}</span>
            </button>
          }
        </div>
        <p class="foot">Undecided by {{ deadline(c.deadline) }}, the last option happens by default.
          @if (c.province) { <button type="button" class="link" (click)="store.selectProvince(c.province)">show on map</button> }</p>
      </article>
    }
  `,
  styles: `
    .choice { width: min(560px, 90vw); background: rgba(17, 22, 34, 0.97); border: 1px solid #c9a35b; border-radius: 14px; padding: 14px 16px; box-shadow: 0 16px 50px rgba(0,0,0,0.6); }
    header { display: flex; align-items: center; gap: 8px; } h3 { margin: 0; font-family: Georgia, serif; font-weight: 400; font-size: 20px; }
    .tag { font-size: 10px; text-transform: uppercase; letter-spacing: 0.12em; background: #c9a35b; color: #12100b; padding: 2px 7px; border-radius: 8px; font-weight: 700; }
    p { font-size: 14px; color: #d6dbe6; line-height: 1.45; }
    .opts { display: flex; flex-direction: column; gap: 6px; }
    .opts button { display: flex; flex-direction: column; align-items: flex-start; text-align: left; padding: 8px 12px !important; gap: 2px; }
    .opts button:hover { border-color: #c9a35b !important; }
    .opts strong { font-size: 14px; } .opts span { font-size: 12px; color: #aab4c6; }
    .foot { font-size: 11.5px; color: #968e7b; margin: 8px 0 0; }
    .link { background: none !important; border: none !important; color: #e0c27a !important; padding: 0 !important; text-decoration: underline; cursor: pointer; font-size: 11.5px; }
  `,
})
export class ChoiceCardComponent {
  readonly store = inject(GameStore);
  deadline(turn: number) {
    const g = this.store.game();
    if (!g) return '';
    const months = turn - g.turn + 1;
    return months <= 1 ? 'the end of this month' : `${months} months from now`;
  }
}
