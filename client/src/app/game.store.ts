import { Injectable, WritableSignal, computed, effect, inject, signal } from '@angular/core';
import { ApiService, errorText } from './api.service';
import { applyFog } from './game/fog';
import { TimelineItem, buildTimeline, dayLabel } from './game/timeline';
import { Army, BattleRecord, Character, GameState, JobInfo, MapData, MapMode, Nation, OperationPlan, ProviderInfo, TurnReport, WorldAction, TalkTarget, Catalogue, Briefing } from './models';

export type Tab = 'economy' | 'opinion' | 'warfare' | 'rivals' | 'advisor' | 'nation' | 'government' | 'province' | 'diplomacy' | 'trade' | 'policy' | 'research' | 'command' | 'military' | 'navy' | 'intel' | 'chronicle';
export type MilitarySub = 'army' | 'command' | 'navy' | 'air' | 'nuclear';

@Injectable({ providedIn: 'root' })
export class GameStore {
  private api = inject(ApiService);

  readonly map = signal<MapData | null>(null);
  readonly providers = signal<ProviderInfo[]>([]);
  /** The state as the player knows it: everything that arrives passes through the fog of war. */
  readonly game = fogged(signal<GameState | null>(null));
  private readonly moneySync = effect(() => syncMoneyDisplay(this.game()));
  /** Re-renders everything after the money display changes. */
  refreshMoney() { syncMoneyDisplay(this.game()); this.game.update(g => (g ? { ...g } : g)); }
  readonly provider = signal('claude');
  readonly mapMode = signal<MapMode>('political');
  readonly tab = signal<Tab>('nation');
  readonly selectedProvince = signal<string | null>(null);
  readonly selectedNation = signal<string | null>(null);
  readonly selectedArmy = signal<string | null>(null);
  /** The player's order queue for this month: one card per order. Saved in the browser per game. */
  readonly orders = signal<string[]>([]);
  /** Operation planning: armies picked, target clicked, and the server's preview. */
  readonly planArmies = signal<string[]>([]);
  readonly planning = signal(false);
  readonly plan = signal<OperationPlan | null>(null);
  readonly openBattle = signal<BattleRecord | null>(null);
  /** Army whose detail card is open. */
  readonly inspectedArmy = signal<string | null>(null);
  /** The army shown in the detailed deployment panel. */
  readonly focusArmy = signal<string | null>(null);
  /** Character whose dossier is open. */
  readonly inspectedCharacter = signal<string | null>(null);
  /** Background generation jobs (flag designs) for this game. */
  readonly jobs = signal<JobInfo[]>([]);
  private jobTimer: ReturnType<typeof setInterval> | undefined;
  readonly busy = signal(false);
  readonly turning = signal(false);
  readonly error = signal<string | null>(null);
  readonly toast = signal<string | null>(null);
  readonly report = signal<TurnReport | null>(null);
  readonly settingsOpen = signal(false);
  readonly catalogue = signal<Catalogue | null>(null);
  /** How far » plays: 1, 3, 6 or 12 months, or 0 = until something important happens (up to a year). */
  readonly jumpLength = signal<number>(1);
  readonly jumpProgress = signal<{ done: number; total: number } | null>(null);
  private stopJump = false;
  readonly difficulty = signal('normal');
  readonly realism = signal('cinematic');
  readonly playerName = signal(localStorage.getItem('wl-player-name') ?? '');
  readonly pendingChoice = computed(() => (this.game()?.choices ?? []).find(c => !c.resolved) ?? null);
  intervene() { this.stopJump = true; }
  async decide(option: string) {
    const g = this.game(), c = this.pendingChoice();
    if (!g || !c) return;
    await this.run(async () => { const r = await this.api.decide(g.id, c.id, option); this.game.set(r.state); this.flash(r.result); });
  }
  async rename(name: string) {
    const g = this.game();
    if (!g || !name.trim()) return;
    localStorage.setItem('wl-player-name', name.trim());
    await this.run(async () => { const r = await this.api.setOptions(g.id, { playerName: name.trim() }); this.game.set(r.state); this.flash(`You are now ${name.trim()}.`); });
  }
  async setRealism(level: string) {
    const g = this.game();
    if (!g) return;
    const label = level === 'unhinged' ? 'Anything goes' : level === 'grounded' ? 'Grounded' : 'Cinematic';
    await this.run(async () => { const r = await this.api.setOptions(g.id, { realism: level }); this.game.set(r.state); this.flash(`Realism: ${label}.`); });
  }
  async setDifficulty(level: string) {
    const g = this.game();
    if (!g) return;
    await this.run(async () => { const r = await this.api.setOptions(g.id, { difficulty: level }); this.game.set(r.state); this.flash(`Difficulty: ${level}.`); });
  }
  readonly designerOpen = signal(false);
  readonly aircraftDesignerOpen = signal(false);
  readonly advising = signal(false);
  readonly sideWidth = signal(Number(localStorage.getItem('wl.sideWidth')) || 380);
  async askAdviser(message: string) {
    const g = this.game();
    if (!g || this.advising()) return;
    // Show the question at once while the adviser thinks.
    this.game.set({ ...g, adviser: { lines: [...(g.adviser?.lines ?? []), { role: 'player', text: message, date: g.dateLabel, turn: g.turn, charts: [], orders: [] }], nextOrderId: g.adviser?.nextOrderId ?? 1 } });
    this.advising.set(true);
    this.error.set(null);
    try { const r = await this.api.askAdviser(g.id, message, this.provider()); this.game.set(r.state); }
    catch (e) { this.error.set(errorText(e)); this.game.set(g); }
    finally { this.advising.set(false); }
  }
  async settleAdviserOrder(oid: string, verb: 'do' | 'cancel') {
    const g = this.game();
    if (!g) return;
    await this.run(async () => {
      const r = await this.api.adviserOrder(g.id, oid, verb);
      this.game.set(r.state);
      if (r.queue) this.addOrder(r.queue);
      else this.flash(r.result);
    });
  }
  async clearAdviser() {
    const g = this.game();
    if (!g) return;
    await this.run(async () => { const r = await this.api.clearAdviser(g.id); this.game.set(r.state); });
  }
  readonly militarySub = signal<MilitarySub>('army');
  readonly briefings = signal<Briefing[]>([]);
  async loadBriefings() { const g = this.game(); if (g) { try { this.briefings.set(await this.api.highCommand(g.id)); } catch { /* ignore */ } } }
  openMilitary(sub: MilitarySub) { this.militarySub.set(sub); this.tab.set('military'); }
  aircraftName(id: string) { return this.game()?.aircraftDesigns?.find(d => d.id === id)?.name ?? id; }
  async saveAircraft(body: { name: string; hull: string; modules: string[] }) {
    const g = this.game();
    if (!g) return false;
    let ok = false;
    await this.run(async () => { const r = await this.api.saveAircraft(g.id, body); this.game.set(r.state); this.flash(`${r.design.name} saved.`); ok = true; });
    return ok;
  }
  async deleteAircraft(designId: string) {
    const g = this.game();
    if (!g) return;
    await this.run(async () => { const r = await this.api.deleteAircraft(g.id, designId); this.game.set(r.state); });
  }
  /** Year in review: the year shown, or null when closed. */
  readonly yearReview = signal<number | null>(null);
  readonly selectedFleet = signal<string | null>(null);
  private catalogueEra = 'modern';
  async loadCatalogue() { if (!this.catalogue()) { try { this.catalogue.set(await this.api.catalogue(this.catalogueEra)); } catch { /* offline */ } } }
  designName(id: string) { return this.game()?.designs?.find(d => d.id === id)?.name ?? id; }
  async saveDesign(body: { name: string; hull: string; modules: string[] }) {
    const g = this.game();
    if (!g) return false;
    let ok = false;
    await this.run(async () => { const r = await this.api.saveDesign(g.id, body); this.game.set(r.state); this.flash(`${r.design.name} class saved.`); ok = true; });
    return ok;
  }
  async deleteDesign(designId: string) {
    const g = this.game();
    if (!g) return;
    await this.run(async () => { const r = await this.api.deleteDesign(g.id, designId); this.game.set(r.state); });
  }

  // ---------- direct conversations ----------
  /** Talks panel: null = closed, '' = list only, otherwise the open conversation id. */
  readonly talkOpen = signal<string | null>(null);
  /** A new conversation not yet started (no message sent). */
  readonly talkDraft = signal<TalkTarget | null>(null);
  readonly talking = signal(false);
  readonly conversations = computed(() => [...(this.game()?.conversations ?? [])].sort((a, b) => b.updatedTurn - a.updatedTurn || (b.unread ? 1 : 0) - (a.unread ? 1 : 0)));
  readonly unreadTalks = computed(() => this.conversations().filter(c => c.unread).length);
  readonly pendingDeals = computed(() => this.conversations().reduce((n, c) => n + c.deals.filter(d => d.status === 'offered').length, 0));

  /** Open talks with a person or a nation (its spokesperson). Reuses an existing conversation. */
  talkTo(target: TalkTarget) {
    const g = this.game();
    if (!g) return;
    let charId = target.characterId;
    if (!charId && target.nation) charId = this.spokesperson(target.nation)?.id;
    const existing = this.conversations().find(c => c.characterId === charId || (target.conversationId && c.id === target.conversationId));
    this.actionsOpen.set(false);
    if (existing) { this.openConversation(existing.id); return; }
    this.talkDraft.set(charId ? { characterId: charId } : target);
    this.talkOpen.set('new');
  }
  openConversation(id: string) {
    const g = this.game();
    this.talkDraft.set(null);
    this.talkOpen.set(id);
    const c = g?.conversations?.find(x => x.id === id);
    if (g && c?.unread) {
      this.game.set({ ...g, conversations: g.conversations!.map(x => (x.id === id ? { ...x, unread: false } : x)) });
      void this.api.markRead(g.id, id).catch(() => undefined);
    }
  }
  spokesperson(nation: string) {
    const people = this.cast(nation);
    return people.find(c => c.role === 'foreign') ?? people.find(c => c.role === 'head_of_government') ?? people.find(c => c.role === 'head_of_state') ?? null;
  }
  /** Convene a summit with the spokespeople of several nations. */
  async conveneSummit(nations: string[], subject: string) {
    const g = this.game();
    if (!g) return;
    await this.run(async () => {
      const r = await this.api.summit(g.id, nations, subject);
      this.game.set(r.state);
      this.talkDraft.set(null);
      this.talkOpen.set(r.conversationId);
    });
  }
  async changeGuests(conversationId: string, change: { add?: string; remove?: string }) {
    const g = this.game();
    if (!g) return;
    await this.run(async () => { const r = await this.api.participants(g.id, conversationId, change); this.game.set(r.state); });
  }
  /** At a summit: let one delegate speak without the player saying anything. */
  giveFloor(characterId: string) { void this.say('', characterId); }

  async say(text: string, speaker?: string) {
    const g = this.game();
    const open = this.talkOpen();
    const msg = text.trim();
    if (!g || (!msg && !speaker) || open === null || this.talking()) return;
    const target: TalkTarget = open === 'new' ? (this.talkDraft() ?? {}) : { conversationId: open };
    this.talking.set(true);
    this.error.set(null);
    try {
      const r = await this.api.talk(g.id, target, msg, this.provider(), speaker);
      this.game.set(r.state);
      this.talkDraft.set(null);
      this.talkOpen.set(r.conversationId);
    } catch (e) { this.error.set(errorText(e)); }
    finally { this.talking.set(false); }
  }
  async settleDeal(conversationId: string, dealId: string, verb: 'sign' | 'decline') {
    const g = this.game();
    if (!g) return;
    await this.run(async () => {
      const r = await this.api.deal(g.id, conversationId, dealId, verb);
      this.game.set(r.state);
      this.flash(r.result);
    });
  }
  /** The Gazette, opened on request only. */
  readonly gazette = signal<TurnReport | null>(null);
  readonly actionsOpen = signal(true);

  /** The month's major moments, stepped through with the date control. cursor -1 = not playing. */
  readonly timeline = signal<TimelineItem[]>([]);
  readonly cursor = signal(-1);
  readonly currentEvent = computed(() => { const i = this.cursor(); return i >= 0 ? this.timeline()[i] ?? null : null; });
  readonly atEnd = computed(() => this.cursor() >= this.timeline().length - 1);
  /** The date shown on the map: the current event's day while playing, else the first of the current month. */
  readonly dateLabel = computed(() => this.currentEvent()?.date ?? (this.game() ? dayLabel(this.game()!.dateLabel, 1) : ''));

  readonly player = computed<Nation | null>(() => {
    const g = this.game();
    return g ? g.nations[g.playerNation] : null;
  });
  readonly myArmies = computed<Army[]>(() => {
    const g = this.game();
    return g ? g.armies.filter(a => a.owner === g.playerNation) : [];
  });

  /** Which map file is loaded: each era has its own world. */
  readonly mapFile = signal<string | null>(null);
  readonly era = computed(() => this.game()?.era ?? 'modern');
  readonly medieval = computed(() => this.era() === 'medieval');

  async loadMap(file = 'world.json') {
    if (!this.map() || this.mapFile() !== file) {
      const data = await this.api.map(file);
      this.map.set(data);
      this.mapFile.set(file);
    }
    if (!this.providers().length) {
      try { this.providers.set(await this.api.providers()); } catch { /* server offline: start screen shows the error */ }
    }
  }

  async open(id: string) {
    await this.run(async () => {
      const g = await this.api.load(id);
      this.enter(g);
    });
  }

  enter(g: GameState) {
    moneyEra = g.era ?? 'modern';
    if (this.mapFile() !== (g.mapFile ?? 'world.json')) void this.loadMap(g.mapFile ?? 'world.json');
    if (this.catalogueEra !== moneyEra) { this.catalogue.set(null); this.catalogueEra = moneyEra; }
    this.game.set(g);
    this.provider.set(g.provider);
    this.selectedProvince.set(g.nations[g.playerNation]?.capitalProvince ?? null);
    this.selectedNation.set(g.playerNation);
    this.selectedArmy.set(null);
    this.tab.set('nation');
    this.report.set(null);
    this.orders.set(loadQueue(g.id, g.turn));
    this.cancelPlan();
    const last = g.history[g.history.length - 1];
    this.timeline.set(last ? buildTimeline(g, last) : []);
    this.cursor.set(-1);
    this.gazette.set(null);
    this.inspectedArmy.set(null);
    this.watchJobs();
  }

  /** A quick read on a written order before it is queued. */
  async previewOrder(text: string) {
    const g = this.game();
    if (!g || !text.trim()) return null;
    try { return await this.api.previewOrder(g.id, text); } catch { return null; }
  }
  /** Rewrites a vague order into a clear one (the AI if available, else a tidy-up). */
  async enhanceOrder(text: string) {
    const g = this.game();
    if (!g || !text.trim()) return text;
    try { return (await this.api.enhanceOrder(g.id, text, this.provider())).text; } catch (e) { this.error.set(errorText(e)); return text; }
  }
  async setFog(on: boolean) {
    const g = this.game();
    if (!g) return;
    await this.run(async () => { const r = await this.api.setOptions(g.id, { fog: on }); this.game.set(r.state); this.flash(on ? 'Fog of war on: you see other nations through your intelligence.' : 'Fog of war off: you see everything.'); });
  }
  leave() { this.game.set(null); this.report.set(null); clearInterval(this.jobTimer); }

  /** Poll background jobs; when one finishes, pull the updated game so new flags appear without interrupting play. */
  private watchJobs() {
    clearInterval(this.jobTimer);
    this.jobTimer = setInterval(async () => {
      const g = this.game();
      if (!g || this.turning()) return;
      try {
        const before = this.jobs();
        const now = await this.api.jobs(g.id);
        this.jobs.set(now);
        const finished = now.some(j => j.status === 'done' && before.find(b => b.id === j.id)?.status !== 'done');
        if (finished && before.length) {
          const fresh = await this.api.load(g.id);
          if (this.game()?.id === fresh.id && !this.turning()) this.game.set(fresh);
        }
      } catch { /* server busy or offline: try again next tick */ }
    }, 4000);
  }

  async redesignFlag(code: string) {
    const g = this.game();
    if (!g) return;
    await this.api.redesignFlag(g.id, code);
    this.flash('A new flag is being designed in the background.');
  }

  // ---------- characters ----------
  character(id: string | null | undefined): Character | null {
    return id ? this.game()?.characters?.find(c => c.id === id) ?? null : null;
  }
  cast(nation: string): Character[] {
    return (this.game()?.characters ?? []).filter(c => c.nation === nation && c.alive && c.active);
  }
  flagOf(code: string | null | undefined) { return code ? this.game()?.nations[code]?.flag ?? '' : ''; }

  selectProvince(id: string) {
    const g = this.game();
    if (!g) return;
    if (this.planning()) { void this.requestPlan(id); return; }
    const army = this.selectedArmy();
    if (army) {
      this.selectedArmy.set(null);
      void this.command({ type: 'move_army', army, province: id });
      return;
    }
    this.selectedProvince.set(id);
    this.selectedNation.set(g.provinces[id]?.owner ?? null);
    if (this.tab() !== 'diplomacy') this.tab.set('province');
  }

  selectNation(code: string) {
    const g = this.game();
    this.selectedNation.set(code);
    const cap = g?.nations[code]?.capitalProvince;
    if (cap) this.selectedProvince.set(cap);
  }

  async command(cmd: WorldAction) {
    const g = this.game();
    if (!g) return;
    await this.run(async () => {
      const r = await this.api.command(g.id, cmd);
      this.game.set(r.state);
      this.flash(r.result);
    });
  }

  addOrder(text: string) {
    const t = text.trim();
    if (!t) return;
    this.setOrders([...this.orders(), t]);
    this.flash('Order queued for this month.');
  }
  updateOrder(i: number, text: string) { this.setOrders(this.orders().map((o, j) => (j === i ? text : o))); }
  removeOrder(i: number) { this.setOrders(this.orders().filter((_, j) => j !== i)); }
  moveOrder(i: number, d: number) {
    const list = [...this.orders()];
    const j = i + d;
    if (j < 0 || j >= list.length) return;
    [list[i], list[j]] = [list[j], list[i]];
    this.setOrders(list);
  }
  private setOrders(list: string[]) {
    this.orders.set(list);
    const g = this.game();
    if (g) saveQueue(g.id, g.turn, list);
  }

  // ---------- operation planning ----------
  togglePlanArmy(id: string) {
    const cur = this.planArmies();
    this.planArmies.set(cur.includes(id) ? cur.filter(x => x !== id) : [...cur, id]);
  }
  startPlanning() {
    if (!this.planArmies().length) return;
    this.selectedArmy.set(null);
    this.plan.set(null);
    this.planning.set(true);
  }
  cancelPlan() { this.planning.set(false); this.plan.set(null); this.planArmies.set([]); }
  async requestPlan(province: string) {
    const g = this.game();
    if (!g) return;
    await this.run(async () => this.plan.set(await this.api.plan(g.id, this.planArmies(), province)));
  }
  async executePlan(name: string, kind = 'offensive') {
    const p = this.plan();
    if (!p) return;
    const ids = p.armies.filter(x => x.reachable).map(a => a.id).join(',');
    const label = name ? (this.medieval() ? name : `Operation ${name}`) : '';
    this.error.set(null);
    await this.command({ type: 'launch_operation', army: ids, province: p.target, text: label ? `${kind}:${label}` : kind });
    if (!this.error()) this.cancelPlan();
  }

  async endTurn() {
    const g0 = this.game();
    if (!g0 || this.turning()) return;
    if (this.pendingChoice()) { this.error.set('A decision is waiting. Choose an option first.'); return; }
    const length = this.jumpLength();
    const total = length === 0 ? 12 : length;
    this.turning.set(true);
    this.error.set(null);
    this.stopJump = false;
    const reports: TurnReport[] = [];
    let state = g0;
    try {
      for (let i = 0; i < total; i++) {
        this.jumpProgress.set(total > 1 ? { done: i, total } : null);
        const orders = i === 0 ? this.orders() : [];
        const r = await this.api.turn(state.id, orders, this.provider());
        state = r.state;
        reports.push(r.report);
        this.game.set(state);
        if (i === 0) { saveQueue(g0.id, g0.turn, []); this.orders.set([]); }
        const decision = (state.choices ?? []).some(c => !c.resolved);
        if (this.stopJump || decision || (length === 0 && majorFor(state, r.report))) break;
      }
      this.report.set(reports[reports.length - 1]);
      this.timeline.set(reports.flatMap(r => buildTimeline(state, r)));
      // Crossed into a new year: roll the newsreel.
      if (state.year > g0.year && (state.series?.length ?? 0) > 1) this.yearReview.set(state.year - 1);
      this.cursor.set(0);
      if (reports.length > 1) this.flash(`Played ${reports.length} months.`);
      void this.loadBriefings();
    } catch (e) {
      this.error.set(errorText(e));
      if (reports.length) { this.timeline.set(reports.flatMap(r => buildTimeline(state, r))); this.cursor.set(0); }
    } finally {
      this.turning.set(false);
      this.jumpProgress.set(null);
    }
  }

  // ---------- timeline ----------
  /** Step to the next major event; past the last one, advance the world a month. */
  next() {
    if (this.turning()) return;
    // Idle (planning the month) or at the last event: play the next month. Otherwise step forward.
    if (this.cursor() >= 0 && this.cursor() < this.timeline().length - 1) this.cursor.update(i => i + 1);
    else void this.endTurn();
  }
  prev() {
    if (this.cursor() > 0) this.cursor.update(i => i - 1);
    else if (this.cursor() === -1 && this.timeline().length) this.cursor.set(this.timeline().length - 1);
  }
  /** Leave the timeline and go back to planning the month. */
  closeTimeline() { this.cursor.set(-1); }
  openGazette() { const g = this.game(); const r = g?.history[g.history.length - 1]; if (r) this.gazette.set(r); }

  flash(msg: string) {
    this.toast.set(msg);
    setTimeout(() => { if (this.toast() === msg) this.toast.set(null); }, 3500);
  }

  private async run(fn: () => Promise<void>) {
    this.busy.set(true);
    this.error.set(null);
    try { await fn(); } catch (e) { this.error.set(errorText(e)); } finally { this.busy.set(false); }
  }

  // ---------- derived helpers ----------
  opinion(a: string, b: string): number {
    const g = this.game();
    if (!g || a === b) return 0;
    return g.opinions[a < b ? `${a}|${b}` : `${b}|${a}`] ?? 0;
  }
  treatiesBetween(a: string, b: string) {
    return (this.game()?.treaties ?? []).filter(t => (t.a === a && t.b === b) || (t.a === b && t.b === a));
  }
  atWar(a: string, b: string) {
    return (this.game()?.wars ?? []).some(w => (w.attackers.includes(a) && w.defenders.includes(b)) || (w.attackers.includes(b) && w.defenders.includes(a)));
  }
  allied(a: string, b: string) { return this.treatiesBetween(a, b).some(t => t.type === 'alliance'); }
  nationName(code: string) { return this.game()?.nations[code]?.name ?? code; }
  provinceName(id: string | null) { return id ? this.game()?.provinces[id]?.name ?? id : ''; }
}

const queueKey = (id: string, turn: number) => `wl-orders-${id}-${turn}`;
function loadQueue(id: string, turn: number): string[] {
  try { return JSON.parse(localStorage.getItem(queueKey(id, turn)) ?? '[]'); } catch { return []; }
}
function saveQueue(id: string, turn: number, list: string[]) {
  try { list.length ? localStorage.setItem(queueKey(id, turn), JSON.stringify(list)) : localStorage.removeItem(queueKey(id, turn)); } catch { /* storage full or blocked */ }
}

/** The era whose money is being shown: modern dollars (billions) or 1400s ducats (millions). */
export let moneyEra = 'modern';
export const setMoneyEra = (era: string) => { moneyEra = era; };
export const moneyUnit = () => (moneyEra === 'medieval' ? 'ducats' : '$');
/** Show money in a nation's own currency (null: US dollars). Set from the currency panel and kept across sessions. */
let displayNation: string | null = (() => { try { return localStorage.getItem('wl-money-display'); } catch { return null; } })();
let displayRate = 1, displaySymbol = '$';
export const moneyDisplay = () => displayNation;
export const setMoneyDisplay = (code: string | null) => {
  displayNation = code;
  try { code ? localStorage.setItem('wl-money-display', code) : localStorage.removeItem('wl-money-display'); } catch { /* blocked */ }
};
/** Called whenever the game changes: the rate moves month by month. */
export const syncMoneyDisplay = (g: GameState | null) => {
  const c = displayNation && g ? g.nations[displayNation]?.currency : null;
  if (!c || displayNation !== g?.playerNation) { displayRate = 1; displaySymbol = '$'; return; }
  displayRate = c.rate; displaySymbol = c.symbol || c.code;
};
export const fmtMoney = (bn: number): string => {
  if (bn < 0) return `−${fmtMoney(-bn)}`;
  if (moneyEra !== 'medieval' && displaySymbol !== '$') {
    const v = bn * displayRate, s = displaySymbol;
    return v >= 1e6 ? `${s}${(v / 1e6).toFixed(2)}Q` : v >= 1000 ? `${s}${(v / 1000).toFixed(2)}T` : v >= 1 ? `${s}${v.toFixed(1)}B` : `${s}${(v * 1000).toFixed(0)}M`;
  }
  if (moneyEra === 'medieval')
    return bn >= 1 ? `${bn.toFixed(bn >= 100 ? 0 : 2)}M ducats` : bn >= 0.001 ? `${Math.round(bn * 1000).toLocaleString()}K ducats` : `${Math.abs(Math.round(bn * 1e6)).toLocaleString()} ducats`;
  return bn >= 1000 ? `$${(bn / 1000).toFixed(2)}T` : bn >= 1 ? `$${bn.toFixed(1)}B` : `$${(bn * 1000).toFixed(0)}M`;
};
export const fmtPop = (m: number) => (m >= 1 ? `${m.toFixed(m >= 100 ? 0 : 1)}M` : `${Math.round(m * 1000)}K`);
export const fmtTroops = (k: number) => (k >= 1000 ? `${(k / 1000).toFixed(2)}M` : `${Math.round(k)}K`);


/** Something worth stopping a long jump for. */
function majorFor(g: GameState, r: TurnReport): boolean {
  const me = g.playerNation;
  if ((r.battleRecords ?? []).some(b => b.attacker === me || b.defenders.includes(me))) return true;
  return r.events.some(e => e.nations.includes(me) && ['military', 'battle', 'decision', 'diplomacy', 'political'].includes(e.kind))
    || r.events.some(e => e.kind === 'military' && /war|invad/i.test(e.title));
}

/** Wraps a state signal so every set or update is filtered through the fog of war. */
function fogged(s: WritableSignal<GameState | null>): WritableSignal<GameState | null> {
  const set = s.set.bind(s);
  s.set = (v: GameState | null) => set(applyFog(v));
  s.update = (fn: (v: GameState | null) => GameState | null) => set(applyFog(fn(s())));
  return s;
}
