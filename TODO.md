# What's left to do

The modern world is the focus for now; the 1400 era should keep running but gets no new features until modern is in good shape.

## Next features (queued, in order)

1. **New ways of governing, made on the fly.** Create institutions with their own rules (councils, guilds, a secret court, a citizens' assembly, a technocratic board…), each with its own panel. Give the game master tools to create, change and run them from written orders.
2. **Deeper control at home.** Region-by-region orders: curfews, development funds, martial law in one province, police and media control, labour rules, internal borders.
3. **Unit training.** Training programmes that take months and raise experience and quality (basic, mountain, urban, amphibious, special forces), drills and joint exercises, and training missions for allies.
4. **Battle replays.** Store each battle as a step-by-step replay: a generated local map with towns, open ground and terrain, units down to company level, and phases you can step through (approach, contact, breakthrough, pursuit).

## Gaps in the modern simulation

- **Money:** central banks and interest rates per country, bond markets and sovereign debt crises, sovereign wealth funds. Currency now exists, but event and news text from the server still quotes dollars even when the player shows money in their own currency.
- **People:** inequality and social classes, public opinion on specific issues (not just approval), lasting effects of media and propaganda, pandemics.
- **World stage:** peacekeeping, international courts, arms-control treaties that change the simulation.
- **Industry and the planet:** an energy transition (oil demand falling over time), climate effects, an AI/tech race beyond the research tree, corporations as actors.
- **Military:** partisans and guerrilla war in occupied land, war exhaustion beyond war support, prisoners of war, refugees after wars end.

## Known rough edges

- **Not tested with a live AI game master.** Everything since the Venice provider (ambitions, schemes, deals, institutions, war operations, strife, markets, ranks, sanctions, currency) was tested offline and headless only. The game master's new tools need a real Claude, DeepSeek or Venice game to check it uses them well.
- **Foreign naval bases** pick the host's capital as their site and charge rent that looks too high (a German naval base in the US landed in Washington DC at $3.1bn a month).
- **Command tree drag and drop** was built but not exercised in the browser.
- **No button to rename yourself** in a game already started (the server supports it).
- **1400 era:** no medieval map traffic (caravans, cogs, roads); balance checked only by automated runs; currency is modern only.
- **Token cost:** about 17–19k input tokens per game month. The easiest saving is trimming the leader profiles of distant nations (about 4–5k tokens a month).

## Licensing

The 1400 border data comes from [historical-basemaps](https://github.com/aourednik/historical-basemaps), which is GPL-3.0. The generated 1400 map files (`client/public/map/world-1400.json`, `server/Worldline.Api/Data/medieval-1400.json`, `tools/medieval/`) are derived from it, so distributing Worldline with them likely means GPL-3.0 terms apply. Worldline has no LICENSE file yet.
