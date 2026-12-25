import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { fmtMoney, fmtTroops, GameStore } from '../game.store';
import { Rival, StatChange } from '../models';
import { PortraitComponent } from '../shared/portrait.component';
import { IconComponent } from '../shared/icon.component';
import { FlagComponent } from '../shared/flag.component';

const KIND_LABEL: Record<string, string> = { nemesis: 'Nemesis', betrayer: 'Betrayer', general: 'Enemy general', friend: 'Friend abroad' };

/** The people who take you personally: nemeses, enemy generals with a reputation, friends, and those who betrayed you. */
@Component({
  selector: 'wl-rivals-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [PortraitComponent, FlagComponent, IconComponent],
  template: `
    <p class="intro">Some foreign leaders take you personally. A <b>nemesis</b> taunts, plots and stirs trouble in your country. Enemy <b>generals</b> who keep meeting your armies earn a reputation. <b>Friends</b> help, and can turn on you.</p>
    @for (group of groups(); track group.kind) {
      <h3>{{ group.label }}</h3>
      @for (r of group.items; track r.id) {
        @if (person(r); as c) {
          <article class="card" [attr.data-kind]="r.kind">
            <wl-portrait [c]="c" [size]="56" />
            <div class="body">
              <div class="top">
                <b>{{ c.name }}</b>
                <wl-flag [svg]="store.game()?.nations?.[r.nation]?.flag" style="--flag-w: 18px" />
                <span class="kind">{{ label(r.kind) }}</span>
              </div>
              <div class="title">{{ c.title }}, {{ store.game()?.nations?.[r.nation]?.name }}</div>
              @if (r.epithet) { <div class="epithet">{{ r.kind === 'general' ? c.name.split(' ').slice(-1)[0] + ' ' + r.epithet : '\u201c' + r.epithet + '\u201d' }}</div> }
              @if (r.kind === 'general') {
                <div class="record"><span class="w">{{ r.wins }} won</span> \u00b7 <span class="l">{{ r.losses }} lost</span> against you</div>
              } @else {
                <div class="feel"><span>Hatred</span><i><b [style.left.%]="(r.feeling + 100) / 2"></b></i><span>Devotion</span></div>
              }
              <ul class="hist">@for (h of last(r); track $index) { <li><em>{{ h.date }}</em> {{ h.text }}</li> }</ul>
              @if (c.alive && c.active && r.kind !== 'general') {
                <button type="button" class="tiny" (click)="store.talkTo({ characterId: c.id })"><wl-icon name="talks" [size]="13" /> Talk</button>
              }
            </div>
          </article>
        }
      }
    } @empty {
      <p class="empty">Nobody has made it personal yet. Make enemies, win battles, or keep friends close, and names will appear here.</p>
    }
  `,
  styles: `
    .intro { font-size: 12.5px; color: var(--muted); margin: 0 0 6px; }
    .card { display: flex; gap: 10px; padding: 10px; margin-bottom: 8px; border-radius: 6px; background: var(--panel); border: 1px solid var(--line); animation: wr-in 0.25s ease-out; }
    .card[data-kind='nemesis'], .card[data-kind='betrayer'] { border-color: #6b2a22; background: linear-gradient(135deg, rgba(110, 30, 20, 0.18), var(--panel) 60%); }
    .card[data-kind='friend'] { border-color: #2f5a3f; }
    .body { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 3px; }
    .top { display: flex; align-items: center; gap: 6px; } .top b { font-family: var(--serif); font-size: 15px; }
    .kind { margin-left: auto; font: 700 9.5px var(--sans); letter-spacing: 0.14em; text-transform: uppercase; color: var(--brass); }
    [data-kind='nemesis'] .kind, [data-kind='betrayer'] .kind { color: #ef8a7a; }
    .title { font-size: 12px; color: var(--muted); }
    .epithet { font-family: var(--serif); font-style: italic; color: var(--parchment); font-size: 13px; }
    .record { font-size: 12px; } .w { color: #ef8a7a; } .l { color: #7fcf97; }
    .feel { display: grid; grid-template-columns: auto 1fr auto; gap: 6px; align-items: center; font-size: 10px; color: var(--faint); }
    .feel i { position: relative; height: 5px; border-radius: 3px; background: linear-gradient(90deg, #8e2a22, #4a4438 50%, #2f6b46); }
    .feel b { position: absolute; top: -3px; width: 3px; height: 11px; background: var(--parchment); border-radius: 1px; transform: translateX(-50%); }
    .hist { list-style: none; padding: 0; margin: 2px 0 0; font-size: 11.5px; color: var(--text-2); }
    .hist em { color: var(--brass); font-style: normal; margin-right: 4px; font-size: 10.5px; }
    .tiny { align-self: flex-start; font-size: 11px; padding: 3px 9px !important; display: inline-flex; gap: 4px; align-items: center; margin-top: 3px; }
    .empty { color: var(--faint); font-size: 12.5px; }
  `,
})
export class RivalsPanelComponent {
  readonly store = inject(GameStore);
  readonly groups = computed(() => {
    const rs = (this.store.game()?.rivals ?? []).filter(r => r.status === 'active');
    const order: Rival['kind'][] = ['nemesis', 'betrayer', 'general', 'friend'];
    const titles: Record<string, string> = { nemesis: 'Your nemesis', betrayer: 'Betrayers', general: 'Enemy generals', friend: 'Friends abroad' };
    return order.map(kind => ({ kind, label: titles[kind], items: rs.filter(r => r.kind === kind) })).filter(g => g.items.length);
  });
  person(r: Rival) { return this.store.game()?.characters.find(c => c.id === r.characterId) ?? null; }
  label(k: string) { return KIND_LABEL[k] ?? k; }
  last(r: Rival) { return [...r.history].reverse().slice(0, 3); }
}

/** "Since last month": the player's key numbers with arrows, good changes in green and bad in red. */
@Component({
  selector: 'wl-changes',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [IconComponent],
  template: `
    @if (items().length) {
      <section class="changes" [class.light]="light()">
        <div class="wr-label">Since last month</div>
        <ul>
          @for (c of items(); track c.key) {
            <li [class.good]="good(c)" [class.bad]="!good(c)">
              <span class="name">{{ c.label }}</span>
              <span class="from">{{ fmt(c, c.before) }}</span>
              <wl-icon [name]="c.after > c.before ? 'up' : 'down'" [size]="13" [weight]="2.4" />
              <b>{{ fmt(c, c.after) }}</b>
            </li>
          }
        </ul>
      </section>
    }
  `,
  styles: `
    .changes { padding: 8px 10px; border-radius: 6px; background: var(--panel); border: 1px solid var(--line); }
    ul { list-style: none; padding: 0; margin: 4px 0 0; display: grid; grid-template-columns: 1fr 1fr; gap: 2px 12px; }
    li { display: grid; grid-template-columns: 1fr auto 14px auto; gap: 4px; align-items: center; font-size: 12px; }
    .name { color: var(--text-2); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
    .from { color: var(--faint); font-size: 11px; }
    b { font-variant-numeric: tabular-nums; }
    li.good wl-icon, li.good b { color: #7fcf97; } li.bad wl-icon, li.bad b { color: #ef8a7a; }
    .light { background: rgba(255, 250, 235, 0.5); border-color: #c9b38a; } .light .name { color: #3a2a14; } .light .from { color: #7a6a4a; }
    .light li.good b, .light li.good wl-icon { color: #2f6b3a; } .light li.bad b, .light li.bad wl-icon { color: #8e2a22; }
  `,
})
export class ChangesComponent {
  readonly changes = input<StatChange[] | undefined>([]);
  readonly light = input(false);
  readonly items = computed(() => (this.changes() ?? []).slice(0, 10));
  good(c: StatChange) { return (c.after > c.before) === c.upIsGood; }
  fmt(c: StatChange, v: number) {
    if (c.unit === 'money') return fmtMoney(v);
    if (c.unit === 'troops') return fmtTroops(v);
    if (c.unit === 'pct') return `${Math.round(v)}%`;
    if (c.unit === 'count') return String(Math.round(v));
    return v.toFixed(Math.abs(v) < 10 ? 1 : 0);
  }
}
