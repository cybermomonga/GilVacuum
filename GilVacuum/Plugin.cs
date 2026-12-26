using Dalamud.Bindings.ImGui;
using Dalamud.Plugin;
using ECommons;
using ECommons.Configuration;
using ECommons.GameHelpers;
using ECommons.ImGuiMethods;
using ECommons.SimpleGui;
using System;
using System.Linq;

namespace GilVacuum;

public sealed class Plugin : IDalamudPlugin
{
    public static Plugin P;
    public static Config C;
    public static LifestreamIpc Lifestream;
    public static AutoRetainerIpc AutoRetainer;
    public static VnavIpc Vnav;

    public Sender Sender = new();
    public Receiver Receiver = new();
    public MainWindow Window;

    public Plugin(IDalamudPluginInterface pi)
    {
        P = this;
        var migrated = MigrateFromOldName(pi); // ECommons の初期化前 (設定読み込み前) に行う
        ECommonsMain.Init(pi, this);
        if (migrated != null) ECommons.Logging.PluginLog.Information($"[GilVacuum] config migration: {migrated}");
        C = EzConfig.Init<Config>();
        if (C.MeetPoints.Count == 0 && (C.MeetX != 0 || C.MeetY != 0 || C.MeetZ != 0))
        {
            C.MeetPoints[0] = [C.MeetX, C.MeetY, C.MeetZ]; // リムサ固定時代の集合地点を引き継ぐ
            EzConfig.Save();
        }
        Lifestream = new();
        AutoRetainer = new();
        Vnav = new();
        Window = EzConfigGui.Init(new MainWindow());
        EzCmd.Add("/gilvac", OnCommand, "ウィンドウを開く / start sender | start receiver | stop");
        TradeLog.Init();
        Svc.Framework.Update += OnUpdate;
    }

    /// 旧名 SalvageCourier の設定があれば引き継ぐ (連絡用ファイルは引き継がない)
    static string MigrateFromOldName(IDalamudPluginInterface pi)
    {
        try
        {
            var dir = pi.ConfigDirectory;
            var oldDir = new System.IO.DirectoryInfo(System.IO.Path.Combine(dir.Parent!.FullName, "SalvageCourier"));
            var oldCfg = System.IO.Path.Combine(oldDir.FullName, "DefaultConfig.json");
            var newCfg = System.IO.Path.Combine(dir.FullName, "DefaultConfig.json");
            if (!System.IO.File.Exists(oldCfg) || System.IO.File.Exists(newCfg)) return null;
            dir.Create();
            System.IO.File.Copy(oldCfg, newCfg);
            return "copied from SalvageCourier";
        }
        catch (Exception e) { return $"failed: {e.Message}"; }
    }

    public void Dispose()
    {
        Svc.Framework.Update -= OnUpdate;
        TradeLog.Dispose();
        Sender.Stop("プラグイン終了");
        Receiver.Stop("プラグイン終了");
        ECommonsMain.Dispose();
        P = null;
    }

    void OnCommand(string cmd, string args)
    {
        switch (args.Trim().ToLowerInvariant())
        {
            case "start sender": Sender.Start(C.SenderChars); break;
            case "start receiver": Receiver.Start(); break;
            case "stop": Sender.Stop(); Receiver.Stop(); break;
            default: EzConfigGui.Window.IsOpen ^= true; break;
        }
    }

    DateTime cfgStamp = DateTime.MinValue;
    DateTime cfgCheck = DateTime.MinValue;
    /// A/B 2クライアントで同じ設定ファイルを共有しているので、他方が保存したら読み直す
    void SyncConfig()
    {
        if ((DateTime.UtcNow - cfgCheck).TotalSeconds < 1) return;
        cfgCheck = DateTime.UtcNow;
        try
        {
            var path = EzConfig.DefaultConfigurationFileName;
            if (!System.IO.File.Exists(path)) return;
            var t = System.IO.File.GetLastWriteTimeUtc(path);
            if (t == cfgStamp) return;
            if (cfgStamp != DateTime.MinValue)
                C = EzConfig.Set(EzConfig.LoadConfiguration<Config>(path, false));
            cfgStamp = t;
        }
        catch (Exception e) { ECommons.Logging.PluginLog.Warning($"config reload: {e.Message}"); }
    }

    /// キャラごとの所持数を記録 (変化した時だけ保存)
    public static void RememberCount(string nameWithWorld, int n)
    {
        if (string.IsNullOrEmpty(nameWithWorld)) return;
        if (C.LastCounts.TryGetValue(nameWithWorld, out var old) && old == n) return;
        C.LastCounts[nameWithWorld] = n;
        EzConfig.Save();
    }

    public static void RememberGil(string nameWithWorld, long gil)
    {
        if (string.IsNullOrEmpty(nameWithWorld)) return;
        if (C.LastGil.TryGetValue(nameWithWorld, out var old) && old == gil) return;
        C.LastGil[nameWithWorld] = gil;
        EzConfig.Save();
    }

    DateTime countCheck = DateTime.MinValue;

    void OnUpdate(object _)
    {
        SyncConfig();
        // ログイン中のキャラが巡回リストにいれば所持数を更新
        if ((DateTime.UtcNow - countCheck).TotalSeconds > 3 && Player.Available && !Svc.Condition[Dalamud.Game.ClientState.Conditions.ConditionFlag.TradeOpen])
        {
            countCheck = DateTime.UtcNow;
            var me = Player.NameWithWorld;
            if (C.SenderChars.Contains(me)) { RememberCount(me, Items.CountAll()); RememberGil(me, Game.Gil); }
        }
        Sender.Tick();
        Receiver.Tick();
    }
}
