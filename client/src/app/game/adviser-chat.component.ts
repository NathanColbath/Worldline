import { ChangeDetectionStrategy, Component, ElementRef, computed, effect, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { GameStore } from '../game.store';
import { ChartViewComponent } from '../shared/chart-view.component';
import { Advice, computeAdvice } from './advisor-panel.component';

/** Conversation with the chief adviser, at the top of the Advisor tab: answers, charts drawn from real data, orders to confirm. */
@Component({
  selector: 'wl-adviser-chat',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, ChartViewComponent],
  template: `
    <section class="chat">
      <header>
        <strong>Your adviser</strong>
        @if (lines().length) { <button type="button" class="tiny" (click)="store.clearAdviser()" title="Start a fresh conversation">Clear</button> }
      </header>
      <div class="lines" #scroller [style.height.px]="height()">
        @if (note(); as n) {
          <section class="sitrep" [class.open]="noteOpen()">
            <button type="button" class="sitrep-head" (click)="noteOpen.set(!noteOpen())">
              <span>\u{1F396} Chief of Staff \u00b7 {{ n.date }}</span><span class="chev">{{ noteOpen() ? '\u25B4' : '\u25BE' }}</span>
            </button>
            @if (noteOpen()) {
              <div class="note">@for (b of blocks(n.text); track $index) { @if (b.list) { <ul>@for (i of b.items; track $index) { <li>{{ i }}</li> }</ul> } @else { <p>{{ b.text }}</p> } }</div>
            }
          </section>
        }
        @if (outcomes().length) {
          <section class="sitrep" [class.open]="ordersOpen()">
            <button type="button" class="sitrep-head" (click)="ordersOpen.set(!ordersOpen())">
              <span>\u{1F4DC} Last month's orders</span>
              <span class="count">{{ doneCount() }}/{{ outcomes().length }} done</span><span class="chev">{{ ordersOpen() ? '\u25B4' : '\u25BE' }}</span>
            </button>
            @if (ordersOpen()) {
              <ul class="outcomes">
                @for (o of outcomes(); track o.index) {
                  <li [attr.data-status]="o.status"><span class="st">{{ statusLabel(o.status) }}</span>
                    <div><b>{{ o.order }}</b>@for (b of blocks(o.result); track $index) { @if (!b.list) { <p>{{ b.text }}</p> } }</div></li>
                }
              </ul>
            }
          </section>
        }
        <section class="sitrep" [class.open]="reportOpen()">
          <button type="button" class="sitrep-head" (click)="reportOpen.set(!reportOpen())">
            <span>\u{1F4CB} Situation report \u00b7 {{ store.game()?.dateLabel }}</span>
            <span class="count" [class.hot]="urgent() > 0">{{ advice().length ? advice().length + ' item' + (advice().length === 1 ? '' : 's') : 'all quiet' }}</span>
            <span class="chev">{{ reportOpen() ? '\u25B4' : '\u25BE' }}</span>
          </button>
          @if (reportOpen()) {
            @for (a of advice(); track a.title) {
              <div class="advice" [attr.data-level]="a.level">
                <span class="icon">{{ a.icon }}</span>
                <div class="body">
                  <b>{{ a.title }}</b>
                  <p>{{ a.text }}</p>
                  <div class="acts">
                    @if (a.order) { <button type="button" (click)="store.addOrder(a.order)">Queue: {{ a.order }}</button> }
                    @if (a.tab) { <button type="button" (click)="go(a)">Open {{ a.tab }}</button> }
                  </div>
                </div>
              </div>
            } @empty { <p class="calm">All quiet. No urgent matters need your attention this month.</p> }
          }
        </section>
        @if (!lines().length) {
          <p class="hint">Ask for a summary, an explanation of any system, or a chart ("chart our GDP", "compare our army with Russia", "show the budget").
            Tell me what to do and I'll draft the orders for you to confirm.</p>
        }
        @for (l of lines(); track $index) {
          <div class="msg" [class.mine]="l.role === 'player'">
            <div class="bubble">
              @for (b of blocks(l.text); track $index) {
                @if (b.list) { <ul>@for (i of b.items; track $index) { <li>{{ i }}</li> }</ul> } @else { <p>{{ b.text }}</p> }
              }
            </div>
            @for (c of l.charts; track $index) { <div class="chartbox"><wl-chart-view [spec]="$any(c)" /></div> }
            @for (o of l.orders; track o.id) {
              <div class="order" [class]="'order ' + o.status">
                <span class="ico">\u{1F4DD}</span>
                <span class="what">{{ o.summary }}@if (o.result && o.status !== 'offered') { <small>{{ o.result }}</small> }</span>
                @if (o.status === 'offered') {
                  <button type="button" class="go" (click)="store.settleAdviserOrder(o.id, 'do')" [disabled]="store.busy()">Do it</button>
                  <button type="button" class="ghost" (click)="store.settleAdviserOrder(o.id, 'cancel')" [disabled]="store.busy()">Cancel</button>
                } @else { <em>{{ o.status }}</em> }
              </div>
            }
          </div>
        }
        @if (store.advising()) { <div class="msg"><div class="bubble typing"><i></i><i></i><i></i></div></div> }
      </div>
      <div class="grip" (pointerdown)="startResize($event)" title="Drag to resize"></div>
      @if (!lines().length) {
        <div class="sugg">@for (s of suggestions; track s) { <button type="button" class="chip" (click)="ask(s)">{{ s }}</button> }</div>
      }
      <form class="compose" (submit)="send($event)">
        <input [(ngModel)]="text" name="q" placeholder="Ask your adviser\u2026" [disabled]="store.advising()" autocomplete="off" />
        <button type="submit" [disabled]="store.advising() || !text.trim()">Ask</button>
      </form>
    </section>
  `,
  styles: `
    .chat { background: #131d31; border: 1px solid #333c4b; border-radius: 10px; display: flex; flex-direction: column; margin-bottom: 10px; }
    header { display: flex; align-items: center; padding: 7px 10px; border-bottom: 1px solid #232b38; font-family: Georgia, serif; font-size: 15px; }
    .tiny { margin-left: auto; font-size: 10.5px; padding: 1px 8px !important; font-family: system-ui, sans-serif; }
    .lines { min-height: 140px; overflow-y: auto; padding: 8px 10px; display: flex; flex-direction: column; gap: 6px; }
    .hint { font-size: 12px; color: #968e7b; margin: 2px 0; line-height: 1.45; }
    .msg { display: flex; flex-direction: column; align-items: flex-start; max-width: 100%; } .msg.mine { align-items: flex-end; }
    .bubble p { margin: 0 0 6px; } .bubble p:last-child { margin-bottom: 0; }
    .bubble ul { margin: 2px 0 6px; padding-left: 18px; } .bubble li { margin: 2px 0; }
    .grip { height: 8px; cursor: ns-resize; background: linear-gradient(#232b38, #232b38) center / 40px 3px no-repeat; border-top: 1px solid #232b38; touch-action: none; }
    .grip:hover { background: linear-gradient(#c9a35b, #c9a35b) center / 50px 3px no-repeat; }
    .sitrep { border: 1px solid #333c4b; border-radius: 8px; background: #151d2a; margin-bottom: 4px; }
    .sitrep-head { width: 100%; display: flex; gap: 8px; align-items: center; background: none !important; border: none !important; padding: 6px 9px !important; color: #ece3cf !important; font-size: 12.5px; text-align: left; cursor: pointer; }
    .sitrep-head .count { margin-left: auto; font-size: 11px; color: #a89f8a; } .sitrep-head .count.hot { color: #ef8a7a; } .chev { color: #a89f8a; }
    .sitrep.open { padding-bottom: 4px; }
    .advice { display: flex; gap: 8px; padding: 7px 9px; margin: 4px 6px; border-radius: 6px; background: #10161f; border-left: 3px solid #8a7340; }
    .advice[data-level='danger'] { border-left-color: #e8564a; background: #231822; } .advice[data-level='warn'] { border-left-color: #c9a35b; } .advice[data-level='good'] { border-left-color: #3fa66b; }
    .advice .icon { font-size: 16px; } .advice .body { flex: 1; min-width: 0; } .advice b { font-size: 12.5px; }
    .advice p { margin: 2px 0 4px; font-size: 12px; color: #ddd3bd; }
    .acts { display: flex; flex-wrap: wrap; gap: 4px; } .acts button { font-size: 10.5px; padding: 2px 8px !important; }
    .note { margin: 2px 8px 8px; background: #efe6d2; color: #2a2116; border-radius: 8px; padding: 8px 10px; font-family: Georgia, serif; font-size: 13.5px; line-height: 1.45; }
    .note p { margin: 0 0 6px; } .note p:last-child { margin: 0; } .note ul { margin: 0 0 6px; padding-left: 18px; }
    .outcomes { list-style: none; padding: 0; margin: 2px 6px 6px; display: flex; flex-direction: column; gap: 4px; }
    .outcomes li { display: flex; gap: 8px; background: #10161f; border-radius: 6px; padding: 6px 8px; font-size: 12.5px; }
    .outcomes p { margin: 2px 0 0; color: #ddd3bd; font-size: 12px; }
    .st { flex: none; font-size: 9.5px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.08em; padding: 2px 6px; border-radius: 4px; height: fit-content; background: #3a4252; }
    [data-status='success'] .st { background: #2f6b46; } [data-status='partial'] .st { background: #7a6520; }
    [data-status='failed'] .st { background: #7a2630; } [data-status='pending'] .st { background: #2f4f7a; }
    .calm { color: #8fd18a; font-size: 12.5px; margin: 4px 10px 8px; }
    .bubble { background: #1b2740; border: 1px solid #333c4b; padding: 6px 9px; border-radius: 10px 10px 10px 3px; font-size: 13px; line-height: 1.45; white-space: pre-wrap; max-width: 92%; }
    .msg.mine .bubble { background: #2b3d24; border-color: #3f5a33; border-radius: 10px 10px 3px 10px; }
    .chartbox { width: 100%; background: #10161f; border: 1px solid #22304a; border-radius: 8px; padding: 6px 8px; margin-top: 4px; box-sizing: border-box; }
    .order { display: flex; gap: 6px; align-items: center; width: 100%; box-sizing: border-box; background: #2a2412; border: 1px solid #c9a35b; border-radius: 8px; padding: 5px 8px; margin-top: 4px; font-size: 12.5px; }
    .order.done { background: #142a20; border-color: #3fa66b; } .order.cancelled, .order.failed { opacity: 0.65; border-color: #4a5a7a; background: #151d2a; }
    .order .what { flex: 1; display: flex; flex-direction: column; } .order small { color: #a89f8a; font-size: 11px; } .order em { font-style: normal; color: #a89f8a; font-size: 11px; }
    .go { background: #c9a35b !important; color: #12100b !important; border: none !important; font-weight: 700; font-size: 11.5px; padding: 3px 9px !important; }
    .ghost { background: none !important; border: 1px solid #5a4a22 !important; color: #e6c779 !important; font-size: 11.5px; padding: 3px 8px !important; }
    .typing { display: flex; gap: 4px; padding: 9px 12px; }
    .typing i { width: 6px; height: 6px; border-radius: 50%; background: #a89f8a; animation: blink 1.2s infinite; }
    .typing i:nth-child(2) { animation-delay: 0.2s; } .typing i:nth-child(3) { animation-delay: 0.4s; }
    @keyframes blink { 0%, 80%, 100% { opacity: 0.25; } 40% { opacity: 1; } }
    .sugg { display: flex; flex-wrap: wrap; gap: 4px; padding: 0 10px 6px; }
    .chip { font-size: 11px; padding: 2px 9px !important; border-radius: 12px !important; }
    .compose { display: flex; gap: 6px; padding: 7px 10px; border-top: 1px solid #232b38; } .compose input { flex: 1; min-width: 0; font-size: 13px; }
  `,
})
export class AdviserChatComponent {
  readonly store = inject(GameStore);
  private readonly scroller = viewChild<ElementRef<HTMLElement>>('scroller');
  text = '';
  readonly suggestions = ['Situation report', 'How are we doing?', 'Chart our GDP', 'Show the budget', 'Compare our army with our neighbours', 'How are world prices moving?', 'How does supply work?'];

  readonly lines = computed(() => this.store.game()?.adviser?.lines ?? []);
  readonly advice = computed(() => computeAdvice(this.store));
  readonly urgent = computed(() => this.advice().filter(a => a.level === 'danger').length);
  readonly reportOpen = signal(true);
  readonly noteOpen = signal(true);
  readonly ordersOpen = signal(false);
  readonly note = computed(() => {
    const h = this.store.game()?.history ?? [];
    const r = [...h].reverse().find(x => x.advisorNote);
    return r ? { text: r.advisorNote, date: r.date } : null;
  });
  readonly outcomes = computed(() => {
    const h = this.store.game()?.history ?? [];
    return (h[h.length - 1]?.orderOutcomes ?? []).filter(o => o.status !== 'skipped');
  });
  readonly doneCount = computed(() => this.outcomes().filter(o => o.status === 'success').length);
  statusLabel(s: string) { return s === 'success' ? 'Done' : s === 'partial' ? 'Partly' : s === 'failed' ? 'Failed' : 'Under way'; }
  readonly height = signal(Number(localStorage.getItem('wl.adviserHeight')) || Math.max(420, window.innerHeight - 260));

  /** Splits a reply into short paragraphs and bullet lists so long answers stay readable. */
  blocks(text: string): { list: boolean; text?: string; items?: string[] }[] {
    const out: { list: boolean; text?: string; items?: string[] }[] = [];
    const bullet = /^([-\u2022*]|\d+[.)])\s+/;
    const flush = (para: string[]) => {
      if (!para.length) return;
      const joined = para.join(' ');
      if (joined.length <= 220) { out.push({ list: false, text: joined }); return; }
      // Long paragraph: two sentences per paragraph.
      const sentences = joined.match(/[^.!?]+[.!?]+(?:["\u201d)]+)?\s*|[^.!?]+$/g) ?? [joined];
      for (let i = 0; i < sentences.length; i += 2) out.push({ list: false, text: sentences.slice(i, i + 2).join('').trim() });
    };
    for (const chunk of text.split(/\n\s*\n/)) {
      let para: string[] = [];
      let items: string[] = [];
      for (const raw of chunk.split('\n')) {
        const l = raw.trim();
        if (!l) continue;
        if (bullet.test(l)) { flush(para); para = []; items.push(l.replace(bullet, '')); }
        else { if (items.length) { out.push({ list: true, items }); items = []; } para.push(l); }
      }
      if (items.length) out.push({ list: true, items });
      flush(para);
    }
    return out;
  }

  go(a: Advice) {
    if (a.province) this.store.selectProvince(a.province);
    if (a.tab) this.store.tab.set(a.tab);
  }

  startResize(e: PointerEvent) {
    e.preventDefault();
    const startY = e.clientY, startH = this.height();
    const move = (ev: PointerEvent) => this.height.set(Math.round(Math.min(window.innerHeight - 160, Math.max(140, startH + ev.clientY - startY))));
    const up = () => {
      window.removeEventListener('pointermove', move);
      window.removeEventListener('pointerup', up);
      localStorage.setItem('wl.adviserHeight', String(this.height()));
    };
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', up);
  }

  constructor() {
    effect(() => {
      const n = this.lines().length;
      this.store.advising();
      if (!n) return;
      queueMicrotask(() => { const el = this.scroller()?.nativeElement; if (el) el.scrollTop = el.scrollHeight; });
    });
  }

  ask(s: string) { this.text = ''; if (!this.report(s)) void this.store.askAdviser(s); }
  /** "Situation report" opens the report at the top instead of asking the server. */
  private report(s: string) {
    if (!/situation report|sitrep|^report$/i.test(s.trim())) return false;
    this.reportOpen.set(true);
    queueMicrotask(() => this.scroller()?.nativeElement.scrollTo({ top: 0, behavior: 'smooth' }));
    return true;
  }
  send(e: Event) {
    e.preventDefault();
    const t = this.text.trim();
    if (!t) return;
    this.text = '';
    if (!this.report(t)) void this.store.askAdviser(t);
  }
}
