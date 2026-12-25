import { ChangesComponent } from './rivals-panel.component';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { GameStore, fmtTroops } from '../game.store';
import { TurnReport, WorldEvent } from '../models';
import { MapSnippetComponent } from '../map/map-snippet.component';

const KIND_RANK: Record<string, number> = { military: 7, political: 6, diplomatic: 5, disaster: 4, economic: 3, science: 2, social: 1 };
const SECTIONS: { kind: string; title: string }[] = [
  { kind: 'military', title: 'War & Security' }, { kind: 'political', title: 'Politics' }, { kind: 'diplomatic', title: 'Diplomacy' },
  { kind: 'economic', title: 'Business & Markets' }, { kind: 'disaster', title: 'Disasters' }, { kind: 'science', title: 'Science' },
  { kind: 'social', title: 'Society' }, { kind: 'other', title: 'Elsewhere' },
];

/** The monthly newspaper: lead story with a map "photo", your orders' outcomes, the front, and world news by section. */
@Component({
  selector: 'wl-report-modal',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MapSnippetComponent, ChangesComponent],
  template: `
    <div class="backdrop" (click)="store.gazette.set(null)"></div>
    <article class="paper" role="dialog" aria-label="Monthly newspaper">
      <header class="mast">
        <div class="ears"><span>No. {{ report().turn }}</span><span>{{ report().provider === 'offline' ? 'Wire service edition' : 'Special correspondents' }}</span></div>
        <div class="name">The Worldline Gazette</div>
        <div class="dateline"><span>{{ report().date }}</span><span>“All the history that's fit to print”</span><span>Price: one turn</span></div>
      </header>

      <div class="scroll">
        <section class="lead">
          <div class="lead-text">
            <span class="kicker">{{ lead()?.kind ?? 'World' }}</span>
            <h1>{{ report().headline }}</h1>
            @if (lead(); as l) { <p class="deck">{{ l.description }}</p> }
            <div class="cols">
              @for (para of paragraphs(); track $index) { <p>{{ para }}</p> }
            </div>
          </div>
          <aside class="lead-side">
            @if (lead()?.province; as prov) {
              <figure class="photo">
                <wl-map-snippet [province]="prov" [span]="200" />
                <figcaption>{{ store.provinceName(prov) }} · {{ lead()?.title }}</figcaption>
              </figure>
            }
            @if (report().advisorNote) {
              <div class="advisor">
                <div class="av">🎖</div>
                <div><b>From your Chief of Staff</b><p>{{ report().advisorNote }}</p></div>
              </div>
            }
            @if (report().changes?.length) { <wl-changes class="chg" [changes]="report().changes" [light]="true" /> }
            @if (report().cliffhangers?.length) {
              <div class="next"><b>Next month</b>@for (t of report().cliffhangers; track $index) { <p>{{ t }}</p> }</div>
            }
          </aside>
        </section>

        @if (report().orderOutcomes.length) {
          <section class="block orders">
            <h2>Your Government's Month</h2>
            <div class="order-grid">
              @for (o of report().orderOutcomes; track o.index) {
                <div class="order" [attr.data-status]="o.status">
                  <span class="stamp">{{ stamp(o.status) }}</span>
                  <b>{{ o.index }}. {{ o.order }}</b>
                  <p>{{ o.result }}</p>
                </div>
              }
            </div>
          </section>
        }

        @if (report().battleRecords.length || report().battles.length) {
          <section class="block front">
            <h2>From the Front</h2>
            <div class="battles">
              @for (b of report().battleRecords; track b.id) {
                <button type="button" class="battle" (click)="store.openBattle.set(b)">
                  <wl-map-snippet [province]="b.province" [span]="90" />
                  <div class="bt">
                    <b>Battle of {{ store.provinceName(b.province) }}</b>
                    <span>{{ store.nationName(b.attacker) }} vs {{ names(b.defenders) }}</span>
                    <span class="res" [class.win]="b.attackerWon">{{ b.attackerWon ? 'Attackers prevail' : 'Defenders hold' }}
                      · losses {{ troops(b.attackerLoss) }} / {{ troops(b.defenderLoss) }}</span>
                    <span class="open">Open battle map ▸</span>
                  </div>
                </button>
              }
            </div>
            @if (otherFront().length) {
              <ul class="wire">@for (l of otherFront(); track $index) { <li>{{ l }}</li> }</ul>
            }
          </section>
        }

        @for (s of sections(); track s.kind) {
          <section class="block">
            <h2>{{ s.title }}</h2>
            <div class="stories">
              @for (e of s.events; track $index; let first = $first) {
                <div class="story" [class.feature]="first && s.events.length > 2" (click)="toggle(e)">
                  @if (first && s.events.length > 2 && e.province) {
                    <wl-map-snippet class="thumb" [province]="e.province" [span]="140" />
                  }
                  <h3>{{ e.title }}</h3>
                  <p>{{ e.description }}</p>
                  @if (e.province) { <span class="where">📍 {{ store.provinceName(e.province) }}</span> }
                </div>
              }
            </div>
          </section>
        }

        <section class="block fine">
          @if (report().applied.length) {
            <details><summary>Official record: what changed ({{ report().applied.length }})</summary>
              <ul>@for (a of report().applied; track $index) { <li>{{ a }}</li> }</ul></details>
          }
          @if (report().rejected.length) {
            <details><summary>Plans that came to nothing ({{ report().rejected.length }})</summary>
              <ul>@for (a of report().rejected; track $index) { <li>{{ a }}</li> }</ul></details>
          }
        </section>
      </div>

      <footer><button type="button" class="primary" (click)="store.gazette.set(null)">Back to the map</button></footer>
    </article>
  `,
  styles: `
    .chg { display: block; margin-top: 10px; }
    .next { margin-top: 10px; padding: 8px 10px; border: 1px dashed #8a6a2f; border-radius: 3px; }
    .next b { font-variant: small-caps; letter-spacing: 0.1em; color: #7a2a1a; } .next p { margin: 3px 0 0; font-style: italic; font-size: 13px; }
    .backdrop { position: fixed; inset: 0; background: rgba(5, 8, 14, 0.75); z-index: 20; }
    .paper { position: fixed; z-index: 21; inset: 3vh 5vw; background: #f1e9d6; color: #1f1a14; border-radius: 4px; display: flex; flex-direction: column;
      box-shadow: 0 24px 70px rgba(0,0,0,0.65); overflow: hidden;
      background-image: radial-gradient(rgba(120, 90, 40, 0.06) 1px, transparent 1px); background-size: 4px 4px; }
    .mast { padding: 10px 28px 6px; border-bottom: 4px double #2a2116; text-align: center; }
    .ears, .dateline { display: flex; justify-content: space-between; font-size: 11px; text-transform: uppercase; letter-spacing: 0.12em; color: #5b4c36; }
    .dateline { border-top: 1px solid #2a2116; margin-top: 4px; padding-top: 4px; }
    .name { font-family: 'Old English Text MT', 'UnifrakturMaguntia', Georgia, serif; font-size: 44px; line-height: 1.05; letter-spacing: 0.01em; }
    .scroll { overflow-y: auto; flex: 1; padding: 16px 28px 8px; }
    .lead { display: grid; grid-template-columns: 1fr 320px; gap: 24px; border-bottom: 1px solid #2a2116; padding-bottom: 16px; }
    .kicker { font-size: 11px; text-transform: uppercase; letter-spacing: 0.18em; color: #7a1f12; font-weight: 700; }
    h1 { font-family: Georgia, 'Times New Roman', serif; font-size: 40px; line-height: 1.08; margin: 4px 0 8px; }
    .deck { font-family: Georgia, serif; font-style: italic; font-size: 17px; margin: 0 0 12px; color: #3b3024; }
    .cols { column-count: 2; column-gap: 22px; column-rule: 1px solid rgba(42, 33, 22, 0.25); }
    .cols p { font-family: Georgia, serif; font-size: 15px; line-height: 1.55; margin: 0 0 10px; text-align: justify; hyphens: auto; }
    .cols p:first-child::first-letter { font-size: 46px; float: left; line-height: 0.85; padding: 4px 6px 0 0; font-weight: 700; }
    .photo { margin: 0; border: 1px solid #2a2116; background: #fff; padding: 5px; }
    .photo wl-map-snippet { height: 190px; }
    figcaption { font-size: 11px; font-style: italic; color: #5b4c36; padding-top: 4px; }
    .advisor { display: flex; gap: 10px; margin-top: 12px; background: #e4d8bc; border: 1px solid #c9b994; padding: 10px 12px; }
    .av { width: 38px; height: 38px; border-radius: 50%; background: #2a3b5c; display: grid; place-items: center; font-size: 20px; flex: none; }
    .advisor p { margin: 3px 0 0; font-size: 13px; line-height: 1.45; }
    .block { padding: 14px 0 6px; border-bottom: 1px solid rgba(42, 33, 22, 0.35); }
    h2 { font-family: Georgia, serif; font-size: 14px; text-transform: uppercase; letter-spacing: 0.22em; margin: 0 0 10px;
      display: flex; align-items: center; gap: 10px; }
    h2::after { content: ''; flex: 1; border-top: 2px solid #2a2116; }
    .order-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 10px; }
    .order { position: relative; background: #fbf6ea; border: 1px solid #d8c9a6; padding: 10px 12px 10px; }
    .order b { font-size: 14px; display: block; padding-right: 70px; } .order p { margin: 4px 0 0; font-size: 13px; line-height: 1.4; }
    .stamp { position: absolute; right: 8px; top: 8px; font: 700 11px system-ui; letter-spacing: 0.1em; text-transform: uppercase; padding: 2px 6px;
      border: 2px solid currentColor; border-radius: 3px; transform: rotate(-6deg); }
    [data-status='success'] .stamp { color: #1f6b3a; } [data-status='partial'] .stamp { color: #8a6a10; }
    [data-status='failed'] .stamp { color: #9b2f2f; } [data-status='pending'] .stamp { color: #2f5f9b; } [data-status='skipped'] .stamp { color: #777; }
    .battles { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 10px; }
    .battle { all: unset; display: flex; gap: 10px; cursor: pointer; background: #fbf6ea; border: 1px solid #d8c9a6; padding: 6px; }
    .battle:hover { border-color: #7a1f12; }
    .battle wl-map-snippet { width: 120px; height: 80px; flex: none; }
    .bt { display: flex; flex-direction: column; gap: 2px; font-size: 13px; }
    .bt b { font-family: Georgia, serif; font-size: 15px; }
    .res { color: #3b5f9b; } .res.win { color: #9b2f2f; } .open { color: #7a1f12; font-weight: 600; font-size: 12px; }
    .wire { columns: 2; font-size: 13px; margin: 8px 0 0; padding-left: 18px; }
    .stories { column-width: 260px; column-gap: 22px; column-rule: 1px solid rgba(42, 33, 22, 0.2); }
    .story { break-inside: avoid; margin-bottom: 12px; cursor: default; }
    .story h3 { font-family: Georgia, serif; font-size: 17px; line-height: 1.2; margin: 0 0 4px; }
    .story.feature h3 { font-size: 22px; }
    .story p { margin: 0; font-family: Georgia, serif; font-size: 14px; line-height: 1.45; }
    .thumb { height: 110px; border: 1px solid #2a2116; margin-bottom: 6px; }
    .where { font-size: 11px; color: #6b5d48; }
    .fine { font-size: 13px; border-bottom: none; } details { margin-bottom: 6px; } summary { cursor: pointer; color: #5b4c36; }
    footer { padding: 10px 28px; border-top: 1px solid #c9b994; display: flex; justify-content: flex-end; background: #ebe1c9; }
    @media (max-width: 900px) { .paper { inset: 0; } .lead { grid-template-columns: 1fr; } .cols { column-count: 1; } h1 { font-size: 28px; } .name { font-size: 30px; } }
  `,
})
export class ReportModalComponent {
  readonly store = inject(GameStore);
  readonly report = input.required<TurnReport>();
  readonly expanded = signal<WorldEvent | null>(null);
  troops = fmtTroops;

  readonly ranked = computed(() => {
    const me = this.store.game()?.playerNation ?? '';
    return [...this.report().events].sort((a, b) =>
      Number(b.nations.includes(me)) - Number(a.nations.includes(me)) || (KIND_RANK[b.kind] ?? 0) - (KIND_RANK[a.kind] ?? 0));
  });
  /** The lead is the event matching the headline, else the top-ranked one. */
  readonly lead = computed(() => this.report().events.find(e => e.title === this.report().headline) ?? this.ranked()[0] ?? null);
  readonly sections = computed(() => {
    const lead = this.lead();
    const rest = this.ranked().filter(e => e !== lead);
    return SECTIONS.map(s => ({ ...s, events: rest.filter(e => (SECTIONS.some(x => x.kind === e.kind) ? e.kind : 'other') === s.kind) }))
      .filter(s => s.events.length);
  });
  readonly otherFront = computed(() => this.report().battles.filter(l => !l.startsWith('Battle of')));

  paragraphs() {
    const lead = this.lead();
    return this.report().narrative.split(/\n+/).map(p => p.trim()).filter(p => p && p !== lead?.description);
  }
  names(codes: string[]) { return codes.map(c => this.store.nationName(c)).join(' & '); }
  stamp(s: string) { return s === 'success' ? 'Done' : s === 'partial' ? 'Partly' : s === 'failed' ? 'Refused' : s === 'pending' ? 'Under way' : 'No AI'; }
  toggle(e: WorldEvent) { this.expanded.set(this.expanded() === e ? null : e); }
}
