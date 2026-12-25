using ECommons.Configuration;
using System.Collections.Generic;

namespace SalvageCourier;

public class Config : IEzConfig
{
    /// 送り手キャラ一覧 "Name@HomeWorld"
    public List<string> SenderChars = [];
    /// 実行チェックを外したキャラ
    public HashSet<string> DisabledChars = [];
    /// キャラごとの最後に確認した対象アイテム数
    public Dictionary<string, int> LastCounts = [];
    /// テレポ後に歩いて合流する固定地点 (リムサ下甲板層)
    public bool UseMeetPoint = false;
    public float MeetX, MeetY, MeetZ;
    public int PartnerWaitTimeoutSec = 1200;
    public float TradeDistance = 3.5f;
    public int TradeRequestIntervalMs = 4000;
    public int UiDelayMs = 400;
    public bool ReturnHomeWhenFinished = true;
    /// 送り手: トレードが終わったら FC ハウスへ戻ってから次のキャラへ
    public bool SenderReturnToFc = false;
    /// 前回確認で送るものがなかったキャラはログインせずに飛ばす
    public bool SkipEmptyChars = true;
    /// ギルも送る (GilKeep を残して残りを全部)
    public bool SendGil = false;
    public int GilKeep = 1_000_000;
    /// キャラごとの最後に確認した所持ギル
    public Dictionary<string, long> LastGil = [];
}
