using FFXIVClientStructs.FFXIV.Client.Game;
using System.Collections.Generic;

namespace SalvageCourier;

public static unsafe class Items
{
    /// 沈没船の指輪/腕輪/耳飾り/首飾り と 高級版 (22500-22507)
    public static readonly uint[] TargetIds = [22500, 22501, 22502, 22503, 22504, 22505, 22506, 22507];

    public static readonly InventoryType[] Bags =
    [
        InventoryType.Inventory1, InventoryType.Inventory2,
        InventoryType.Inventory3, InventoryType.Inventory4,
    ];

    public static int CountAll()
    {
        var im = InventoryManager.Instance();
        var total = 0;
        foreach (var id in TargetIds) total += im->GetInventoryItemCount(id);
        return total;
    }

    public record struct SlotRef(InventoryType Type, int Slot, uint ItemId, int Quantity);

    /// 鞄の中の対象アイテムのスロット一覧
    public static List<SlotRef> FindSlots()
    {
        var ret = new List<SlotRef>();
        var im = InventoryManager.Instance();
        var targets = new HashSet<uint>(TargetIds);
        foreach (var type in Bags)
        {
            var cont = im->GetInventoryContainer(type);
            if (cont == null) continue;
            for (var i = 0; i < cont->Size; i++)
            {
                var slot = cont->GetInventorySlot(i);
                if (slot == null) continue;
                var id = slot->GetItemId();
                if (id != 0 && targets.Contains(id))
                    ret.Add(new(type, i, id, (int)slot->GetQuantity()));
            }
        }
        return ret;
    }
}
