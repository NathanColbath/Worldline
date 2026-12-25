import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

const LENGTH: Record<string, number> = { patrol: 70, corvette: 100, frigate: 130, destroyer: 160, cruiser: 180, carrier: 228, submarine: 160, amphibious: 200 };

interface Part { kind: 'rect' | 'circle' | 'line' | 'text'; x: number; y: number; w?: number; h?: number; r?: number; x2?: number; y2?: number; fill?: string; stroke?: string; t?: string; }

/** A side-view silhouette drawn from a hull and its fitted modules. */
@Component({
  selector: 'wl-ship',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg viewBox="0 0 240 64" [attr.aria-label]="label()" role="img">
      <line x1="0" x2="240" y1="44" y2="44" class="sea" />
      <path [attr.d]="hullPath()" class="hull" [class.armored]="mods().includes('armor')" />
      @for (p of parts(); track $index) {
        @switch (p.kind) {
          @case ('rect') { <rect [attr.x]="p.x" [attr.y]="p.y" [attr.width]="p.w" [attr.height]="p.h" [attr.fill]="p.fill ?? '#93a0b4'" rx="0.8" /> }
          @case ('circle') { <circle [attr.cx]="p.x" [attr.cy]="p.y" [attr.r]="p.r" [attr.fill]="p.fill ?? '#93a0b4'" /> }
          @case ('line') { <line [attr.x1]="p.x" [attr.y1]="p.y" [attr.x2]="p.x2" [attr.y2]="p.y2" [attr.stroke]="p.stroke ?? '#93a0b4'" stroke-width="1.6" /> }
          @case ('text') { <text [attr.x]="p.x" [attr.y]="p.y" class="mark">{{ p.t }}</text> }
        }
      }
    </svg>
  `,
  styles: `
    svg { width: 100%; height: auto; display: block; }
    .sea { stroke: #2b5a7a; stroke-width: 1; stroke-dasharray: 3 3; }
    .hull { fill: #5c6a80; stroke: #2a3242; stroke-width: 1; } .hull.armored { stroke: #d6ccb6; stroke-width: 1.8; }
    .mark { fill: #f4e7c5; font: 700 6px system-ui, sans-serif; }
  `,
})
export class ShipSilhouetteComponent {
  readonly hull = input('frigate');
  readonly modules = input<string[]>([]);
  readonly mods = computed(() => this.modules());
  readonly label = computed(() => `${this.hull()} with ${this.modules().join(', ') || 'no modules'}`);

  private readonly len = computed(() => LENGTH[this.hull()] ?? 130);
  private readonly x0 = computed(() => (240 - this.len()) / 2);

  readonly hullPath = computed(() => {
    const L = this.len(), x = this.x0(), h = this.hull();
    if (h === 'submarine') return `M${x},40 Q${x + 4},33 ${x + 18},33 L${x + L - 18},33 Q${x + L},36 ${x + L},40 Q${x + L - 4},47 ${x + L - 22},47 L${x + 14},47 Q${x},46 ${x},40 Z`;
    const deck = h === 'carrier' ? 30 : h === 'amphibious' ? 32 : 36;
    const draft = h === 'patrol' || h === 'corvette' ? 47 : 50;
    return `M${x},${deck} L${x + L - 10},${deck} L${x + L},${deck - 3} L${x + L - 14},${draft} L${x + 6},${draft} L${x},${deck + 6} Z`;
  });

  readonly parts = computed<Part[]>(() => {
    const L = this.len(), x = this.x0(), h = this.hull(), mods = this.modules();
    const out: Part[] = [];
    const count = (m: string) => mods.filter(x => x === m).length;
    if (h === 'submarine') {
      out.push({ kind: 'rect', x: x + L * 0.42, y: 25, w: 16, h: 9, fill: '#6b7890' });
      out.push({ kind: 'line', x: x + L * 0.42 + 8, y: 25, x2: x + L * 0.42 + 8, y2: 18 });
      if (mods.includes('torpedoes')) for (let i = 0; i < 2; i++) out.push({ kind: 'circle', x: x + L - 14, y: 38 + i * 4, r: 1.3, fill: '#d6ccb6' });
      if (mods.includes('anti_ship_missiles') || mods.includes('cruise_missiles')) for (let i = 0; i < 4; i++) out.push({ kind: 'rect', x: x + L * 0.25 + i * 5, y: 31, w: 3.5, h: 2.5, fill: '#d6ccb6' });
      if (mods.includes('sonar')) out.push({ kind: 'circle', x: x + L - 5, y: 41, r: 2.6, fill: '#3d8fb0' });
      if (mods.includes('stealth')) out.push({ kind: 'line', x: x + 10, y: 47, x2: x + L - 20, y2: 47, stroke: '#1a1f2a' });
      return out;
    }
    const deck = h === 'carrier' ? 30 : h === 'amphibious' ? 32 : 36;
    if (h === 'carrier' || (h === 'amphibious' && mods.includes('air_wing'))) {
      out.push({ kind: 'rect', x: x + 4, y: deck - 2, w: L - 8, h: 2, fill: '#7a8698' });
      out.push({ kind: 'rect', x: x + L * 0.62, y: deck - 14, w: 14, h: 12, fill: '#6b7890' });
      out.push({ kind: 'line', x: x + L * 0.62 + 7, y: deck - 14, x2: x + L * 0.62 + 7, y2: deck - 22 });
      const planes = count('air_wing') * (h === 'carrier' ? 4 : 2);
      for (let i = 0; i < planes; i++) out.push({ kind: 'text', x: x + 10 + i * ((L * 0.5) / Math.max(1, planes)), y: deck - 3, t: '\u2708' });
    } else {
      // Superstructure: angular if stealthy.
      const sx = x + L * 0.42, sw = L * 0.2;
      out.push({ kind: 'rect', x: sx, y: deck - (mods.includes('stealth') ? 13 : 11), w: sw, h: mods.includes('stealth') ? 13 : 11, fill: mods.includes('stealth') ? '#56637a' : '#6b7890' });
      out.push({ kind: 'line', x: sx + sw / 2, y: deck - 11, x2: sx + sw / 2, y2: deck - 22 });
      if (mods.includes('radar')) out.push({ kind: 'rect', x: sx + sw / 2 - 4, y: deck - 21, w: 8, h: 4, fill: '#c9a35b' });
    }
    let bow = x + L - 22;
    for (let i = 0; i < count('gun'); i++) { out.push({ kind: 'rect', x: bow - 6, y: deck - 4, w: 8, h: 4 }); out.push({ kind: 'line', x: bow + 2, y: deck - 3, x2: bow + 10, y2: deck - 4 }); bow -= 12; }
    let vls = x + L * 0.66;
    for (const m of ['anti_ship_missiles', 'cruise_missiles']) for (let i = 0; i < count(m); i++) {
      for (let c = 0; c < 3; c++) out.push({ kind: 'rect', x: vls + c * 4, y: deck - 3, w: 3, h: 3, fill: m === 'cruise_missiles' ? '#e8963a' : '#d9534a' });
      vls += 13;
    }
    let aft = x + 14;
    for (let i = 0; i < count('sam'); i++) { for (let c = 0; c < 2; c++) out.push({ kind: 'rect', x: aft + c * 4, y: deck - 3, w: 3, h: 3, fill: '#338ced' }); aft += 10; }
    for (let i = 0; i < count('ciws'); i++) { out.push({ kind: 'circle', x: x + L * 0.38 - i * 8, y: deck - 2, r: 2.2, fill: '#d6ccb6' }); }
    if (mods.includes('helicopter') && h !== 'carrier') { out.push({ kind: 'rect', x: x + 4, y: deck - 1.5, w: 20, h: 1.5, fill: '#a8b2c2' }); out.push({ kind: 'text', x: x + 11, y: deck - 3, t: 'H' }); }
    if (mods.includes('torpedoes')) out.push({ kind: 'rect', x: x + L * 0.32, y: deck + 2, w: 8, h: 2, fill: '#d6ccb6' });
    if (mods.includes('sonar')) out.push({ kind: 'circle', x: x + L - 12, y: 49, r: 2.6, fill: '#3d8fb0' });
    if (mods.includes('engines')) out.push({ kind: 'rect', x: x + L * 0.36, y: deck - 9, w: 5, h: 9, fill: '#3a4252' });
    if (mods.includes('troop_bay')) out.push({ kind: 'rect', x: x + 1, y: deck + 4, w: 8, h: 8, fill: '#2a3242' });
    if (mods.includes('mines')) for (let i = 0; i < 3; i++) out.push({ kind: 'circle', x: x + 6 + i * 4, y: deck - 2, r: 1.5, fill: '#e6c779' });
    return out;
  });
}
