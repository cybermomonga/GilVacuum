using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using ECommons.Automation;
using ECommons.Automation.UIInput;
using ECommons.GameHelpers;
using ECommons.Logging;
using ECommons.UIHelpers.AddonMasterImplementations;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;
using System;
using System.Linq;
using static ECommons.GenericHelpers;

namespace GilVacuum;

public static unsafe class Game
{
    /// 集合場所の候補。エーテライトID は Lifestream の WorldChangeAetheryte と同じ値
    public record City(string Name, string Place, uint Aetheryte, ushort Territory);
    public static readonly City[] Cities =
    [
        new("リムサ・ロミンサ", "リムサ・ロミンサ：下甲板層", 8, 129),
        new("グリダニア", "グリダニア：新市街", 2, 132),
        new("ウルダハ", "ウルダハ：ナル回廊", 9, 130),
    ];
    public static City MeetCity => Cities[Math.Clamp(Plugin.C.MeetCity, 0, Cities.Length - 1)];
    public static uint MeetAetheryte => MeetCity.Aetheryte;
    public static ushort MeetTerritory => MeetCity.Territory;

    public static bool InMeetPlace => Svc.ClientState.TerritoryType == MeetTerritory;

    /// 操作可能で、移動中/詠唱中/ロード中/会話中ではない
    public static bool Ready =>
        Player.Available && Player.Interactable
        && !Svc.Condition[ConditionFlag.BetweenAreas] && !Svc.Condition[ConditionFlag.BetweenAreas51]
        && !Svc.Condition[ConditionFlag.Casting] && !Svc.Condition[ConditionFlag.OccupiedInQuestEvent]
        && !Svc.Condition[ConditionFlag.Occupied33] && !Svc.Condition[ConditionFlag.OccupiedInCutSceneEvent]
        && !Player.IsAnimationLocked;

    public static bool HasMeetPoint => Plugin.C.MeetPoints.TryGetValue(Plugin.C.MeetCity, out var p) && p is { Length: 3 };
    public static System.Numerics.Vector3 MeetPoint =>
        Plugin.C.MeetPoints.TryGetValue(Plugin.C.MeetCity, out var p) && p is { Length: 3 } ? new(p[0], p[1], p[2]) : Player.Position;
    public static float DistanceToMeetPoint => System.Numerics.Vector3.Distance(Player.Position, MeetPoint);
    public static bool AtMeetPoint => !Plugin.C.UseMeetPoint || !HasMeetPoint || !InMeetPlace || DistanceToMeetPoint <= 1.0f;

    static System.DateTime lastMeetMove = System.DateTime.MinValue;
    /// 集合地点へ歩く (必要なら)。到着済みなら true
    public static bool WalkToMeetPoint()
    {
        if (AtMeetPoint) return true;
        var v = Plugin.Vnav;
        if (v.PathfindAndMoveCloseTo == null || v.IsReady?.Invoke() != true) return false;
        var busy = v.PathfindInProgress?.Invoke() == true || v.IsRunning?.Invoke() == true;
        if (!busy && Ready && (System.DateTime.UtcNow - lastMeetMove).TotalSeconds > 3)
        {
            lastMeetMove = System.DateTime.UtcNow;
            PluginLog.Information($"[Game] Walk to meet point ({DistanceToMeetPoint:F1}m)");
            v.PathfindAndMoveCloseTo(MeetPoint, false, 0.5f);
        }
        return false;
    }

    public static bool TradeOpen => Svc.Condition[ConditionFlag.TradeOpen];

    public static void TeleportMeetPlace()
    {
        PluginLog.Information($"[Game] Teleport to {MeetCity.Name}");
        Telepo.Instance()->Teleport(MeetAetheryte, 0);
    }

    public static IPlayerCharacter FindPlayer(string name, string homeWorld) =>
        Svc.Objects.OfType<IPlayerCharacter>().FirstOrDefault(x =>
            x.Name.ToString() == name && x.HomeWorld.ValueNullable?.Name.ToString() == homeWorld);

    public static float DistanceTo(IPlayerCharacter pc) => System.Numerics.Vector3.Distance(Player.Position, pc.Position);

    public static void RequestTrade(IPlayerCharacter pc)
    {
        PluginLog.Information($"[Game] Trade request -> {pc.Name}");
        Svc.Targets.Target = pc;
        Chat.SendMessage("/trade");
    }

    // ---------------- Trade window ----------------

    static string TradeConfirmText => Svc.Data.GetExcelSheet<Addon>().GetRow(102223).Text.ToString();

    public static bool TryGetTradeAddon(out AtkUnitBase* addon) =>
        TryGetAddonByName("Trade", out addon) && IsAddonReady(addon);

    /// 自分側のトレード枠に入っているアイテム数
    public static int MyOfferedCount()
    {
        var c = InventoryManager.Instance()->GetInventoryContainer(InventoryType.HandIn);
        if (c == null) return 0;
        var n = 0;
        for (var i = 0; i < 5 && i < c->Size; i++)
            if (c->GetInventorySlot(i)->GetItemId() != 0) n++;
        return n;
    }

    public static bool SelfLocked => ECommons.GameHelpers.TradeDetectionManager.SelfReadyForTrade;
    public static bool PartnerLocked => ECommons.GameHelpers.TradeDetectionManager.PartnerReadyForTrade;
    public static IPlayerCharacter TradePartner => ECommons.GameHelpers.TradeDetectionManager.GetTradePartner();

    /// 「トレード」(準備完了)ボタンを押す
    public static bool ClickTradeButton()
    {
        if (!TryGetTradeAddon(out var addon)) return false;
        if (addon->UldManager.NodeListCount <= 3) return false;
        var node = addon->UldManager.NodeList[3];
        if (node == null) return false;
        var btn = (AtkComponentButton*)node->GetComponent();
        if (btn == null || !btn->IsEnabled) return false;
        PluginLog.Information("[Game] Click trade button");
        btn->ClickAddonButton(addon);
        return true;
    }

    /// トレード確定の Yes/No に Yes。押したら true
    static System.DateTime lastYes = System.DateTime.MinValue;
    public static bool ConfirmTradeYesno()
    {
        if ((System.DateTime.UtcNow - lastYes).TotalMilliseconds < 1000) return false;
        var want = TradeConfirmText;
        for (var i = 1; i < 10; i++)
        {
            var ptr = (AtkUnitBase*)Svc.GameGui.GetAddonByName("SelectYesno", i).Address;
            if (ptr == null) continue;
            if (!IsAddonReady(ptr)) continue;
            var m = new AddonMaster.SelectYesno(ptr);
            if (m.Text == want)
            {
                PluginLog.Information("[Game] Confirm trade (Yes)");
                m.Yes();
                lastYes = System.DateTime.UtcNow;
                return true;
            }
        }
        return false;
    }

    // ---------------- Gil ----------------

    public const int MaxGilPerTrade = 1_000_000;
    public const long MaxGil = 999_999_999;

    public static long Gil => InventoryManager.Instance()->GetGil();

    /// トレード画面のギル入力欄を開く
    public static bool OpenGilInput()
    {
        if (!TryGetTradeAddon(out var addon)) return false;
        PluginLog.Information("[Game] Open gil input");
        Callback.Fire(addon, true, 2, Callback.ZeroAtkValue);
        return true;
    }

    /// 個数入力に指定値を入れて確定
    public static bool InputNumericValue(int value)
    {
        if (!TryGetInputNumeric(out var addon)) return false;
        PluginLog.Information($"[Game] InputNumeric {value}");
        Callback.Fire(addon, true, value);
        return true;
    }

    // ---------------- Offering items ----------------

    static uint OpenInventoryAddonId()
    {
        foreach (var name in new[] { "InventoryExpansion", "InventoryLarge", "Inventory" })
        {
            if (TryGetAddonByName<AtkUnitBase>(name, out var a) && a->IsVisible) return a->Id;
        }
        return 0;
    }

    /// アイテムスロットのコンテキストメニューを開く (トレード中は「トレードに出す」がある)
    public static bool OpenContextForSlot(InventoryType type, int slot)
    {
        var addonId = OpenInventoryAddonId();
        if (addonId == 0)
        {
            PluginLog.Warning("[Game] No inventory window open");
            return false;
        }
        AgentInventoryContext.Instance()->OpenForItemSlot(type, slot, 0, addonId);
        return true;
    }

    public static bool TryGetContextMenu(out AtkUnitBase* addon) =>
        TryGetAddonByName("ContextMenu", out addon) && IsAddonReady(addon) && addon->IsVisible;

    /// 開いているコンテキストメニューの「トレード」系項目を選ぶ
    public static bool SelectTradeInContextMenu()
    {
        if (!TryGetContextMenu(out var addon)) return false;
        var m = new AddonMaster.ContextMenu(addon);
        var entries = m.Entries;
        foreach (var e in entries)
        {
            var t = e.Text;
            if (t.Contains("トレード") || t.Contains("Trade", System.StringComparison.OrdinalIgnoreCase))
            {
                PluginLog.Information($"[Game] Context menu select '{t}'");
                return e.Select();
            }
        }
        PluginLog.Warning($"[Game] Trade entry not found in context menu: {string.Join(" / ", entries.Select(x => x.Text))}");
        return false;
    }

    public static void CloseContextMenu()
    {
        if (TryGetContextMenu(out var addon)) addon->Close(true);
    }

    public static bool TryGetInputNumeric(out AtkUnitBase* addon) =>
        TryGetAddonByName("InputNumeric", out addon) && IsAddonReady(addon);

    /// 個数入力に最大数を入れて OK
    public static bool InputNumericMax()
    {
        if (!TryGetInputNumeric(out var addon)) return false;
        var m = new AddonMaster.InputNumeric(addon);
        PluginLog.Information($"[Game] InputNumeric {m.Max}");
        m.Ok((int)m.Max);
        return true;
    }
}
