import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { GameStore, fmtMoney } from '../game.store';
import { TechDef } from '../models';

/** The technology tree: branches, what is done, what can be started, and the research budget. */
@Component({
  selector: 'wl-research-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe],
  template: `
    @if (store.player()?.research; as r) {
      <h3>Research</h3>
      <div class="now">
        @if (current(); as c) {
          <div><span>Researching</span><strong>{{ c.name }}</strong></div>
          <div class="meter"><i [style.width.%]="(r.points / c.cost) * 100"></i></div>
          <span class="muted small">{{ r.points | number: '1.0-0' }} / {{ c.cost }} points \u00b7 +{{ r.rate | number: '1.1-1' }} a month \u00b7 about {{ eta(c) }}</span>
        } @else {
          <strong>Nothing being researched.</strong><span class="muted small">Choose a technology below. Points bank up to 400 meanwhile ({{ r.points | number: '1.0-0' }} banked).</span>
        }
      </div>
      <label class="slider">Research budget <b>{{ spend() * 100 | number: '1.1-1' }}% of {{ store.medieval() ? 'wealth' : 'GDP' }}</b> \u00b7 {{ money(((store.player()?.gdp ?? 0) / 12) * spend()) }} a month
        <input type="range" min="0" max="0.04" step="0.0025" [value]="spend()" (input)="draft.set(+$any($event.target).value)" (change)="setSpend()" />
      </label>

      @for (b of branches(); track b.name) {
        <h4>{{ b.name }}</h4>
        <div class="techs">
          @for (t of b.techs; track t.id) {
            <button type="button" class="tech" [class.done]="isDone(t)" [class.cur]="r.current === t.id" [class.locked]="!isDone(t) && !available(t)"
                    [disabled]="isDone(t) || !available(t) || store.busy()" (click)="choose(t)" [title]="t.help">
              <strong>{{ t.name }}</strong>
              <span>{{ isDone(t) ? 'Done' : r.current === t.id ? 'In progress' : available(t) ? t.cost + ' pts' : 'Needs ' + needs(t) }}</span>
              <small>{{ t.help }}</small>
            </button>
          }
        </div>
      }
    }
  `,
  styles: `
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 16px 0 8px; }
    h4 { font-size: 12px; color: #c9a35b; margin: 14px 0 6px; font-weight: 600; }
    .now { background: #151d2a; border-radius: 8px; padding: 8px 10px; display: flex; flex-direction: column; gap: 4px; }
    .now div:first-child { display: flex; gap: 8px; align-items: baseline; } .now span { font-size: 11px; color: #a89f8a; }
    .meter { height: 7px; background: #1c2533; border-radius: 4px; overflow: hidden; } .meter i { display: block; height: 100%; background: #00a888; }
    .slider { display: flex; flex-direction: column; gap: 4px; font-size: 12.5px; margin: 10px 0; } .slider input { width: 100%; }
    .techs { display: grid; grid-template-columns: 1fr 1fr; gap: 5px; }
    .tech { display: flex; flex-direction: column; align-items: flex-start; text-align: left; padding: 6px 8px !important; gap: 1px; }
    .tech strong { font-size: 12px; } .tech span { font-size: 10.5px; color: #e6c779; } .tech small { font-size: 10px; color: #968e7b; line-height: 1.3; }
    .tech.done { background: #142a20 !important; border-color: #2f6a48 !important; opacity: 0.85; } .tech.done span { color: #8fdca8; }
    .tech.cur { border-color: #00a888 !important; } .tech.locked { opacity: 0.5; }
    .muted { color: #968e7b; } .small { font-size: 11px; }
  `,
})
export class ResearchPanelComponent {
  readonly store = inject(GameStore);
  readonly money = fmtMoney;
  readonly draft = signal<number | null>(null);

  constructor() { void this.store.loadCatalogue(); }

  private readonly techs = computed(() => this.store.catalogue()?.techs ?? []);
  private readonly done = computed(() => new Set(this.store.player()?.research?.done ?? []));
  readonly spend = computed(() => this.draft() ?? this.store.player()?.research?.spending ?? 0.01);
  readonly current = computed(() => this.techs().find(t => t.id === this.store.player()?.research?.current) ?? null);
  readonly branches = computed(() => {
    const map = new Map<string, TechDef[]>();
    for (const t of this.techs()) map.set(t.branch, [...(map.get(t.branch) ?? []), t]);
    return [...map.entries()].map(([name, techs]) => ({ name, techs }));
  });

  isDone(t: TechDef) { return this.done().has(t.id); }
  available(t: TechDef) { return t.requires.every(r => this.done().has(r)); }
  needs(t: TechDef) { return t.requires.filter(r => !this.done().has(r)).map(r => this.techs().find(x => x.id === r)?.name ?? r).join(', '); }
  eta(t: TechDef) {
    const r = this.store.player()?.research;
    if (!r || r.rate <= 0) return 'never at this budget';
    const m = Math.ceil(Math.max(0, t.cost - r.points) / r.rate);
    return m <= 1 ? 'next month' : `${m} months`;
  }
  choose(t: TechDef) { void this.store.command({ type: 'research', text: t.id }); }
  setSpend() {
    const v = this.draft();
    if (v == null) return;
    void this.store.command({ type: 'research_spending', amount: v }).then(() => this.draft.set(null));
  }
}
