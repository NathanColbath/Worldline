import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/** Top-down silhouette drawn from an airframe and its systems. */
@Component({
  selector: 'wl-aircraft',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg viewBox="0 0 120 80" role="img" [attr.aria-label]="frame()">
      <g transform="translate(60 40)">
        <path [attr.d]="body()" class="body" [class.stealth]="stealthy()" />
        @for (h of pylons(); track $index) { <rect [attr.x]="h.x - 1.5" [attr.y]="h.y" width="3" height="7" rx="1" [attr.fill]="h.color" /> }
        @if (modules().includes('radar')) { <circle cx="0" [attr.cy]="nose() + 4" r="2.2" fill="#c9a35b" /> }
        @if (frame() === 'awacs') { <ellipse cx="0" cy="2" rx="13" ry="4" fill="#d6ccb6" stroke="#2a3242" /> }
      </g>
    </svg>
  `,
  styles: `
    svg { width: 100%; height: auto; display: block; }
    .body { fill: #7d8aa0; stroke: #2a3242; stroke-width: 1; } .body.stealth { fill: #4f5a6e; }
  `,
})
export class AircraftSilhouetteComponent {
  readonly frame = input('multirole');
  readonly modules = input<string[]>([]);
  readonly stealthy = computed(() => this.frame() === 'stealth_fighter' || this.modules().includes('stealth_coat'));
  readonly nose = computed(() => (this.frame() === 'bomber' ? -34 : this.frame() === 'awacs' ? -30 : this.frame() === 'drone' ? -18 : -32));

  readonly body = computed(() => {
    switch (this.frame()) {
      case 'bomber': return 'M0,-34 L4,-22 L5,-4 L52,10 L52,16 L5,10 L4,26 L14,34 L-14,34 L-4,26 L-5,10 L-52,16 L-52,10 L-5,-4 L-4,-22 Z';
      case 'awacs': return 'M0,-30 L4,-20 L4,-4 L42,6 L42,11 L4,6 L3,24 L12,30 L-12,30 L-3,24 L-4,6 L-42,11 L-42,6 L-4,-4 L-4,-20 Z';
      case 'drone': return 'M0,-18 L3,-10 L3,0 L40,4 L40,7 L3,6 L2,16 L8,20 L-8,20 L-2,16 L-3,6 L-40,7 L-40,4 L-3,0 L-3,-10 Z';
      case 'stealth_fighter': return 'M0,-32 L6,-14 L26,12 L22,16 L10,12 L8,24 L14,30 L-14,30 L-8,24 L-10,12 L-22,16 L-26,12 L-6,-14 Z';
      case 'strike': return 'M0,-30 L4,-14 L30,8 L30,13 L5,8 L4,22 L13,28 L-13,28 L-4,22 L-5,8 L-30,13 L-30,8 L-4,-14 Z';
      case 'heavy_fighter': return 'M0,-34 L5,-16 L28,6 L28,11 L6,9 L6,24 L16,30 L-16,30 L-6,24 L-6,9 L-28,11 L-28,6 L-5,-16 Z';
      case 'light_fighter': return 'M0,-28 L3,-12 L22,8 L22,12 L4,10 L3,20 L10,26 L-10,26 L-3,20 L-4,10 L-22,12 L-22,8 L-3,-12 Z';
      default: return 'M0,-32 L4,-14 L26,6 L26,11 L5,9 L5,22 L14,28 L-14,28 L-5,22 L-5,9 L-26,11 L-26,6 L-4,-14 Z';
    }
  });

  readonly pylons = computed(() => {
    const colors: Record<string, string> = {
      aam_short: '#e8e8e8', aam_long: '#ffffff', bombs: '#5a5a5a', guided_bombs: '#8a8a3a', cruise_missile: '#e8963a', anti_ship: '#d9534a',
      ecm: '#338ced', fuel_tanks: '#a89f8a', recon_pod: '#00a888', cannon: '#d6ccb6', engines: '#e24d8b', radar: '#c9a35b', stealth_coat: '#3a4252',
    };
    const span = this.frame() === 'bomber' ? 44 : this.frame() === 'drone' ? 32 : 22;
    const mods = this.modules().filter(m => !['radar', 'stealth_coat', 'engines'].includes(m));
    return mods.map((m, i) => {
      const side = i % 2 === 0 ? 1 : -1;
      const step = Math.floor(i / 2) + 1;
      return { x: side * (span * step) / (Math.ceil(mods.length / 2) + 1), y: 6, color: colors[m] ?? '#d6ccb6' };
    });
  });
}
