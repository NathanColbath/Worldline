# 1400s scenario: design plan

A second era for Worldline: the world of 1400, played month by month like the modern game, with historical
borders, a medieval rule set and an Age of Discovery where the far side of the world is earned by exploration.

**Status (December 2026): all six phases are implemented and playable.** The map regroups the modern provinces
into 1400 realms rather than cutting new shapes from the border file; balance has had 10–20 year soak tests.

Decisions so far: historical borders, colonization earned by exploration, a full medieval rework of the
systems, start in the 1400s (proposed: **January 1400**, matching the border data below).

## The world in 1400

Timur's empire at its height, about to strike the Ottomans (Ankara, 1402). Early Ming China. A weakened Byzantium
holding little beyond Constantinople. France and England mid–Hundred Years' War. The Kalmar Union, the Teutonic
Order, Poland–Lithuania, Muscovy and the Golden Horde. Mamluk Egypt, the Delhi Sultanate in decline, Vijayanagara,
Majapahit, Mali, Great Zimbabwe, the Aztec and Inca states still regional powers. Portugal has not yet reached
past Cape Bojador; the Americas are unknown to the Old World.

## Phases

Each phase leaves a playable game; later phases deepen it.

### 1. Era foundation
- Scenario files gain an `era` (`modern` | `medieval`) and their own map file; the client loads the map the
  scenario names instead of the single `world.json`.
- An era feature table switches systems on and off: in the medieval era, no air force, missiles and nuclear
  weapons, terrorism, elections or modern chokepoints (Suez, Panama).
- Era-aware wording in the UI and in the AI game master's prompt (rulers, realms, ducats, levies), and a
  medieval system prompt so the AI writes chronicles, not news.

### 2. Map and scenario data
- New generator `tools/build-map-1400.mjs`: realm borders from historical-basemaps `world_1400.geojson`
  (GPL-3.0, see Licensing), cut into provinces using Natural Earth admin-1 shapes so the province grain stays
  playable; medieval region names (Normandy, Wessex, Rûm, Transoxiana…) from a name table.
- Lands with no state in the data become native peoples or empty land, not owned by Old World realms.
- 120–200 realms with population, wealth, government (feudal monarchy, merchant republic, theocracy, tribal
  confederation, steppe horde, empire), capital and colour; outputs `Data/medieval-1400.json` and
  `client/public/map/world-1400.json`.

### 3. Medieval economy, war and trade
- Money in ducats; wealth from land, trade and tolls instead of industry.
- Armies of levies, men-at-arms, knights and mercenaries; sieges matter more, forts are castles.
- Navies of galleys, cogs, carracks and (later) caravels.
- Technology for the period: gunpowder and cannon, caravel and carrack, navigation, printing press, star forts.
- Medieval trade: the Silk Road, spice routes, Hanseatic and Venetian/Genoese networks; chokepoints Bosporus,
  Gibraltar, Øresund, Hormuz, Malacca and Bab-el-Mandeb.

### 4. Feudal politics
- Dynasties and succession (heirs, regencies, disputed claims) built on the existing character system.
- Vassals with fealty, levies and their own ambitions; revolts and usurpation.
- Religion: faiths, the Papacy and its schism (1378–1417), crusades and jihads, excommunication.
- Estates (nobility, clergy, burghers) replace parliament and parties.

### 5. Exploration and colonization
- Terra incognita: each realm sees only what it knows; maps spread by trade and exploration.
- Exploration missions by ship need the right technology (caravel, navigation) and carry real risk.
- Native nations hold most of the Americas, Africa and Oceania; contact, trade, conquest or alliance.
- Settlers found colonies that grow from outposts into provinces over years; colonial administrations can
  later break away.

### 6. Balance and AI
- Tune the AI realms' behaviour for the era, playtest a century of turns, and fix balance.

## Licensing

historical-basemaps is GPL-3.0. Building a map from it is fine for personal use. If Worldline is ever
distributed, the generated 1400 map data would likely need to be GPL-3.0 as well; Worldline has no licence file
yet, so this is a choice to make before publishing.
