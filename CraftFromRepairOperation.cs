using System;

namespace RepairRequiresMaterials;

internal static partial class RepairService
{
    private sealed class PendingRepair
    {
        internal Action? Start;
        internal Func<bool> ContextAlive = null!;
        internal IDisposable? Handle;
        internal Action<bool> Complete = null!;
        internal bool? Result;
    }

    private static PendingRepair? _pending;
    private static int _generation;

    private static bool NeedsDeferredPayment(RepairPreview preview) =>
        preview.PaymentKind == RepairPaymentKind.PovUnique
        || preview.UsesCraftFrom && preview.PaymentKind == RepairPaymentKind.StationMaterials && preview.Costs.Count > 0;

    private static void QueueRepair(Player player, RepairPreview preview, bool manual, Action<bool> completed)
    {
        var item = preview.Item;
        var station = player.GetCurrentCraftingStation();
        float initial = item.m_durability, maximum = item.GetMaxDurability();
        int quality = item.m_quality;
        var pending = new PendingRepair { Complete = completed };
        _pending = pending;

        pending.ContextAlive = () => player != null && player == Player.m_localPlayer && !player.IsDead()
            && !player.IsTeleporting() && station != null && player.GetCurrentCraftingStation() == station;
        bool Valid() => ReferenceEquals(_pending, pending) && pending.ContextAlive()
            && item.m_durability == initial && item.GetMaxDurability() == maximum && item.m_quality == quality
            && (!manual || RepairSelectionState.IsSelected(player, item))
            && RepairCostSystem.TryGetRepairPreview(player, item, out var current, preview)
            && current != null && preview.HasSamePaymentPlan(current);

        // Leave the native RepairOneItem prefix/postfix pair before mutating durability.
        // PoV's postfix charges uniques whose durability increased inside that call.
        pending.Start = () =>
        {
            if (!Valid()) { pending.Result = false; return; }
            if (preview.PaymentKind == RepairPaymentKind.PovUnique)
            {
                if (!CraftFromRepairIntegration.RequestUnique(player, item, Valid, success =>
                {
                    pending.Result = success;
                    if (success)
                    {
                        MarkInventoryDirty(player.GetInventory());
                        NotifyRepairCompleted(player, preview, station);
                    }
                })) pending.Result = false;
                return;
            }

            bool changed = false;
            pending.Handle = CraftFromRepairIntegration.Request(player, preview, Valid, (_, receipt) =>
            {
                if (!Valid()) return;
                item.m_durability = maximum;
                changed = true;
                receipt();
                CompleteItem(player, preview, 1f - initial / maximum);
                NotifyRepairCompleted(player, preview, station);
            }, _ =>
            {
                if (changed) item.m_durability = initial;
            }, (count, _) => pending.Result = count == 1);
        };
    }

    internal static void UpdatePendingRepair()
    {
        var pending = _pending;
        if (pending == null) return;
        try
        {
            if (!pending.Result.HasValue && !pending.ContextAlive())
            {
                CancelPendingRepair();
                return;
            }
            var start = pending.Start;
            pending.Start = null;
            start?.Invoke();
        }
        catch (Exception ex)
        {
            pending.Result = false;
            RepairRequiresMaterialsPlugin.Log.LogWarning($"CraftFrom repair interrupted: {ex.GetBaseException().Message}");
        }
        if (ReferenceEquals(_pending, pending) && pending.Result is bool success)
        {
            _pending = null;
            pending.Complete(success);
        }
    }

    internal static void CancelPendingRepair()
    {
        _generation++;
        var pending = _pending;
        if (pending == null) return;
        _pending = null;
        try { pending.Handle?.Dispose(); }
        finally { FinishRepairOperation(); }
    }
}
