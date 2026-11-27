using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RepairRequiresMaterials;

internal enum RepairPaymentKind
{
    Free,
    StationMaterials,
    CraftingSkillFree,
    PovUnique
}

internal sealed class RepairPreview
{
    internal RepairPreview(
        ItemDrop.ItemData item,
        RepairPaymentKind paymentKind,
        IReadOnlyList<RepairMaterialCost> costs,
        int durabilityBucketPercent,
        bool usesNearbyContainers,
        bool hasRawMaterialCost = false,
        string repairCostRoundingToken = "",
        string skillFreeTicketToken = "",
        bool usesCraftFrom = false)
    {
        Item = item;
        PaymentKind = paymentKind;
        Costs = costs;
        DurabilityBucketPercent = durabilityBucketPercent;
        UsesNearbyContainers = usesNearbyContainers;
        UsesCraftFrom = usesCraftFrom;
        HasRawMaterialCost = hasRawMaterialCost;
        RepairCostRoundingToken = repairCostRoundingToken;
        SkillFreeTicketToken = skillFreeTicketToken;
    }

    internal ItemDrop.ItemData Item { get; }
    internal RepairPaymentKind PaymentKind { get; }
    internal IReadOnlyList<RepairMaterialCost> Costs { get; }
    internal int DurabilityBucketPercent { get; }
    internal bool UsesNearbyContainers { get; }
    internal bool UsesCraftFrom { get; }
    internal bool HasRawMaterialCost { get; }
    internal string RepairCostRoundingToken { get; }
    internal string SkillFreeTicketToken { get; }

    internal RepairPreview WithPayment(RepairPaymentKind paymentKind, string ticketToken)
    {
        return new RepairPreview(
            Item,
            paymentKind,
            Costs,
            DurabilityBucketPercent,
            UsesNearbyContainers,
            HasRawMaterialCost,
            RepairCostRoundingToken,
            ticketToken,
            UsesCraftFrom);
    }

    internal bool HasSamePaymentPlan(RepairPreview other)
    {
        if (!ReferenceEquals(Item, other.Item)
            || PaymentKind != other.PaymentKind
            || DurabilityBucketPercent != other.DurabilityBucketPercent
            || HasRawMaterialCost != other.HasRawMaterialCost
            || !string.Equals(RepairCostRoundingToken, other.RepairCostRoundingToken, StringComparison.Ordinal)
            || !string.Equals(SkillFreeTicketToken, other.SkillFreeTicketToken, StringComparison.Ordinal)
            || (PaymentKind != RepairPaymentKind.CraftingSkillFree
                && (UsesNearbyContainers != other.UsesNearbyContainers || UsesCraftFrom != other.UsesCraftFrom))
            || Costs.Count != other.Costs.Count)
        {
            return false;
        }

        for (int i = 0; i < Costs.Count; ++i)
        {
            RepairMaterialCost left = Costs[i];
            RepairMaterialCost right = other.Costs[i];
            if (!string.Equals(left.ResourcePrefabName, right.ResourcePrefabName, StringComparison.Ordinal)
                || left.RequiredAmount != right.RequiredAmount)
            {
                return false;
            }
        }

        return true;
    }
}

internal sealed class RepairMaterialCost
{
    internal RepairMaterialCost(
        Piece.Requirement sourceRequirement,
        int requiredAmount,
        int availableAmount,
        string resourcePrefabName)
    {
        SourceRequirement = sourceRequirement;
        RequiredAmount = requiredAmount;
        AvailableAmount = availableAmount;
        ResourcePrefabName = resourcePrefabName;
    }

    internal Piece.Requirement SourceRequirement { get; }
    internal int RequiredAmount { get; }
    internal int AvailableAmount { get; set; }
    internal string ResourcePrefabName { get; }
    internal bool IsAffordable => AvailableAmount >= RequiredAmount;
}

internal static class RepairCostSystem
{
    private const string OnlyOneIngredientRoundingKey = "#only-one-ingredient-group";
    private const string BuiltInRepairMaterialPatterns = "Mold*, *_mold";
    private static volatile PrefabPatternMatcher _blacklistedMaterialPrefabs = PrefabPatternMatcher.Parse(BuiltInRepairMaterialPatterns);

    private sealed class AggregatedRequirement
    {
        internal AggregatedRequirement(
            Piece.Requirement sourceRequirement,
            long baseRecipeAmount,
            long qualityIncrementRecipeAmount,
            string prefabName)
        {
            SourceRequirement = sourceRequirement;
            BaseRecipeAmount = baseRecipeAmount;
            QualityIncrementRecipeAmount = qualityIncrementRecipeAmount;
            PrefabName = prefabName;
        }

        internal Piece.Requirement SourceRequirement { get; }
        internal long BaseRecipeAmount { get; set; }
        internal long QualityIncrementRecipeAmount { get; set; }
        internal string PrefabName { get; }
    }

    private static readonly List<ItemDrop.ItemData> WornItems = new();

    internal static void SetBlacklistedPrefabPatterns(string? patterns)
    {
        _blacklistedMaterialPrefabs = PrefabPatternMatcher.Parse(BuiltInRepairMaterialPatterns + "," + patterns);
    }

    internal static void GetRepairableItems(Player player, List<ItemDrop.ItemData> results)
    {
        results.Clear();
        if ((Object)(object)player == null)
        {
            return;
        }

        CraftingStation? station = player.GetCurrentCraftingStation();
        bool atGalleonAnvil = ArtisanMasteryCompat.IsRepairStation(station);
        if (atGalleonAnvil && !ArtisanMasteryCompat.CanUseStation(player))
        {
            return;
        }

        WornItems.Clear();
        player.GetInventory().GetWornItems(WornItems);

        foreach (ItemDrop.ItemData item in WornItems)
        {
            if (CanBuildPaymentPlan(player, item, station, atGalleonAnvil))
            {
                results.Add(item);
            }
        }
    }

    internal static bool TryGetRepairPreview(
        Player player,
        ItemDrop.ItemData item,
        out RepairPreview? preview,
        RepairPreview? accepted = null)
    {
        preview = null;
        if (player == null) return false;
        if (!player.NoCostCheat() && CraftFromRepairIntegration.IsUnique(item))
            return CraftFromRepairIntegration.TryUniquePreview(player, item, out preview);
        if (!CanRepairStructurally(player, item))
        {
            return false;
        }

        CraftingStation? station = player.GetCurrentCraftingStation();
        bool atGalleonAnvil = ArtisanMasteryCompat.IsRepairStation(station);
        // A stale or unreachable ship station cannot retain a repair exception,
        // including when the player has enabled the no-cost cheat.
        if (atGalleonAnvil && !ArtisanMasteryCompat.CanUseStation(player))
        {
            return false;
        }

        if (player.NoCostCheat())
        {
            preview = new RepairPreview(
                item,
                RepairPaymentKind.Free,
                Array.Empty<RepairMaterialCost>(),
                GetDurabilityBucketPercent(item),
                usesNearbyContainers: false);
            return true;
        }

        if (station == null && !atGalleonAnvil)
        {
            return false;
        }

        Recipe? recipe = FindRepairRecipe(player, item, station, atGalleonAnvil);
        if (recipe == null)
        {
            // A ship anvil cannot provide a price for recipe-less equipment.
            if (atGalleonAnvil || station == null || !CanUseExternalStationRepair(player, item, station))
            {
                return false;
            }

            preview = new RepairPreview(
                item,
                RepairPaymentKind.StationMaterials,
                Array.Empty<RepairMaterialCost>(),
                GetDurabilityBucketPercent(item),
                usesNearbyContainers: false);
            return true;
        }

        RepairPreview? stationPreview = BuildMaterialPreview(player, item, recipe, accepted);
        if (stationPreview == null)
        {
            return false;
        }

        preview = CraftingFreeRepairSystem.ResolvePreview(player, stationPreview);
        return true;
    }

    internal static bool CanAfford(Player player, RepairPreview preview)
    {
        if (player.NoCostCheat())
        {
            return true;
        }

        switch (preview.PaymentKind)
        {
            case RepairPaymentKind.Free:
            case RepairPaymentKind.CraftingSkillFree:
                return true;
            case RepairPaymentKind.PovUnique:
            case RepairPaymentKind.StationMaterials:
                for (int index = 0; index < preview.Costs.Count; ++index)
                {
                    if (!preview.Costs[index].IsAffordable)
                    {
                        return false;
                    }
                }

                return true;
            default:
                return false;
        }
    }

    internal static bool CanRepairStructurally(Player player, ItemDrop.ItemData item)
    {
        if ((Object)(object)player == null
            || item == null
            || !player.GetInventory().ContainsItem(item)
            || !item.m_shared.m_useDurability
            || !item.m_shared.m_canBeReparied)
        {
            return false;
        }

        float maxDurability = item.GetMaxDurability();
        return maxDurability > 0f && item.m_durability < maxDurability;
    }

    internal static bool CanRepairAtStation(
        Player player,
        ItemDrop.ItemData item,
        CraftingStation? station,
        Recipe recipe)
    {
        if (station == null
            || recipe == null
            || !station.CheckUsable(player, false)
            || ((Object)(object)recipe.m_craftingStation == null && (Object)(object)recipe.m_repairStation == null))
        {
            return false;
        }

        bool validStation = (recipe.m_repairStation != null && recipe.m_repairStation.m_name == station.m_name)
            || (recipe.m_craftingStation != null && recipe.m_craftingStation.m_name == station.m_name)
            || item.m_worldLevel < Game.m_worldLevel;

        return validStation && (Mathf.Min(station.GetLevel(), 4) >= recipe.m_minStationLevel
            || PathOfValheimanCompat.AllowsStationRepair(player, item, station, recipe));
    }

    private static bool CanBuildPaymentPlan(
        Player player,
        ItemDrop.ItemData item,
        CraftingStation? station,
        bool atGalleonAnvil)
    {
        if (player == null) return false;
        if (!player.NoCostCheat() && CraftFromRepairIntegration.IsUnique(item))
            return CraftFromRepairIntegration.AtUniqueTable(player, item);

        if (!CanRepairStructurally(player, item))
        {
            return false;
        }

        if (player.NoCostCheat())
        {
            return true;
        }

        return station != null
               && (FindRepairRecipe(player, item, station, atGalleonAnvil) != null
                   || (!atGalleonAnvil && CanUseExternalStationRepair(player, item, station)));
    }

    private static bool CanUseExternalStationRepair(
        Player player,
        ItemDrop.ItemData item,
        CraftingStation station)
    {
        if (!station.CheckUsable(player, false)
            || RepairRecipeCatalog.GetRecipes(item).Count != 0
            || ObjectDB.instance == null
            || ObjectDB.instance.GetRecipe(item) != null)
        {
            return false;
        }

        InventoryGui gui = InventoryGui.instance;
        return (Object)(object)gui != null && gui.CanRepair(item);
    }

    private static Recipe? FindRepairRecipe(
        Player player,
        ItemDrop.ItemData item,
        CraftingStation? station,
        bool atGalleonAnvil)
    {
        IReadOnlyList<Recipe> exactRecipes = RepairRecipeCatalog.GetRecipes(item);
        bool hasEnabledExactRecipe = false;

        foreach (Recipe recipe in exactRecipes)
        {
            if (recipe == null || !recipe.m_enabled)
            {
                continue;
            }

            hasEnabledExactRecipe = true;
            if (CanUseMaterialRepairRecipe(item, recipe)
                && (atGalleonAnvil || CanRepairAtStation(player, item, station, recipe)))
            {
                return recipe;
            }
        }

        if (!hasEnabledExactRecipe)
        {
            foreach (Recipe recipe in exactRecipes)
            {
                if (recipe != null
                    && !recipe.m_enabled
                    && CanUseMaterialRepairRecipe(item, recipe)
                    && (atGalleonAnvil || CanRepairAtStation(player, item, station, recipe)))
                {
                    return recipe;
                }
            }
        }

        // ItemData normally carries m_dropPrefab. Retain Valheim's shared-name
        // lookup only for unusual items without an exact prefab recipe.
        if (exactRecipes.Count == 0 && item.m_dropPrefab == null && ObjectDB.instance != null)
        {
            Recipe? fallback = ObjectDB.instance.GetRecipe(item);
            if (fallback != null
                && CanUseMaterialRepairRecipe(item, fallback)
                && (atGalleonAnvil || CanRepairAtStation(player, item, station, fallback)))
            {
                return fallback;
            }
        }

        return null;
    }

    private static bool CanUseMaterialRepairRecipe(ItemDrop.ItemData item, Recipe recipe)
    {
        Piece.Requirement[] recipeResources = recipe.m_resources ?? Array.Empty<Piece.Requirement>();
        bool useFirstUpgradeAsBase = !HasBaseRecipeCost(recipeResources);
        string itemPrefabName = CleanPrefabName(item.m_dropPrefab != null ? item.m_dropPrefab.name : string.Empty);
        string itemSharedName = item.m_shared.m_name;
        bool hasAllowedMaterial = false;
        foreach (Piece.Requirement requirement in recipeResources)
        {
            if (requirement?.m_resItem == null
                || requirement.m_upgraderResource
                || (GetBaseRepairAmount(requirement, useFirstUpgradeAsBase) <= 0
                    && GetQualityIncrementRecipeAmount(requirement, item.m_quality) <= 0))
            {
                continue;
            }

            string resourcePrefabName = ResolveItemDropPrefabName(requirement.m_resItem);
            string resourceSharedName = requirement.m_resItem.m_itemData.m_shared.m_name;
            if ((itemPrefabName.Length > 0
                 && string.Equals(resourcePrefabName, itemPrefabName, StringComparison.Ordinal))
                || string.Equals(resourceSharedName, itemSharedName, StringComparison.Ordinal))
            {
                return false;
            }

            if (!IsExcludedRepairMaterial(
                    requirement.m_resItem.m_itemData.m_shared.m_itemType,
                    resourcePrefabName))
            {
                hasAllowedMaterial = true;
            }
        }

        return hasAllowedMaterial;
    }

    private static RepairPreview? BuildMaterialPreview(
        Player player,
        ItemDrop.ItemData item,
        Recipe recipe,
        RepairPreview? accepted)
    {
        int bucketPercent = GetDurabilityBucketPercent(item);
        double missingDurabilityPercent = GetChargeableDamagePercent(item, bucketPercent);
        bool minimumOneMaterial = RepairRequiresMaterialsPlugin.MinimumOneMaterialPerRepair.Value.IsOn();
        double baseMaterialPercent = Mathf.Clamp(
            RepairRequiresMaterialsPlugin.BaseMaterialCostPercent.Value,
            0f,
            100f);
        double qualityIncrementMaterialPercent = Mathf.Clamp(
            RepairRequiresMaterialsPlugin.QualityIncrementMaterialCostPercent.Value,
            0f,
            100f);

        bool useCraftFrom = CraftFromRepairIntegration.CanUseChestMaterials(player);
        Piece.Requirement[] recipeResources = recipe.m_resources ?? Array.Empty<Piece.Requirement>();
        bool useFirstUpgradeAsBase = !HasBaseRecipeCost(recipeResources);
        Dictionary<string, AggregatedRequirement> requirementsByName = new(StringComparer.Ordinal);
        List<AggregatedRequirement> orderedRequirements = new(recipeResources.Length);

        foreach (Piece.Requirement requirement in recipeResources)
        {
            if (requirement?.m_resItem == null || requirement.m_upgraderResource)
            {
                continue;
            }

            long baseRecipeAmount = GetBaseRepairAmount(requirement, useFirstUpgradeAsBase);
            long qualityIncrementRecipeAmount = GetQualityIncrementRecipeAmount(requirement, item.m_quality);
            if (baseRecipeAmount <= 0 && qualityIncrementRecipeAmount <= 0)
            {
                continue;
            }

            string resourcePrefabName = ResolveItemDropPrefabName(requirement.m_resItem);
            if (IsExcludedRepairMaterial(
                    requirement.m_resItem.m_itemData.m_shared.m_itemType,
                    resourcePrefabName))
            {
                continue;
            }

            string resourceName = useCraftFrom ? resourcePrefabName : requirement.m_resItem.m_itemData.m_shared.m_name;
            if (recipe.m_requireOnlyOneIngredient)
            {
                orderedRequirements.Add(
                    new AggregatedRequirement(
                        requirement,
                        baseRecipeAmount,
                        qualityIncrementRecipeAmount,
                        resourcePrefabName));
                continue;
            }

            if (requirementsByName.TryGetValue(resourceName, out AggregatedRequirement? existing))
            {
                existing.BaseRecipeAmount += baseRecipeAmount;
                existing.QualityIncrementRecipeAmount += qualityIncrementRecipeAmount;
                continue;
            }

            AggregatedRequirement aggregated = new(
                requirement,
                baseRecipeAmount,
                qualityIncrementRecipeAmount,
                resourcePrefabName);
            requirementsByName.Add(resourceName, aggregated);
            orderedRequirements.Add(aggregated);
        }

        if (orderedRequirements.Count == 0)
        {
            return null;
        }

        bool useNearbyContainers = useCraftFrom || (!CraftFromRepairIntegration.Installed && AzuCraftyBoxesCompat.ShouldUseNearbyContainers());
        bool nearbyCountFailed = false;
        List<RepairMaterialCost> costs = new(orderedRequirements.Count);
        List<(RepairMaterialCost Cost, bool HasRawCost)>? alternatives = recipe.m_requireOnlyOneIngredient
            ? new List<(RepairMaterialCost Cost, bool HasRawCost)>(orderedRequirements.Count)
            : null;
        RepairCostRoundingContext? roundingContext = null;
        bool selectedPlanHasRawCost = false;

        foreach (AggregatedRequirement aggregated in orderedRequirements)
        {
            double rawRepairAmount = CalculateRawRepairAmount(
                aggregated.BaseRecipeAmount,
                aggregated.QualityIncrementRecipeAmount,
                baseMaterialPercent,
                qualityIncrementMaterialPercent,
                missingDurabilityPercent);
            bool hasRawCost = rawRepairAmount > 0d;
            if (hasRawCost)
            {
                roundingContext ??= RepairCostRoundingSystem.CreateContext(item, player.GetInventory());
                selectedPlanHasRawCost = true;
            }

            string roundingKey = recipe.m_requireOnlyOneIngredient
                ? OnlyOneIngredientRoundingKey
                : aggregated.SourceRequirement.m_resItem.m_itemData.m_shared.m_name;
            int requiredAmount = hasRawCost
                ? roundingContext!.Round(rawRepairAmount, roundingKey)
                : 0;
            if (hasRawCost && minimumOneMaterial)
            {
                requiredAmount = Math.Max(1, requiredAmount);
            }

            if (requiredAmount <= 0)
            {
                if (recipe.m_requireOnlyOneIngredient)
                {
                    alternatives!.Add((new RepairMaterialCost(
                        aggregated.SourceRequirement,
                        requiredAmount: 0,
                        availableAmount: 0,
                        aggregated.PrefabName), hasRawCost));
                }

                continue;
            }

            Piece.Requirement requirement = aggregated.SourceRequirement;
            int inventoryAmount = useCraftFrom ? 0 : CountInventory(player, requirement);
            RepairMaterialCost cost = new(
                requirement,
                requiredAmount,
                inventoryAmount,
                aggregated.PrefabName);
            int availableAmount = inventoryAmount;
            if (useCraftFrom)
            {
                // A receipt validation checks identity and price; CraftFrom verifies stock before its debit.
                availableAmount = accepted == null ? CraftFromRepairIntegration.Count(player, aggregated.PrefabName) : 0;
            }
            else if (useNearbyContainers
                && !AzuCraftyBoxesCompat.TryCountAvailable(player, cost, inventoryAmount, out availableAmount))
            {
                useNearbyContainers = false;
                nearbyCountFailed = true;
                availableAmount = inventoryAmount;
            }

            cost.AvailableAmount = availableAmount;
            if (alternatives != null)
            {
                alternatives.Add((cost, hasRawCost));
            }
            else
            {
                costs.Add(cost);
            }
        }

        if (nearbyCountFailed)
        {
            IEnumerable<RepairMaterialCost> countedCosts = alternatives != null
                ? alternatives.Select(alternative => alternative.Cost)
                : costs;
            foreach (RepairMaterialCost cost in countedCosts)
            {
                cost.AvailableAmount = CountInventory(player, cost.SourceRequirement);
            }
        }

        if (alternatives is { Count: > 0 })
        {
            // Preserve the accepted alternative when checking the price after the debit.
            int selectedIndex = accepted?.Costs.Count == 1
                ? alternatives.FindIndex(a => a.Cost.ResourcePrefabName == accepted.Costs[0].ResourcePrefabName)
                : alternatives.FindIndex(a => a.Cost.IsAffordable);
            if (selectedIndex < 0)
            {
                selectedIndex = 0;
            }

            (RepairMaterialCost selectedCost, bool selectedHasRawCost) = alternatives[selectedIndex];
            selectedPlanHasRawCost = selectedHasRawCost;
            costs = selectedCost.RequiredAmount > 0
                ? new List<RepairMaterialCost> { selectedCost }
                : new List<RepairMaterialCost>();
        }

        return new RepairPreview(
            item,
            RepairPaymentKind.StationMaterials,
            costs,
            bucketPercent,
            useNearbyContainers && costs.Count > 0,
            selectedPlanHasRawCost,
            selectedPlanHasRawCost ? roundingContext?.Token ?? string.Empty : string.Empty,
            usesCraftFrom: useCraftFrom && costs.Count > 0);
    }

    private static int CountInventory(Player player, Piece.Requirement requirement)
    {
        string name = requirement.m_resItem.m_itemData.m_shared.m_name;
        return player.GetInventory().CountItems(name, -1, true);
    }

    private static bool IsExcludedRepairMaterial(
        ItemDrop.ItemData.ItemType itemType,
        string? prefabName)
    {
        return EquipmentTypeRules.IsEquipment(itemType)
               || itemType == ItemDrop.ItemData.ItemType.Trophy
               || _blacklistedMaterialPrefabs.IsMatch(prefabName);
    }

    private static bool HasBaseRecipeCost(IEnumerable<Piece.Requirement> requirements)
    {
        return requirements.Any(requirement =>
            requirement?.m_resItem != null
            && !requirement.m_upgraderResource
            && requirement.GetAmount(1) > 0);
    }

    private static long GetBaseRepairAmount(Piece.Requirement requirement, bool useFirstUpgradeAsBase)
    {
        long baseAmount = Math.Max(0L, requirement.GetAmount(1));
        if (baseAmount > 0 || !useFirstUpgradeAsBase)
        {
            return baseAmount;
        }

        // Upgrade-only recipes encode their first usable material amount at quality 2.
        return Math.Max(0L, requirement.GetAmount(2));
    }

    private static long GetQualityIncrementRecipeAmount(Piece.Requirement requirement, int quality)
    {
        return quality > 1
            ? Math.Max(0L, requirement.GetAmount(quality))
            : 0L;
    }

    private static double CalculateRawRepairAmount(
        long baseRecipeAmount,
        long qualityIncrementRecipeAmount,
        double baseMaterialPercent,
        double qualityIncrementMaterialPercent,
        double missingDurabilityPercent)
    {
        if (missingDurabilityPercent <= 0
            || ((baseRecipeAmount <= 0 || baseMaterialPercent <= 0d)
                && (qualityIncrementRecipeAmount <= 0 || qualityIncrementMaterialPercent <= 0d)))
        {
            return 0d;
        }

        double weightedPercentAmount = baseRecipeAmount * baseMaterialPercent
            + qualityIncrementRecipeAmount * qualityIncrementMaterialPercent;
        double scaledRepairAmount = weightedPercentAmount * missingDurabilityPercent / 10000d;
        if (!(scaledRepairAmount > 0d))
        {
            return 0d;
        }

        return scaledRepairAmount;
    }

    private static double GetChargeableDamagePercent(ItemDrop.ItemData item, int durabilityBucketPercent)
    {
        float maxDurability = item.GetMaxDurability();
        if (maxDurability <= 0f)
        {
            return 0d;
        }

        double damagePercent = Math.Max(0d, Math.Min(100d,
            (maxDurability - (double)item.m_durability) * 100d / maxDurability));
        float threshold = Mathf.Clamp(
            RepairRequiresMaterialsPlugin.FreeRepairDamageThresholdPercent.Value, 0f, 100f);
        if (damagePercent < threshold)
        {
            return 0d;
        }

        int bucketDamagePercent = 100 - durabilityBucketPercent;
        // Preserve existing paid costs. Only a lowered free threshold can expose
        // sub-10% damage, which must not silently remain free through bucket zero.
        return bucketDamagePercent > 0 ? bucketDamagePercent : damagePercent;
    }

    private static int GetDurabilityBucketPercent(ItemDrop.ItemData item)
    {
        float maxDurability = item.GetMaxDurability();
        if (maxDurability <= 0f)
        {
            return 0;
        }

        float durabilityPercent = Mathf.Clamp01(item.m_durability / maxDurability);
        int bucket = Mathf.CeilToInt(durabilityPercent * 10f);
        return Mathf.Clamp(bucket, 0, 10) * 10;
    }

    private static string ResolveItemDropPrefabName(ItemDrop itemDrop)
    {
        string dropPrefabName = itemDrop?.m_itemData?.m_dropPrefab != null
            ? itemDrop.m_itemData.m_dropPrefab.name
            : string.Empty;
        return CleanPrefabName(string.IsNullOrWhiteSpace(dropPrefabName) ? itemDrop?.name ?? string.Empty : dropPrefabName);
    }

    private static string CleanPrefabName(string value)
    {
        string result = value?.Trim() ?? string.Empty;
        const string cloneSuffix = "(Clone)";
        return result.EndsWith(cloneSuffix, StringComparison.OrdinalIgnoreCase)
            ? result.Substring(0, result.Length - cloneSuffix.Length).Trim()
            : result;
    }
}
