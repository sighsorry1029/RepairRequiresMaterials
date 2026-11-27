using System;
using System.Linq;
using System.Reflection;
using BepInEx.Bootstrap;

namespace RepairRequiresMaterials;

// Both mods remain optional. CraftFrom calls HandlesRepairButton before replaying native repair.
public static class CraftFromRepairIntegration
{
    internal const string PluginGuid = "sighsorry.CraftFrom";
    private const string Dust = "PT_AzuriteDust";
    private delegate IDisposable Use(Player player, string[] names, int[] amounts, int units,
        Func<ItemDrop.ItemData, bool>? filter, Func<bool> validate, Action<int, Action> apply,
        Action<int> rollback, Action<int, string> complete);
    private static Use? use;
    private static Func<Player, string, Func<ItemDrop.ItemData, bool>?, int>? count;
    private static Func<Player, bool>? available;
    private static Func<bool>? chestNode;
    private static Func<ItemDrop.ItemData, bool>? unique;
    private static Func<Player, bool>? atTable;
    private static Func<int>? dustPrice;
    private static Func<Player, Container?, int>? dustStock;
    private static Func<Player, ItemDrop.ItemData, Func<bool>, Action<bool>, bool>? repairUnique;
    internal static bool Installed { get; private set; }

    public static bool HandlesRepairButton(Player player) => Installed && player != null && player == Player.m_localPlayer;

    internal static void Initialize()
    {
        if (!Chainloader.PluginInfos.TryGetValue(PluginGuid, out var plugin) || plugin.Instance == null) return;
        Installed = true;
        Type? api = plugin.Instance.GetType().Assembly.GetType("CraftFrom.API");
        try
        {
            if (Bind<Func<int>>(api, "get_MaterialContractVersion")() != 1)
                throw new NotSupportedException("Unsupported material contract.");
            count = Bind<Func<Player, string, Func<ItemDrop.ItemData, bool>?, int>>(api, "GetAvailableMaterialCount");
            use = Bind<Use>(api, "RequestMaterialUse");
            available = Bind<Func<Player, bool>>(api, "IsMaterialServiceAvailable");
        }
        catch (Exception ex) { Warn(ex); }

        if (!Chainloader.PluginInfos.TryGetValue(PathOfValheimanCompat.PluginGuid, out var pov))
        {
            chestNode = () => true;
            return;
        }
        try
        {
            var assembly = pov.Instance.GetType().Assembly;
            var repair = assembly.GetType("PassiveTree.Loot.UniqueRepair");
            unique = Bind<Func<ItemDrop.ItemData, bool>>(repair, "Applies");
            var hasNode = Bind<Func<bool>>(assembly.GetType("PassiveTree.CraftAttributes"), "get_ChestsForRepair");
            var policy = api?.GetProperty("RequirePoVChestNodes", BindingFlags.Public | BindingFlags.Static)?.GetGetMethod();
            var requireNode = (Func<bool>?)policy?.CreateDelegate(typeof(Func<bool>));
            // Earlier CraftFrom versions always required PoV's repair node.
            chestNode = requireNode == null ? hasNode : () => !requireNode() || hasNode();
            atTable = Bind<Func<Player, bool>>(assembly.GetType("PassiveTree.RunicCraft.Anvil"), "AtTable");
            dustPrice = Bind<Func<int>>(repair, "get_Cost");
            dustStock = Bind<Func<Player, Container?, int>>(repair, "Stock");
            repairUnique = Bind<Func<Player, ItemDrop.ItemData, Func<bool>, Action<bool>, bool>>(api, "TryRequestPovUniqueRepair");
        }
        catch (Exception ex) { Warn(ex); }
    }

    private static T Bind<T>(Type? type, string name) where T : Delegate
    {
        var signature = typeof(T).GetMethod("Invoke")!.GetParameters().Select(p => p.ParameterType).ToArray();
        var method = type?.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static
            | BindingFlags.DeclaredOnly, null, signature, null) ?? throw new MissingMethodException(type?.FullName, name);
        return (T)method.CreateDelegate(typeof(T));
    }

    internal static void Shutdown()
    {
        Installed = false;
        available = null;
        count = null;
        use = null;
        chestNode = null;
        unique = null;
        atTable = null;
        dustPrice = null;
        dustStock = null;
        repairUnique = null;
    }

    internal static bool CanUseChestMaterials(Player player) => available?.Invoke(player) == true && chestNode?.Invoke() == true;
    internal static int Count(Player player, string prefab) => count!(player, prefab, null);
    internal static bool IsUnique(ItemDrop.ItemData item) => unique?.Invoke(item) == true;

    internal static bool AtUniqueTable(Player player, ItemDrop.ItemData item) =>
        player != null && player == Player.m_localPlayer && player.GetInventory().ContainsItem(item)
        && item.m_durability < item.GetMaxDurability() && repairUnique != null && atTable!(player)
        && player.GetCurrentCraftingStation() is { } station && station.CheckUsable(player, false);

    internal static bool TryUniquePreview(Player player, ItemDrop.ItemData item, out RepairPreview? preview)
    {
        preview = null;
        if (!AtUniqueTable(player, item)) return false;
        int cost = player.NoCostCheat() ? 0 : dustPrice!();
        RepairMaterialCost[] costs = Array.Empty<RepairMaterialCost>();
        if (cost > 0)
        {
            var dust = ObjectDB.instance?.GetItemPrefab(Dust)?.GetComponent<ItemDrop>();
            if (dust == null) return false;
            costs = new[] { new RepairMaterialCost(new Piece.Requirement { m_resItem = dust },
                cost, dustStock!(player, null), Dust) };
        }
        preview = new RepairPreview(item, RepairPaymentKind.PovUnique, costs, 0, true);
        return true;
    }

    internal static IDisposable Request(Player player, RepairPreview preview, Func<bool> valid, Action<int, Action> apply,
        Action<int> rollback, Action<int, string> complete) =>
        use!(player, preview.Costs.Select(c => c.ResourcePrefabName).ToArray(),
            preview.Costs.Select(c => c.RequiredAmount).ToArray(), 1, null, valid, apply, rollback, complete);

    internal static bool RequestUnique(Player player, ItemDrop.ItemData item, Func<bool> valid, Action<bool> complete) =>
        repairUnique?.Invoke(player, item, valid, complete) == true;

    private static void Warn(Exception ex) => RepairRequiresMaterialsPlugin.Log.LogWarning(
        $"Optional CraftFrom repair contract unavailable: {ex.GetBaseException().Message}");
}
