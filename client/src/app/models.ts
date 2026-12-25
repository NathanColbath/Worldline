export interface MapProvince { id: string; n: string; c: string; d: string; x: number; y: number; }
export interface MapCity { n: string; x: number; y: number; p: string; cap: boolean; }
export interface MapData { width: number; height: number; provinces: MapProvince[]; countries: { c: string; d: string }[]; cities?: MapCity[]; }

export interface ScenarioNation { code: string; name: string; color: string; gdp: number; population: number; government: string; military: number; capitalProvince: string | null;
  short?: string; religion?: string; culture?: string; techGroup?: string; rank?: number; overlord?: string; dynasty?: string; ruler?: string | null; rulerTitle?: string | null; description?: string; }
export interface Scenario { id: string; name: string; description: string; startYear: number; startMonth: number; mapVersion: number; era?: string; mapFile?: string; nations: ScenarioNation[]; }
export interface ProviderInfo { id: string; displayName: string; available: boolean; }
export interface SavedGame { id: string; nation: string; nationName: string; date: string; turn: number; provider: string; updatedUtc: string; mapVersion: number; scenarioId?: string; era?: string; }

export interface Budget { policies?: number; research?: number;
 revenue: number; civil: number; military: number; interest: number; investment: number; trade: number; net: number; }

export interface Nation {
  estimated?: boolean; intelLevel?: number; bank?: BankState; forces?: ForceState; corruption?: number;
  code: string; name: string; color: string; government: string; leader: string; goals: string;
  capitalProvince: string | null; alive: boolean; flag: string; flagSource: string;
  gdp: number; productivity: number; taxRate: number; civilSpending: number; treasury: number; debt: number;
  annualGrowth: number; lastBudget: Budget;
  population: number; stability: number; warSupport: number;
  militaryQuality: number; manpower: number; manpowerCap: number; trade?: NationTrade; policies?: string[]; policySince?: Record<string, number>;
  intel?: Intel; air?: AirForce; research?: Research; politics?: DomesticPolitics; demography?: Demography; command?: CommandState; counterTerror?: number;
  realm?: RealmState; ambition?: Ambition | null; constitution?: Constitution; bodies?: Body[]; agenda?: string[]; strife?: Strife; finance?: NationFinance; currency?: CurrencyState;
}

export interface NationFinance { confidence: number; index: number; history: number[]; rating: string; recession: boolean; recessionMonths: number; unemployment: number; growthEffect: number; stimulus: number; defaulted: boolean; }
export interface Crisis { id: string; kind: string; name: string; origin: string; startTurn: number; monthsLeft: number; severity: number; hit: string[]; }
export interface WorldEconomy { cycle: number; drift: number; bubble: number; phase: string; phaseSince: number; index: number; history: number[]; rate: number; crises: Crisis[]; }
export interface Strife { level: number; stage: string; movement: string; since: number; rebels: string; cause: string; }
export interface Constitution { set: boolean; parliament: boolean; elections: boolean; legislature: string; titles: Record<string, string>; abolished: string[]; offices?: Office[]; }
export interface Office { id: string; title: string; portfolio: string; created: number; }
export interface BodyEntry { turn: number; date: string; kind: string; text: string; }
export interface Body {
  id: string; name: string; kind: string; purpose: string; chairTitle: string; powers: string[]; rules: string[];
  seats: number; loyal: number; independent: number; opposed: number; voting: string; budget: number; independence: number;
  influence: number; trust: number; status: string; created: number; directive: string; directiveTurn: number; log: BodyEntry[];
}
export interface InstitutionTemplate { id: string; label: string; name: string; kind: string; chair: string; powers: string[]; seats: number; voting: string; independence: number; purpose: string; rules: string[]; }
export interface InstitutionCatalogue { powers: { id: string; label: string; effect: string }[]; templates: InstitutionTemplate[]; kinds: string[]; votings: string[]; maxBodies: number; maxPowers: number; maxRules: number; }
export interface Ambition { kind: string; title: string; target: string; provinces: string[]; startTurn: number; deadline: number; progress: number; status: string; note: string; endTurn: number; }
export interface Scheme { id: string; owner: string; name: string; kind: string; province: string; cost: number; months: number; monthsLeft: number; strength: number; startTurn: number; status: string; endTurn: number; }

export interface Estate { id: string; loyalty: number; influence: number; privileges: string[]; }
export interface RealmState {
  short: string; religion: string; culture: string; techGroup: string; dynasty: string; rank: number; liege: string; bond: string; fealty: number; hre: boolean;
  legitimacy: number; prestige: number; authority: number; estates: Record<string, Estate>; known: string[]; colonists: number; excommunicated: boolean;
  leviesRaised: boolean; leviesSince: number; regency: number; claimant: string; lastSuccessionTurn: number;
}
export interface Discovery { id: string; name: string; by: string; turn: number; date: string; }
export interface Crusade { kind: string; calledBy: string; target: string; religion: string; startTurn: number; endTurn: number; joined: string[]; }
export interface Christendom { emperor: string; papacy: string; antipope: string; schismEndsTurn: number; crusade: Crusade | null; discoveries: Discovery[]; }
export interface Colony { province: string; owner: string; settlers: number; progress: number; foundedTurn: number; name: string; }
export interface Expedition { id: string; owner: string; leader: string; target: string; from: string; bySea: boolean; ships: number; men: number; funding: number; months: number; needed: number; status: string; result: string; startTurn: number; }

export interface Province {
  id: string; name: string; owner: string; controller: string; lon: number; lat: number;
  terrain: string; resource: string; coastal: boolean; isCapital: boolean;
  population: number; development: number; industry: number; fort: number; unrest: number; devastation: number; gdp: number;
  siegeProgress: number; siegeBy: string; rgo?: number; depot?: number; shipyard?: number; airbase?: number; minority?: string; separatism?: number; autonomy?: boolean; capacity?: Record<string, number> | null;
  neighbors: string[]; seaNeighbors: string[];
  religion?: string; culture?: string; nativePeople?: string; natives?: number; nativeHostility?: number; region?: string;
}

export interface Formation { name: string; type: string; share: number; commanderId?: string | null; }
export interface ArmyGroup { id: string; owner: string; name: string; commanderId: string | null; created: number; }
export interface Army {
  estimated?: boolean; contractor?: string | null;
  id: string; name: string; owner: string; province: string; strength: number; morale: number; target: string | null; path: string[];
  commanderId: string | null; formations: Formation[]; experience: number;
  supply?: number; supplyState?: string; encircled?: boolean; attrition?: number;
  stance?: string; lentBy?: string | null; operationId?: string | null; groupId?: string | null;
}
export interface MilBase { id: string; owner: string; host: string; province: string; kind: string; rent: number; startTurn: number; status: string; }
export interface Operation { id: string; owner: string; name: string; kind: string; armies: string[]; target: string; origin: string; startTurn: number; endTurn: number; status: string; progress: string; odds: number; log: string[]; }
export interface Concession { id: string; investor: string; host: string; province: string; resource: string; name: string; level: number; invested: number; share: number; startTurn: number; status: string; earned: number; lastDividend: number; }
export interface Memory { turn: number; date: string; text: string; }
export interface Character {
  id: string; name: string; nation: string; role: string; title: string; age: number; traits: string[]; skill: number; loyalty: number;
  alive: boolean; active: boolean; armyId: string | null; battles: number; victories: number; memories: Memory[]; hue: number;
  rank?: number; post?: string | null; female?: boolean;
}
export interface JobInfo { id: string; kind: string; target: string; reason: string; status: string; message: string; }
export interface Treaty { secret?: boolean; type: string; a: string; b: string; startTurn: number; value: number; flow?: number; flowAtStart?: number; measures?: string[]; }
export interface Ultimatum { id: string; from: string; to: string; demands: string[]; summary: string; consequence: string; issued: number; deadline: number; status: string; outcome: string; }
export interface CurrencyState { name: string; code: string; symbol: string; rate: number; regime: string; anchor: string; parity: number; inflation: number; pulse: number; edge: number; startRate: number; }
export interface Loan { id: string; lender: string; borrower: string; principal: number; rate: number; months: number; monthsLeft: number; instalment: number; startTurn: number; terms: string; }
export interface Modifier { nation: string; province: string; stat: string; amount: number; from: string; reason: string; monthsLeft: number; startTurn: number; }
export interface Commitment { nation: string; summary: string; turn: number; until: number; }
export interface War { id: string; name: string; attackers: string[]; defenders: string[]; startTurn: number; warScore: number; goal: string;  prisoners?: Record<string, number>;}

export interface WorldEvent { title: string; description: string; kind: string; nations: string[]; location?: string; province?: string; source?: string; day?: number; }
export interface TurnReport {
  turn: number; date: string; provider: string; orders: string; headline: string; narrative: string; advisorNote: string;
  events: WorldEvent[]; battles: string[]; applied: string[]; rejected: string[];
  battleRecords: BattleRecord[]; orderList: string[]; orderOutcomes: OrderOutcome[]; changes?: StatChange[]; cliffhangers?: string[];
}

export interface BattleRecord {
  id: string; turn: number; province: string; from: string; attacker: string; attackerArmy: string; defenders: string[];
  attackerBefore: number; attackerLoss: number; defenderBefore: number; defenderLoss: number;
  attackerPower: number; defenderPower: number; terrain: string; fort: number; amphibious: boolean; attackerWon: boolean; notes: string[]; day?: number;
}
export interface OrderOutcome { index: number; order: string; status: 'success' | 'partial' | 'failed' | 'pending' | 'skipped'; result: string; }

export interface ArmyPlan { id: string; name: string; strength: number; path: string[]; months: number; amphibious: boolean; reachable: boolean; }
export interface OperationPlan {
  target: string; targetName: string; owner: string; controller: string; terrain: string; fort: number;
  attackStrength: number; defenceStrength: number; nearbyDefence: number; odds: number; siegeMonths: number; arrivalMonths: number;
  armies: ArmyPlan[]; warnings: string[]; summary: string; supplyForecast?: number;
}

export interface FateEntry { turn: number; date: string; text: string; }
export interface PlayerFate {
  status: 'in_power' | 'fallen' | 'exile' | 'ended'; reason: string; fallen: string; successor: string; since: number; host: string;
  support: number; funds: number; backers: string[]; attempts: number; falls: number; comebacks: number; threat: number;
  legacy: number; verdict: string; epilogue: string; log: FateEntry[];
}
export interface Rival { id: string; characterId: string; nation: string; kind: 'nemesis' | 'general' | 'friend' | 'betrayer'; feeling: number; epithet: string; since: number; wins: number; losses: number; status: string; history: FateEntry[]; }
export interface Arc { id: string; template: string; title: string; stage: number; path: string[]; status: string; teaser: string; started: number; log: FateEntry[]; }
export interface IntelView { level: number; quality: 'good' | 'partial' | 'poor'; troops: number; stability: number; warSupport: number; approval: number; sources: string; }
export interface IntelReport { turn: number; date: string; nation: string; text: string; confidence: 'low' | 'medium' | 'high'; }
export interface StatChange { key: string; label: string; before: number; after: number; unit: string; upIsGood: boolean; }
export interface OrderPreview { score: number; likelihood: 'likely' | 'uncertain' | 'unlikely'; summary: string; risks: string[]; tips: string[]; nations: string[]; }
export interface Bailout { amount: number; start: number; monthsLeft: number; spendingCap: number; taxFloor: number; tariffCap: number; conditions: string[]; broken: boolean; }
export interface BankState { ready: boolean; policyRate: number; independent: boolean; yield: number; debtRate: number; yieldHistory: number[]; panic: number; fund: number; fundReturn: number; froth: number; bailout: Bailout | null; }
export interface ForceState { exhaustion: number; ammo: number; fuel: number; ammoLines: number; fuelLines: number; rail: number; cyberOffense: number; cyberDefense: number; drones: number; satellites: number; asat: number; occupation: string; prisoners: string; warCrimes: number; indicted: boolean; ready: boolean; }
export interface Corporation { id: string; name: string; nation: string; sector: string; value: number; influence: number; mood: number; stateOwned: boolean; log: FateEntry[]; }
export interface Faction { id: string; kind: string; name: string; leader: string; members: string[]; strength: number; satisfaction: number; demand: string; log: FateEntry[]; }
export interface IssuePoll { key: string; label: string; salience: number; approve: number; history: number[]; }
export interface Pmc { id: string; name: string; home: string; available: number; price: number; quality: number; brutality: number; }
export interface Proxy { id: string; sponsor: string; target: string; side: string; budget: number; since: number; exposed: boolean; active: boolean; }
export interface GameState {
  corporations?: Corporation[]; factions?: Faction[]; polls?: IssuePoll[]; resistance?: Record<string, number>; pmcs?: Pmc[]; proxies?: Proxy[];
  fate?: PlayerFate; rivals?: Rival[]; arcs?: Arc[]; cliffhangers?: string[]; fog?: boolean; intel?: Record<string, IntelView>;
  hiddenArmies?: string[]; hiddenTreaties?: string[]; intelReports?: IntelReport[];
  realism?: string; schemes?: Scheme[]; playerName?: string; playerCharacterId?: string;
  bases?: MilBase[]; operations?: Operation[]; armyGroups?: ArmyGroup[]; ultimatums?: Ultimatum[]; credibility?: Record<string, number>; concessions?: Concession[]; economy?: WorldEconomy; loans?: Loan[]; commitments?: Commitment[]; modifiers?: Modifier[];
  id: string; scenarioId: string; playerNation: string; provider: string; turn: number; year: number; month: number; dateLabel: string;
  nations: Record<string, Nation>; provinces: Record<string, Province>; armies: Army[];
  opinions: Record<string, number>; treaties: Treaty[]; wars: War[]; history: TurnReport[]; pendingNotes: string[];
  characters: Character[]; mapVersion: number; conversations?: Conversation[];
  market?: Market | null; supplyMap?: Record<string, number>;
  difficulty?: string; choices?: Choice[]; spyOps?: SpyOp[]; bodies?: WorldBodies; aircraftDesigns?: AircraftDesign[]; squadrons?: Squadron[]; terrorGroups?: TerrorGroup[]; adviser?: AdviserChat;
  projects?: Project[]; policyLog?: PolicyEvent[]; designs?: ShipDesign[]; fleets?: Fleet[]; series?: Snapshot[];
  era?: string; mapFile?: string; church?: Christendom; colonies?: Colony[]; expeditions?: Expedition[];
}

export interface GoodBalance { prod: number; cons: number; imports: number; exports: number; fulfilment: number; stockDraw: number; }
export interface PartnerValue { nation: string; good: string; value: number; }
export interface NationTrade {
  tariff: number; exportBans: string[]; stock: Record<string, number>; targets: Record<string, number>; goods: Record<string, GoodBalance>;
  exportValue: number; importValue: number; revenue: number; priceEffect: number; basins: string[];
  topExports: PartnerValue[]; topImports: PartnerValue[];
}
export interface GoodMarket { price: number; supply: number; demand: number; traded: number; unmet: number; shock: number; history: number[]; }
export interface Chokepoint { id: string; name: string; province: string; lat: number; lon: number; status: 'open' | 'contested' | 'closed'; closedBy: string; }
export interface TradeFlow { from: string; to: string; good: string; value: number; }
export interface Market { ready: boolean; goods: Record<string, GoodMarket>; chokepoints: Chokepoint[]; flows: TradeFlow[]; }

/** Display order and colours: the validated categorical palette (dark), adjacent pairs colour-blind safe. */
export const GOODS: { id: string; name: string; color: string; icon: string }[] = [
  { id: 'metals', name: 'Metals', color: '#338ced', icon: '\u26CF' },
  { id: 'energy', name: 'Energy', color: '#e76624', icon: '\u{1F6E2}' },
  { id: 'tech', name: 'Technology', color: '#00a888', icon: '\u{1F4BB}' },
  { id: 'goods', name: 'Consumer goods', color: '#d28e05', icon: '\u{1F4E6}' },
  { id: 'rare_earths', name: 'Rare earths', color: '#e24d8b', icon: '\u{1F48E}' },
  { id: 'food', name: 'Food', color: '#0aac23', icon: '\u{1F33E}' },
  { id: 'arms', name: 'Arms', color: '#9887ef', icon: '\u{1F6E1}' },
];

export const RESOURCE_ICONS: Record<string, string> = {
  oil: '\u{1F6E2}', gas: '\u{1F525}', coal: '\u26AB', uranium: '\u2622', iron: '\u26CF', copper: '\u{1F7E0}', gold: '\u{1F947}',
  rare_earths: '\u{1F48E}', grain: '\u{1F33E}', timber: '\u{1F332}', fish: '\u{1F41F}',
};
export const RESOURCE_COLORS: Record<string, string> = {
  oil: '#3a3a44', gas: '#7a5a3a', coal: '#4a4a4a', uranium: '#7a8a2a', iron: '#6a6f7a', copper: '#a8673a', gold: '#b8962a',
  rare_earths: '#8a4a8a', grain: '#a89a4a', timber: '#3a6a3a', fish: '#3a6a8a', none: '#2e333d',
};

export interface Project {
  id: string; nation: string; province: string; kind: string; good: string; label: string; cost: number; months: number; progress: number;
  gain: number; startTurn: number; startDate: string; designId: string; count: number; paused: boolean;
}
export interface AircraftDesign { id: string; owner: string; name: string; frame: string; modules: string[]; air: number; ground: number; survival: number; stealth: number; sensors: number; range: number; cost: number; months: number; base: number; size: number; }
export interface Squadron { id: string; name: string; owner: string; designId: string; aircraft: number; readiness: number; experience: number; base: string; mission: string; sorties: number; kills: number; losses: number; }
export interface FrameDef { id: string; name: string; slots: number; cost: number; months: number; air: number; ground: number; survival: number; range: number; stealth: number; base: number; size: number; allowed: string[]; }
export interface SystemDef { id: string; name: string; cost: number; help: string; requires: string; stats: Record<string, number>; }
export interface CommandLog { turn: number; date: string; area: string; officer: string; text: string; }
export interface CommandState { army: boolean; navy: boolean; air: boolean; posture: string; log: CommandLog[]; }
export interface Briefing { area: string; officer: string; officerId: string; level: string; title: string; text: string; suggest: WorldAction | null; suggestLabel: string; province: string; }
export interface TerrorGroup { id: string; name: string; kind: string; base: string; baseProvince: string; strength: number; targets: string[]; sponsors: string[]; attacks: number; lastAttack: number; destroyed: boolean; }
export interface AdviserOrder { id: string; summary: string; action: WorldAction; status: string; result: string; }
export interface AdviserLine { role: 'player' | 'adviser'; text: string; date: string; turn: number; charts: unknown[]; orders: AdviserOrder[]; }
export interface AdviserChat { lines: AdviserLine[]; nextOrderId: number; }
export interface Intel { networks: Record<string, number>; counterIntel: number; }
export interface SpyOp { id: string; nation: string; target: string; op: string; province: string; turn: number; result: string; done: boolean; exposed: boolean; }
export interface AirForce { fighters: number; strike: number; drones: number; missiles: number; airDefense: number; edge: number; sortiesUsed: number; warheads: number; nuclearProgress: number; alert: number; }
export interface Research { points: number; rate: number; current: string; done: string[]; spending: number; }
export interface Party { id: string; name: string; ideology: string; seats: number; color: string; inGovernment: boolean; }
export interface DomesticPolitics { parties: Party[]; approval: number; nextElection: number; lastProtest: number; approvalHistory: number[]; }
export interface Demography { netMigration: number; refugees: number; fled: number; }
export interface Resolution { id: string; type: string; target: string; war: string; proposedBy: string; text: string; turn: number; status: string; votes: Record<string, string>; yes: number; no: number; abstain: number; vetoedBy: string; }
export interface Bloc { id: string; name: string; kind: string; members: string[]; commonTariff: number; democraciesOnly: boolean; }
export interface WorldBodies { resolutions: Resolution[]; blocs: Bloc[]; nextSession: number; armsEmbargoes: Record<string, number>; }
export interface TechDef { id: string; name: string; branch: string; cost: number; requires: string[]; effects: Record<string, number>; unlocks: string; help: string; }
export interface OpDef { id: string; name: string; need: number; help: string; }
export interface AirKind { id: string; name: string; cost: number; months: number; help: string; }
export interface ChoiceOption { id: string; label: string; detail: string; }
export interface Choice {
  id: string; template: string; title: string; text: string; options: ChoiceOption[]; target: string; province: string; character: string;
  amount: number; turn: number; deadline: number; default: string; outcome: string; resolved: boolean;
}
export interface PolicyEvent { turn: number; date: string; nation: string; policy: string; action: string; detail: string; }
export interface PolicyDef { id: string; name: string; category: string; description: string; upkeep: number; effects: Record<string, number>; conflicts: string[]; }
export interface ShipDesign {
  id: string; owner: string; name: string; hull: string; modules: string[]; attack: number; antiAir: number; antiSub: number; defense: number;
  speed: number; stealth: number; air: number; landAttack: number; transport: number; sensors: number; mines: number; cost: number; months: number; yard: number; submarine: boolean;
}
export interface ShipGroup { designId: string; count: number; health: number; names?: string[]; }
export interface Fleet { id: string; name: string; owner: string; zone: string; target: string | null; mission: string; groups: ShipGroup[]; admiralId: string | null; experience: number; victories?: number; sunk?: number; }
export interface Snapshot {
  turn: number; date: string; gdp: number; growth: number; treasury: number; debt: number; stability: number; troops: number; ships: number;
  exports: number; imports: number; prod: Record<string, number>; cons: Record<string, number>;
}
export interface HullDef { id: string; name: string; slots: number; cost: number; months: number; defense: number; speed: number; yard: number; allowed: string[]; }
export interface ModuleDef { id: string; name: string; cost: number; help: string; stats: Record<string, number>; }
export interface ZoneDef { id: string; name: string; lat: number; lon: number; }
export interface BuildKind { id: string; good: string; name: string; months: number; help: string; }
export interface Catalogue { hulls: HullDef[]; modules: ModuleDef[]; zones: ZoneDef[]; policies: PolicyDef[]; construction: BuildKind[]; techs: TechDef[]; spyOps: OpDef[]; airKinds: AirKind[]; permanent: string[]; frames: FrameDef[]; systems: SystemDef[];
  ships?: MedievalShip[]; units?: string[]; regions?: Region[]; faiths?: string[]; }
export interface Region { id: string; name: string; world: string; neighbors: string[]; seas: string[]; }
export interface MedievalShip { id: string; name: string; cost: number; months: number; yard: number; unlock: string; help: string; }

export interface ChatLine { role: 'player' | 'them' | 'note'; speaker: string; speakerId?: string; text: string; turn: number; date: string; }
export interface Deal { id: string; type: string; giver: string; receiver: string; amount: number; summary: string; status: string; result: string; turn: number; order?: WorldAction | null; }
export interface Conversation {
  id: string; nation: string; characterId: string; subject: string; startedTurn: number; updatedTurn: number;
  incoming: boolean; unread: boolean; lines: ChatLine[]; deals: Deal[]; summit?: boolean; participants?: string[];
}
export interface TalkTarget { conversationId?: string; characterId?: string; nation?: string; }

export interface WorldAction { type: string; actor?: string; target?: string; province?: string; army?: string; amount?: number; text?: string; }

export interface ProviderSettings { configured: boolean; source: 'app' | 'config' | 'environment' | 'none'; hint: string; model: string; models: string[]; }
export interface VeniceModelInfo { id: string; name: string; contextTokens: number; supportsSchema: boolean; isDefault: boolean; reasoning: boolean; }
export interface SettingsView { claude: ProviderSettings; deepSeek: ProviderSettings; venice: ProviderSettings & { modelDetails: VeniceModelInfo[] }; }

export type MapMode = 'political' | 'war' | 'diplomacy' | 'economy' | 'trade' | 'supply' | 'resources' | 'unrest' | 'terrain';
