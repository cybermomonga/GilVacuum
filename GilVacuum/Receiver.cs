using ECommons.GameHelpers;
using ECommons.Logging;
using System;

namespace GilVacuum;

/// アカウントB側：送り手のいるワールドの集合都市へ移動し、送り手からのトレードだけを自動で受ける
public class Receiver
{
    enum St { Off, Listen, Travel, GoMeetPlace, WalkToPoint, Arrived, ReturnHome }

    St state = St.Off;
    DateTime stateSince;
    DateTime lastAction = DateTime.MinValue;
    DateTime lastPoll = DateTime.MinValue;
    SenderState target;
    int handledSeq;
    bool travelRequested;
    bool tpRequested;
    int returnedForSeq = -1;

    public string Status { get; private set; } = "停止中";
    public bool Running => state != St.Off;
    public bool IsError { get; private set; }
    public bool IsWaiting => state == St.Listen;
    public bool IsTraveling => state is St.Travel or St.GoMeetPlace or St.WalkToPoint or St.ReturnHome;
    public bool IsArrived => state == St.Arrived;
    public string TargetLabel => target == null ? "" : $"{target.Name}@{target.HomeWorld}";
    public string TargetWorld => target?.World ?? "";

    public void Start()
    {
        handledSeq = Link.ReadSender()?.Seq ?? 0;
        // 既に待っている送り手がいれば拾う
        var s = Link.ReadSender();
        if (s != null && s.Phase == SenderPhase.Waiting) handledSeq = s.Seq - 1;
        WriteState(ReceiverPhase.Idle, 0);
        IsError = false;
        Go(St.Listen);
        Status = "送り手待ち";
    }

    public void Stop(string why = "停止")
    {
        if (state == St.Off) return;
        PluginLog.Information($"[Receiver] stop: {why}");
        state = St.Off;
        Status = why;
        WriteState(ReceiverPhase.Idle, handledSeq);
    }

    void Go(St s)
    {
        PluginLog.Debug($"[Receiver] {state} -> {s}");
        state = s;
        stateSince = DateTime.UtcNow;
        travelRequested = tpRequested = false;
    }

    TimeSpan InState => DateTime.UtcNow - stateSince;
    bool Throttle(int ms)
    {
        if ((DateTime.UtcNow - lastAction).TotalMilliseconds < ms) return false;
        lastAction = DateTime.UtcNow;
        return true;
    }

    void WriteState(ReceiverPhase p, int ack, string msg = "")
    {
        Link.WriteReceiver(new()
        {
            Phase = p,
            AckSeq = ack,
            Name = Player.Available ? Player.Name : "",
            HomeWorld = Player.Available ? Player.HomeWorldName : "",
            Message = msg,
            Gil = Player.Available ? Game.Gil : 0,
        });
    }

    void Fail(string msg)
    {
        PluginLog.Error($"[Receiver] {msg}");
        WriteState(ReceiverPhase.Error, target?.Seq ?? 0, msg);
        state = St.Off;
        IsError = true;
        Status = $"エラー: {msg}";
    }

    public void Tick()
    {
        if (state == St.Off) return;
        try { TickInner(); }
        catch (Exception e)
        {
            PluginLog.Error(e.ToString());
            Fail(e.Message);
        }
    }

    void TickInner()
    {
        var cfg = Plugin.C;

        // トレード処理は状態に関係なく、期待した相手のときだけ行う
        HandleTrade();

        SenderState s = null;
        if ((DateTime.UtcNow - lastPoll).TotalMilliseconds > 500)
        {
            lastPoll = DateTime.UtcNow;
            s = Link.ReadSender();
        }

        switch (state)
        {
            case St.Listen:
                if (s == null) return;
                if (s.Phase == SenderPhase.Waiting && s.Seq > handledSeq)
                {
                    target = s;
                    handledSeq = s.Seq;
                    PluginLog.Information($"[Receiver] target {s.Name}@{s.HomeWorld} on {s.World} (seq {s.Seq})");
                    Status = $"{s.Name} のいる {s.World} へ移動";
                    WriteState(ReceiverPhase.Traveling, s.Seq);
                    Go(St.Travel);
                }
                else if (s.Phase == SenderPhase.Finished && cfg.ReturnHomeWhenFinished && Player.Available && !Player.IsInHomeWorld && s.Seq == handledSeq && handledSeq > 0 && returnedForSeq != s.Seq)
                {
                    returnedForSeq = s.Seq;
                    Status = "完了：ホームへ帰還";
                    Go(St.ReturnHome);
                }
                break;

            case St.Travel:
                if (s != null && s.Seq == target.Seq && s.Phase is SenderPhase.Aborted) { Go(St.Listen); Status = "送り手が中断"; return; }
                if (Player.Available && Player.CurrentWorldName == target.World)
                {
                    if (Game.Ready && Plugin.Lifestream.IsBusy?.Invoke() != true) Go(St.GoMeetPlace);
                    return;
                }
                if (Plugin.Lifestream.IsBusy?.Invoke() == true) return;
                if (!Game.Ready) return;
                if ((!travelRequested || InState.TotalSeconds > 120) && Throttle(3000))
                {
                    if (Plugin.Lifestream.TPAndChangeWorld == null) { Fail("Lifestream が見つかりません"); return; }
                    var sameDc = Plugin.Lifestream.CanVisitSameDC?.Invoke(target.World) == true;
                    var crossDc = !sameDc && Plugin.Lifestream.CanVisitCrossDC?.Invoke(target.World) == true;
                    if (!sameDc && !crossDc) { Fail($"{target.World} へ移動できません"); return; }
                    PluginLog.Information($"[Receiver] TPAndChangeWorld {target.World} dc={crossDc}");
                    Plugin.Lifestream.TPAndChangeWorld(target.World, crossDc, null, true, (int)Game.MeetAetheryte, false, false);
                    travelRequested = true;
                    stateSince = DateTime.UtcNow;
                }
                if (InState.TotalSeconds > 900) Fail("ワールド移動タイムアウト");
                break;

            case St.GoMeetPlace:
                if (Game.InMeetPlace && Game.Ready)
                {
                    Go(St.WalkToPoint);
                    return;
                }
                if (Game.Ready && !Game.InMeetPlace && (!tpRequested || InState.TotalSeconds > 20) && Throttle(3000))
                {
                    Game.TeleportMeetPlace();
                    tpRequested = true;
                    stateSince = DateTime.UtcNow;
                }
                if (InState.TotalSeconds > 90) Fail($"{Game.MeetCity.Name}へのテレポ失敗");
                break;

            case St.WalkToPoint:
                // 集合地点に着いたら(または30秒で諦めて)到着を通知。送り手側でも接近するので失敗しても続行できる
                if ((Game.WalkToMeetPoint() && Game.Ready) || InState.TotalSeconds > 30)
                {
                    Plugin.Vnav.Stop?.Invoke();
                    WriteState(ReceiverPhase.Arrived, target.Seq);
                    Status = $"{target.World} {Game.MeetCity.Name}到着、{target.Name} からのトレード待ち";
                    Go(St.Arrived);
                }
                break;

            case St.Arrived:
                if (!Game.TradeOpen && Throttle(2000)) WriteState(ReceiverPhase.Arrived, target.Seq); // 所持ギルを更新
                if (s == null || s.Seq != target.Seq) { if (s != null && s.Seq > target.Seq) Go(St.Listen); return; }
                if (s.Phase is SenderPhase.Done or SenderPhase.Aborted or SenderPhase.Finished)
                {
                    PluginLog.Information($"[Receiver] seq {target.Seq} {s.Phase}");
                    Status = $"{target.Name} 完了、次の送り手待ち";
                    Go(St.Listen);
                }
                break;

            case St.ReturnHome:
                if (Player.Available && Player.IsInHomeWorld && Game.Ready) { Status = "完了 (ホーム帰還済み)"; Go(St.Listen); return; }
                if (Plugin.Lifestream.IsBusy?.Invoke() == true || !Game.Ready) return;
                if ((!travelRequested || InState.TotalSeconds > 120) && Throttle(3000))
                {
                    var home = Player.HomeWorldName;
                    var crossDc = !Player.IsInHomeDC;
                    Plugin.Lifestream.TPAndChangeWorld?.Invoke(home, crossDc, null, true, null, false, false);
                    travelRequested = true;
                    stateSince = DateTime.UtcNow;
                }
                break;
        }
    }

    void HandleTrade()
    {
        if (!Game.TradeOpen || target == null) return;
        var partner = Game.TradePartner;
        if (partner == null) return;
        if (partner.Name.ToString() != target.Name || partner.HomeWorld.ValueNullable?.Name.ToString() != target.HomeWorld)
            return; // 知らない相手には何もしない

        if (Game.ConfirmTradeYesno()) return;
        // 送り手が準備完了したらこちらも準備完了
        if (Game.PartnerLocked && !Game.SelfLocked && Throttle(1000))
            Game.ClickTradeButton();
    }
}
