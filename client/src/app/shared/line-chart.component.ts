import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';

export interface ChartSeries { name: string; color: string; values: number[]; }

/**
 * Small multi-series line chart: one y-axis, recessive grid, 2px lines, crosshair + tooltip on hover,
 * a legend for two or more series, and a table view for screen readers and exact values.
 */
@Component({
  selector: 'wl-line-chart',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <figure class="chart">
      <figcaption>
        <span class="title">{{ title() }}</span>
        @if (series().length > 1) {
          <span class="legend">@for (s of series(); track s.name) { <span><i [style.background]="s.color"></i>{{ s.name }}</span> }</span>
        }
        <button type="button" class="tbl" (click)="table.set(!table())" [attr.aria-pressed]="table()">{{ table() ? 'Chart' : 'Table' }}</button>
      </figcaption>
      @if (table()) {
        <div class="table-wrap">
          <table>
            <thead><tr><th></th>@for (s of series(); track s.name) { <th>{{ s.name }}</th> }</tr></thead>
            <tbody>@for (l of labels(); track $index; let i = $index) {
              <tr><td>{{ l }}</td>@for (s of series(); track s.name) { <td>{{ fmt()(s.values[i]) }}</td> }</tr>
            }</tbody>
          </table>
        </div>
      } @else if (count() < 2) {
        <p class="empty">Play a few months to see a trend.</p>
      } @else {
        <svg [attr.viewBox]="'0 0 ' + W + ' ' + H" (pointermove)="move($event)" (pointerleave)="hover.set(-1)" role="img" [attr.aria-label]="title()">
          @for (t of ticks(); track t.v) {
            <line class="grid" [attr.x1]="L" [attr.x2]="W - R" [attr.y1]="t.y" [attr.y2]="t.y" />
            <text class="axis" [attr.x]="L - 4" [attr.y]="t.y + 3" text-anchor="end">{{ fmt()(t.v) }}</text>
          }
          <text class="axis" [attr.x]="L" [attr.y]="H - 2">{{ labels()[0] }}</text>
          <text class="axis" [attr.x]="W - R" [attr.y]="H - 2" text-anchor="end">{{ labels()[labels().length - 1] }}</text>
          @for (s of paths(); track s.name) {
            <path class="line" [attr.d]="s.d" [attr.stroke]="s.color" />
          }
          @if (hover() >= 0) {
            <line class="cross" [attr.x1]="x(hover())" [attr.x2]="x(hover())" [attr.y1]="T" [attr.y2]="H - B" />
            @for (s of series(); track s.name) {
              @if (s.values[hover()] != null) { <circle [attr.cx]="x(hover())" [attr.cy]="y(s.values[hover()])" r="4" [attr.fill]="s.color" class="dot" /> }
            }
          }
        </svg>
        @if (hover() >= 0) {
          <div class="tip" [style.left.%]="tipLeft()">
            <b>{{ labels()[hover()] }}</b>
            @for (s of series(); track s.name) { <div><i [style.background]="s.color"></i>{{ s.name }} <span>{{ fmt()(s.values[hover()]) }}</span></div> }
          </div>
        }
      }
    </figure>
  `,
  styles: `
    .chart { margin: 8px 0 14px; position: relative; }
    figcaption { display: flex; align-items: center; gap: 8px; font-size: 12px; margin-bottom: 2px; flex-wrap: wrap; }
    .title { color: #ece3cf; font-weight: 600; }
    .legend { display: flex; flex-wrap: wrap; gap: 4px 10px; color: #c4baa4; font-size: 11px; }
    .legend span { display: flex; align-items: center; gap: 4px; } .legend i, .tip i { width: 10px; height: 3px; border-radius: 2px; display: inline-block; }
    .tbl { margin-left: auto; font-size: 10px; padding: 1px 7px !important; background: none !important; border: 1px solid #333c4b !important; color: #a89f8a !important; }
    svg { width: 100%; height: auto; display: block; touch-action: none; }
    .grid { stroke: #22304a; stroke-width: 1; }
    .axis { fill: #847c6a; font-size: 9px; font-variant-numeric: tabular-nums; }
    .line { fill: none; stroke-width: 2; stroke-linejoin: round; stroke-linecap: round; }
    .cross { stroke: #766f5f; stroke-width: 1; stroke-dasharray: 2 3; }
    .dot { stroke: #10161f; stroke-width: 2; }
    .tip { position: absolute; top: 22px; transform: translateX(-50%); background: #0d1424; border: 1px solid #333c4b; border-radius: 6px; padding: 5px 8px; font-size: 11px; pointer-events: none; white-space: nowrap; z-index: 2; color: #ece3cf; }
    .tip div { display: flex; align-items: center; gap: 5px; } .tip span { margin-left: auto; padding-left: 10px; font-variant-numeric: tabular-nums; }
    .empty { font-size: 12px; color: #847c6a; margin: 6px 0; }
    .table-wrap { max-height: 180px; overflow: auto; } table { width: 100%; font-size: 11px; border-collapse: collapse; }
    th, td { padding: 2px 4px; text-align: right; border-top: 1px solid #1b2431; } th:first-child, td:first-child { text-align: left; }
  `,
})
export class LineChartComponent {
  readonly title = input('');
  readonly series = input<ChartSeries[]>([]);
  readonly labels = input<string[]>([]);
  readonly fmt = input<(v: number) => string>(v => (v == null ? '\u2014' : Math.abs(v) >= 100 ? v.toFixed(0) : v.toFixed(2)));
  /** Start the axis at zero (for amounts); false fits the data (for indices and rates). */
  readonly zero = input(false);
  readonly table = signal(false);
  readonly hover = signal(-1);

  readonly W = 320; readonly H = 120; readonly L = 34; readonly R = 6; readonly T = 6; readonly B = 14;

  readonly count = computed(() => Math.max(0, ...this.series().map(s => s.values.length)));
  private readonly range = computed(() => {
    const all = this.series().flatMap(s => s.values).filter(v => v != null && isFinite(v));
    if (!all.length) return { lo: 0, hi: 1 };
    let lo = Math.min(...all), hi = Math.max(...all);
    if (this.zero()) lo = Math.min(0, lo);
    if (hi - lo < 1e-9) { hi += 1; lo -= this.zero() ? 0 : 1; }
    const pad = (hi - lo) * 0.08;
    return { lo: this.zero() && lo >= 0 ? 0 : lo - pad, hi: hi + pad };
  });
  readonly ticks = computed(() => {
    const { lo, hi } = this.range();
    return [0, 0.5, 1].map(f => { const v = lo + (hi - lo) * f; return { v, y: this.y(v) }; });
  });
  readonly paths = computed(() => this.series().map(s => ({
    name: s.name, color: s.color,
    d: s.values.map((v, i) => `${i ? 'L' : 'M'}${this.x(i).toFixed(1)},${this.y(v).toFixed(1)}`).join(' '),
  })));
  readonly tipLeft = computed(() => Math.min(80, Math.max(20, (this.x(this.hover()) / this.W) * 100)));

  x(i: number) { const n = this.count(); return this.L + (n <= 1 ? 0 : (i / (n - 1)) * (this.W - this.L - this.R)); }
  y(v: number) { const { lo, hi } = this.range(); return this.H - this.B - ((v - lo) / (hi - lo)) * (this.H - this.B - this.T); }

  move(e: PointerEvent) {
    const svg = e.currentTarget as SVGSVGElement;
    const r = svg.getBoundingClientRect();
    const px = ((e.clientX - r.left) / r.width) * this.W;
    const n = this.count();
    const i = Math.round(((px - this.L) / (this.W - this.L - this.R)) * (n - 1));
    this.hover.set(Math.max(0, Math.min(n - 1, i)));
  }
}
