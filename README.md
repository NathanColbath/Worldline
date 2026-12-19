# Worldline

An AI-driven grand-strategy sandbox. Pick any nation on a province-level world map, write orders as its
head of government, and an AI game master plays out the rest of the world one month at a time.

The AI decides *intent* (what governments try to do, what happens in the news) and returns structured
actions. A deterministic engine decides *outcome*: economy, budgets, unrest, army movement, battles,
occupation and war score. That split keeps the world consistent from turn to turn.

## What's in the box

- **2,657 real provinces** across 193 nations from Natural Earth admin-1 (US states, German Länder, Russian oblasts,
  French and Italian regions...). Countries with very fine divisions are merged into official regions. Every province
  has population, development, industry, terrain, a resource, forts, unrest and devastation. The map is drawn on canvas.
- **Month timeline**: press the date control's » to play a month, then step through its major events one at a time while
  the map flies to each. Actions are queued in the docked Actions panel. The Gazette is optional (📰 button).
- **Named characters**: every nation has a head of state, head of government, ministers, intelligence chief, opposition
  leader, chief of staff, admirals and a general per army, with traits, skill, loyalty and memories. Elections, coups,
  scandals, assassinations and battles change who holds office, and the AI game master sees and updates them.
- **Talks** (💬 in the top bar, Talk on anyone in the People tab, or Open talks in Diplomacy): speak directly to
  foreign leaders, foreign ministers, envoys, and your own ministers and generals. The AI plays the person, with their
  traits, loyalty and memories; offline, a rule-based voice answers. Leaders and foreign ministers can agree treaties
  (trade, alliances, non-aggression, military access, money, lifting sanctions, peace) that appear as cards you Sign or
  Decline; anyone can make promises. Talk shifts relations (capped per month), is remembered, and goes to the game master
  at month end. Foreign governments also send envoys on their own with offers, pleas and warnings.
- **Summits** (+ Summit in Talks): bring two to eight nations to one table. Their delegates answer in turn, argue with
  each other along their own interests, and each nation's offers arrive as separate deal cards. Click a delegate to give
  them the floor, invite anyone (a nation or a named person) mid-summit, or show someone the door.
- **World trade** (`Domain/Trade.cs`, Trade tab, Trade map mode): seven goods (food, energy, metals, rare earths,
  consumer goods, technology, arms) produced province by province from resources and industry, so seizing an oil
  region or a breadbasket moves real output. One world market sets prices from scarcity and stranded demand.
  Ships route through sea basins and nine chokepoints (Hormuz, Malacca, Suez, Bab-el-Mandeb, Bosporus, Gibraltar,
  Panama, Danish Straits, Sunda); wars, sanctions or a deliberate closure block them and force long detours or
  shortages. Exporters earn levies (petrostates live on them); price swings feed growth. Shortages bite: food hits
  stability and unrest, energy/tech/metals slow growth and factories, arms thin army supply. Policy: tariffs, export
  bans, strategic reserves, and closing straits you control. AI nations ban food exports in a crunch; oil cycles are
  supply shocks.
- **Logistics** (`Domain/Logistics.cs`, Supply map mode): supply flows from home territory, the capital and depots
  through friendly land and between friendly ports, thinning with every province (mountains, jungle and poor roads
  cost more). Crowded or overextended armies take attrition and lose morale and fighting power; encircled armies can
  surrender. Build depots (Province tab, also in occupied land) to push the front. The operation planner forecasts
  supply at the target, and AI armies pull back when starving.
- **Construction** (`Domain/Construction.cs`): factories, chip fabs, arms plants, mines, energy fields, farms, infrastructure,
  forts, depots, shipyards and airbases take months; progress shows on the map and in the Nation and Province tabs.
- **Policies** (`Domain/Policies.cs`, Policy tab): 17 national policies with real effects and upkeep, and a world policy
  record. Democracies have a **parliament** (`Domain/Politics.cs`): parties, coalition, approval, elections; a policy
  needs 50% support or a costly decree.
- **Military tab** (Army, Navy, Air force, Missiles & nuclear):
  - Navy (`Domain/Navy.cs`): fleets of named ships in nine seas, admirals, missions (patrol, blockade, raid, escort),
    battles, refits, transfers, scrapping, sea-control table, shipyards, and a **ship designer** (hull + modules).
    Sea control decides landings, sea supply and blockades of trade.
  - Air force (`Domain/AirUnits.cs`): named squadrons at airbases with readiness, experience, kills and losses; missions
    (air superiority, strike, close support, patrol, reserve); combat radius limits; an **aircraft designer**.
  - Missiles, air defence and nuclear forces (`Domain/Strategic.cs`): strikes from the Province tab, alerts, threats,
    second-strike retaliation.
- **Your adviser** (Advisor tab, `Domain/Adviser.cs`): ask for summaries, explanations of any system, or charts drawn from
  real game data (GDP, budget, prices, trade partners, army comparisons, parliament, fronts, sea power and more); tell it
  what to do and it drafts orders (taxes, policies, research, construction, military moves, or written orders for your
  Actions queue) for you to confirm. Your Chief of Staff (High Command tab, `Domain/Staff.cs`) does the same for the war.
- **High Command tab** (`Domain/HighCommand.cs`): briefings from your chiefs (fronts, seas, air war, intelligence
  estimates, threats) with one-click suggestions; delegate the army, navy or air force to run the war on a defensive,
  balanced or aggressive posture, with a command log.
- **Intel tab** (`Domain/Espionage.cs`, `Domain/Terrorism.cs`): spy networks, counter-intelligence, covert operations;
  fictional militant groups that strike, state sponsors, counter-terrorism raids.
- **Research tab** (`Domain/Tech.cs`): 25 technologies across 10 branches; some unlock ship modules.
- **World Assembly and trade blocs** (`Domain/Assembly.cs`, Diplomacy tab): resolutions with votes and vetoes, sanctions,
  ceasefires, arms embargoes, climate accords; join or leave blocs such as the EU or ASEAN.
- **Population** (`Domain/Population.cs`): refugees and migration; regional movements with separatism, autonomy,
  crackdowns and referendums.
- **Play length and Intervene**: play 1, 3, 6 or 12 months or "until something happens"; stop mid-jump. **Choice events**
  (`Domain/Choices.cs`) pause the clock for a decision. **Difficulty** (easy to brutal) shapes AI aggression, the economy
  and how strict the game master is. A **year-in-review newsreel** opens every January.
- **Map**: economic hubs glow by output; ports, airbases, construction sites, fleets (NATO sea symbols) and a Resources mode.
- **Armies** have an order of battle (infantry, mechanised, armour, artillery, airborne, marines, air wings), experience
  and a commander. Composition, terrain and the commander's skill and traits change combat power. Click any army for its card.
- **War view** (War map mode): sides coloured, front lines along real borders, attack arrows for every advancing army.
- **Flags**: simplified real flags for well-known nations and generated flags for the rest. New nations and regime
  changes get a fresh flag (and a recoloured map) immediately, and an AI-designed flag in the background when a key is set.
- **Economy**: GDP is the sum of province output. Monthly budget with taxes, civil spending, military upkeep,
  debt interest, trade income and investment. Growth reacts to stability, war, sanctions, trade and debt.
- **Diplomacy**: opinions, alliances (allies join defensive wars automatically), trade deals, sanctions,
  military access and non-aggression pacts. The modern scenario starts with NATO, CSTO and the Russo-Ukrainian war.
- **Military**: armies with strength, morale and quality. Click an army, then a province, to march.
  Battles use terrain, forts and amphibious penalties. Armies occupy enemy land, and AI nations fight their own wars.
- **Map modes**: political, diplomacy (relative to you), economy, unrest, terrain. Occupied land is striped.
- **Map look**: curved country names that follow each country's shape, faint province lines under strong borders,
  coastline glow, paper grain, capital stars and city diamonds, smooth zoom. Armies are NATO-style unit symbols:
  blue rectangle friendly, red diamond hostile, green square neutral, with echelon marks (XX to XXXXX) and an
  armour oval for mechanised forces.
- **Order queue**: add orders one at a time as cards (edit, reorder, remove). The AI reports an outcome for each
  (done, partly, refused, under way), shown as stamps in the newspaper and in the Advisor tab.
- **Advisor tab**: your Chief of Staff's note plus a live briefing (wars, sieges, hostile neighbours, deficits,
  unrest, idle armies, openings) with one-click "queue this order" buttons.
- **The Worldline Gazette**: lead story with a map "photo", your government's month, From the Front battle cards,
  and world news by section.
- **Operations and invasions**: tick armies in the Military tab, press Plan operation, click a target and see
  each army's route, arrival time, sea crossings, defending forces, nearby counter-attack threat and win odds before
  launching. Fortified enemy provinces must be besieged (one month per fort level). Every battle is recorded and
  can be opened as a battle map (from the map's ⚔ markers, the newspaper or the Chronicle).
- **Living world** (`Domain/WorldDirector.cs`): every month, with or without an AI, nations trade, ally, sanction,
  arm, go to war and make peace (with truces). Elections, protests, coups and secessions happen, and random events
  strike: earthquakes, storms, floods, wildfires, outbreaks, booms, crashes, oil swings, discoveries and breakthroughs.
  Events are pinned on the map and listed in the World News panel; click one to fly to it.
- **AI game masters**: Claude (Opus 5.5, structured outputs), DeepSeek (JSON mode), or Offline (engine only).

## Run it

You need the .NET 10 SDK and Node 22+.

```powershell
# API on http://localhost:5080
dotnet run --project server/Worldline.Api --launch-profile http
```

```powershell
# Client on http://localhost:4200 (proxies /api to the server)
npm --prefix client start
```

### AI credentials

The easy way: click **⚙ Settings** (start screen or the game's top bar), paste your Claude and/or DeepSeek key,
pick a model and press **Save**. The key goes only to your local server, is encrypted on disk with ASP.NET Data
Protection (DPAPI on Windows) in `server/Worldline.Api/App_Data/settings.json` (gitignored), and is never shown in
full again. **Test connection** lists models only, so it costs nothing.

Alternatively, for Claude, either of:

```powershell
dotnet user-secrets set "Ai:Claude:ApiKey" "<your key>" --project server/Worldline.Api
```

or set the `ANTHROPIC_API_KEY` environment variable before starting the server. An `ant auth login`
profile also works.

DeepSeek:

```powershell
dotnet user-secrets set "Ai:DeepSeek:ApiKey" "<your key>" --project server/Worldline.Api
```

or set `DEEPSEEK_API_KEY`. Optional settings: `Ai:Claude:Model` (default `claude-opus-5-5`) and
`Ai:DeepSeek:Model` (default `deepseek-chat`).

Without keys, pick **Offline** to play with the engine only. Panel commands work offline; written orders need an AI.

## Layout

| Path | What |
|---|---|
| `server/Worldline.Api/Domain` | Game state, scenario loading, the deterministic engine, action catalogue |
| `server/Worldline.Api/Ai` | Prompt builder, response schema, Claude / DeepSeek / Offline providers |
| `server/Worldline.Api/Services` | Turn orchestration, JSON save files (`App_Data/games`) |
| `server/Worldline.Api/Data/modern.json` | Generated scenario seed |
| `client/src/app` | Angular 22 client: map, panels, newspaper turn report |
| `client/public/map/world.json` | Generated projected map geometry |
| `tools/` | Map + scenario generator (`node build-map.mjs`) and nation stats table |

## Regenerating the map

The generator reads Natural Earth's admin-1 file (public domain), which is not committed. Download
`ne_10m_admin_1_states_provinces.geojson` from the natural-earth-vector repository into `tools/data/`, then:

```powershell
cd tools; npm install; node --max-old-space-size=6000 build-map.mjs
```

Bump `mapVersion` in the generator when province ids change; saves from another map version will not load.

Province counts, names and starting stats come from `tools/build-map.mjs` and `tools/nation-stats.mjs`.
Province names are generated from direction within each country. Swapping in real admin-1 boundaries
(for example Natural Earth states and provinces) is the planned upgrade.
