using ECommons.GameHelpers;
using ECommons.Logging;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SalvageCourier;

/// アカウントA側：登録キャラを順番に回ってトレードで送り出す
public unsafe class Sender
{
    enum St { Off, NextChar, Relog, CheckItems, GoMeetPlace, Announce, WaitPartner, Approach, RequestTrade, Offer, Lock, WaitClose, CharDone }

    St state = St.Off;
    DateTime stateSince;
    DateTime lastAction = DateTime.MinValue;
    int charIndex = -1;
    List<string> chars = [];
    int seq;
    bool relogRequested;
    bool tpRequested;
    bool moveRequested;
    int offerSlotIdx;
    List<Items.SlotRef> pending = [];
    int offerStep; // 0=open menu,1=select,2=numeric

    public string Status { get; private set; } = "停止中";
    public bool Running => state != St.Off;
    public bool IsError { get; private set; }
    public bool IsFinished { get; private set; }
    public int Index => charIndex;
    public int Count => chars.Count;
    public string CurrentChar => charIndex >= 0 && charIndex < chars.Count ? chars[charIndex] : "";
    public int TotalSent { get; private set; }

    public void Start(IEnumerable<string> list)
    {
        chars = list.Where(x => !string.IsNullOrWhiteSpace(x) && !Plugin.C.DisabledChars.Contains(x)).Select(x => x.Trim()).ToList();
        if (chars.Count == 0) { Status = "実行するキャラがありません"; return; }
        seq = (Link.ReadSender()?.Seq ?? 0);
        charIndex = -1;
        TotalSent = 0;
        IsError = IsFinished = false;
        Go(St.NextChar);
    }

    public void Stop(string why = "停止")
    {
        if (state == St.Off) return;
        PluginLog.Information($"[Sender] stop: {why}");
        Plugin.Vnav.Stop?.Invoke();
        Link.WriteSender(new() { Phase = SenderPhase.Aborted, Seq = seq });
        state = St.Off;
        Status = why;
    }

    void Fail(string why)
    {
        Stop(why);
        IsError = true;
    }

    void Go(St s)
    {
        PluginLog.Debug($"[Sender] {state} -> {s}");
        state = s;
        stateSince = DateTime.UtcNow;
        relogRequested = tpRequested = moveRequested = false;
    }

    TimeSpan InState => DateTime.UtcNow - stateSince;
    bool Throttle(int ms)
    {
        if ((DateTime.UtcNow - lastAction).TotalMilliseconds < ms) return false;
        lastAction = DateTime.UtcNow;
        return true;
    }
    bool Timeout(int sec, string what)
    {
        if (InState.TotalSeconds < sec) return false;
        Fail($"タイムアウト: {what}");
        return true;
    }

    public void Tick()
    {
        if (state == St.Off) return;
        try { TickInner(); }
        catch (Exception e)
        {
            PluginLog.Error(e.ToString());
            Fail($"エラー: {e.Message}");
        }
    }

    void TickInner()
    {
        var cfg = Plugin.C;
        switch (state)
        {
            case St.NextChar:
                charIndex++;
                if (charIndex >= chars.Count)
                {
                    Link.WriteSender(new() { Phase = SenderPhase.Finished, Seq = seq });
                    state = St.Off;
                    IsFinished = true;
                    Status = $"全キャラ完了 (送ったアイテム {TotalSent} 個)";
                    PluginLog.Information("[Sender] finished");
                    return;
                }
                Status = $"[{charIndex + 1}/{chars.Count}] {CurrentChar} へ切り替え";
                Go(St.Relog);
                break;

            case St.Relog:
                if (Player.Available && Player.NameWithWorld == CurrentChar)
                {
                    if (Game.Ready && InState.TotalSeconds > 0) Go(St.CheckItems);
                    return;
                }
                if (!relogRequested && Throttle(2000))
                {
                    if (Plugin.AutoRetainer.Relog == null) { Fail("AutoRetainer が見つかりません"); return; }
                    var ok = Plugin.AutoRetainer.Relog(CurrentChar);
                    PluginLog.Information($"[Sender] Relog({CurrentChar}) = {ok}");
                    if (!ok) { Fail($"Relog 失敗: {CurrentChar} (AutoRetainer にキャラ登録済みか確認)"); return; }
                    relogRequested = true;
                }
                Timeout(300, "キャラ切り替え");
                break;

            case St.CheckItems:
            {
                var n = Items.CountAll();
                Plugin.RememberCount(CurrentChar, n);
                if (n == 0)
                {
                    PluginLog.Information($"[Sender] {CurrentChar}: no items, skip");
                    Status = $"{CurrentChar}: 対象アイテムなし";
                    Go(St.NextChar);
                    return;
                }
                Status = $"{CurrentChar}: {n} 個 → リムサへ";
                Go(St.GoMeetPlace);
                break;
            }

            case St.GoMeetPlace:
                if (Game.InMeetPlace && Game.Ready) { Go(St.Announce); return; }
                if (Game.Ready && !Game.InMeetPlace && (!tpRequested || InState.TotalSeconds > 20) && Throttle(3000))
                {
                    Game.TeleportMeetPlace();
                    tpRequested = true;
                    stateSince = DateTime.UtcNow;
                }
                Timeout(90, "リムサへのテレポ");
                break;

            case St.Announce:
                seq++;
                Link.WriteSender(new()
                {
                    Phase = SenderPhase.Waiting,
                    Seq = seq,
                    Name = Player.Name,
                    HomeWorld = Player.HomeWorldName,
                    World = Player.CurrentWorldName,
                });
                Status = $"{CurrentChar}: {Player.CurrentWorldName} リムサで受け手待ち";
                Go(St.WaitPartner);
                break;

            case St.WaitPartner:
            {
                Game.WalkToMeetPoint(); // 受け手を待つ間に集合地点へ
                var r = Link.ReadReceiver();
                if (r != null && r.AckSeq == seq && r.Phase == ReceiverPhase.Error)
                {
                    Fail($"受け手エラー: {r.Message}");
                    return;
                }
                if (r != null && r.AckSeq == seq && r.Phase == ReceiverPhase.Arrived)
                {
                    var pc = Game.FindPlayer(r.Name, r.HomeWorld);
                    if (pc != null) { Go(St.Approach); return; }
                }
                Timeout(cfg.PartnerWaitTimeoutSec, "受け手の到着");
                break;
            }

            case St.Approach:
            {
                var r = Link.ReadReceiver();
                var pc = r == null ? null : Game.FindPlayer(r.Name, r.HomeWorld);
                if (pc == null) { if (InState.TotalSeconds > 30) Fail("受け手が見つからない"); return; }
                var dist = Game.DistanceTo(pc);
                if (dist <= cfg.TradeDistance)
                {
                    Plugin.Vnav.Stop?.Invoke();
                    if (Game.Ready) Go(St.RequestTrade);
                    return;
                }
                if (!moveRequested && Throttle(1000))
                {
                    if (Plugin.Vnav.PathfindAndMoveCloseTo == null) { Fail($"受け手が遠い({dist:F1}m)が vnavmesh が無い"); return; }
                    Plugin.Vnav.PathfindAndMoveCloseTo(pc.Position, false, cfg.TradeDistance - 1f);
                    moveRequested = true;
                }
                else if (moveRequested && Plugin.Vnav.PathfindInProgress?.Invoke() == false && Plugin.Vnav.IsRunning?.Invoke() == false && Throttle(3000))
                {
                    moveRequested = false; // 再試行
                }
                Timeout(60, "受け手への接近");
                break;
            }

            case St.RequestTrade:
            {
                if (Game.TradeOpen && Game.TryGetTradeAddon(out _))
                {
                    pending = Items.FindSlots();
                    if (pending.Count == 0) { Go(St.Lock); return; }
                    offerSlotIdx = 0;
                    offerStep = 0;
                    Go(St.Offer);
                    return;
                }
                var r = Link.ReadReceiver();
                var pc = r == null ? null : Game.FindPlayer(r.Name, r.HomeWorld);
                if (pc == null) { Go(St.Approach); return; }
                if (!Game.TradeOpen && Game.Ready && Throttle(cfg.TradeRequestIntervalMs))
                    Game.RequestTrade(pc);
                Timeout(60, "トレード開始");
                break;
            }

            case St.Offer:
                if (!Game.TradeOpen) { Go(St.RequestTrade); return; }
                if (Game.MyOfferedCount() >= 5 || offerSlotIdx >= pending.Count)
                {
                    Go(St.Lock);
                    return;
                }
                TickOffer();
                Timeout(60, "アイテムをトレード枠に入れる");
                break;

            case St.Lock:
                if (!Game.TradeOpen) { Go(St.WaitClose); return; }
                Game.ConfirmTradeYesno();
                if (!Game.SelfLocked && Throttle(1500)) Game.ClickTradeButton();
                Timeout(90, "トレード確定");
                break;

            case St.WaitClose:
                if (Game.TradeOpen) return;
                if (!Game.Ready) return;
                if (InState.TotalSeconds < 1.5) return; // インベントリ反映待ち
                {
                    var left = Items.CountAll();
                    if (left > 0)
                    {
                        Status = $"{CurrentChar}: 残り {left} 個";
                        Go(St.RequestTrade);
                    }
                    else { Plugin.RememberCount(CurrentChar, 0); Go(St.CharDone); }
                }
                break;

            case St.CharDone:
                Link.WriteSender(new()
                {
                    Phase = SenderPhase.Done,
                    Seq = seq,
                    Name = Player.Name,
                    HomeWorld = Player.HomeWorldName,
                    World = Player.CurrentWorldName,
                });
                PluginLog.Information($"[Sender] {CurrentChar} done");
                Go(St.NextChar);
                break;
        }
    }

    void TickOffer()
    {
        var cfg = Plugin.C;
        var s = pending[offerSlotIdx];
        switch (offerStep)
        {
            case 0: // コンテキストメニューを開く
                if (Game.TryGetInputNumeric(out _)) { offerStep = 2; return; }
                if (!Throttle(cfg.UiDelayMs)) return;
                Game.CloseContextMenu();
                if (Game.OpenContextForSlot(s.Type, s.Slot)) offerStep = 1;
                break;
            case 1: // 「トレードに出す」
                if (!Throttle(cfg.UiDelayMs)) return;
                if (Game.SelectTradeInContextMenu())
                {
                    offerStep = s.Quantity > 1 ? 2 : 3;
                }
                else if ((DateTime.UtcNow - lastAction).TotalSeconds > 3)
                {
                    offerStep = 0;
                }
                break;
            case 2: // 個数入力
                if (!Throttle(cfg.UiDelayMs)) return;
                if (Game.InputNumericMax()) offerStep = 3;
                break;
            case 3: // 次のスロットへ
                if (!Throttle(cfg.UiDelayMs)) return;
                TotalSent += s.Quantity;
                offerSlotIdx++;
                offerStep = 0;
                break;
        }
    }
}
