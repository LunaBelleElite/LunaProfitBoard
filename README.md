# Luna Profit Board

**See which crafts are worth your gil, ranked by the numbers you care about.**

Luna Profit Board is a Dalamud plugin for Final Fantasy XIV. Type `/lpb` and
pick a category, a crafting job, or neither, then press Search prices. It asks
Universalis what the crafted items cost on your home world and what their
ingredients cost where you choose to buy them, works out the profit on each one, and shows a table you can sort by any
column. Tick the crafts you like, set how many of each, and copy them as a
Teamcraft link. You can also send a row to Luna Shopping List, or put items on
Luna Gil Tracker's watch list.

It never buys, sells or crafts anything for you.

If you find a bug, open an issue here and say what you did.

## Add the repository in the game

One address lists all of LunaBelleElite's Dalamud plugins. Add it once and
Luna Profit Board shows up in the installer, along with the others.

1. Type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this address:
   `https://raw.githubusercontent.com/LunaBelleElite/LunaPlugins/main/repo.json`
3. Click the plus button, then **Save and Close**.
4. Open `/xlplugins`, search for **Luna Profit Board** and install it.

## What you can do with it

**Search prices.**

- **Category** is a market category, or one of four presets (Glamour, Potions,
  Food, Housing), or Any category. **Job** is one crafting job, or Any job.
  Neither is required.
- **Show top** is how many rows the table shows: 10, 30, 50 or 100. The top rows
  follow your sort.
- **Buy materials from** picks where the ingredients are priced. **My region**
  is the default and prices materials from the listings in your own data center.
  **All data centers** also checks the data centers you can travel to (Aether
  adds Chaos and Materia, Chaos adds Aether and Materia, Elemental adds Materia,
  Materia adds none) and prices them from the listings across all of them. You need Data
  Center Travel to buy there. It costs two more sets of requests per extra data
  center (prices and listings), for ingredients only, and the line under the
  controls counts them.
  Selling prices stay on your home world. The setting is remembered.
- **+ Add filter** adds a recipe level range, an item name, hide switches for
  master-book recipes and expert recipes, or "Ignore recent prices". It also
  reads your character: **Hide recipes whose book I don't own** and **Only
  what I can craft now** (your level, your master books and your recipe list).
  The Job dropdown shows your level in each job.
- **+ Add filter** can also set a minimum for sales a day, profit or margin %.
  Rows under it disappear. A sales minimum also makes the search smaller:
  selling prices are fetched first, and materials only for items that sell
  enough. Lowering it later needs a new search.
- A line under the controls says how many items and requests the search will
  take before you press anything.
- A search prices at most 100 ids, ingredients included, starting with the
  highest recipe level. If more items match, a **Fetch all** button appears. It
  asks you to confirm first, because that can be many requests.
- Prices fetched in the last 15 minutes are reused. The window remembers your
  filters and sort.

**Read the table.**

- Pick a **Sort by** column and up to three **then by** columns in the row above
  the table, each with its own direction, so ties on profit can fall back to,
  say, sales per day. Clicking another column's header sorts by it alone. There's no
  combined score.
- Hover a column header to see what that figure means. The dropdowns, filters
  and buttons explain themselves on hover too.
- Items that can be high quality get a row for NQ and one for HQ.
- **Show columns**, above the table, hides the columns you don't care about.
  An outline on the button tells you some are hidden. The tick and Crafts
  columns always show, and your choice is remembered.
- If a cell or heading is too narrow for its text, hover it to read all of it.
- **Profit/day** is profit times how many sell a day on your home world. That
  figure counts items, not separate sales, so it's the most you could make if
  every one sold were yours.
- Hover an item name for a card like the game's item tooltip: icon, name in its
  rarity colour, category, then stats, jobs and materia slots for gear, effects
  for food and medicine, and the description. HQ rows show HQ figures. It's
  drawn by this plugin, so it isn't the game's own tooltip.
- Profit is the sale price after the 5% tax, minus what the materials cost,
  including the 5% tax you pay on buying them. For a part you can craft, it uses
  whichever is cheaper, buying it or crafting it.
- A Flags column warns about thin sales, old data, price spikes, a material priced
  at its single cheapest listing (**Unit price**) and a material with too few
  listed (**Short supply**). Hover it for the reason.
- Expert recipes carry a marker in the name, and so do master-book recipes
  whose book you don't own. The name's hover card says what's stopping you.
- Parts are only crafted with recipes your character can make right now;
  everything else is priced as bought.

**Make it look the way you like.**

- Press **Settings** at the top of the board, or the settings button in the
  plugin installer. There are six looks: Dark ledger (the one you start with),
  Parchment, Ink blue, Forest banker, Burgundy leather and Moonlit plum.
- Change any colour you don't like. **Reset** beside it, or **Reset to preset**,
  puts it back.
- **My themes** saves your colours under a name, so you can load them again
  later. Each one is a small text file, and **Open themes folder** shows you
  where they are, for backing up or sending to someone.
- **Copy theme as text** and **Paste theme** hand a theme to a friend without
  any files.
- Profit and margin show green when you'd gain and red when you'd lose, in all
  six looks. Your colours are remembered.

**Take it with you.**

- Tick rows and set **Crafts** for each. **Copy Teamcraft link** copies the
  ticked crafts.
- Right-click a row for a small menu. **Copy item name** copies the plain name.
  **Open on Universalis** opens that item's market page in your browser.
- The same menu can send the item to Luna Shopping List. **Export to Luna
  Shopping List** makes a new list named after the item, adding "(2)", "(3)"
  and so on if you already have one by that name. **Add to existing LSL list**
  opens your lists so you can drop it into one. The amount is the row's
  **Crafts** if it's ticked (1 if not), times what one craft makes. The line
  under the copy buttons says where it went, or what Luna Shopping List said
  back. Both entries are greyed out if Luna Shopping List isn't loaded or is
  too old, and the tooltip tells you which.
- It can also put items on Luna Gil Tracker's watch list. **Add to Gil Tracker
  watch list** takes the row you clicked, and **Add ticked items to Gil Tracker
  watch list** takes every ticked row the table is showing, so a ticked row that
  a filter has hidden stays out. Items are watched in either quality on your
  home world, with no target price. Ones you already watch are left alone, and
  the line under the copy buttons tells you. The entries are greyed out if Luna
  Gil Tracker isn't loaded or is too old.

## What it won't do

Prices come from Universalis, which is built from what other players upload. A
listing can be gone by the time you get there, and the profit figures assume the
item sells at the listed price minus 1 gil, after the 5% tax.

Materials are priced for the amount one craft needs. The board reads the
listings, NQ or HQ, in the places **Buy materials from** says (your data center,
or every data center you can travel to), takes the cheapest units and moves up
to the next listing when one runs out, then adds the 5% buying tax. The table
shows the cost but not which world it came from. If a material's listings can't
be fetched it is priced at its single cheapest listing and the row says **Unit
price**; if fewer are listed than a craft needs, it says **Short supply**. A
material used in two branches of one recipe is priced for each branch on its
own. Gathering isn't counted: every part is either bought from
the market board or crafted. An HQ row costs the same materials as the NQ row.

Teamcraft's link holds only the ticked crafts, not their sub-parts.

A preset that matches no category says "(no matching categories)" in the
Category list.

## What you need

- Final Fantasy XIV with Dalamud (API level 15).
- Luna Shopping List 1.2.0.0 or newer, only for the two right-click entries
  that send a row to it.
- A newer Luna Gil Tracker, only for the two right-click entries that add to its
  watch list.

## Something not working right?

[Open an issue](https://github.com/LunaBelleElite/LunaProfitBoard/issues) and
tell me what happened. I read every one. The form asks for your plugin and
Dalamud versions and what you did. If you can, paste the lines from `/xllog`
around the time it went wrong. That's usually what turns "it broke" into
something I can chase down.

Would rather talk it through? Come find me on the
[LunaPrograms Discord](https://discord.gg/64Gg9qdgsT). The FF14 Plugins section
has a support channel for how-do-I questions and a bug-reports channel for
things that are actually broken.

## Licence and credits

Luna Profit Board is free software under the GNU Affero General Public License
version 3, which you'll find in the `LICENSE` file. Copyright 2026
LunaBelleElite.

The themes, the settings window, saved themes and the column chooser come from
Luna Gil Tracker, another of my plugins, under the same licence.

Prices come from [Universalis](https://universalis.app), a community-run market
board service. Thanks to the people who keep it running.

Teamcraft is a separate project, and this isn't affiliated with it. It isn't affiliated with or endorsed by Square
Enix either. Final Fantasy is a trademark of Square Enix.
