import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { GameStore, fmtTroops } from '../game.store';

const KIND_LABEL: Record<string, string> = {
  yours: 'Your government', battle: 'Battle', summary: 'Month in review', military: 'War & security', political: 'Politics',
  diplomatic: 'Diplomacy', economic: 'Economy', disaster: 'Disaster', science: 'Science', social: 'Society', other: 'World',
};

/** The floating card for the current timeline moment. */
@Component({
  selector: 'wl-event-card',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (store.currentEvent(); as e) {
      <article class="card" [attr.data-kind]="e.kind">
        <header>
          <span class="kind">{{ kindLabel(e.kind) }}</span>
          <span class="date">{{ e.date }}</span>
          <button type="button" class="x" (click)="store.closeTimeline()" title="Close (Esc)">&#10005;</button>
        </header>
        <h2>{{ e.title }}</h2>
        <p class="text">{{ e.text }}</p>

        @if (e.outcomes?.length) {
          <ul class="outcomes">
            @for (o of e.outcomes; track o.index) {
              <li [attr.data-status]="o.status"><span class="st">{{ stamp(o.status) }}</span><div><b>{{ o.order }}</b><p>{{ o.result }}</p></div></li>
            }
          </ul>
        }

        @if (e.battle; as b) {
          <div class="battle">
            <div class="side"><b>{{ store.nationName(b.attacker) }}</b><span>{{ troops(b.attackerBefore) }} &rarr; {{ troops(b.attackerBefore - b.attackerLoss) }}</span></div>
            <div class="vs" [class.won]="b.attackerWon">{{ b.attackerWon ? 'Attackers win' : 'Defenders hold' }}</div>
            <div class="side right"><b>{{ names(b.defenders) }}</b><span>{{ troops(b.defenderBefore) }} &rarr; {{ troops(b.defenderBefore - b.defenderLoss) }}</span></div>
          </div>
        }

        @if (e.kind === 'summary') {
          @if (e.stats; as s) {
            <div class="stats"><span><b>{{ s.events }}</b> events</span><span><b>{{ s.battles }}</b> battles</span><span><b>{{ s.wars }}</b> active wars</span></div>
          }
          @if (e.minor?.length) {
            <details class="minor"><summary>Also this month ({{ e.minor!.length }})</summary>
              <ul>@for (m of e.minor!; track $index) { <li>{{ m.title }}</li> }</ul></details>
          }
        }

        <footer>
          @if (e.nations.length && e.kind !== 'summary') {
            <div class="chips">
              @for (c of e.nations.slice(0, 4); track c) {
                <button type="button" class="chip" (click)="store.selectNation(c); store.tab.set('diplomacy')">
                  <i [style.background]="store.game()?.nations?.[c]?.color"></i>{{ store.nationName(c) }}</button>
              }
            </div>
          }
          <div class="acts">
            @if (e.battle) { <button type="button" (click)="store.openBattle.set(e.battle!)">Battle map</button> }
            @if (e.kind === 'summary') { <button type="button" (click)="store.openGazette()">Read the Gazette</button> }
            <button type="button" (click)="store.prev()" [disabled]="store.cursor() === 0">&#8249; Prev</button>
            <button type="button" class="primary" (click)="store.next()">
              {{ store.atEnd() ? 'Plan ' + store.game()?.dateLabel + ' \u00bb' : 'Next \u203a' }}</button>
          </div>
        </footer>
      </article>
    }
  `,
  styles: `
    .card { width: min(520px, 92vw); background: rgba(15, 22, 38, 0.97); border: 1px solid #3a4252; border-left: 4px solid #c9a35b;
      border-radius: 12px; padding: 12px 16px 12px; box-shadow: 0 16px 40px rgba(0,0,0,0.55); animation: rise 0.22s ease-out; }
    @keyframes rise { from { transform: translateY(12px); opacity: 0; } to { transform: none; opacity: 1; } }
    [data-kind='battle'], [data-kind='military'] { border-left-color: #e8564a; }
    [data-kind='diplomatic'] { border-left-color: #6f9fe0; } [data-kind='economic'] { border-left-color: #5fbf73; }
    [data-kind='disaster'] { border-left-color: #f0a040; } [data-kind='political'] { border-left-color: #b98ae0; }
    [data-kind='yours'] { border-left-color: #f4e7c5; }
    header { display: flex; align-items: center; gap: 10px; font-size: 11px; text-transform: uppercase; letter-spacing: 0.12em; }
    .kind { color: #c9a35b; font-weight: 700; } .date { color: #a89f8a; }
    .x { margin-left: auto; background: none !important; border: none !important; color: #a89f8a !important; padding: 2px 4px !important; }
    h2 { font-family: Georgia, serif; font-size: 22px; line-height: 1.2; margin: 6px 0 6px; color: #f4efe2; }
    .text { margin: 0 0 8px; font-size: 14px; line-height: 1.5; color: #d5dbe6; }
    .outcomes { list-style: none; padding: 0; margin: 0 0 8px; display: flex; flex-direction: column; gap: 6px; max-height: 220px; overflow-y: auto; }
    .outcomes li { display: flex; gap: 8px; font-size: 13px; } .outcomes p { margin: 2px 0 0; color: #ddd3bd; }
    .st { flex: none; font-size: 10px; font-weight: 700; text-transform: uppercase; padding: 2px 6px; border-radius: 4px; background: #3a4252; height: fit-content; }
    [data-status='success'] .st { background: #2f6b46; } [data-status='partial'] .st { background: #7a6520; }
    [data-status='failed'] .st { background: #7a2630; } [data-status='pending'] .st { background: #2f4f7a; }
    .battle { display: grid; grid-template-columns: 1fr auto 1fr; gap: 10px; align-items: center; background: #1b1f2e; border-radius: 8px; padding: 8px 10px; margin-bottom: 8px; font-size: 13px; }
    .side { display: flex; flex-direction: column; } .side.right { text-align: right; } .side span { color: #a89f8a; }
    .vs { font-size: 11px; font-weight: 700; text-transform: uppercase; color: #7fb2d6; } .vs.won { color: #ff8a6a; }
    .stats { display: flex; gap: 14px; font-size: 13px; color: #ddd3bd; margin-bottom: 6px; }
    .minor { font-size: 13px; color: #ddd3bd; margin-bottom: 6px; } .minor ul { margin: 4px 0 0; padding-left: 18px; max-height: 140px; overflow-y: auto; }
    footer { display: flex; align-items: center; gap: 8px; flex-wrap: wrap; }
    .chips { display: flex; gap: 4px; flex-wrap: wrap; }
    .chip { font-size: 11px; padding: 3px 8px !important; border-radius: 12px !important; display: flex; align-items: center; gap: 5px; }
    .chip i { width: 9px; height: 9px; border-radius: 2px; display: inline-block; }
    .acts { margin-left: auto; display: flex; gap: 6px; }
    .acts button { font-size: 13px; padding: 6px 12px; }
  `,
})
export class EventCardComponent {
  readonly store = inject(GameStore);
  troops = fmtTroops;
  kindLabel(k: string) { return KIND_LABEL[k] ?? k; }
  names(codes: string[]) { return codes.map(c => this.store.nationName(c)).join(' & '); }
  stamp(s: string) { return s === 'success' ? 'Done' : s === 'partial' ? 'Partly' : s === 'failed' ? 'Refused' : 'Under way'; }
}
