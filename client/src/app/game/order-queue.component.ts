import { ChangeDetectionStrategy, Component, ElementRef, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { GameStore } from '../game.store';

/**
 * The month's order queue: the player adds orders one at a time, each becomes a card that can be
 * edited, reordered or removed, and the whole list goes to the game master when the month ends.
 */
@Component({
  selector: 'wl-order-queue',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule],
  template: `
    @if (store.game(); as g) {
      <div class="queue">
        <div class="cards">
          @for (n of g.pendingNotes; track $index) {
            <div class="card done" title="Already carried out this month">
              <span class="badge">✓</span><span class="text">{{ n }}</span>
            </div>
          }
          @for (o of store.orders(); track $index; let i = $index) {
            <div class="card" [class.editing]="editing() === i">
              <span class="badge">{{ i + 1 }}</span>
              @if (editing() === i) {
                <input class="edit" [ngModel]="o" (ngModelChange)="store.updateOrder(i, $event)" (keydown.enter)="editing.set(null)" (blur)="editing.set(null)" />
              } @else {
                <span class="text" (dblclick)="editing.set(i)" title="Double-click to edit">{{ o }}</span>
              }
              <span class="tools">
                <button type="button" title="Move up" (click)="store.moveOrder(i, -1)" [disabled]="i === 0">▲</button>
                <button type="button" title="Edit" (click)="editing.set(i)">✎</button>
                <button type="button" title="Remove" (click)="store.removeOrder(i)">✕</button>
              </span>
            </div>
          }
          @if (!store.orders().length && !g.pendingNotes.length) {
            <div class="empty">No orders queued for {{ g.dateLabel }}. Add one below, or use the Diplomacy and Province panels.</div>
          }
        </div>

        <div class="composer">
          <input #box class="new" [placeholder]="'Add an order for ' + g.dateLabel + ' — e.g. “Propose a defence pact with Lithuania”'"
                 [ngModel]="draft()" (ngModelChange)="draft.set($event)" (keydown.enter)="add()" [disabled]="store.turning()" />
          <button type="button" (click)="add()" [disabled]="!draft().trim() || store.turning()">Add order</button>
          <select [ngModel]="store.provider()" (ngModelChange)="store.provider.set($event)" [disabled]="store.turning()" title="AI game master">
            @for (p of store.providers(); track p.id) { <option [value]="p.id" [disabled]="!p.available">{{ p.displayName }}</option> }
          </select>
          <button type="button" class="primary end" [disabled]="store.turning()" (click)="store.endTurn()">
            {{ store.turning() ? 'Simulating…' : 'End month ▸' }}
            @if (store.orders().length) { <small>{{ store.orders().length }} order{{ store.orders().length === 1 ? '' : 's' }}</small> }
          </button>
        </div>
        <div class="ideas">
          @for (t of ideas; track t) { <button type="button" class="chip" (click)="draft.set(t); box.focus()">{{ t }}</button> }
        </div>
      </div>
    }
  `,
  styles: `
    .queue { display: flex; flex-direction: column; gap: 6px; }
    .cards { display: flex; gap: 6px; overflow-x: auto; padding-bottom: 2px; min-height: 34px; }
    .card { flex: none; display: flex; align-items: center; gap: 8px; max-width: 360px; background: #1b263b; border: 1px solid #33415c;
      border-radius: 8px; padding: 5px 6px 5px 6px; font-size: 13px; }
    .card.done { background: #17291f; border-color: #2f5a3d; color: #b9dcc0; }
    .card.editing { border-color: #d9b45b; }
    .badge { flex: none; width: 20px; height: 20px; border-radius: 50%; background: #d9b45b; color: #12100b; font-weight: 700; font-size: 11px;
      display: grid; place-items: center; }
    .done .badge { background: #3fa66b; color: #fff; }
    .text { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; cursor: text; }
    .edit { width: 260px; padding: 3px 6px; }
    .tools { display: flex; gap: 2px; }
    .tools button { background: none !important; border: none !important; color: #9aa6bd !important; padding: 2px 4px !important; font-size: 11px; }
    .tools button:hover:not(:disabled) { color: #fff !important; }
    .empty { color: #7d889e; font-size: 13px; align-self: center; }
    .composer { display: flex; gap: 8px; }
    .new { flex: 1; }
    .end { min-width: 150px; display: flex; flex-direction: column; align-items: center; line-height: 1.1; }
    .end small { font-weight: 500; font-size: 11px; opacity: 0.8; }
    .ideas { display: flex; gap: 6px; overflow-x: auto; }
    .chip { flex: none; font-size: 11px; padding: 3px 9px !important; border-radius: 12px !important; color: #9aa6bd !important; }
    @media (max-width: 900px) { .composer { flex-wrap: wrap; } .new { flex-basis: 100%; } }
  `,
})
export class OrderQueueComponent {
  readonly store = inject(GameStore);
  readonly draft = signal('');
  readonly editing = signal<number | null>(null);
  private readonly box = viewChild<ElementRef<HTMLInputElement>>('box');

  readonly ideas = [
    'Launch a nationwide infrastructure programme',
    'Send envoys to court a new ally',
    'Fund an intelligence operation against our rival',
    'Hold a televised address to rally the nation',
    'Pass anti-corruption reforms',
    'Increase defence procurement',
  ];

  add() {
    const t = this.draft().trim();
    if (!t) return;
    this.store.addOrder(t);
    this.draft.set('');
    this.box()?.nativeElement.focus();
  }
}
