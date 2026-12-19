import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { GameStore } from '../game.store';
import { computeAdvice } from './advisor-panel.component';

/** Docked panel where the player submits actions for the month, one at a time, with suggestions. */
@Component({
  selector: 'wl-actions-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule],
  template: `
    @if (store.game(); as g) {
      <section class="panel">
        <header>
          <h2>Actions</h2>
          <button type="button" class="x" (click)="store.actionsOpen.set(false)" title="Hide">&#10005;</button>
        </header>
        <p class="intro">Submit actions for <b>{{ store.player()?.name }}</b> for {{ g.dateLabel }}. Each action shapes how the world responds when the month plays out.</p>
        <button type="button" class="brainstorm" (click)="showIdeas.set(!showIdeas())">{{ showIdeas() ? 'Hide suggestions' : 'Help me brainstorm actions' }}</button>
        @if (showIdeas()) {
          <div class="ideas">
            @for (i of ideas(); track i) { <button type="button" class="idea" (click)="draft.set(i); focus()">{{ i }}</button> }
          </div>
        }

        <div class="list">
          @for (n of g.pendingNotes; track $index) {
            <div class="item done"><span class="b">&#10003;</span><span>{{ n }}</span></div>
          }
          @for (o of store.orders(); track $index; let i = $index) {
            <div class="item">
              <span class="b">{{ i + 1 }}</span>
              @if (editing() === i) {
                <textarea rows="2" [ngModel]="o" (ngModelChange)="store.updateOrder(i, $event)" (keydown.enter)="$event.preventDefault(); editing.set(null)" (blur)="editing.set(null)"></textarea>
              } @else {
                <span class="t" (dblclick)="editing.set(i)">{{ o }}</span>
              }
              <span class="tools">
                <button type="button" (click)="editing.set(i)" title="Edit">&#9998;</button>
                <button type="button" (click)="store.removeOrder(i)" title="Remove">&#10005;</button>
              </span>
            </div>
          }
          @if (!store.orders().length && !g.pendingNotes.length) {
            <p class="empty">No actions yet. Write one below, use the suggestions, or act directly from the Province, Diplomacy and Military tabs.</p>
          }
        </div>

        <div class="composer">
          <textarea #box rows="2" [placeholder]="'Enter your action...'" [ngModel]="draft()" (ngModelChange)="draft.set($event)"
                    (keydown.enter)="$event.preventDefault(); add()" [disabled]="store.turning()"></textarea>
          <button type="button" class="send" (click)="add()" [disabled]="!draft().trim() || store.turning()" title="Add action (Enter)">&#10148;</button>
        </div>
      </section>
    }
  `,
  styles: `
    .panel { width: 360px; height: 100%; display: flex; flex-direction: column; background: rgba(13, 20, 34, 0.96); border: 1px solid #26344f;
      border-radius: 12px; box-shadow: 0 12px 36px rgba(0,0,0,0.45); overflow: hidden; }
    header { display: flex; align-items: center; padding: 12px 14px 6px; border-bottom: 1px solid #1f2b44; }
    h2 { margin: 0; font-size: 18px; } .x { margin-left: auto; background: none !important; border: none !important; color: #9aa6bd !important; }
    .intro { margin: 10px 14px 8px; font-size: 13px; color: #c9d1e0; line-height: 1.45; }
    .brainstorm { margin: 0 14px 8px; background: #2a2450 !important; border-color: #4a3f8a !important; color: #c9b8ff !important; font-size: 13px; }
    .ideas { margin: 0 14px 8px; display: flex; flex-direction: column; gap: 4px; max-height: 190px; overflow-y: auto; }
    .idea { text-align: left; font-size: 12px; padding: 6px 9px !important; }
    .list { flex: 1; overflow-y: auto; padding: 4px 14px; display: flex; flex-direction: column; gap: 6px; }
    .item { display: flex; gap: 8px; align-items: flex-start; background: #1b263b; border: 1px solid #2b3a58; border-radius: 10px; padding: 8px; font-size: 13px; }
    .item.done { background: #17291f; border-color: #2f5a3d; color: #b9dcc0; }
    .b { flex: none; width: 20px; height: 20px; border-radius: 50%; background: #d9b45b; color: #12100b; font-weight: 700; font-size: 11px; display: grid; place-items: center; }
    .done .b { background: #3fa66b; color: #fff; }
    .t { flex: 1; line-height: 1.4; cursor: text; } .item textarea { flex: 1; font-size: 13px; }
    .tools { display: flex; flex-direction: column; gap: 2px; }
    .tools button { background: none !important; border: none !important; color: #7d889e !important; padding: 0 3px !important; font-size: 12px; }
    .tools button:hover { color: #fff !important; }
    .empty { color: #7d889e; font-size: 13px; }
    .composer { display: flex; gap: 8px; padding: 10px 14px 12px; border-top: 1px solid #1f2b44; }
    .composer textarea { flex: 1; resize: none; }
    .send { width: 44px; background: #2f5fb8 !important; border-color: #4a7ad6 !important; font-size: 16px; }
  `,
})
export class ActionsPanelComponent {
  readonly store = inject(GameStore);
  readonly draft = signal('');
  readonly editing = signal<number | null>(null);
  readonly showIdeas = signal(false);
  private readonly box = viewChild<ElementRef<HTMLTextAreaElement>>('box');

  /** Suggestions: the advisor's recommended orders first, then situational ideas. */
  readonly ideas = computed(() => {
    const g = this.store.game(), me = this.store.player();
    if (!g || !me) return [];
    const fromAdvisor = computeAdvice(this.store).map(a => a.order).filter((o): o is string => !!o);
    const neighbours = [...new Set(Object.values(g.provinces).filter(p => p.owner === me.code).flatMap(p => p.neighbors)
      .map(id => g.provinces[id]?.owner).filter(c => c && c !== me.code))] as string[];
    const rival = neighbours.sort((a, b) => this.store.opinion(me.code, a) - this.store.opinion(me.code, b))[0];
    const friend = neighbours.sort((a, b) => this.store.opinion(me.code, b) - this.store.opinion(me.code, a))[0];
    const big = Object.values(g.nations).filter(n => n.alive && n.code !== me.code).sort((a, b) => b.gdp - a.gdp)[0];
    const extra = [
      friend && `Propose a joint infrastructure and energy project with ${g.nations[friend].name}`,
      rival && `Run an intelligence operation to learn ${g.nations[rival].name}'s military plans`,
      big && `Court investment from ${big.name} with a state visit`,
      'Announce a national industrial strategy to boost manufacturing',
      'Reshuffle the cabinet to bring in reformers',
      'Launch a public diplomacy campaign to improve our image abroad',
      'Expand the military academy and train new officers',
    ].filter((x): x is string => !!x);
    return [...new Set([...fromAdvisor, ...extra])].slice(0, 9);
  });

  add() {
    const t = this.draft().trim();
    if (!t) return;
    this.store.addOrder(t);
    this.draft.set('');
    this.focus();
  }
  focus() { this.box()?.nativeElement.focus(); }
}
