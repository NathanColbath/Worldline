# What's left to do

The modern world is the focus for now; the 1400 era should keep running but gets no new features until modern is in good shape.

## Next features (queued, in order)

1. **Deeper control at home.** Region-by-region orders: curfews, development funds, martial law in one province, police and media control, labour rules, internal borders.
2. **Unit training.** Training programmes that take months and raise experience and quality (basic, mountain, urban, amphibious, special forces), drills and joint exercises, and training missions for allies.
3. **Battle replays.** Store each battle as a step-by-step replay: a generated local map with towns, open ground and terrain, units down to company level, and phases you can step through (approach, contact, breakthrough, pursuit).

## Gaps in the modern simulation

- **Money:** event and news text from the server still quotes dollars even when the player shows money in their own currency.
- **People:** inequality and social classes, public opinion on specific issues (not just approval), lasting effects of media and propaganda, pandemics.
- **World stage:** peacekeeping, international courts, arms-control treaties that change the simulation.
- **Industry and the planet:** an energy transition (oil demand falling over time), climate effects, an AI/tech race beyond the research tree, corporations as actors.
- **Military:** refugees after wars end.

## Known rough edges

- **Banking, corporations, factions, polls, war aftermath and the war machine** were tested offline, headless (`WL_SIM`) and in the browser, not with a live game master. The offline Russia-Ukraine war still collapses Ukraine within a year (that predates these systems; the new pressures add to it).
- **Factions** exist only in the player's government; computer-run nations have none. Corporation names are built from the country's name and can read oddly.

- **Fate, rivals, story arcs, fog of war, order feedback, the war-room look** were tested offline, headless (`WL_FATE`) and in the browser, not with a live game master. Check that it respects fog in its narrative, answers exile orders sensibly, and uses rivals.
- **Fog of war** applies to stability, approval, war support, army sizes, armies on the map and secret pacts. Other foreign numbers (GDP, treasury, trade) are still exact; and computer-run nations may only rarely sign secret pacts.
- **Narrow windows** (about 1024px): the clock overlaps the Actions panel, and the map is mostly covered when Actions and a decision are both open.
- **Sound** is generated in the browser; it starts after the first click, and the mute button turns off both music and effects.

- **Institutions** (done: founding, powers, votes, instructions, demands, control) are tested offline and headless only. Still to check with a live game master: that it answers instructions with institution_act and founds bodies for other nations when it fits. Computer-run nations never found institutions on their own, and 1400 realms cannot found them yet.

- **Not tested with a live AI game master.** Everything since the Venice provider (ambitions, schemes, deals, institutions, war operations, strife, markets, ranks, sanctions, currency) was tested offline and headless only. The game master's new tools need a real Claude, DeepSeek or Venice game to check it uses them well.
- **Foreign naval bases** pick the host's capital as their site and charge rent that looks too high (a German naval base in the US landed in Washington DC at $3.1bn a month).
- **Command tree drag and drop** was built but not exercised in the browser.
- **No button to rename yourself** in a game already started (the server supports it).
- **1400 era:** no medieval map traffic (caravans, cogs, roads); balance checked only by automated runs; currency is modern only.
- **Token cost:** about 17–19k input tokens per game month. The easiest saving is trimming the leader profiles of distant nations (about 4–5k tokens a month).

## Licensing

The 1400 border data comes from [historical-basemaps](https://github.com/aourednik/historical-basemaps), which is GPL-3.0. The generated 1400 map files (`client/public/map/world-1400.json`, `server/Worldline.Api/Data/medieval-1400.json`, `tools/medieval/`) are derived from it, so distributing Worldline with them likely means GPL-3.0 terms apply. Worldline has no LICENSE file yet.
