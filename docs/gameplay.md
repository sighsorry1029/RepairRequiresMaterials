# RepairRequiresMaterials player and admin guide

## Repair costs

Each ingredient has its own repair cost. Use the item's current quality and the amount its recipe charges to reach that quality. For a recipe with no base crafting cost, the first upgrade supplies the base amount.

```text
full repair = base amount × base rate + current upgrade amount × upgrade rate
material cost = full repair × chargeable damage fraction
```

Suppose a quality-4 weapon costs 40 Iron to make and its three upgrades cost 20, 40 and 60 Iron. A 50% repair at the default rates costs `(40 × 0.15 + 60 × 0.05) × 0.50 = 4.5` Iron. The game charges 4 or 5 Iron, with an equal chance of either. Fractional costs roll once per ingredient and repair cycle. Reopening the station keeps that roll.

Damage below the configured threshold is free. At or above it, damage rounds down in steps of 10 percentage points. For example, a threshold of 20% makes 19% damage free and charges for 30% on gear with 37% damage. A threshold below 10% uses the exact damage fraction within that first step. A threshold of 100% charges only for fully broken gear.

Turn on `Minimum One Material Per Repair` to round any **positive cost that would become zero** up to one. The free damage band, skill-based free repairs and excluded ingredients still apply. A recipe offering a choice of ingredients uses just one of them.

Equipment, trophies, upgrade-only catalysts such as Battle and Protection Idols, and prefabs matching `Mold*` or `*_mold` are always excluded from repair costs. Other ingredients, including ammunition, can be excluded by prefab name. Equipment needs a recipe with at least one eligible ingredient to appear in the repair list. An exception covers recipe-less items that another mod explicitly makes repairable, such as Homestead's Dvergr circlet. Those use the other mod's station rule and cost no materials.

## Crafting skill

- **Free repairs.** The chance scales linearly between the level-0 and level-100 settings. The level-100 setting caps both values. Each item keeps its result until repaired. A change to the material-cost plan makes a previously free repair payable for the rest of that cycle. Successful repairs award Crafting experience based on durability restored.
- **Bonus output.** At a station that uses Crafting skill, each base item in an eligible stackable result rolls for one extra. At level 100 with default settings, 20 arrows give 20 independent rolls at 25%. The successes appear as one combined bonus. Excluded output prefabs receive no Crafting production bonus.
- **Equipment changes.** Crafting skill shortens queued equip and manual unequip actions. With equipment changes while running enabled, switching gear pauses sprint until the action finishes. Sprint resumes if Run is still active. Jumping or dodging cancels the action.

## Incinerator returns

Dismantling uses the recipe you know. For each material, the default return is 10% of its base crafting amount plus 20% of **all** upgrade amounts through the item's current quality. The quality-4 weapon in the example above contributes `40 × 0.10 + (20 + 40 + 60) × 0.20 = 28` Iron. For stackable sources, amounts scale with the stack size divided by the recipe output count.

Tools, weapons, bows, shields, torches, armor, capes, utility items and trinkets qualify. Add other source prefabs with `Additional Dismantleable Items`. Quest items and blacklisted sources are skipped. Dismantling needs an eligible recipe with fixed ingredients. If multiple eligible recipes have different material costs, the item is skipped. Dismantling excludes upgrade-only catalysts from returns. The repair material blacklist applies only to repairs.

Matching returns are added together before rounding. A total of 0.1 Iron gives a 10% chance of one Iron. Dismantling consumes the eligible source stack, including its enchantments and custom data, even when the roll returns zero. The incinerator needs enough room for the results to complete the operation.

## Configuration

The config file is `BepInEx/config/sighsorry.RepairRequiresMaterials.cfg`. The server synchronizes gameplay settings. Each player chooses their own `Modifier Key`. Percentage settings accept numbers from 0 to 100, except `Bonus Output Chance At Level 100`, which accepts 0 to 25.

| Section | Setting | Default |
| --- | --- | --- |
| 1 - General | Lock Configuration | On |
| | Allow Equipment Changes While Running | On |
| 2 - Repair Costs | Base Material Cost Percent | 15 |
| | Quality Increment Material Cost Percent | 5 |
| | Free Repair Damage Threshold Percent | 10 |
| | Minimum One Material Per Repair | Off |
| | Repair Material Blacklist | Empty |
| 3 - Crafting Skill Effects | Enable Free Repairs | On |
| | Free Repair Chance At Level 0 | 10 |
| | Free Repair Chance At Level 100 | 30 |
| | Galleon Anvil Free Repair Bonus | 15 percentage points |
| | Bonus Output Chance At Level 100 | 25 |
| | Bonus Output Excluded Prefabs | `Simple_*_Socket, Advanced_*_Socket, Perfect_*_Socket` |
| | Equip Time Reduction At Level 100 | 50 |
| 4 - Incinerator Dismantling | Enabled | On |
| | Modifier Key | `LeftAlt` |
| | Base Material Return Percent | 10 |
| | Cumulative Upgrade Material Return Percent | 20 |
| | Incinerator Build Recipe | `Tin:8,Copper:4,Bronze:2,Thunderstone:1` |
| | Thunderstone Required Global Key | `defeated_eikthyr` |
| | Additional Dismantleable Items | Empty |
| | Item Blacklist | Empty |

**Prefab lists.** `Repair Material Blacklist`, `Bonus Output Excluded Prefabs` and `Additional Dismantleable Items` accept case-insensitive prefab names separated by commas, semicolons or newlines. Each pattern matches the whole name. `Iron` matches one prefab, while `Simple_*_Socket` matches names such as `Simple_Red_Socket`. The incinerator's `Item Blacklist` takes comma-separated exact names, ignores case and overrides additional entries.

**Building the incinerator.** Use exact `ItemPrefab:Amount` entries with positive integer amounts and the same separators. An empty or invalid recipe restores the original build requirements. Vanilla uses `Iron:8,Copper:4,Thunderstone:1`. Set the value to `None` for a free build. Haldor offers Thunderstone after Eikthyr by default. Use `defeated_gdking` for The Elder or clear the setting to restore the original trader requirement. The trader reads the change when his stock refreshes, including when dismantling is disabled.

## Optional mods

- **AzuCraftyBoxes.** Repairs use materials in your inventory first, then permitted nearby containers. Snapshot-only kg Item Drawers are excluded because their withdrawals cannot be verified.
- **Path of Valheiman.** The Auto Repair node pays the usual cost for each affordable item. Its staff and high-level station exceptions apply to the recipe PoV approves. When PoV freezes vanilla skill progression, the Crafting tooltip shows the effective level used by RRM, including gear bonuses.
- **Artisan Mastery.** The installed Galleon anvil accepts eligible repair recipes from any station type or level. Use the mouse wheel or gamepad up/down in the crafting group to select an item. Leaving the anvil's reach closes the repair screen. The bonus above the repair button adds percentage points to the free-repair chance, up to 100%. For example, 30% becomes 45% with the default bonus. Both stations share one roll per cycle. An anvil-only free result can be redeemed only at an active Galleon anvil. Bonus changes apply when the next ticket is decided.

### Galleon storage

RRM protects the Galleon's six additional compartments when it recognizes Artisan Mastery's storage routines. A moving ship leaves ownership with a player using a compartment. On ship destruction, RRM checks the saved inventory against the cargo crate before deleting the source. It accepts Valheim's inventory-format update from 109 to 110 and checks that the items and their data survived it.

If ownership or a transfer cannot be verified, RRM keeps the source data and logs the compartment/ZDO ID for the server admin. It quarantines interrupted transfers for inspection. Retained data may be inaccessible in game after the ship is gone. These checks protect new transfers. Recovery of previously lost items or a transfer interrupted by a process crash is outside their scope.

## Admin command

Run `rrm_setdurability <0-100>` in the in-game console as the host or a server admin. For example, `rrm_setdurability 50` sets every durability-bearing piece of equipment in your inventory, including worn gear, to half its quality-adjusted maximum. On a dedicated server, the server authorizes your connection before your client applies the change.
