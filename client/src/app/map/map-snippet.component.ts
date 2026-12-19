import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { GameStore } from '../game.store';

/** A small static crop of the world map around one province, used as a "photo" in the newspaper. */
@Component({
  selector: 'wl-map-snippet',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (view(); as v) {
      <svg [attr.viewBox]="v.box" preserveAspectRatio="xMidYMid slice">
        <rect x="-5000" y="-5000" width="12000" height="12000" fill="#c9d6dc" />
        @for (p of v.provinces; track p.id) { <path [attr.d]="p.d" [attr.fill]="p.fill" [class.focus]="p.id === province()" /> }
        @for (c of v.borders; track c) { <path class="border" [attr.d]="c" /> }
        <g [attr.transform]="'translate(' + v.x + ',' + v.y + ') scale(' + v.u + ')'">
          <circle class="ring" r="11" /><circle class="dot" r="3.5" />
        </g>
      </svg>
    }
  `,
  styles: `
    :host { display: block; overflow: hidden; }
    svg { width: 100%; height: 100%; display: block; filter: sepia(0.35) saturate(0.8) contrast(1.05); }
    path { stroke: rgba(40, 30, 20, 0.25); stroke-width: 0.5px; vector-effect: non-scaling-stroke; }
    path.focus { stroke: #7a1f12; stroke-width: 2px; }
    .border { fill: none; stroke: rgba(40, 30, 20, 0.75); stroke-width: 1.1px; }
    .ring { fill: none; stroke: #7a1f12; stroke-width: 2; }
    .dot { fill: #7a1f12; }
  `,
})
export class MapSnippetComponent {
  private store = inject(GameStore);
  readonly province = input.required<string>();
  /** Width of the crop in map units; smaller is closer. */
  readonly span = input(160);

  readonly view = computed(() => {
    const map = this.store.map(), g = this.store.game();
    const p = map?.provinces.find(x => x.id === this.province());
    if (!map || !g || !p) return null;
    const w = this.span(), h = w * 0.6;
    const x0 = p.x - w / 2, y0 = p.y - h / 2;
    const provinces = map.provinces
      .filter(q => q.x > x0 - w * 0.5 && q.x < x0 + w * 1.5 && q.y > y0 - h * 0.6 && q.y < y0 + h * 1.6)
      .map(q => ({ id: q.id, d: q.d, fill: g.nations[g.provinces[q.id]?.controller ?? q.c]?.color ?? '#999' }));
    const owners = new Set(provinces.map(q => g.provinces[q.id]?.owner));
    return {
      box: `${x0} ${y0} ${w} ${h}`, provinces, x: p.x, y: p.y, u: w / 320,
      borders: map.countries.filter(c => owners.has(c.c)).map(c => c.d),
    };
  });
}
