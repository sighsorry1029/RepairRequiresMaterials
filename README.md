# RepairRequiresMaterials

Repair worn gear with materials from its crafting recipe, or dismantle spare gear in the incinerator to recover some of those materials.

## Showcase

The hammer button shows the selected item, its durability and the materials you need.

![Selected equipment and available/required material counts beside the repair button](https://i.ibb.co/dsnSzh2B/repairrequirematerials.png)

Scroll over the repair button to choose a different item.

![Scrolling through damaged gear at a workbench](https://i.ibb.co/rKQtzCgt/repairrotation.gif)

One click repairs the selected item.

![Materials being spent on a single equipment repair](https://i.ibb.co/60ms43mk/repairrequirematerials.gif)

A Crafting skill bonus can make the repair `FREE`.

![A free repair shown beside the repair button](https://i.ibb.co/nN1mtWz3/freerepair.png)

Recovered materials stay in the incinerator.

![Equipment and recovered materials in the incinerator inventory](https://i.ibb.co/XmTbcn0/incineratordismantle.png)

Dismantling a load of spare gear with the lever.

![Using the incinerator lever to dismantle equipment](https://i.ibb.co/F4VLfkPj/incineratordismantle.gif)

## Getting started

For multiplayer, install the same mod version on the host or dedicated server and on every player's client. In-game text is available in English and Korean.

- **Repair gear.** Open a station of the right type and level for the item. Scroll over the hammer button to choose your gear, then click to repair. A count of `2/3` means you have two materials and need three.
- **Crafting skill.** Higher levels improve your chance of free repairs and extra output from eligible stackable recipes. They also speed up gear changes. Hover over Crafting in the Skills tab for details.
- **Dismantle gear.** Load the incinerator, close it and press **Left Alt + Use** on the lever. This consumes every eligible item inside whose recipe you know, even if the roll yields zero materials. Use the lever on its own for ordinary incineration.

## Default settings

Repairs are free below **10% damage**. From 10% damage onward, costs scale with wear. A full repair uses **15% of the base recipe** plus **5% of the upgrade cost for the item's current quality**, before rounding. Molds matching `Mold*` or `*_mold` are always excluded from repair costs.

Crafting can waive a repair bill, with a **10% chance at level 0** and **30% at level 100**. Reopening the station keeps the same roll.

Dismantling returns **10% of base materials** and **20% of all upgrade materials spent**, on average. Edit `BepInEx/config/sighsorry.RepairRequiresMaterials.cfg` to change these rates. The server syncs gameplay settings. Each player can rebind the dismantling modifier locally.

## Compatibility

- **CraftFrom** can supply repair materials from nearby chests. With Path of Valheiman installed, the server's `RequirePoVChestNodes` setting controls whether ordinary and runic repairs require a chest-use node.
- **AzuCraftyBoxes** lets you pay for repairs from your inventory first, then from permitted nearby containers.
- **Artisan Mastery** adds a Galleon anvil where you can repair gear from any station for the usual materials, with **+15 percentage points** to the free-repair chance by default. RRM also checks transfers from the ship's six extra storage compartments when the ship is destroyed.
- **Path of Valheiman** uses the same material costs for its Auto Repair node and skips gear you can't afford to repair.
- **Homestead** can make recipe-less gear such as the Dvergr circlet repairable. It follows the station rule set by that mod and costs no materials.

## Guides

[Settings, repair costs and admin commands](https://github.com/sighsorry1029/RepairRequiresMaterials/blob/main/docs/gameplay.md)
