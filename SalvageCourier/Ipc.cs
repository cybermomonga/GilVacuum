using ECommons.EzIpcManager;
using System;
using System.Numerics;

namespace SalvageCourier;

public class LifestreamIpc
{
    public LifestreamIpc() => EzIPC.Init(this, "Lifestream", SafeWrapper.AnyException);

    [EzIPC] public Func<bool> IsBusy;
    [EzIPC] public Action Abort;
    [EzIPC] public Func<string, bool> CanVisitSameDC;
    [EzIPC] public Func<string, bool> CanVisitCrossDC;
    /// (world, isDcTransfer, secondaryTeleport, noSecondaryTeleport, gateway, doNotify, returnToGateway)
    [EzIPC] public Action<string, bool, string, bool, int?, bool?, bool?> TPAndChangeWorld;
    /// FCハウスへ (Lifestream の設定に従って入口まで移動/入室)
    [EzIPC] public Func<bool> TeleportToFC;
}

public class AutoRetainerIpc
{
    public AutoRetainerIpc() => EzIPC.Init(this, "AutoRetainer.PluginState", SafeWrapper.AnyException);

    [EzIPC] public Func<bool> IsBusy;
    [EzIPC] public Func<bool> CanAutoLogin;
    /// "Name@HomeWorld"
    [EzIPC] public Func<string, bool> Relog;
    [EzIPC] public Func<bool> GetMultiModeStatus;
}

public class VnavIpc
{
    public VnavIpc() => EzIPC.Init(this, "vnavmesh", SafeWrapper.AnyException);

    [EzIPC("Nav.IsReady")] public Func<bool> IsReady;
    [EzIPC("SimpleMove.PathfindAndMoveCloseTo")] public Func<Vector3, bool, float, bool> PathfindAndMoveCloseTo;
    [EzIPC("SimpleMove.PathfindInProgress")] public Func<bool> PathfindInProgress;
    [EzIPC("Path.IsRunning")] public Func<bool> IsRunning;
    [EzIPC("Path.Stop")] public Action Stop;
}
