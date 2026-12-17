# Changelog

## 1.4.0.0 - 2026-12-16

- The board table is now drawn by the shared Luna table, the same one other Luna plugins use. Column hover text now wraps. Everything else should look and work as before.

## 1.3.0.1 - 2026-12-16

- Settings tab labels are readable on the picked or hovered tab.

## 1.3.0.0 - 2026-12-15

- **Settings uses the shared Luna settings window**, the same one Luna Gil Tracker uses. Appearance is now a tab, its contents scroll inside a region under the tab bar, and some hover texts are reworded. The title-bar cog opens it too.
- **Colour vision.** A new choice (Standard, Red-green, Blue-yellow) for the gain, loss and warning colours. Every Luna plugin shares it, so a choice already made in Gil Tracker applies here.
- **My themes is shared** with Gil Tracker and later Luna plugins. Your old themes are copied across once; a name already used with other colours arrives as "name (Profit Board)". Deleting a theme deletes it for every plugin, so the button reads **Confirm delete (all plugins)**.
- **Reset to preset** keeps a Button hover or Button pressed colour you stored, and theme names can be longer.
- **Going back is one-way.** After the first save of any setting under 1.3.0.0 (not just a theme edit, because the whole settings file is rewritten), Profit Board 1.2.0.1 cannot read the settings file, so going back would reset every Profit Board setting.

## 1.2.0.1 - 2026-12-14

- Fixed: **Confirm delete** for a saved theme no longer stays waiting after you save a theme or close Settings, so a single later click can't delete it.

## 1.2.0.0 - 2026-12-14

- **Show only the columns you want.** A **Show columns** button above the table lets you untick any column, and your choice is remembered. The tick and Crafts columns always show.
- **My themes.** In Settings you can now save your colours under a name, load them again or delete them. Each theme is a small text file, and **Open themes folder** takes you to them.
- **Cut-off text shows in full.** Hover a cell or heading that doesn't fit its column.
- Table lines are stronger in every look, so columns are easier to tell apart.
- Parchment and Burgundy leather now have pale title and table header bands with dark text.
- These come from Luna Gil Tracker 1.6.0.0, another of my plugins, under the same AGPL-3.0 licence.

## 1.1.0.0 - 2026-12-13

- **Send items to Luna Gil Tracker's watch list.** Right-click a row and pick **Add to Gil Tracker watch list**, or **Add ticked items to Gil Tracker watch list** for every ticked row the table is showing. Items are watched in either quality on your home world with no target price, and you're told which ones you were already watching. This needs a newer Luna Gil Tracker.

## 1.0.0.0 - 2026-12-12

The first full release.

- **Pick a look.** A new **Settings** window has six themes, and you can change any colour, copy a theme as text or paste one in. The themes are ported from Luna Gil Tracker, another of my plugins, under the same AGPL-3.0 licence.
- **Profit/day** is a new column: profit times how many sell on your home world each day. That figure counts items rather than separate sales, so treat it as the most you could make.
- **Set minimums** for sales a day, profit or margin under **+ Add filter**. With a sales minimum, items that sell too slowly are dropped before their materials are fetched, so searches are smaller.
- **Hover an item name** for a card like the game's item tooltip: icon, rarity colour, stats, jobs, description and, for food and medicine, what it gives. Your recipe notes show underneath.

## 0.16.0.0 - 2026-12-10

- **Materials are priced for the amount a craft really needs.** The board used to cost every material at its single cheapest unit, so one lone cheap listing could make a recipe look far better than it is. It now looks at the listings and prices the cheapest units you'd have to buy, moving up to the next listing when the first runs out.
- Two new flags in the Flags column. **Unit price** means a material's listings couldn't be fetched, so it was priced at its cheapest single listing and the cost may be too low. **Short supply** means fewer of a material are listed than one craft needs.
- Searches make more requests than before, because listings are fetched on top of prices. The line under the controls counts them.

## 0.15.0.1 - 2026-12-08

- Rows that show the same number now count as tied, so your **then by** column sorts them. Two items both showing 1.0 sales per day used to stay in their hidden 1.04-versus-0.96 order instead of falling back to margin.

## 0.15.0.0 - 2026-12-08

- **Sort by more than one column.** Above the table you can now pick a **Sort by** column and up to three **then by** columns, each with its own up or down arrow. Ties on the first column are ordered by the next, and so on.
- Clicking the header of the column you're sorting by flips its direction and keeps your then-by columns. Clicking any other header sorts by that column alone. A number column's header sorts highest first, the same as the sort row.
- Your sort is remembered between sessions, and the one-column sort you had before carries over.

## 0.14.0.0 - 2026-12-07

- The board now knows what your character can craft. Master-book recipes only say `[book not owned]` when you're missing the book, and hovering an item name tells you what's stopping you: your level, the book, or a recipe you haven't learned yet.
- Two new filters: **Hide recipes whose book I don't own** and **Only what I can craft now**.
- The Job dropdown shows your level in each job.
- Parts are only crafted with recipes you can actually make. Anything else is priced as bought.

## 0.13.0.0 - 2026-12-07

- Hover a column header, a dropdown, a filter or a button and it tells you what it's for. The presets in Category list which market categories they search.
- Reporting a bug or asking for a feature now goes through a short form on GitHub, and there's a Discord link if you'd rather chat.

## 0.12.0.0 - 2026-12-07

- The right-click menu and the copy buttons are simpler.

## 0.11.0.1 - 2026-12-07

- The `/lpb` help line now simply says it opens or closes the board.

## 0.11.0.0 - 2026-12-07

- **Send a row to Luna Shopping List** from the right-click menu. **Export to Luna Shopping List** makes a new list named after the item, and **Add to existing LSL list** drops it into one of your lists.
- The amount is the row's Crafts if it's ticked, otherwise 1, times what one craft makes.
- Needs Luna Shopping List 1.2.0.0 or newer. Without it, both entries are greyed out and the tooltip says why.

## 0.10.0.0 - 2026-12-07

- **Buy materials from** is a new dropdown. **My region**, the default, prices materials at the cheapest unit price in your own data center, as before.
- **All data centers** also checks the data centers you can travel to and uses the cheapest unit price across them. It needs Data Center Travel. Aether adds Chaos and Materia, Chaos adds Aether and Materia, Elemental adds Materia, and Materia adds none.
- It sends one more set of requests per extra data center, for ingredients only, and the summary line counts them. Selling prices stay on your home world, and the table shows only the cost, not where it came from.
- The setting is remembered between sessions.

## 0.9.1.0 - 2026-12-07

- **Right-click menu** on any table row: Copy item name and Open on Universalis.

## 0.9.0.0 - 2026-12-06

- **No job needed.** Job and category are both optional.
- New Category, Job and Show dropdowns, a home world line and a **+ Add filter** menu for recipe level, item name and the two hide switches.
- **Search prices** replaces the Refresh button.
- A search now prices at most 100 ids, ingredients included, starting with the highest recipe level. **Fetch all** asks first.
- A line under the controls says how many items and requests a search will take.
- Prices fetched in the last 15 minutes are reused, and requests to Universalis are spaced 200 ms apart.
- The table fills the window height, and the window can be resized.

## 0.8.0.0 - 2026-12-06

- **Prices load.** Search prices now reads Universalis's reply. A missing price shows as no data, not 0.
- Items that can't be sold on the market board are left out.

## 0.7.0.0 - 2026-12-06

- **The board window**, opened with `/lpb`. It has a sortable table and remembers your filters and sort.
- Four category presets: Glamour, Potions, Food and Housing.
- Hide switches for master-book and expert recipes.
- **Copy Teamcraft link**, with a crafts quantity for each ticked row.
- Profit counts the 5% tax on both selling and buying. Flags mark thin sales, old data and price spikes.
