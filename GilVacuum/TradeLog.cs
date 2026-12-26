using Dalamud.Game.ClientState.Objects.SubKinds;
using ECommons.GameHelpers;
using ECommons.Logging;
using Lumina.Excel.Sheets;
using System;
using System.IO;
using System.Linq;

namespace GilVacuum;

/// トレードが成立するたびに、やりとりした中身を記録する。
/// 2クライアント目は dalamud.log に書けないことがあるので、プラグインの設定フォルダにも書く。
public static class TradeLog
{
    static string FilePath => Path.Combine(Svc.PluginInterface.ConfigDirectory.FullName, "trades.log");
    const long MaxBytes = 1_000_000;

    public static void Init() => TradeDetectionManager.OnTradeEnd += OnTradeEnd;
    public static void Dispose() => TradeDetectionManager.OnTradeEnd -= OnTradeEnd;

    static string ItemName(uint id)
    {
        var hq = id > 1_000_000;
        var baseId = hq ? id - 1_000_000 : id;
        var name = Svc.Data.GetExcelSheet<Item>().GetRowOrDefault(baseId)?.Name.ToString();
        return (string.IsNullOrEmpty(name) ? $"#{baseId}" : name) + (hq ? "(HQ)" : "");
    }

    static void OnTradeEnd(IPlayerCharacter partner, TradeDetectionManager.TradeDescriptor result)
    {
        try
        {
            if (result == null) return; // 何も動かなかった(キャンセル等)
            var me = Player.Available ? Player.NameWithWorld : "?";
            var who = partner == null ? "?" : $"{partner.Name}@{partner.HomeWorld.ValueNullable?.Name}";
            var sent = result.ReceivedItems.Where(x => x.Quantity < 0).Select(x => $"{ItemName(x.ItemID)} x{-x.Quantity}").ToList();
            var got = result.ReceivedItems.Where(x => x.Quantity > 0).Select(x => $"{ItemName(x.ItemID)} x{x.Quantity}").ToList();
            var parts = new System.Collections.Generic.List<string>();
            if (sent.Count > 0) parts.Add("渡した: " + string.Join(", ", sent));
            if (got.Count > 0) parts.Add("受け取った: " + string.Join(", ", got));
            if (result.ReceivedGil != 0) parts.Add($"ギル {result.ReceivedGil:+#,0;-#,0}");
            var line = $"{me} ⇄ {who}  {string.Join(" / ", parts)}";
            PluginLog.Information($"[Trade] {line}");
            Append($"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {line}");
        }
        catch (Exception e) { PluginLog.Warning($"[Trade] log failed: {e.Message}"); }
    }

    static void Append(string line)
    {
        var path = FilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var fi = new FileInfo(path);
        if (fi.Exists && fi.Length > MaxBytes) File.Move(path, path + ".old", true);
        // 2クライアントが同じファイルに書くので、書けなければ少し待って再試行
        for (var i = 0; i < 5; i++)
        {
            try { File.AppendAllText(path, line + Environment.NewLine); return; }
            catch (IOException) { System.Threading.Thread.Sleep(20); }
        }
    }
}
