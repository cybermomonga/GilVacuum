using ECommons.Logging;
using Newtonsoft.Json;
using System;
using System.IO;

namespace SalvageCourier;

public enum SenderPhase { Idle, Waiting, Done, Finished, Aborted }
public enum ReceiverPhase { Idle, Traveling, Arrived, Error }

/// 送り手(A)が書き、受け手(B)が読む
public class SenderState
{
    public SenderPhase Phase = SenderPhase.Idle;
    public int Seq;
    public string Name = "";
    public string HomeWorld = "";
    /// 待ち合わせワールド(送り手の現在ワールド)
    public string World = "";
    public DateTime Updated;
}

/// 受け手(B)が書き、送り手(A)が読む
public class ReceiverState
{
    public ReceiverPhase Phase = ReceiverPhase.Idle;
    /// どの Seq に対する状態か
    public int AckSeq;
    public string Name = "";
    public string HomeWorld = "";
    public string Message = "";
    /// 受け手の所持ギル (上限超え防止用)
    public long Gil;
    public DateTime Updated;
}

/// 同じPC上の2クライアント間でファイル経由で状態をやりとりする。
/// それぞれ自分のファイルだけを書くので書き込み競合は起きない。
public static class Link
{
    static string Dir => Path.Combine(Svc.PluginInterface.ConfigDirectory.FullName, "link");
    static string SenderPath => Path.Combine(Dir, "sender.json");
    static string ReceiverPath => Path.Combine(Dir, "receiver.json");

    public static void WriteSender(SenderState s) { s.Updated = DateTime.UtcNow; Write(SenderPath, s); }
    public static void WriteReceiver(ReceiverState s) { s.Updated = DateTime.UtcNow; Write(ReceiverPath, s); }
    public static SenderState ReadSender() => Read<SenderState>(SenderPath);
    public static ReceiverState ReadReceiver() => Read<ReceiverState>(ReceiverPath);

    static void Write<T>(string path, T obj)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var tmp = path + "." + Environment.ProcessId + ".tmp";
            File.WriteAllText(tmp, JsonConvert.SerializeObject(obj, Formatting.Indented));
            File.Move(tmp, path, true);
        }
        catch (Exception e)
        {
            PluginLog.Warning($"[Link] write failed {path}: {e.Message}");
        }
    }

    static T Read<T>(string path) where T : class
    {
        for (var i = 0; i < 3; i++)
        {
            try
            {
                if (!File.Exists(path)) return null;
                return JsonConvert.DeserializeObject<T>(File.ReadAllText(path));
            }
            catch (IOException) { System.Threading.Thread.Sleep(10); }
            catch (Exception e)
            {
                PluginLog.Warning($"[Link] read failed {path}: {e.Message}");
                return null;
            }
        }
        return null;
    }
}
