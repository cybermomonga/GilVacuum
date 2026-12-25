using Dalamud.Bindings.ImGui;
using Dalamud.Plugin;
using ECommons;
using ECommons.Configuration;
using ECommons.GameHelpers;
using ECommons.ImGuiMethods;
using ECommons.SimpleGui;
using System;
using System.Linq;

namespace SalvageCourier;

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
        ECommonsMain.Init(pi, this);
        C = EzConfig.Init<Config>();
        Lifestream = new();
        AutoRetainer = new();
        Vnav = new();
        Window = EzConfigGui.Init(new MainWindow());
        EzCmd.Add("/salvage", OnCommand, "ウィンドウを開く / start sender | start receiver | stop");
        Svc.Framework.Update += OnUpdate;
    }

    public void Dispose()
    {
        Svc.Framework.Update -= OnUpdate;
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
