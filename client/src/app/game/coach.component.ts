import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { GameStore } from '../game.store';
import { IconComponent } from '../shared/icon.component';

interface Step { icon: string; title: string; text: string; where: string; }

/** A short guided tour of the monthly loop and the things that matter, written for a first game. */
@Component({
  selector: 'wl-coach',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    <div class="veil" (click)="close()"></div>
    <article class="dossier card" [attr.data-where]="s().where">
      <div class="head"><span class="seal"><wl-icon [name]="s().icon" [size]="18" /></span>
        <div><span class="kicker">How to play \u00b7 {{ step() + 1 }} of {{ steps().length }}</span><h2>{{ s().title }}</h2></div></div>
      <p>{{ s().text }}</p>
      <div class="dots">@for (x of steps(); track $index) { <i [class.on]="$index === step()" (click)="stepChange.emit($index)"></i> }</div>
      <div class="btns">
        <button type="button" class="skip" (click)="close()">Skip the tour</button>
        @if (step() > 0) { <button type="button" (click)="stepChange.emit(step() - 1)">Back</button> }
        @if (step() < steps().length - 1) { <button type="button" class="primary" (click)="stepChange.emit(step() + 1)">Next</button> }
        @else { <button type="button" class="primary" (click)="close()">To the war room</button> }
      </div>
    </article>
  `,
  styles: `
    .veil { position: fixed; inset: 0; z-index: 44; background: rgba(5, 7, 10, 0.55); }
    .card { position: fixed; z-index: 45; width: min(440px, 92vw); left: 50%; top: 50%; transform: translate(-50%, -50%); animation: wr-in 0.25s ease-out; }
    .card[data-where='right'] { left: auto; right: calc(var(--side-w, 380px) + 24px); transform: translateY(-50%); }
    .card[data-where='left'] { left: 390px; transform: translateY(-50%); }
    .card[data-where='top'] { top: 70px; transform: translateX(-50%); }
    .head { display: flex; gap: 12px; align-items: center; }
    .seal { width: 40px; height: 40px; flex: none; }
    .kicker { font: 600 10px var(--sans); letter-spacing: 0.22em; text-transform: uppercase; color: #7a5a2a; }
    h2 { margin: 2px 0 0; font-size: 22px; }
    p { font-family: var(--serif); font-size: 15px; line-height: 1.55; margin: 10px 0; }
    .dots { display: flex; gap: 6px; justify-content: center; margin: 6px 0 10px; }
    .dots i { width: 8px; height: 8px; border-radius: 50%; background: #c9b38a; cursor: pointer; } .dots i.on { background: #7a2a1a; }
    .btns { display: flex; gap: 8px; justify-content: flex-end; align-items: center; }
    .skip { margin-right: auto; background: none !important; border: none !important; box-shadow: none !important; color: #7a5a2a !important; text-decoration: underline; padding: 0 !important; }
  `,
})
export class CoachComponent {
  private readonly store = inject(GameStore);
  readonly step = input(0);
  readonly stepChange = output<number | null>();
  readonly steps = computed<Step[]>(() => {
    const n = this.store.player()?.name ?? 'your country';
    return [
      { icon: 'crown', where: 'center', title: 'Welcome to the war room', text: `You lead ${n}. The game moves a month at a time, and every month has the same three steps: read the situation, give your orders, then end the month and watch the world answer.` },
      { icon: 'briefing', where: 'right', title: '1 \u00b7 Read the situation', text: 'The bar at the top shows your key numbers and how they moved last month. On the right, Briefing has your adviser (ask anything; it can draw charts), the chronicle, and the people who have it in for you.' },
      { icon: 'orders', where: 'left', title: '2 \u00b7 Give orders', text: 'Write orders in plain words in the Actions panel at the bottom left. As you type, a quick read tells you how likely the order is to work and what could go wrong; the sparkle button rewrites a vague order into a precise one. Many things can also be done directly in the side panel.' },
      { icon: 'next', where: 'top', title: '3 \u00b7 End the month', text: 'Press the brass button on the clock. Events then play out one by one on the map. A decision may stop the clock until you choose. Under the clock, \u201cNext month\u201d hints at what is coming.' },
      { icon: 'warning', where: 'center', title: 'Stay in power', text: 'You can lose power: an election, an impeachment, a coup or an assassin. If you fall, you can flee into exile and fight your way back, carry on as your successor, or end the game and read history\u2019s verdict.' },
      { icon: 'map', where: 'center', title: 'Read the map', text: 'Switch what the map shows at the top. Zoom in on a front to see divisions deployed along it, and closer still for battalions. Fog of war hides what your spies cannot see, and enemy numbers are only estimates. Good luck.' },
    ];
  });
  readonly s = computed(() => this.steps()[Math.min(this.step(), this.steps().length - 1)]);
  close() { localStorage.setItem('wl.coached', '1'); this.stepChange.emit(null); }
}
