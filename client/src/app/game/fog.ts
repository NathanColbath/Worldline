import { GameState, Nation } from '../models';

/**
 * Fog of war on the client's copy of the state: other nations' stability, war support and approval become the
 * intelligence estimates the server computed; armies the player cannot see are removed; secret pacts stay hidden;
 * visible enemy armies are only as precise as the intelligence on their owner.
 */
export function applyFog(g: GameState | null): GameState | null {
  if (!g || !g.fog || !g.intel) return g;
  const me = g.playerNation;
  const hidden = new Set(g.hiddenArmies ?? []);
  const hiddenTreaties = new Set(g.hiddenTreaties ?? []);
  const nations: Record<string, Nation> = {};
  for (const [code, n] of Object.entries(g.nations)) {
    const iv = code === me ? null : g.intel[code];
    if (!iv) { nations[code] = n; continue; }
    nations[code] = {
      ...n, stability: iv.stability, warSupport: iv.warSupport, estimated: true, intelLevel: iv.level,
      politics: n.politics ? { ...n.politics, approval: iv.approval } : n.politics,
    } as Nation;
  }
  const armies = g.armies.filter(a => !hidden.has(a.id)).map(a => {
    const iv = a.owner === me ? null : g.intel![a.owner];
    if (!iv || iv.level >= 70) return a;
    // Partial or poor intelligence: a rounded headcount, and the make-up only roughly known.
    const step = iv.level >= 40 ? 5 : 10;
    const strength = Math.max(step, Math.round(a.strength / step) * step);
    const formations = iv.level >= 40 ? a.formations : a.formations.map(f => ({ ...f, type: 'unknown', name: 'Unidentified formation' }));
    return { ...a, strength, formations, estimated: true };
  });
  const treaties = g.treaties.filter(t => !hiddenTreaties.has(`${t.type}:${t.a}:${t.b}`));
  return { ...g, nations, armies, treaties };
}
