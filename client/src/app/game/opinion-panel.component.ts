import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { GameStore } from '../game.store';
import { Faction } from '../models';
import { PortraitComponent } from '../shared/portrait.component';

/** Polls by issue: what voters care about most, and how they rate the government on each. */
@Component({
  selector: 'wl-opinion-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe],
  template: `
    <p class="intro">Approval follows these issues, weighted by how much voters care about each. The biggest issue is the one to watch.</p>
    @if (top(); as t) { <div class="top"><span class="wr-label">Voters care most about</span><b>{{ t.label }}</b><em>{{ t.approve | number: '1.0-0' }}% approve of you</em></div> }
    @for (p of polls(); track p.key) {
      <div class="issue">
        <div class="name"><span>{{ p.label }}</span><em [style.opacity]="0.4 + p.salience / 160">{{ p.salience >= 55 ? 'big issue' : p.salience >= 30 ? 'matters' : 'minor' }}</em></div>
        <div class="bar"><i class="yes" [style.width.%]="p.approve"></i><i class="no" [style.width.%]="100 - p.approve"></i></div>
        <div class="nums"><b [class.bad]="p.approve < 35" [class.good]="p.approve > 55">{{ p.approve | number: '1.0-0' }}%</b>
          <svg viewBox="0 0 60 16" class="trend"><polyline [attr.points]="trend(p.history)" /></svg></div>
      </div>
    } @empty { <p class="intro">The first polls come in next month.</p> }
    @if ((store.player()?.corruption ?? 0) > 15) {
      <p class="warn">Whispers of corruption are growing around your government. Sooner or later, journalists will find out.</p>
    }
  `,
  styles: `
    .intro { font-size: 12.5px; color: var(--muted); margin: 0 0 8px; }
    .top { display: flex; flex-direction: column; padding: 8px 10px; margin-bottom: 10px; border-radius: 5px; background: var(--panel); border: 1px solid var(--brass-lo); }
    .top b { font: 600 18px var(--serif); color: var(--parchment); } .top em { font-size: 12px; color: var(--muted); font-style: normal; }
    .issue { display: grid; grid-template-columns: 1fr 120px 92px; gap: 8px; align-items: center; padding: 5px 0; border-bottom: 1px solid rgba(58,66,82,0.4); font-size: 12.5px; }
    .name { display: flex; flex-direction: column; } .name em { font-size: 10px; color: var(--brass); font-style: normal; text-transform: uppercase; letter-spacing: 0.08em; }
    .bar { display: flex; height: 8px; border-radius: 4px; overflow: hidden; gap: 1px; } .yes { background: #3f8a5c; } .no { background: #6b2a22; }
    .nums { display: flex; gap: 6px; align-items: center; justify-content: flex-end; } .nums b.bad { color: #ef8a7a; } .nums b.good { color: #7fcf97; }
    .trend { width: 60px; height: 16px; } .trend polyline { fill: none; stroke: var(--brass); stroke-width: 1.3; }
    .warn { margin-top: 10px; font-size: 12.5px; color: #efb0a0; font-style: italic; }
  `,
})
export class OpinionPanelComponent {
  readonly store = inject(GameStore);
  readonly polls = computed(() => [...(this.store.game()?.polls ?? [])].sort((a, b) => b.salience - a.salience));
  readonly top = computed(() => this.polls()[0] ?? null);
  trend(h: number[]) {
    const v = h.slice(-12);
    if (v.length < 2) return '';
    const lo = Math.min(...v, 0), hi = Math.max(...v, 100);
    return v.map((x, i) => `${(i / (v.length - 1)) * 60},${16 - ((x - lo) / (hi - lo)) * 14 - 1}`).join(' ');
  }
}

/** The factions around your cabinet table: who leads them, how strong and how happy they are. */
@Component({
  selector: 'wl-factions',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DecimalPipe, PortraitComponent],
  template: `
    @for (f of factions(); track f.id) {
      <div class="fac" [class.angry]="f.satisfaction < 30">
        @if (leader(f); as l) { <wl-portrait [c]="l" [size]="40" /> }
        <div class="body">
          <div class="top"><b>{{ f.name }}</b><span class="str">{{ f.strength | number: '1.0-0' }}% of the cabinet</span></div>
          <div class="sub">Led by {{ leader(f)?.name ?? '\u2014' }} \u00b7 {{ f.members.length }} member{{ f.members.length === 1 ? '' : 's' }} \u00b7 wants {{ wants(f.kind) }}</div>
          <div class="mood"><span>Satisfaction</span><i><b [style.width.%]="f.satisfaction" [class.low]="f.satisfaction < 30" [class.mid]="f.satisfaction >= 30 && f.satisfaction < 50"></b></i><em>{{ f.satisfaction | number: '1.0-0' }}</em></div>
          @if (f.log.length) { <div class="last">{{ f.log[f.log.length - 1].date }}: {{ f.log[f.log.length - 1].text }}</div> }
        </div>
      </div>
    } @empty { <p class="muted">Factions form once your cabinet has settled in.</p> }
  `,
  styles: `
    .fac { display: flex; gap: 10px; padding: 8px; margin-bottom: 6px; border-radius: 6px; background: var(--panel); border: 1px solid var(--line); }
    .fac.angry { border-color: #6b2a22; }
    .body { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 3px; }
    .top { display: flex; align-items: baseline; gap: 6px; } .top b { font: 600 14px var(--serif); } .str { margin-left: auto; font-size: 11px; color: var(--brass); }
    .sub { font-size: 11.5px; color: var(--muted); }
    .mood { display: grid; grid-template-columns: 70px 1fr 24px; gap: 6px; align-items: center; font-size: 10.5px; color: var(--faint); }
    .mood i { height: 5px; border-radius: 3px; background: #0d131c; overflow: hidden; } .mood b { display: block; height: 100%; background: #3fa66b; }
    .mood b.mid { background: #c9a35b; } .mood b.low { background: #c8453b; } .mood em { font-style: normal; text-align: right; color: var(--text-2); }
    .last { font-size: 11px; color: var(--faint); font-style: italic; }
    .muted { color: var(--faint); font-size: 12px; }
  `,
})
export class FactionsComponent {
  readonly store = inject(GameStore);
  readonly factions = computed(() => [...(this.store.game()?.factions ?? [])].sort((a, b) => b.strength - a.strength));
  leader(f: Faction) { return this.store.game()?.characters.find(c => c.id === f.leader) ?? null; }
  wants(kind: string) {
    return ({ hawks: 'a strong military', doves: 'peace and diplomacy', reformers: 'clean government', technocrats: 'growth and balanced books', populists: 'low taxes and welfare',
      nationalists: 'national pride and borders', liberals: 'trade and alliances', old_guard: 'stability and patronage' } as Record<string, string>)[kind] ?? kind;
  }
}
