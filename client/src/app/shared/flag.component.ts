import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { DomSanitizer } from '@angular/platform-browser';

/** A nation's flag. Flags are server-sanitised SVG, shown through <img> so they can never run script. */
@Component({
  selector: 'wl-flag',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `@if (url(); as u) { <img [src]="u" [alt]="alt()" [title]="alt()" /> } @else { <span class="blank" [style.background]="fallback()"></span> }`,
  styles: `
    :host { display: inline-flex; flex: none; }
    img, .blank { width: var(--flag-w, 24px); height: calc(var(--flag-w, 24px) * 2 / 3); border-radius: 2px; box-shadow: 0 0 0 1px rgba(0,0,0,0.35); display: block; object-fit: cover; }
  `,
})
export class FlagComponent {
  private sanitizer = inject(DomSanitizer);
  readonly svg = input<string | null | undefined>('');
  readonly alt = input('');
  readonly fallback = input('#555');
  readonly url = computed(() => {
    const s = this.svg();
    return s ? this.sanitizer.bypassSecurityTrustUrl('data:image/svg+xml;charset=utf-8,' + encodeURIComponent(s)) : null;
  });
}
