import { ChangeDetectionStrategy, Component, input } from '@angular/core';

export interface UnitSymbolData {
  affiliation: 'friend' | 'hostile' | 'neutral'; echelon: string; mechanized: boolean; color: string; label: string;
  mine?: boolean; selected?: boolean;
}

/**
 * A NATO-style (APP-6 inspired) land unit symbol drawn around (0,0), about 16 units wide.
 * Friendly = blue rectangle, hostile = red diamond, neutral = green square; X = infantry,
 * oval = armour (mechanised); echelon marks above; owner colour bar and strength below.
 */
@Component({
  selector: 'g[wlUnit]',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.mine]': 'unit().mine', '[class.selected]': 'unit().selected' },
  template: `
    @switch (unit().affiliation) {
      @case ('friend') {
        <svg:rect class="frame friend" x="-8" y="-5.5" width="16" height="11" />
        <svg:path class="glyph" d="M-8,-5.5 L8,5.5 M-8,5.5 L8,-5.5" />
      }
      @case ('hostile') {
        <svg:path class="frame hostile" d="M0,-8 L8,0 0,8 -8,0 Z" />
        <svg:path class="glyph" d="M-4,-4 L4,4 M-4,4 L4,-4" />
      }
      @default {
        <svg:rect class="frame neutral" x="-6.5" y="-6.5" width="13" height="13" />
        <svg:path class="glyph" d="M-6.5,-6.5 L6.5,6.5 M-6.5,6.5 L6.5,-6.5" />
      }
    }
    @if (unit().mechanized) { <svg:ellipse class="glyph" rx="4.4" ry="2.4" /> }
    <svg:rect class="flag" x="-8" [attr.y]="unit().affiliation === 'hostile' ? 9 : 7" width="16" height="2.2" [attr.fill]="unit().color" />
    <svg:text class="ech" [attr.y]="unit().affiliation === 'hostile' ? -9.5 : -7.5">{{ unit().echelon }}</svg:text>
    <svg:text class="str" [attr.y]="unit().affiliation === 'hostile' ? 17.5 : 15.5">{{ unit().label }}</svg:text>
  `,
  styles: `
    .frame { stroke: #111; stroke-width: 1; }
    .friend { fill: #80b4e8; } .hostile { fill: #ec8b82; } .neutral { fill: #9ed49e; }
    .glyph { fill: none; stroke: #111; stroke-width: 0.9; }
    .flag { stroke: #111; stroke-width: 0.4; }
    :host(.mine) .frame { stroke: #fff7d6; stroke-width: 1.3; }
    :host(.selected) .frame { stroke: #ffd34d; stroke-width: 2.2; }
    text { text-anchor: middle; pointer-events: none; paint-order: stroke; stroke: rgba(0, 0, 0, 0.65); }
    .ech { font: 700 5px system-ui, sans-serif; fill: #fff; stroke-width: 1.4px; letter-spacing: -0.02em; }
    .str { font: 600 6.2px system-ui, sans-serif; fill: #fff; stroke-width: 1.7px; }
  `,
})
export class UnitSymbolComponent {
  readonly unit = input.required<UnitSymbolData>();
}
