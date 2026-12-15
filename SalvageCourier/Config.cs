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
}
