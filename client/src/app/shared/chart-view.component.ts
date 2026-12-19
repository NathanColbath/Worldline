import { ChangeDetectionStrategy, Component, computed, input, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { LineChartComponent } from './line-chart.component';

export interface ChartSpecSeries { name: string; values: number[]; }
export interface ChartSpec { kind: 'line' | 'bar' | 'hbar' | 'pie'; title: string; unit: string; labels: string[]; series: ChartSpecSeries[]; note: string; }

/** Categorical slots in fixed order (validated for the dark panel: adjacent pairs colour-blind safe). */
export const SERIES_COLORS = ['#338ced', '#e76624', '#00a888', '#d28e05', '#e24d8b', '#0aac23', '#9887ef'];

/** Renders an adviser chart: line, vertical or horizontal bars, or a donut. Hover for values; a table view for exact numbers. */
@Component({
  selector: 'wl-chart-view',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, LineChartComponent],
  template: `
    @if (spec(); as s) {
      @if (s.kind === 'line') {
        <wl-line-chart [title]="s.title + (s.unit ? ' (' + s.unit + ')' : '')" [series]="lineSeries()" [labels]="s.labels" [fmt]="fmt" [zero]="false" />
      } @else {
        <figure class="chart">
          <figcaption>
            <span class="title">{{ s.title }}<em>{{ s.unit ? ' \u00b7 ' + s.unit : '' }}</em></span>
            @if (s.series.length > 1) {
              <span class="legend">@for (x of s.series; track x.name; let i = $index) { <span><i [style.background]="color(i)"></i>{{ x.name }}</span> }</span>
            }
            <button type="button" class="tbl" (click)="table.set(!table())">{{ table() ? 'Chart' : 'Table' }}</button>
          </figcaption>
          @if (table()) {
            <table>
              <thead><tr><th></th>@for (x of s.series; track x.name) { <th>{{ x.name }}</th> }</tr></thead>
              <tbody>@for (l of s.labels; track $index; let i = $index) { <tr><td>{{ l }}</td>@for (x of s.series; track x.name) { <td>{{ x.values[i] | number: '1.0-2' }}</td> }</tr> }</tbody>
            </table>
          } @else if (s.kind === 'pie') {
            <div class="pie">
              <svg viewBox="-60 -60 120 120" role="img" [attr.aria-label]="s.title">
                @for (a of arcs(); track $index) {
                  <path [attr.d]="a.d" [attr.fill]="color($index)" class="slice" (pointerenter)="hover.set($index)" (pointerleave)="hover.set(-1)" />
                }
                <text x="0" y="-2" text-anchor="middle" class="ctr">{{ hover() >= 0 ? (arcs()[hover()].pct | number: '1.0-0') + '%' : '' }}</text>
                <text x="0" y="10" text-anchor="middle" class="ctr2">{{ hover() >= 0 ? s.labels[hover()] : '' }}</text>
              </svg>
              <ul>@for (l of s.labels; track $index; let i = $index) {
                <li [class.on]="hover() === i" (pointerenter)="hover.set(i)" (pointerleave)="hover.set(-1)"><i [style.background]="color(i)"></i>{{ l }}<b>{{ s.series[0].values[i] | number: '1.0-1' }}</b><em>{{ arcs()[i].pct | number: '1.0-0' }}%</em></li>
              }</ul>
            </div>
          } @else {
            <svg [attr.viewBox]="'0 0 ' + W + ' ' + height()" class="bars" role="img" [attr.aria-label]="s.title">
              @if (s.kind === 'hbar') {
                <line class="axis-line" [attr.x1]="x0()" [attr.x2]="x0()" y1="0" [attr.y2]="height()" />
                @for (l of s.labels; track $index; let i = $index) {
                  <text class="lab" x="0" [attr.y]="rowY(i) + rowH() / 2 + 3">{{ l }}</text>
                  @for (x of s.series; track x.name; let j = $index) {
                    <rect class="bar" [attr.x]="Math.min(x0(), xv(x.values[i]))" [attr.y]="rowY(i) + j * barH() + 1" [attr.width]="Math.max(1, Math.abs(xv(x.values[i]) - x0()))" [attr.height]="barH() - 2"
                          [attr.fill]="color(j)" rx="2" (pointerenter)="tip.set({ i, j })" (pointerleave)="tip.set(null)" />
                    @if (s.series.length === 1) { <text class="val" [attr.x]="Math.max(x0(), xv(x.values[i])) + 3" [attr.y]="rowY(i) + j * barH() + barH() / 2 + 2.5">{{ compact(x.values[i]) }}</text> }
                  }
                }
              } @else {
                <line class="axis-line" [attr.x1]="L" [attr.x2]="W" [attr.y1]="y0()" [attr.y2]="y0()" />
                @for (l of s.labels; track $index; let i = $index) {
                  @for (x of s.series; track x.name; let j = $index) {
                    <rect class="bar" [attr.x]="colX(i) + j * colW() + 1" [attr.y]="Math.min(y0(), yv(x.values[i]))" [attr.width]="colW() - 2" [attr.height]="Math.max(1, Math.abs(yv(x.values[i]) - y0()))"
                          [attr.fill]="color(j)" rx="2" (pointerenter)="tip.set({ i, j })" (pointerleave)="tip.set(null)" />
                  }
                  @if (s.labels.length * s.series.length <= 12) {
                    @for (x of s.series; track x.name; let j = $index) {
                      <text class="val" [attr.x]="colX(i) + j * colW() + colW() / 2" [attr.y]="Math.min(y0(), yv(x.values[i])) - 2" text-anchor="middle">{{ compact(x.values[i]) }}</text>
                    }
                  }
                  <text class="lab c" [attr.x]="colX(i) + groupW() / 2" [attr.y]="height() - 2" text-anchor="middle">{{ short(l) }}</text>
                }
              }
            </svg>
            @if (tip(); as t) {
              <div class="tipline">{{ s.labels[t.i] }} \u00b7 {{ s.series[t.j].name }}: <b>{{ s.series[t.j].values[t.i] | number: '1.0-2' }}</b> {{ s.unit }}</div>
            }
          }
          @if (s.note) { <p class="note">{{ s.note }}</p> }
        </figure>
      }
    }
  `,
  styles: `
    .chart { margin: 6px 0 10px; }
    figcaption { display: flex; align-items: center; gap: 8px; font-size: 12px; margin-bottom: 4px; flex-wrap: wrap; }
    .title { color: #e0e1dd; font-weight: 600; } .title em { color: #8994a9; font-style: normal; font-weight: 400; }
    .legend { display: flex; flex-wrap: wrap; gap: 4px 10px; color: #b8c0d0; font-size: 11px; } .legend span { display: flex; align-items: center; gap: 4px; }
    .legend i, .pie li i { width: 10px; height: 10px; border-radius: 2px; display: inline-block; }
    .tbl { margin-left: auto; font-size: 10px; padding: 1px 7px !important; background: none !important; border: 1px solid #2a3a5a !important; color: #9aa6bd !important; }
    .bars { width: 100%; height: auto; display: block; }
    .bar { stroke: #111a2b; stroke-width: 1; } .bar:hover { opacity: 0.85; }
    .axis-line { stroke: #4a5a7a; stroke-width: 1; }
    .lab { fill: #b8c0d0; font-size: 9.5px; } .lab.c { font-size: 8.5px; } .val { fill: #e0e1dd; font-size: 8.5px; font-variant-numeric: tabular-nums; }
    .tipline { font-size: 11.5px; color: #cfd6e4; margin-top: 2px; }
    .pie { display: grid; grid-template-columns: 130px 1fr; gap: 10px; align-items: center; }
    .pie svg { width: 130px; height: 130px; } .slice { stroke: #111a2b; stroke-width: 2; cursor: default; }
    .ctr { fill: #f4e7c5; font: 700 13px system-ui, sans-serif; } .ctr2 { fill: #9aa6bd; font-size: 7.5px; }
    .pie ul { list-style: none; margin: 0; padding: 0; font-size: 11.5px; }
    .pie li { display: grid; grid-template-columns: 14px 1fr auto 40px; gap: 4px; align-items: center; padding: 1px 0; color: #cfd6e4; }
    .pie li.on { color: #fff; } .pie li b { font-variant-numeric: tabular-nums; font-weight: 500; } .pie li em { text-align: right; color: #8994a9; font-style: normal; }
    table { width: 100%; font-size: 11px; border-collapse: collapse; } th, td { padding: 2px 4px; text-align: right; border-top: 1px solid #1d2840; } th:first-child, td:first-child { text-align: left; }
    .note { font-size: 11px; color: #8994a9; margin: 2px 0 0; }
  `,
})
export class ChartViewComponent {
  readonly spec = input<ChartSpec | null>(null);
  readonly table = signal(false);
  readonly hover = signal(-1);
  readonly tip = signal<{ i: number; j: number } | null>(null);
  readonly Math = Math;
  readonly W = 320; readonly L = 4;
  readonly fmt = (v: number) => (v == null ? '\u2014' : Math.abs(v) >= 100 ? v.toFixed(0) : v.toFixed(2));

  color(i: number) { return SERIES_COLORS[i % SERIES_COLORS.length]; }
  short(l: string) { return l.length > 10 ? l.slice(0, 9) + '\u2026' : l; }

  readonly lineSeries = computed(() => (this.spec()?.series ?? []).map((s, i) => ({ name: s.name, color: this.color(i), values: s.values })));

  private readonly range = computed(() => {
    const all = (this.spec()?.series ?? []).flatMap(s => s.values);
    const lo = Math.min(0, ...all), hi = Math.max(0, ...all);
    return { lo, hi: hi - lo < 1e-9 ? lo + 1 : hi };
  });

  // Horizontal bars
  readonly labelW = 92;
  // leave room on the right for value labels
  readonly rowH = computed(() => Math.max(12, (this.spec()?.series.length ?? 1) * 10 + 4));
  readonly barH = computed(() => (this.rowH() - 2) / Math.max(1, this.spec()?.series.length ?? 1));
  readonly height = computed(() => this.spec()?.kind === 'hbar' ? (this.spec()?.labels.length ?? 0) * this.rowH() + 4 : 130);
  rowY(i: number) { return i * this.rowH() + 2; }
  x0() { return this.xv(0); }
  xv(v: number) { const { lo, hi } = this.range(); return this.labelW + ((v - lo) / (hi - lo)) * (this.W - this.labelW - 30); }

  // Vertical bars
  readonly groupW = computed(() => (this.W - this.L) / Math.max(1, this.spec()?.labels.length ?? 1));
  readonly colW = computed(() => Math.min(28, (this.groupW() - 6) / Math.max(1, this.spec()?.series.length ?? 1)));
  colX(i: number) { return this.L + i * this.groupW() + (this.groupW() - this.colW() * (this.spec()?.series.length ?? 1)) / 2; }
  y0() { return this.yv(0); }
  yv(v: number) { const { lo, hi } = this.range(); return 118 - ((v - lo) / (hi - lo)) * 104; }
  compact(v: number) { const a = Math.abs(v); return a >= 1e6 ? (v / 1e6).toFixed(1) + 'M' : a >= 1e4 ? (v / 1e3).toFixed(0) + 'k' : a >= 1000 ? (v / 1e3).toFixed(1) + 'k' : a >= 100 ? v.toFixed(0) : v.toFixed(1); }

  // Donut
  readonly arcs = computed(() => {
    const vals = (this.spec()?.series[0]?.values ?? []).map(v => Math.max(0, v));
    const total = vals.reduce((a, b) => a + b, 0) || 1;
    let a0 = -Math.PI / 2;
    return vals.map(v => {
      const a1 = a0 + (v / total) * Math.PI * 2;
      const large = a1 - a0 > Math.PI ? 1 : 0;
      const R = 56, r = 32;
      const p = (a: number, rad: number) => `${(Math.cos(a) * rad).toFixed(2)},${(Math.sin(a) * rad).toFixed(2)}`;
      const d = v <= 0 ? '' : `M${p(a0, R)} A${R},${R} 0 ${large} 1 ${p(a1 - 0.0001, R)} L${p(a1 - 0.0001, r)} A${r},${r} 0 ${large} 0 ${p(a0, r)} Z`;
      a0 = a1;
      return { d, pct: (v / total) * 100 };
    });
  });
}
