# Raider Ascendancy

A LocalExile mod for Path of Exile 3.29 (LocalExile 0.7.3-beta): the Ranger's **Raider** ascendancy as it was in 3.24,
in place of the Warden. Its 13 nodes with their 3.24 names, icons, stats, layout and links, the ascendancy's name and
flavour text, the Scion's Ascendant "Raider" option, and the passive tree background, on the server and in the client.
Needs LocalExile with its core patch (`core-patch/`).

| Node | 3.24 effect |
|---|---|
| Evasion, Onslaught Effect (x2) | 15% increased Evasion Rating, 15% increased Effect of Onslaught on you |
| Rapid Assault | Onslaught |
| Avatar of the Chase | 100% increased Effect of Onslaught on you, 10% more chance to Evade Attacks during Onslaught |
| Evasion, Frenzy Charge Duration (x2) | 15% increased Evasion Rating, 15% increased Frenzy Charge Duration |
| Way of the Poacher | 20% chance to gain a Frenzy Charge on Kill and on hitting a Rare or Unique Enemy, +1 to Maximum Frenzy Charges |
| Avatar of the Slaughter | per Frenzy Charge: 10% increased Evasion Rating, 4% increased Movement Speed, 4% increased Attack Speed, 10% increased Attack Damage |
| Evasion, Elemental Damage (x2) | 15% increased Evasion Rating, 10% increased Elemental Damage |
| Quartz Infusion | +40% chance to Suppress Spell Damage, Phasing |
| Avatar of the Veil | while Phasing: 50% chance to avoid Elemental Ailments, nearby Enemies have -20% to all Elemental Resistances (Exposure) |

## How it works

- **One source of truth:** `mods/raiderascendancy/RaiderData.cs` holds the 3.24 Raider (from GGG's 3.24 tree export,
  as Path of Building keeps it). 3.25 turned the same `PassiveSkills` rows (`AscendancyRaider*`, same graph ids) into the
  Warden and added nine nodes; the mod puts the 3.24 contents back in those rows and takes the nine out of the graph
  (they also stop belonging to the ascendancy, so Forbidden Flame/Flesh cannot roll them).
- **Server:** the Gateway reads the tree before any mod loads, so the rows are client-table edits,
  `client-tables/raider.json` (written by `tools/RaiderEdits` from `RaiderData.cs`). The core patch adds a general hook,
  `ModClientTables`: at start the Gateway applies every installed mod's `client-tables/*.json` to a copy of
  `data/client.db` (`client.mods.db`, rebuilt only when the edits or client.db change) and reads that. The core patch also
  teaches the server the Raider stats it did not know: attack damage per Frenzy Charge, "more chance to Evade during
  Onslaught", Onslaught on full Frenzy Charges (Ascendant), and Avatar of the Veil's ailment avoidance and Exposure
  while Phasing. The script (`Server/`) checks at start that the Gateway read the Raider and logs what is wrong if not.
- **Client:** the client reads the passive graph and tables before client mods load, so `RaiderTables.cs` (compiled by
  both halves) writes the Raider's `Metadata/PassiveSkillGraph.psg`, `Data/PassiveSkills.datc64` and
  `Data/Ascendancy.datc64` (every language) into `Client/Mods/raiderascendancy/files/`, which LECE serves from the
  first read. The client half keeps the stock files in `stock/`; the server half rewrites the copies from them at every
  LocalExile start. The tables match the server's row for row (checked offline).
- **Passive Multiplier:** its client half reads `Data/PassiveSkills.datc64` after this mod's copy is served, so it
  scales the Raider's rows like any ascendancy's (ascendancy multiplier; flags such as Onslaught and Phasing stay), and
  its server half scales the same nodes through `PassiveTree.StatsHook`. Avatar of the Veil's -20% Exposure counts as a
  buff and grows with the multiplier.
- **Art:** the node icons, the Ascendant portrait and the class select picture are still 3.24's in the 3.29 client.
  The tree background and the ascendancy illustration beside the Ranger's start were repainted for the Warden
  (lightning sword, flasks, green glow); `tools/RaiderArt` rebuilds both from the user's own client. The background takes
  Path of Building's copy of the 3.24 tree export (498 px); the illustration takes the class select picture, which is
  the same painting before 3.25 (`tools/RaiderArt/Illustration.cs`). Each is painted only where it differs from the 3.29
  picture, so the rest stays full size. The output is game art: it is built locally and never committed.

## Install

1. Build: `.\build.ps1` (needs the .NET 10 SDK, network access once for the 3.24 background, and a
   LocalExile-ClientExtender checkout beside this repository for `tools/RaiderArt`). In Waypoint, use
   **Install from folder** on `out\raiderascendancy`.
2. With LocalExile closed, install the core patch: `.\core-patch\install-core-patches.ps1 -LocalExile D:\Games\LocalExile\LocalExile`.
   Run it again after a LocalExile update; `-Restore` takes it out.
3. Start LocalExile. The Gateway log shows `[mods] client tables: ... row(s) changed` and `Raider Ascendancy: the Raider is
   the Ranger's ascendancy`. The first time the game runs with the mod the client half writes the tree files and asks
   for a restart; from the second start the tree shows the Raider.

With a 3.24 client at hand (`Content.ggpk` or a Steam folder), `.\build.ps1 -Client324 <path>` takes the 3.24
textures themselves (background, ascendancy illustration, class select picture) instead.

## Settings

None.

## Limits

- Without `-Client324`, the repainted parts (the sword and belt, about 5% of the illustration and 10% of the
  background) are upscaled from smaller 3.24 pictures, so they are softer than the rest. The small Raider class icon is
  not checked.
- Izaro's line when the ascendancy is chosen is 3.29's file (not checked).
- A Warden character's saved tree is not converted. Refund its ascendancy points (or start a new Ranger) after
  installing: what the server does with Warden-only nodes still allocated (now outside the graph) is not checked.

## License

Public domain, under the [Unlicense](LICENSE), except `core-patch/*.patch`: they change LocalExile's source, so they
stay under LocalExile's GPL-2.0 license.
