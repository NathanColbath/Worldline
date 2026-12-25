import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export interface PortraitSubject { id: string; name: string; age: number; female?: boolean; role: string; title?: string; nation?: string; hue?: number; rank?: number; alive?: boolean; }

/** Small deterministic random from a string. */
function rng(seed: string) {
  let h = 2166136261;
  for (let i = 0; i < seed.length; i++) { h ^= seed.charCodeAt(i); h = Math.imul(h, 16777619); }
  return () => { h ^= h << 13; h ^= h >>> 17; h ^= h << 5; return ((h >>> 0) % 10000) / 10000; };
}

const SKIN = ['#f1d3b3', '#e4bc93', '#cf9d72', '#a8744c', '#7a5236', '#5c3b27'];
const HAIR = ['#1d140c', '#2f2014', '#4a3020', '#6b4a2b', '#8a6a3c', '#b39b6a'];

/**
 * An engraved portrait drawn from the character's id: face shape, skin and hair, beard, glasses, age lines, and dress
 * by office (uniform and medals for officers, a crown for monarchs, a suit for ministers), with hatched shading.
 */
@Component({
  selector: 'wl-portrait',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <svg viewBox="0 0 100 120" [attr.width]="size()" [attr.height]="size() * 1.2" [class.dead]="p().dead" role="img" [attr.aria-label]="c().name">
      <defs>
        <radialGradient [attr.id]="uid + 'bg'" cx="50%" cy="38%" r="70%"><stop offset="0" stop-color="#f6ead0" /><stop offset="1" stop-color="#cdb487" /></radialGradient>
        <pattern [attr.id]="uid + 'hatch'" width="3" height="3" patternUnits="userSpaceOnUse" patternTransform="rotate(35)"><line x1="0" y1="0" x2="0" y2="3" stroke="#2a1d0d" stroke-width="0.6" opacity="0.45" /></pattern>
        <clipPath [attr.id]="uid + 'oval'"><ellipse cx="50" cy="60" rx="44" ry="55" /></clipPath>
      </defs>
      <ellipse cx="50" cy="60" rx="46" ry="57" fill="#8a6a2f" />
      <ellipse cx="50" cy="60" rx="44" ry="55" [attr.fill]="'url(#' + uid + 'bg)'" />
      <g [attr.clip-path]="'url(#' + uid + 'oval)'">
        <!-- shoulders and dress -->
        <path [attr.d]="'M8 120 C10 ' + (96 - p().broad) + ' 28 ' + (86 - p().broad / 2) + ' 50 86 C72 ' + (86 - p().broad / 2) + ' 90 ' + (96 - p().broad) + ' 92 120 Z'" [attr.fill]="p().coat" stroke="#1f160b" stroke-width="1.2" />
        @if (p().dress === 'suit') {
          <path d="M40 87 L50 104 L60 87" fill="#f3ead6" stroke="#1f160b" stroke-width="1" />
          <path d="M48 92 L50 89 L52 92 L51 108 L50 111 L49 108 Z" [attr.fill]="p().tie" stroke="#1f160b" stroke-width="0.8" />
          <path d="M40 87 L46 110 M60 87 L54 110" stroke="#1f160b" stroke-width="1" fill="none" />
        }
        @if (p().dress === 'uniform') {
          <path d="M40 87 L50 97 L60 87" fill="none" stroke="#1f160b" stroke-width="1.2" />
          <rect x="18" y="92" width="16" height="5" rx="1.5" fill="#d8b25c" stroke="#5a4214" stroke-width="0.8" />
          <rect x="66" y="92" width="16" height="5" rx="1.5" fill="#d8b25c" stroke="#5a4214" stroke-width="0.8" />
          @for (m of p().medals; track $index) {
            <rect [attr.x]="30 + $index * 5" y="102" width="4" height="3" [attr.fill]="m" stroke="#1f160b" stroke-width="0.4" />
            <circle [attr.cx]="32 + $index * 5" cy="108" r="1.8" fill="#d8b25c" stroke="#5a4214" stroke-width="0.5" />
          }
          <circle cx="50" cy="100" r="1.2" fill="#d8b25c" /><circle cx="50" cy="107" r="1.2" fill="#d8b25c" /><circle cx="50" cy="114" r="1.2" fill="#d8b25c" />
        }
        @if (p().dress === 'robe') {
          <path d="M30 90 Q50 100 70 90" fill="none" stroke="#d8b25c" stroke-width="3" />
          <path d="M50 92 L50 120" stroke="#d8b25c" stroke-width="2" />
        }
        <!-- neck -->
        <path d="M42 70 L42 86 Q50 90 58 86 L58 70 Z" [attr.fill]="p().skin" stroke="#1f160b" stroke-width="1" />
        <path d="M42 76 L58 70 L58 86 Q50 90 42 86 Z" [attr.fill]="'url(#' + uid + 'hatch)'" />
        <!-- long hair behind -->
        @if (p().hair === 'long') { <path [attr.d]="'M27 48 Q24 82 34 90 L66 90 Q76 82 73 48 Z'" [attr.fill]="p().hairCol" stroke="#1f160b" stroke-width="1" /> }
        <!-- head -->
        <ellipse cx="50" cy="50" [attr.rx]="p().faceW" [attr.ry]="p().faceH" [attr.fill]="p().skin" stroke="#1f160b" stroke-width="1.2" />
        <path [attr.d]="'M' + (50 + p().faceW * 0.15) + ' ' + (50 - p().faceH) + ' A' + p().faceW + ' ' + p().faceH + ' 0 0 1 ' + (50 + p().faceW * 0.15) + ' ' + (50 + p().faceH) + ' Q' + (50 + p().faceW * 0.6) + ' 50 ' + (50 + p().faceW * 0.15) + ' ' + (50 - p().faceH)" [attr.fill]="'url(#' + uid + 'hatch)'" />
        <!-- ears -->
        <ellipse [attr.cx]="50 - p().faceW" cy="52" rx="3" ry="5" [attr.fill]="p().skin" stroke="#1f160b" stroke-width="0.9" />
        <ellipse [attr.cx]="50 + p().faceW" cy="52" rx="3" ry="5" [attr.fill]="p().skin" stroke="#1f160b" stroke-width="0.9" />
        <!-- hair on top -->
        @switch (p().hair) {
          @case ('bald') { <path [attr.d]="'M' + (50 - p().faceW) + ' 50 Q' + (50 - p().faceW - 1) + ' 40 ' + (50 - p().faceW + 3) + ' 38 M' + (50 + p().faceW) + ' 50 Q' + (50 + p().faceW + 1) + ' 40 ' + (50 + p().faceW - 3) + ' 38'" [attr.stroke]="p().hairCol" stroke-width="4" fill="none" /> }
          @case ('bun') { <circle cx="50" cy="24" r="7" [attr.fill]="p().hairCol" stroke="#1f160b" stroke-width="1" /><path [attr.d]="hairCap(0)" [attr.fill]="p().hairCol" stroke="#1f160b" stroke-width="1" /> }
          @default { <path [attr.d]="hairCap(p().part)" [attr.fill]="p().hairCol" stroke="#1f160b" stroke-width="1" /> }
        }
        <!-- brows, eyes, nose, mouth -->
        <path [attr.d]="'M39 ' + (44 - p().brow) + ' q4 -2 8 0 M53 ' + (44 - p().brow) + ' q4 -2 8 0'" stroke="#1f160b" [attr.stroke-width]="p().browW" fill="none" stroke-linecap="round" />
        <ellipse cx="43" cy="49" rx="2.2" ry="1.4" fill="#1f160b" /><ellipse cx="57" cy="49" rx="2.2" ry="1.4" fill="#1f160b" />
        <path [attr.d]="'M50 50 Q' + (48 - p().nose) + ' 58 47.5 60 Q50 61.5 52.5 60'" stroke="#1f160b" stroke-width="1" fill="none" />
        @if (p().age > 50) { <path d="M38 53 q2 2 5 2 M57 55 q3 0 5 -2 M44 40 q6 -1.5 12 0" stroke="#5a4020" stroke-width="0.6" fill="none" opacity="0.7" /> }
        <path [attr.d]="'M44 ' + (66 - p().mouthY) + ' Q50 ' + (67.5 - p().mouthY + p().smile) + ' 56 ' + (66 - p().mouthY)" stroke="#5a2a1a" stroke-width="1.3" fill="none" stroke-linecap="round" />
        @if (p().beard === 'moustache') { <path d="M43 63 Q50 60 57 63 Q50 65 43 63Z" [attr.fill]="p().hairCol" /> }
        @if (p().beard === 'full') { <path [attr.d]="'M' + (50 - p().faceW + 2) + ' 54 Q' + (50 - p().faceW + 2) + ' 78 50 80 Q' + (50 + p().faceW - 2) + ' 78 ' + (50 + p().faceW - 2) + ' 54 Q56 70 50 70 Q44 70 ' + (50 - p().faceW + 2) + ' 54Z'" [attr.fill]="p().hairCol" stroke="#1f160b" stroke-width="0.8" /> }
        @if (p().glasses) { <g stroke="#1f160b" stroke-width="1" fill="rgba(255,255,255,0.12)"><circle cx="43" cy="49" r="4.6" /><circle cx="57" cy="49" r="4.6" /><path d="M47.6 49h4.8" /></g> }
        <!-- headgear -->
        @if (p().crown) {
          <path [attr.d]="'M' + (50 - p().faceW + 2) + ' ' + (50 - p().faceH + 4) + ' L' + (50 - p().faceW + 1) + ' ' + (50 - p().faceH - 9) + ' L41 ' + (50 - p().faceH - 2) + ' L50 ' + (50 - p().faceH - 12) + ' L59 ' + (50 - p().faceH - 2) + ' L' + (50 + p().faceW - 1) + ' ' + (50 - p().faceH - 9) + ' L' + (50 + p().faceW - 2) + ' ' + (50 - p().faceH + 4) + ' Z'" fill="#d8b25c" stroke="#5a4214" stroke-width="1" />
          <circle cx="50" [attr.cy]="50 - p().faceH - 3" r="1.8" fill="#9c2a22" />
        }
        @if (p().cap) {
          <path [attr.d]="'M' + (50 - p().faceW - 4) + ' ' + (50 - p().faceH + 8) + ' Q50 ' + (50 - p().faceH - 14) + ' ' + (50 + p().faceW + 4) + ' ' + (50 - p().faceH + 8) + ' Z'" [attr.fill]="p().coat" stroke="#1f160b" stroke-width="1" />
          <path [attr.d]="'M' + (50 - p().faceW - 5) + ' ' + (50 - p().faceH + 8) + ' L' + (50 + p().faceW + 5) + ' ' + (50 - p().faceH + 8)" stroke="#1f160b" stroke-width="2.4" />
          <circle cx="50" [attr.cy]="50 - p().faceH + 2" r="2.2" fill="#d8b25c" stroke="#5a4214" stroke-width="0.5" />
        }
      </g>
      <ellipse cx="50" cy="60" rx="44" ry="55" fill="none" stroke="#5a4214" stroke-width="1.6" />
      @if (p().dead) { <path d="M14 104 L86 16" stroke="#2a1d0d" stroke-width="2.5" opacity="0.65" /> }
    </svg>
  `,
  styles: `:host { display: inline-block; line-height: 0; } svg { display: block; filter: drop-shadow(0 2px 3px rgba(0,0,0,0.45)); } svg.dead { filter: grayscale(1) drop-shadow(0 2px 3px rgba(0,0,0,0.45)); opacity: 0.8; }`,
})
export class PortraitComponent {
  readonly c = input.required<PortraitSubject>();
  readonly size = input(48);
  readonly uid = 'p' + Math.random().toString(36).slice(2, 8);

  readonly p = computed(() => {
    const c = this.c();
    const r = rng(c.id + c.name);
    const role = c.role ?? '';
    const title = (c.title ?? '').toLowerCase();
    const military = ['general', 'chief_of_staff', 'admiral', 'explorer'].includes(role) || /general|admiral|marshal|colonel|commander/.test(title);
    const monarch = /king|queen|emperor|empress|monarch|sultan|emir|tsar|shah|prince|duke/.test(title);
    const cleric = /bishop|pope|cardinal|imam|ayatollah|supreme leader/.test(title);
    const female = !!c.female;
    const age = c.age || 50;
    const region = (c.nation ?? 'XXX').charCodeAt(0) + (c.nation ?? 'XXX').charCodeAt(1);
    const skin = SKIN[Math.floor((region % 7 + r() * 3) % SKIN.length)];
    const grey = age > 58 ? '#9a9286' : age > 48 && r() < 0.5 ? '#6f665a' : null;
    const hairCol = grey ?? HAIR[Math.floor(r() * HAIR.length)];
    const hair = female ? (r() < 0.5 ? 'long' : r() < 0.5 ? 'bun' : 'short') : age > 55 && r() < 0.45 ? 'bald' : 'short';
    const beard = female ? 'none' : r() < 0.22 ? 'full' : r() < 0.3 ? 'moustache' : 'none';
    const coats = military ? ['#3f4a2f', '#2f3a4a', '#4a3a2a', '#28323f'] : cleric ? ['#2a1d2f', '#e8e0d0'] : ['#23262c', '#2f3238', '#3a3026', '#1d2430'];
    const medals = military ? Array.from({ length: Math.min(5, 1 + Math.floor((c.rank ?? 1) + r() * 2)) }, () => ['#8e2a22', '#2f5a8e', '#d8b25c', '#3b6b3b'][Math.floor(r() * 4)]) : [];
    return {
      skin, hairCol, hair, beard, age, female, medals, crown: monarch, cap: military && r() < 0.65, glasses: !military && r() < 0.28,
      dress: military ? 'uniform' : cleric || monarch && r() < 0.5 ? 'robe' : 'suit',
      coat: coats[Math.floor(r() * coats.length)], tie: ['#8e2a22', '#2f4a7a', '#3b5a3b', '#5a3b6b'][Math.floor(r() * 4)],
      faceW: (female ? 14.5 : 16) + r() * 2.5, faceH: 19 + r() * 3, broad: female ? 0 : 6 + r() * 6, part: r() < 0.5 ? -1 : 1,
      brow: r() * 1.5, browW: female ? 1 : 1.6, nose: r() * 2.5, mouthY: r() * 1.5, smile: r() * 2 - 0.6, dead: c.alive === false,
    };
  });

  hairCap(part: number) {
    const p = this.p();
    const l = 50 - p.faceW - 1, rr = 50 + p.faceW + 1, top = 50 - p.faceH - 3;
    return `M${l} 52 Q${l - 1} ${top + 6} 50 ${top} Q${rr + 1} ${top + 6} ${rr} 52 Q${rr - 2} ${top + 14} ${50 + part * 6} ${top + 9} Q${50 - part * 2} ${top + 13} ${l} 52 Z`;
  }
}
