using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Windowing;
using ECommons.Configuration;
using ECommons.GameHelpers;
using System.Linq;
using System.Numerics;

namespace GilVacuum;

public class MainWindow : Window
{
    int tab;
    string addCharBuf = "";
    bool themePushed;

    public MainWindow() : base("GilVacuum###GilVacuumMain", ImGuiWindowFlags.NoScrollbar)
    {
        SizeConstraints = new() { MinimumSize = new(440, 520), MaximumSize = new(900, 1400) };
        Size = new(480, 640);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    static Plugin P => Plugin.P;
    static Config C => Plugin.C;

    public override void PreDraw()
    {
        Ui.PushTheme();
        themePushed = true;
    }

    public override void PostDraw()
    {
        if (themePushed) Ui.PopTheme();
        themePushed = false;
    }

    public override void Draw()
    {
        DrawHeader();
        tab = Ui.Segmented("tab", tab,
            (FontAwesomeIcon.Ship, "送り手"),
            (FontAwesomeIcon.Anchor, "受け手"),
            (FontAwesomeIcon.SlidersH, "設定"));

        ImGui.BeginChild("body", Vector2.Zero, false);
        switch (tab)
        {
            case 0: DrawSender(); break;
            case 1: DrawReceiver(); break;
            case 2: DrawSettings(); break;
        }
        ImGui.EndChild();
    }

    // ------------------------------------------------------------------
    void DrawHeader()
    {
        Ui.Icon(FontAwesomeIcon.Water, Ui.Accent);
        ImGui.SameLine();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() - 3);
        Ui.Title("Gil Vacuum");

        var (text, color) = GlobalStatus();
        Ui.PillRight(text, color);
        Ui.TextMuted(Player.Available ? $"{Player.Name} @ {Player.CurrentWorldName}" : "ログインしていません");
        ImGui.Dummy(new Vector2(0, 2));
    }

    static (string, Vector4) GlobalStatus()
    {
        var s = P.Sender; var r = P.Receiver;
        if (s.Running) return ("送り手 実行中", Ui.Accent);
        if (r.Running) return (r.IsArrived ? "受け手 待機中" : r.IsTraveling ? "受け手 移動中" : "受け手 待受け", Ui.Info);
        if (s.IsError || r.IsError) return ("エラー", Ui.Danger);
        if (s.IsFinished) return ("完了", Ui.Ok);
        return ("アイドル", Ui.Muted);
    }

    // ------------------------------------------------------------------
    void DrawSender()
    {
        var s = P.Sender;
        var edge = s.Running ? Ui.Accent : s.IsError ? Ui.Danger : s.IsFinished ? Ui.Ok : (Vector4?)null;

        Ui.Card("sstatus", () =>
        {
            Ui.SectionLabel("ステータス");
            ImGui.TextWrapped(s.Status);
            if (s.Running || s.IsFinished)
            {
                var done = s.IsFinished ? s.Count : System.Math.Max(0, s.Index);
                Ui.Progress(s.Count == 0 ? 0 : (float)done / s.Count, $"{done} / {s.Count} キャラ");
            }
            ImGui.Dummy(new Vector2(0, 2));
            var here = Player.Available ? Items.CountAll() : 0;
            Ui.Stats(
                ("現在のキャラ", s.Running ? Short(s.CurrentChar) : "—", null),
                ("トレードに出した数", s.TotalSent.ToString(), Ui.Accent),
                ("このキャラの所持", here.ToString(), here > 0 ? Ui.Text : Ui.Muted));
            if (C.SendGil)
            {
                var gilHere = Player.Available ? Game.Gil : 0;
                Ui.Stats(
                    ("送ったギル", Gil(s.TotalGilSent), Ui.Accent),
                    ("このキャラのギル", Gil(gilHere), null),
                    ("送る予定", Gil(Sender.GilToSend()), null));
            }
        }, edge);

        if (!s.Running)
        {
            if (Ui.PrimaryButton("送り手として開始", FontAwesomeIcon.Play, Ui.Accent)) s.Start(C.SenderChars);
            Ui.TextMuted("※ AutoRetainer のマルチモードはオフにしてください");
        }
        else if (Ui.PrimaryButton("停止", FontAwesomeIcon.Stop, Ui.Danger)) s.Stop();

        ImGui.Dummy(new Vector2(0, 4));
        DrawCharList();
    }

    void DrawCharList()
    {
        var s = P.Sender;
        var enabled = C.SenderChars.Count(x => !C.DisabledChars.Contains(x));
        var totalItems = C.SenderChars.Where(x => !C.DisabledChars.Contains(x)).Sum(x => C.LastCounts.TryGetValue(x, out var n) ? n : 0);

        Ui.SectionLabel($"巡回キャラ  ·  {enabled}/{C.SenderChars.Count} 有効  ·  前回確認 計 {totalItems} 個");
        ImGui.SameLine(ImGui.GetContentRegionMax().X - 150);
        if (Ui.GhostButton("全部オン")) { C.DisabledChars.Clear(); EzConfig.Save(); }
        ImGui.SameLine();
        if (Ui.GhostButton("全部オフ")) { foreach (var c in C.SenderChars) C.DisabledChars.Add(c); EzConfig.Save(); }

        Ui.Card("chars", () =>
        {
            if (C.SenderChars.Count == 0)
                Ui.TextMuted("まだキャラがいません。下から追加してください。");

            for (var i = 0; i < C.SenderChars.Count; i++)
            {
                var ch = C.SenderChars[i];
                var on = !C.DisabledChars.Contains(ch);
                var isCurrent = s.Running && s.CurrentChar == ch;
                ImGui.PushID(ch);

                // 実行中の行をハイライト
                if (isCurrent)
                {
                    var p = ImGui.GetCursorScreenPos();
                    var w = ImGui.GetContentRegionAvail().X;
                    ImGui.GetWindowDrawList().AddRectFilled(p - new Vector2(6, 3), p + new Vector2(w + 6, ImGui.GetFrameHeight() + 3), ImGui.GetColorU32(Ui.AccentDim), 6f);
                }

                if (Ui.Toggle("on", ref on))
                {
                    if (on) C.DisabledChars.Remove(ch); else C.DisabledChars.Add(ch);
                    EzConfig.Save();
                }
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                var (name, world) = Split(ch);
                if (isCurrent) { Ui.Icon(FontAwesomeIcon.CaretRight, Ui.Accent); ImGui.SameLine(); }
                ImGui.TextColored(on ? (isCurrent ? Ui.Accent : Ui.Text) : Ui.Muted, name);
                ImGui.SameLine(0, 4);
                ImGui.TextColored(Ui.Muted, world);

                // 右側：所持数バッジ + 操作
                var right = ImGui.GetContentRegionMax().X;
                var hasCount = C.LastCounts.TryGetValue(ch, out var cnt);
                var badge = hasCount ? $"{cnt} 個" : "未確認";
                if (C.SendGil && C.LastGil.TryGetValue(ch, out var lg)) badge += $" · {Gil(lg)}";
                var empty = C.SkipEmptyChars && Sender.KnownEmpty(ch);
                if (empty) badge = "済";
                var badgeW = ImGui.CalcTextSize(badge).X + 20;
                ImGui.SameLine(right - badgeW - 96);
                ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 3);
                Ui.Pill(badge, empty ? Ui.Ok : hasCount && cnt > 0 ? Ui.Accent : Ui.Muted, false);

                ImGui.SameLine(right - 90);
                if (Ui.IconButton("up", FontAwesomeIcon.ChevronUp, "上へ") && i > 0)
                { (C.SenderChars[i - 1], C.SenderChars[i]) = (C.SenderChars[i], C.SenderChars[i - 1]); EzConfig.Save(); }
                ImGui.SameLine(0, 2);
                if (Ui.IconButton("down", FontAwesomeIcon.ChevronDown, "下へ") && i < C.SenderChars.Count - 1)
                { (C.SenderChars[i + 1], C.SenderChars[i]) = (C.SenderChars[i], C.SenderChars[i + 1]); EzConfig.Save(); }
                ImGui.SameLine(0, 2);
                if (Ui.IconButton("del", FontAwesomeIcon.TrashAlt, "削除", Ui.Danger.WithAlpha(0.8f)))
                {
                    C.DisabledChars.Remove(ch);
                    C.LastCounts.Remove(ch);
                    C.LastGil.Remove(ch);
                    C.SenderChars.RemoveAt(i);
                    EzConfig.Save();
                    ImGui.PopID();
                    break;
                }
                ImGui.PopID();
            }

            ImGui.Separator();
            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 150);
            var submit = ImGui.InputTextWithHint("##add", "Name Surname@World", ref addCharBuf, 100, ImGuiInputTextFlags.EnterReturnsTrue);
            ImGui.SameLine();
            if ((Ui.IconButton("add", FontAwesomeIcon.Plus, "追加") || submit) && addCharBuf.Contains('@'))
            {
                var v = addCharBuf.Trim();
                if (!C.SenderChars.Contains(v)) C.SenderChars.Add(v);
                addCharBuf = "";
                EzConfig.Save();
            }
            ImGui.SameLine();
            var canAddSelf = Player.Available && !C.SenderChars.Contains(Player.NameWithWorld);
            if (!canAddSelf) ImGui.BeginDisabled();
            if (ImGui.Button("現在のキャラ"))
            {
                C.SenderChars.Add(Player.NameWithWorld);
                EzConfig.Save();
            }
            if (!canAddSelf) ImGui.EndDisabled();
        });
    }

    // ------------------------------------------------------------------
    void DrawReceiver()
    {
        var r = P.Receiver;
        var edge = r.Running ? Ui.Info : r.IsError ? Ui.Danger : (Vector4?)null;
        Ui.Card("rstatus", () =>
        {
            Ui.SectionLabel("ステータス");
            ImGui.TextWrapped(r.Status);
            ImGui.Dummy(new Vector2(0, 2));
            var here = Player.Available ? Items.CountAll() : 0;
            Ui.Stats(
                ("相手", string.IsNullOrEmpty(r.TargetLabel) ? "—" : Short(r.TargetLabel), null),
                ("待ち合わせ", string.IsNullOrEmpty(r.TargetWorld) ? "—" : r.TargetWorld, Ui.Info),
                ("受け取り済み所持", here.ToString(), here > 0 ? Ui.Accent : Ui.Muted));
        }, edge);

        if (!r.Running) { if (Ui.PrimaryButton("受け手として開始", FontAwesomeIcon.Play, Ui.Info)) r.Start(); }
        else if (Ui.PrimaryButton("停止", FontAwesomeIcon.Stop, Ui.Danger)) r.Stop();

        ImGui.Dummy(new Vector2(0, 4));
        Ui.Card("rinfo", () =>
        {
            Ui.SectionLabel("動作");
            Bullet(FontAwesomeIcon.Globe, "送り手のワールドへ Lifestream で移動 (DC移動は Lifestream 側で許可が必要)");
            Bullet(FontAwesomeIcon.MapMarkerAlt, C.UseMeetPoint && Game.HasMeetPoint ? $"{Game.MeetCity.Name}の集合地点まで歩いて待機" : $"{Game.MeetCity.Name}のエーテライト前で待機");
            Bullet(FontAwesomeIcon.ShieldAlt, "送り手キャラからのトレードだけ自動で確定");
            if (C.SendGil) Bullet(FontAwesomeIcon.Coins, $"ギルも受け取る (各キャラ {C.GilKeep:N0} ギルを残す)");
            Bullet(FontAwesomeIcon.Home, C.ReturnHomeWhenFinished ? "全完了後にホームワールドへ帰還" : "全完了後はその場で待機");
        });
    }

    static void Bullet(FontAwesomeIcon icon, string text)
    {
        ImGui.PushFont(UiBuilder.IconFontFixedWidth);
        ImGui.TextColored(Ui.Muted, icon.ToIconString());
        ImGui.PopFont();
        ImGui.SameLine();
        ImGui.TextWrapped(text);
    }

    // ------------------------------------------------------------------
    void DrawSettings()
    {
        var changed = false;

        Ui.Card("meet", () =>
        {
            Ui.SectionLabel("集合場所");
            changed |= Field("都市", "", () =>
            {
                var idx = System.Math.Clamp(C.MeetCity, 0, Game.Cities.Length - 1);
                var r = ImGui.Combo("##city", ref idx, Game.Cities.Select(x => x.Name).ToArray(), Game.Cities.Length);
                if (r) C.MeetCity = idx;
                return r;
            });
            Ui.TextMuted("送り手と受け手の両方に反映されます。実行中は変えないでください");
            ImGui.Dummy(new Vector2(0, 2));
            changed |= Ui.Toggle("usemeet", ref C.UseMeetPoint);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("テレポ後に集合地点まで歩く (vnavmesh)");
            if (Game.HasMeetPoint) { var mp = Game.MeetPoint; Ui.TextMuted($"{Game.MeetCity.Name}  座標 {mp.X:F1}, {mp.Y:F1}, {mp.Z:F1}"); }
            else Ui.TextMuted($"{Game.MeetCity.Name}  未設定 (エーテライト前で待ち合わせ)");
            if (Player.Available && Game.InMeetPlace)
            {
                if (ImGui.Button("現在地を集合地点にする"))
                {
                    var p = Player.Position;
                    C.MeetPoints[C.MeetCity] = [p.X, p.Y, p.Z];
                    C.UseMeetPoint = true;
                    changed = true;
                }
                ImGui.SameLine();
                ImGui.AlignTextToFramePadding();
                Ui.TextMuted($"現在地から {Game.DistanceToMeetPoint:F1}m");
            }
            else Ui.TextMuted($"{Game.MeetCity.Place}にいる時に設定できます");
        });

        Ui.Card("gil", () =>
        {
            Ui.SectionLabel("ギル");
            changed |= Ui.Toggle("sendgil", ref C.SendGil);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("ギルも受け手に送る");
            if (!C.SendGil) ImGui.BeginDisabled();
            changed |= Field("各キャラに残す額", "ギル", () =>
            {
                var r = ImGui.InputInt("##keep", ref C.GilKeep, 100_000, 1_000_000);
                if (C.GilKeep < 0) C.GilKeep = 0;
                return r;
            });
            Ui.TextMuted("残す額を超えた分を、1回のトレードにつき最大 100万ギルずつ送ります");
            if (!C.SendGil) ImGui.EndDisabled();
        });

        Ui.Card("behav", () =>
        {
            Ui.SectionLabel("動作");
            changed |= Ui.Toggle("rethome", ref C.ReturnHomeWhenFinished);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("受け手: 全完了後にホームワールドへ戻る");
            changed |= Ui.Toggle("skipempty", ref C.SkipEmptyChars);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("送り手: 前回確認で送るものがなかったキャラは飛ばす");
            changed |= Ui.Toggle("retfc", ref C.SenderReturnToFc);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted("送り手: トレード後に FC ハウスへ戻ってから次のキャラへ (Lifestream)");
            ImGui.Dummy(new Vector2(0, 2));
            changed |= Field("受け手待ちタイムアウト", "秒", () => ImGui.InputInt("##to", ref C.PartnerWaitTimeoutSec, 60));
            changed |= Field("トレード距離", "m", () => ImGui.SliderFloat("##dist", ref C.TradeDistance, 1.5f, 5f, "%.1f"));
            changed |= Field("トレード申請間隔", "ms", () => ImGui.InputInt("##req", ref C.TradeRequestIntervalMs, 500));
            changed |= Field("UI操作の間隔", "ms", () => ImGui.InputInt("##ui", ref C.UiDelayMs, 50));
        });

        if (changed) EzConfig.Save();

        ImGui.PushStyleColor(ImGuiCol.Header, Ui.Surface);
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered, Ui.SurfaceHi);
        if (ImGui.CollapsingHeader("デバッグ"))
        {
            ImGui.Indent(6);
            DrawDebug();
            ImGui.Unindent(6);
        }
        ImGui.PopStyleColor(2);
    }

    static bool Field(string label, string unit, System.Func<bool> widget)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        ImGui.SameLine(ImGui.GetContentRegionMax().X * 0.48f);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 30);
        var r = widget();
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        Ui.TextMuted(unit);
        return r;
    }

    void DrawDebug()
    {
        var s = Link.ReadSender();
        var r = Link.ReadReceiver();
        Ui.TextMuted($"sender.json   {s?.Phase} seq={s?.Seq} {s?.Name}@{s?.HomeWorld} world={s?.World} {s?.Updated:HH:mm:ss}");
        Ui.TextMuted($"receiver.json {r?.Phase} ack={r?.AckSeq} {r?.Name}@{r?.HomeWorld} {r?.Message} {r?.Updated:HH:mm:ss}");
        Ui.TextMuted($"InMeetPlace={Game.InMeetPlace} Ready={Game.Ready} TradeOpen={Game.TradeOpen} SelfLocked={Game.SelfLocked} PartnerLocked={Game.PartnerLocked} Offered={Game.MyOfferedCount()}");
        Ui.TextMuted($"IPC  Lifestream={Plugin.Lifestream.IsBusy != null}  AutoRetainer={Plugin.AutoRetainer.Relog != null}  vnavmesh={Plugin.Vnav.PathfindAndMoveCloseTo != null}");
        ImGui.Dummy(new Vector2(0, 2));
        Ui.TextMuted("単体テスト (トレード画面を開いた状態で)");
        var slots = Player.Available ? Items.FindSlots() : [];
        if (ImGui.Button("メニューを開く") && slots.Count > 0) Game.OpenContextForSlot(slots[0].Type, slots[0].Slot);
        ImGui.SameLine();
        if (ImGui.Button("「トレード」選択")) Game.SelectTradeInContextMenu();
        ImGui.SameLine();
        if (ImGui.Button("個数 最大")) Game.InputNumericMax();
        if (ImGui.Button("トレードボタン")) Game.ClickTradeButton();
        ImGui.SameLine();
        if (ImGui.Button("確定Yes")) Game.ConfirmTradeYesno();
        ImGui.SameLine();
        if (ImGui.Button("トレード記録を開く"))
        {
            var path = System.IO.Path.Combine(Svc.PluginInterface.ConfigDirectory.FullName, "trades.log");
            if (System.IO.File.Exists(path))
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        ImGui.SameLine();
        if (ImGui.Button("リンク状態リセット"))
        {
            Link.WriteSender(new());
            Link.WriteReceiver(new());
        }
        foreach (var x in slots) Ui.TextMuted($"{x.Type}[{x.Slot}] {x.ItemId} x{x.Quantity}");
    }

    // ------------------------------------------------------------------
    static (string name, string world) Split(string nameWithWorld)
    {
        var i = nameWithWorld.IndexOf('@');
        return i < 0 ? (nameWithWorld, "") : (nameWithWorld[..i], "@" + nameWithWorld[(i + 1)..]);
    }

    /// 1,234,567 → 1.23M
    static string Gil(long g) => g >= 1_000_000 ? $"{g / 1_000_000.0:0.##}M" : g >= 1000 ? $"{g / 1000.0:0.#}K" : g.ToString();

    static string Short(string nameWithWorld) => Split(nameWithWorld).name;
}
