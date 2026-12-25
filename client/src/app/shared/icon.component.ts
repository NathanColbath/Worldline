import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Worldline's own engraved line icons, drawn on a 24-unit grid with a single stroke weight so they read as one set.
 * Paths only: no fonts or downloads. Colour follows the text colour.
 */
const ICONS: Record<string, string> = {
  briefing: 'M6 3h9l4 4v14H6z M15 3v4h4 M9 11h7 M9 14h7 M9 17h4',
  state: 'M3 20h18 M5 20v-8 M9 20v-8 M15 20v-8 M19 20v-8 M3 12h18 M12 3 3 9h18z',
  world: 'M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18 M3 12h18 M12 3c3 3 3 15 0 18 M12 3c-3 3-3 15 0 18',
  war: 'M4 4l10 10 M4 4h3l9 9-1 1-2-2 M20 4 10 14 M20 4h-3l-9 9 1 1 2-2 M6 18l-2 2 M18 18l2 2 M14 14l4 4 M10 14l-4 4',
  map: 'M3 6l6-2 6 2 6-2v14l-6 2-6-2-6 2z M9 4v14 M15 6v14',
  compass: 'M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18 M15.5 8.5l-2 5-5 2 2-5z',
  gdp: 'M4 20V10 M10 20V6 M16 20v-8 M3 20h18 M4 8l6-4 6 6 5-4',
  treasury: 'M4 9h16v10H4z M4 9l8-5 8 5 M8 12v4 M12 12v4 M16 12v4',
  stability: 'M12 3v18 M5 7h14 M5 7l-2 6h4z M19 7l-2 6h4z M8 21h8',
  approval: 'M12 4l2.4 5 5.6.6-4.2 3.8 1.2 5.6L12 16.2 7 19l1.2-5.6L4 9.6l5.6-.6z',
  troops: 'M12 3l7 3v5c0 5-3 8-7 10-4-2-7-5-7-10V6z M9 11l2 2 4-4',
  talks: 'M4 5h12v8H9l-4 3v-3H4z M18 9h2v8h-1v3l-4-3h-4',
  gazette: 'M4 5h13v14H6a2 2 0 0 1-2-2z M17 8h3v9a2 2 0 0 1-2 2 M7 8h7 M7 11h7 M7 14h4',
  settings: 'M12 9a3 3 0 1 0 0 6a3 3 0 1 0 0-6 M12 2v3 M12 19v3 M2 12h3 M19 12h3 M5 5l2 2 M17 17l2 2 M5 19l2-2 M17 7l2-2',
  menu: 'M4 6h16 M4 12h16 M4 18h16',
  sound: 'M4 9h4l5-4v14l-5-4H4z M16 9c1.5 1.5 1.5 4.5 0 6 M18.5 6.5c3 3 3 8 0 11',
  mute: 'M4 9h4l5-4v14l-5-4H4z M16 9l5 6 M21 9l-5 6',
  help: 'M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18 M9.5 9.5a2.5 2.5 0 1 1 3.5 2.3c-.6.3-1 .9-1 1.6V14 M12 17v.5',
  rivals: 'M7 8a3 3 0 1 0 0-.01 M17 8a3 3 0 1 0 0-.01 M2 20c0-3 2-6 5-6s5 3 5 6 M12 20c0-3 2-6 5-6s5 3 5 6 M10 4l4 4 M14 4l-4 4',
  intel: 'M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z M12 9a3 3 0 1 0 0 6a3 3 0 1 0 0-6',
  exile: 'M4 20h16 M6 20V9l6-5 6 5v11 M10 20v-5h4v5 M20 4l-3 3 M17 4h3v3',
  crown: 'M3 8l4 4 5-7 5 7 4-4-2 11H5z M5 21h14',
  clock: 'M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18 M12 7v5l3 2',
  next: 'M5 5l8 7-8 7z M13 5l8 7-8 7z',
  enhance: 'M5 19 15 9 M14 4l1 2 2 1-2 1-1 2-1-2-2-1 2-1z M19 10l.7 1.3L21 12l-1.3.7L19 14l-.7-1.3L17 12l1.3-.7z M7 3l.6 1.4L9 5l-1.4.6L7 7l-.6-1.4L5 5l1.4-.6z',
  preview: 'M3 12h4l3-7 4 14 3-7h4',
  warning: 'M12 3 2 20h20z M12 9v5 M12 17v.5',
  up: 'M6 15l6-6 6 6',
  down: 'M6 9l6 6 6-6',
  close: 'M6 6l12 12 M18 6 6 18',
  quill: 'M20 3C12 4 7 9 5 19l2 2c2-6 6-10 13-18z M5 19l-2 2 M9 14h4',
  orders: 'M5 4h14v17H5z M8 8h8 M8 12h8 M8 16h5 M3 6h2 M3 10h2',
  people: 'M12 7a3.5 3.5 0 1 0 0-.01 M5 21c0-4 3-7 7-7s7 3 7 7',
  policy: 'M7 3h10v4H7z M5 7h14l-1 14H6z M9 11h6 M9 15h6',
  research: 'M9 3h6 M10 3v6l-5 9a2 2 0 0 0 2 3h10a2 2 0 0 0 2-3l-5-9V3 M7.5 15h9',
  trade: 'M4 8h13l-3-3 M20 16H7l3 3',
  diplomacy: 'M3 12l4-4 3 2 4-4 3 3 4-1 M3 12l5 5 2-1 3 3 2-1 3 3 3-4',
  military: 'M4 18l16-12 M15 6h5v5 M8 14l2 2 M6 16l2 2 M4 18l2 2',
  command: 'M4 21V4 M4 4h12l-2 4 2 4H4',
  chronicle: 'M5 4h11a3 3 0 0 1 3 3v13H8a3 3 0 0 1-3-3z M5 17a3 3 0 0 1 3-3h11',
  province: 'M12 21s-7-6-7-11a7 7 0 0 1 14 0c0 5-7 11-7 11z M12 7.5a2.5 2.5 0 1 0 0 5a2.5 2.5 0 1 0 0-5',
  nation: 'M5 21V4 M5 4c3-2 6 2 9 0s4-1 5 0v9c-1-1-3-2-5 0s-6-2-9 0',
};

@Component({
  selector: 'wl-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<svg viewBox="0 0 24 24" [attr.width]="size()" [attr.height]="size()" aria-hidden="true">
    <path [attr.d]="d()" fill="none" stroke="currentColor" [attr.stroke-width]="weight()" stroke-linecap="round" stroke-linejoin="round" />
  </svg>`,
  styles: `:host { display: inline-flex; line-height: 0; } svg { display: block; }`,
})
export class IconComponent {
  readonly name = input.required<string>();
  readonly size = input(18);
  readonly weight = input(1.6);
  readonly d = computed(() => ICONS[this.name()] ?? ICONS['help']);
}
