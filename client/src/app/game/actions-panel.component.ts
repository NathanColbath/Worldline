import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { GameStore } from '../game.store';
import { computeAdvice } from './advisor-panel.component';
import { IconComponent } from '../shared/icon.component';
import { OrderPreview } from '../models';

/** Docked panel where the player submits actions for the month, one at a time, with suggestions. */
@Component({
  selector: 'wl-actions-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, IconComponent],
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

        @if (preview(); as p) {
          <div class="preview" [attr.data-l]="p.likelihood">
            <div class="ptop"><span class="badge">{{ p.likelihood === 'likely' ? 'Likely to work' : p.likelihood === 'uncertain' ? 'Uncertain' : 'Unlikely' }}</span>
              <span class="odds"><i [style.width.%]="p.score"></i></span><span class="pc">{{ p.score }}%</span></div>
            <p class="psum">{{ p.summary }}</p>
            @for (r of p.risks; track $index) { <p class="risk"><wl-icon name="warning" [size]="12" /> {{ r }}</p> }
            @for (t of p.tips; track $index) { <p class="tip">{{ t }}</p> }
          </div>
        }
        <div class="composer">
          <textarea #box rows="2" [placeholder]="'Write an order, e.g. Send the 1st Army to retake the border province'" [ngModel]="draft()" (ngModelChange)="onDraft($event)"
                    (keydown.enter)="$event.preventDefault(); add()" [disabled]="store.turning()"></textarea>
          <div class="side-btns">
            <button type="button" class="send" (click)="add()" [disabled]="!draft().trim() || store.turning()" title="Add action (Enter)">&#10148;</button>
            <button type="button" class="enh" (click)="enhance()" [disabled]="!draft().trim() || enhancing()" title="Enhance: rewrite it as a clear, specific order"><wl-icon name="enhance" [size]="16" /></button>
          </div>
        </div>
        @if (enhancing()) { <p class="working">Rewriting your order…</p> }
      </section>
    }
  `,
  styles: `
    .panel { width: 360px; height: 100%; display: flex; flex-direction: column; background: rgba(13, 20, 34, 0.96); border: 1px solid #2a3342;
      border-radius: 12px; box-shadow: 0 12px 36px rgba(0,0,0,0.45); overflow: hidden; }
    header { display: flex; align-items: center; padding: 12px 14px 6px; border-bottom: 1px solid #232b38; }
    h2 { margin: 0; font-size: 18px; } .x { margin-left: auto; background: none !important; border: none !important; color: #a89f8a !important; }
    .intro { margin: 10px 14px 8px; font-size: 13px; color: #c9d1e0; line-height: 1.45; }
    .brainstorm { margin: 0 14px 8px; background: #2a2450 !important; border-color: #4a3f8a !important; color: #c9b8ff !important; font-size: 13px; }
    .ideas { margin: 0 14px 8px; display: flex; flex-direction: column; gap: 4px; max-height: 190px; overflow-y: auto; }
    .idea { text-align: left; font-size: 12px; padding: 6px 9px !important; }
    .list { flex: 1; overflow-y: auto; padding: 4px 14px; display: flex; flex-direction: column; gap: 6px; }
    .item { display: flex; gap: 8px; align-items: flex-start; background: #19212e; border: 1px solid #2b3a58; border-radius: 10px; padding: 8px; font-size: 13px; }
    .item.done { background: #17291f; border-color: #2f5a3d; color: #b9dcc0; }
    .b { flex: none; width: 20px; height: 20px; border-radius: 50%; background: #c9a35b; color: #12100b; font-weight: 700; font-size: 11px; display: grid; place-items: center; }
    .done .b { background: #3fa66b; color: #fff; }
    .t { flex: 1; line-height: 1.4; cursor: text; } .item textarea { flex: 1; font-size: 13px; }
    .tools { display: flex; flex-direction: column; gap: 2px; }
    .tools button { background: none !important; border: none !important; color: #847c6a !important; padding: 0 3px !important; font-size: 12px; }
    .tools button:hover { color: #fff !important; }
    .empty { color: #847c6a; font-size: 13px; }
    .composer { display: flex; gap: 8px; padding: 10px 14px 12px; border-top: 1px solid #232b38; }
    .composer textarea { flex: 1; resize: none; }
    .side-btns { display: flex; flex-direction: column; gap: 4px; }
    .send { width: 44px; background: linear-gradient(180deg, #e3c37a, #b88a2f) !important; border-color: #f0d590 !important; color: #1a1206 !important; font-size: 16px; }
    .enh { width: 44px; display: grid; place-items: center; color: var(--brass-hi) !important; padding: 5px !important; }
    .working { margin: -6px 14px 8px; font-size: 11.5px; color: var(--brass); font-style: italic; }
    .preview { margin: 0 14px 0; padding: 8px 10px; border-radius: 6px 6px 0 0; background: var(--ink-2); border: 1px solid var(--line); border-bottom: none; font-size: 12px; animation: wr-in 0.2s; }
    .ptop { display: flex; align-items: center; gap: 8px; }
    .badge { font: 700 10px var(--sans); letter-spacing: 0.1em; text-transform: uppercase; padding: 2px 7px; border-radius: 3px; }
    [data-l='likely'] .badge { background: #2f6b46; color: #e0f5e6; } [data-l='uncertain'] .badge { background: #7a6520; color: #fff3d0; } [data-l='unlikely'] .badge { background: #7a2630; color: #ffe0e0; }
    .odds { flex: 1; height: 4px; border-radius: 2px; background: #232b38; overflow: hidden; } .odds i { display: block; height: 100%; background: var(--brass); }
    [data-l='likely'] .odds i { background: #4fbf7a; } [data-l='unlikely'] .odds i { background: #d05a4a; }
    .pc { font-variant-numeric: tabular-nums; color: var(--muted); font-size: 11px; }
    .psum { margin: 5px 0 2px; color: var(--text-2); }
    .risk { margin: 2px 0; color: #efb0a0; display: flex; gap: 5px; align-items: flex-start; } .risk wl-icon { margin-top: 2px; }
    .tip { margin: 2px 0; color: var(--muted); font-style: italic; }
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

  readonly preview = signal<OrderPreview | null>(null);
  readonly enhancing = signal(false);
  private previewTimer: ReturnType<typeof setTimeout> | undefined;

  /** Typing: after a short pause, ask for a read on the order. */
  onDraft(v: string) {
    this.draft.set(v);
    clearTimeout(this.previewTimer);
    if (v.trim().length < 8) { this.preview.set(null); return; }
    this.previewTimer = setTimeout(async () => {
      const p = await this.store.previewOrder(v);
      if (this.draft() === v) this.preview.set(p);
    }, 550);
  }
  async enhance() {
    const t = this.draft().trim();
    if (!t) return;
    this.enhancing.set(true);
    const better = await this.store.enhanceOrder(t);
    this.enhancing.set(false);
    this.onDraft(better);
    this.focus();
  }
  add() {
    const t = this.draft().trim();
    if (!t) return;
    this.store.addOrder(t);
    this.draft.set('');
    this.preview.set(null);
    this.focus();
  }
  focus() { this.box()?.nativeElement.focus(); }
}
