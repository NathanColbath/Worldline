import { BattleRecord, GameState, OrderOutcome, TurnReport, WorldEvent } from '../models';

export type TimelineKind = 'yours' | 'battle' | 'summary' | string;

export interface TimelineItem {
  id: string;
  day: number;
  date: string;
  kind: TimelineKind;
  title: string;
  text: string;
  nations: string[];
  province: string | null;
  battle?: BattleRecord;
  outcomes?: OrderOutcome[];
  minor?: WorldEvent[];
  stats?: { events: number; battles: number; wars: number };
}

const KIND_RANK: Record<string, number> = { military: 7, political: 6, diplomatic: 5, disaster: 4, economic: 3, science: 2, social: 1 };
const ROUTINE = /mobilises|state visit|re-elected|sign trade pact/;

export function ordinal(n: number) {
  return n + (n % 100 >= 11 && n % 100 <= 13 ? 'th' : ({ 1: 'st', 2: 'nd', 3: 'rd' } as Record<number, string>)[n % 10] ?? 'th');
}

/** "January 2027" + 15 → "January 15th, 2027". */
export function dayLabel(monthLabel: string, day: number) {
  const [month, year] = monthLabel.split(' ');
  return `${month} ${ordinal(day)}, ${year}`;
}

/**
 * Turns a month's report into a short sequence of major moments to step through: what happened to
 * your orders, the battles that matter, the most important world events in date order, and a closing
 * overview of everything else.
 */
export function buildTimeline(g: GameState, r: TurnReport): TimelineItem[] {
  const me = g.playerNation;
  const items: TimelineItem[] = [];
  const at = (day: number) => dayLabel(r.date, day);

  const outcomes = (r.orderOutcomes ?? []).filter(o => o.status !== 'skipped');
  if (outcomes.length) {
    items.push({
      id: `${r.turn}-orders`, day: 1, date: at(1), kind: 'yours', title: `Your government acts`,
      text: `${outcomes.filter(o => o.status === 'success').length} of ${outcomes.length} orders carried out.`,
      nations: [me], province: g.nations[me]?.capitalProvince ?? null, outcomes,
    });
  }

  // Battles: all of ours, plus the two largest elsewhere.
  const battles = [...(r.battleRecords ?? [])];
  const ours = battles.filter(b => b.attacker === me || b.defenders.includes(me));
  const others = battles.filter(b => !ours.includes(b)).sort((a, b) => b.attackerBefore + b.defenderBefore - (a.attackerBefore + a.defenderBefore)).slice(0, 2);
  for (const b of [...ours, ...others]) {
    const place = g.provinces[b.province]?.name ?? b.province;
    const atk = g.nations[b.attacker]?.name ?? b.attacker;
    const def = b.defenders.map(d => g.nations[d]?.name ?? d).join(' & ');
    items.push({
      id: b.id, day: b.day || 14, date: at(b.day || 14), kind: 'battle', title: `Battle of ${place}`,
      text: `${atk} attacked ${def} with ${Math.round(b.attackerBefore)}k troops against ${Math.round(b.defenderBefore)}k. ` +
        (b.attackerWon ? 'The attackers broke through' : 'The defenders held') +
        `. Losses: ${Math.round(b.attackerLoss)}k and ${Math.round(b.defenderLoss)}k.`,
      nations: [b.attacker, ...b.defenders], province: b.province, battle: b,
    });
  }

  // Events: everything touching us, then the most important of the rest, up to a short list.
  const score = (e: WorldEvent) => (e.nations.includes(me) ? 100 : 0) + (KIND_RANK[e.kind] ?? 0) * 6 - (ROUTINE.test(e.title) ? 30 : 0)
    + Math.max(0, ...e.nations.map(c => Math.log10((g.nations[c]?.gdp ?? 1) + 1) * 4));
  const ranked = [...r.events].sort((a, b) => score(b) - score(a));
  const major = ranked.filter((e, i) => e.nations.includes(me) || (i < 7 && !ROUTINE.test(e.title)));
  const minor = r.events.filter(e => !major.includes(e));
  major.forEach((e, i) => items.push({
    id: `${r.turn}-e${i}`, day: e.day || 10 + i, date: at(e.day || 10 + i), kind: e.kind, title: e.title, text: e.description,
    nations: e.nations, province: e.province || null,
  }));

  items.sort((a, b) => a.day - b.day);
  items.push({
    id: `${r.turn}-summary`, day: 28, date: at(28), kind: 'summary', title: `${r.date} in review`,
    text: r.headline || 'The month draws to a close.', nations: [], province: null, minor,
    stats: { events: r.events.length, battles: battles.length, wars: g.wars.length },
  });
  return items;
}
