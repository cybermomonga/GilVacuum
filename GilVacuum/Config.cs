using ECommons.Configuration;
using System.Collections.Generic;

namespace GilVacuum;

public class Config : IEzConfig
{
    /// 送り手キャラ一覧 "Name@HomeWorld"
    public List<string> SenderChars = [];
    /// 実行チェックを外したキャラ
    public HashSet<string> DisabledChars = [];
    /// キャラごとの最後に確認した対象アイテム数
    public Dictionary<string, int> LastCounts = [];
    /// 集合場所の都市 (0=リムサ・ロミンサ, 1=グリダニア, 2=ウルダハ)
    public int MeetCity = 0;
    /// テレポ後に歩いて合流する固定地点 (都市ごと)
    public bool UseMeetPoint = false;
    public Dictionary<int, float[]> MeetPoints = [];
    /// 旧形式 (リムサ固定時代) の集合地点。読み込み時に MeetPoints[0] へ移す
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
