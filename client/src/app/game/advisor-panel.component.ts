import { ChangesComponent } from './rivals-panel.component';
import { AdviserChatComponent } from './adviser-chat.component';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { GameStore, Tab, fmtMoney, fmtTroops } from '../game.store';

export interface Advice {
  level: 'danger' | 'warn' | 'info' | 'good';
  icon: string; title: string; text: string;
  order?: string; tab?: Tab; province?: string;
}

/** The chief of staff: the AI's note from last month plus a live briefing computed from the game state. */
@Component({
  selector: 'wl-advisor-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [AdviserChatComponent, ChangesComponent],
  template: `
    <wl-changes [changes]="store.game()?.history?.at(-1)?.changes" />
    <wl-adviser-chat />
  `,
  styles: `
    wl-changes { display: block; margin-bottom: 10px; }
    .persona { display: flex; gap: 12px; align-items: center; margin-bottom: 12px; }
    .avatar { width: 52px; height: 52px; border-radius: 50%; background: radial-gradient(circle at 35% 30%, #5b6f96, #19212e);
      border: 2px solid #c9a35b; display: grid; place-items: center; font-size: 26px; flex: none; }
    h2 { margin: 0; font-family: Georgia, serif; font-size: 20px; }
    .role { margin: 2px 0 0; color: #a89f8a; font-size: 12px; }
    h3 { font-size: 12px; text-transform: uppercase; letter-spacing: 0.12em; color: #a89f8a; margin: 18px 0 8px; }
    .note { margin: 0; background: #efe6d2; color: #2a2116; border-radius: 10px; padding: 12px 14px; position: relative; }
    .note::before { content: ''; position: absolute; left: 22px; top: -8px; border: 8px solid transparent; border-bottom-color: #efe6d2; border-top: 0; }
    .note p { margin: 0; font-family: Georgia, serif; font-size: 15px; line-height: 1.45; }
    .note cite { display: block; margin-top: 6px; font-size: 11px; color: #6b5d48; font-style: normal; }
    .outcomes { list-style: none; padding: 0; margin: 0; display: flex; flex-direction: column; gap: 6px; }
    .outcomes li { display: flex; gap: 8px; background: #151d2a; border-radius: 8px; padding: 8px 10px; font-size: 13px; }
    .outcomes p { margin: 2px 0 0; color: #ddd3bd; }
    .st { flex: none; font-size: 10px; font-weight: 700; text-transform: uppercase; letter-spacing: 0.08em; padding: 2px 6px; border-radius: 4px; height: fit-content; background: #3a4252; }
    [data-status='success'] .st { background: #2f6b46; } [data-status='partial'] .st { background: #7a6520; }
    [data-status='failed'] .st { background: #7a2630; } [data-status='pending'] .st { background: #2f4f7a; }
    .advice { display: flex; gap: 10px; padding: 10px; border-radius: 8px; margin-bottom: 8px; background: #151d2a; border-left: 3px solid #8a7340; }
    .advice[data-level='danger'] { border-left-color: #e8564a; background: #231822; }
    .advice[data-level='warn'] { border-left-color: #c9a35b; }
    .advice[data-level='good'] { border-left-color: #3fa66b; }
    .icon { font-size: 18px; line-height: 1.2; }
    .body p { margin: 3px 0 6px; font-size: 13px; color: #ddd3bd; }
    .acts { display: flex; flex-wrap: wrap; gap: 6px; }
    .acts button { font-size: 11px; padding: 4px 9px !important; text-align: left; }
    .calm { color: #8fd18a; font-size: 14px; }
  `,
})
export class AdvisorPanelComponent {
  readonly store = inject(GameStore);

  readonly lastNote = computed(() => {
    const h = this.store.game()?.history ?? [];
    const r = [...h].reverse().find(x => x.advisorNote);
    return r ? { text: r.advisorNote, date: r.date } : null;
  });
  readonly outcomes = computed(() => {
    const h = this.store.game()?.history ?? [];
    return (h[h.length - 1]?.orderOutcomes ?? []).filter(o => o.status !== 'skipped');
  });

  statusLabel(s: string) { return s === 'success' ? 'Done' : s === 'partial' ? 'Partly' : s === 'failed' ? 'Failed' : 'Under way'; }

  go(a: Advice) {
    if (a.province) this.store.selectProvince(a.province);
    if (a.tab) this.store.tab.set(a.tab);
  }

  readonly advice = computed(() => computeAdvice(this.store));
}

/** A briefing built from the game state; used by the Advisor tab and the Actions panel's suggestions. */
export function computeAdvice(store: GameStore): Advice[] {
  const g = store.game(), me = store.player();
  if (!g || !me) return [];
  const out: Advice[] = [];
  const code = me.code;
  const mine = Object.values(g.provinces).filter(p => p.owner === code);
  const myTroops = g.armies.filter(a => a.owner === code).reduce((s, a) => s + a.strength, 0);

  // Wars.
  for (const w of g.wars.filter(w => w.attackers.includes(code) || w.defenders.includes(code))) {
    const ours = w.attackers.includes(code) ? w.attackers : w.defenders;
    const theirs = ours === w.attackers ? w.defenders : w.attackers;
    const score = w.attackers.includes(code) ? w.warScore : -w.warScore;
    const enemyTroops = g.armies.filter(a => theirs.includes(a.owner)).reduce((s, a) => s + a.strength, 0);
    const lost = mine.filter(p => p.controller !== code).length;
    out.push({
      level: score < -20 ? 'danger' : score > 20 ? 'good' : 'warn', icon: '⚔',
      title: `${w.name}: war score ${Math.round(score)}`,
      text: `Enemy forces ${fmtTroops(enemyTroops)} against our ${fmtTroops(myTroops)}.` + (lost ? ` ${lost} of our provinces are occupied.` : '') +
        (score > 35 ? ' We hold the advantage: this is a good moment to dictate terms.' : score < -35 ? ' We are losing; consider seeking peace.' : ''),
      order: score > 35 ? `Demand peace from ${theirs.map(c => g.nations[c]?.name).join(' and ')} with territorial concessions`
        : score < -35 ? `Seek a negotiated peace with ${theirs.map(c => g.nations[c]?.name).join(' and ')}` : undefined,
      tab: 'military',
    });
    const idle = g.armies.filter(a => a.owner === code && !a.target);
    if (idle.length) out.push({ level: 'warn', icon: '⏸', title: `${idle.length} armies idle while at war`, text: 'Select armies in the Military tab and plan an operation.', tab: 'military' });
  }

  // Supply lines.
  for (const a of g.armies.filter(a => a.owner === code && (a.supplyState === 'low' || a.supplyState === 'cut off' || a.encircled)))
    out.push({ level: 'danger', icon: '\u{1F69A}', title: `${a.name} ${a.encircled ? 'is encircled' : 'is short of supply'}`,
      text: `In ${g.provinces[a.province]?.name}: lost ${(a.attrition ?? 0).toFixed(1)}k last month. Pull back, break through, or build a depot nearby.`, tab: 'military', province: a.province });

  // Shortages and the sea lanes.
  const tr = me.trade;
  if (tr) {
    for (const [good, b] of Object.entries(tr.goods).filter(([, b]) => b.fulfilment < 0.92)) {
      const name = good.replace('_', ' ');
      out.push({ level: b.fulfilment < 0.8 ? 'danger' : 'warn', icon: '\u{1F4C9}', title: `${name[0].toUpperCase() + name.slice(1)} shortage: ${(b.fulfilment * 100).toFixed(0)}% of needs`,
        text: good === 'food' ? 'Hunger hurts stability fast. Import more, stop exporting, or build a reserve.'
          : 'Find new suppliers (trade deals), lift bans, or draw on reserves. See the Trade tab.', tab: 'trade' });
    }
  }
  for (const c of (g.market?.chokepoints ?? []).filter(c => c.status === 'closed' && c.closedBy !== code))
    out.push({ level: 'warn', icon: '\u25C6', title: `${c.name} is closed`, text: `Closed by ${g.nations[c.closedBy]?.name ?? 'force'}. Shipping reroutes the long way or stops; prices are rising.`, tab: 'trade' });

  // Sieges.
  for (const p of mine.filter(p => p.siegeBy && p.siegeBy !== code))
    out.push({ level: 'danger', icon: '🏰', title: `${p.name} under siege`, text: `${g.nations[p.siegeBy]?.name} has besieged it ${p.siegeProgress}/${p.fort} months. Relieve it before it falls.`, tab: 'province', province: p.id });

  // Hostile neighbours.
  const neighbours = new Set(mine.flatMap(p => p.neighbors).map(id => g.provinces[id]?.owner).filter(c => c && c !== code));
  for (const n of neighbours) {
    const op = store.opinion(code, n);
    if (op > -45 || store.atWar(code, n)) continue;
    const theirTroops = g.armies.filter(a => a.owner === n).reduce((s, a) => s + a.strength, 0);
    out.push({
      level: theirTroops > myTroops * 1.3 ? 'danger' : 'warn', icon: '⚠', title: `${g.nations[n].name} is hostile (opinion ${op})`,
      text: `They field ${fmtTroops(theirTroops)} against our ${fmtTroops(myTroops)}.` + (theirTroops > myTroops * 1.3 ? ' We are outmatched on this border.' : ''),
      order: `Open talks with ${g.nations[n].name} to reduce border tensions`,
    });
  }

  // Economy.
  const b = me.lastBudget;
  const debtRatio = me.debt / Math.max(me.gdp, 1);
  if (b.net < 0) out.push({ level: debtRatio > 1 ? 'danger' : 'warn', icon: '💸', title: `Deficit of ${fmtMoney(-b.net)} a month`,
    text: `Debt stands at ${Math.round(debtRatio * 100)}% of GDP. Raise taxes, trim spending or grow the economy.`, tab: 'nation' });
  if (me.annualGrowth < 0) out.push({ level: 'warn', icon: '📉', title: `Economy shrinking ${me.annualGrowth.toFixed(1)}% a year`, text: 'Stability, trade deals and investment drive growth.',
    order: 'Launch an economic stimulus and courting of foreign investors' });

  // Society.
  if (me.stability < 40) out.push({ level: me.stability < 25 ? 'danger' : 'warn', icon: '🔥', title: `Stability is low (${Math.round(me.stability)})`,
    text: 'Low stability fuels unrest, cuts tax efficiency and invites coups. Lower taxes or raise civil spending.', tab: 'nation' });
  const hot = mine.filter(p => p.unrest > 60).sort((a, b) => b.unrest - a.unrest);
  if (hot.length) out.push({ level: hot[0].unrest > 85 ? 'danger' : 'warn', icon: '✊', title: `Unrest in ${hot[0].name}${hot.length > 1 ? ` and ${hot.length - 1} more` : ''}`,
    text: `Unrest at ${Math.round(hot[0].unrest)}. Above 88 provinces may break away.`, province: hot[0].id, tab: 'province',
    order: `Restore order and invest in public services in ${hot[0].name}` });

  // Military readiness.
  if (me.manpower < me.manpowerCap * 0.15) out.push({ level: 'warn', icon: '🪖', title: 'Manpower nearly exhausted', text: 'Recruitment will soon stall. Avoid costly offensives.' });

  // Opportunities.
  const friends = [...neighbours].filter(n => store.opinion(code, n) > 40 && !store.allied(code, n));
  if (friends.length) {
    const f = g.nations[friends[0]];
    out.push({ level: 'good', icon: '🤝', title: `${f.name} is friendly`, text: `Opinion ${store.opinion(code, f.code)}. An alliance or trade pact is within reach.`,
      order: `Propose a defensive alliance with ${f.name}` });
  }
  const order = { danger: 0, warn: 1, info: 2, good: 3 };
  return out.sort((a, b) => order[a.level] - order[b.level]);
}
