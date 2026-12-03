namespace RelicDive
{
    /// <summary>レリック（宝箱やショップで得る強化）。同じものを3つまで重ねられる。</summary>
    public static class Relics
    {
        public const int Blade = 0, Boots = 1, Great = 2, Bracelet = 3, Vessel = 4, Fang = 5,
            Bolt = 6, Thorn = 7, Wave = 8, Feather = 9, Crit = 10, Purse = 11, Amulet = 12,
            Mikiri = 13, Oath = 14, Count = 15;
        public const int Max = 3;

        public static readonly string[] Name =
        {
            "鋭い刃", "疾風の靴", "大剣", "連撃の腕輪", "生命の器", "吸血の牙",
            "雷の指輪", "棘の鎧", "剣気", "軽業の羽", "会心の星", "金運の壺", "守りの護符",
            "見切りの眼", "無傷の誓い"
        };

        public static readonly string[] Desc =
        {
            "攻撃力 +30%",
            "移動速度 +15%",
            "攻撃範囲 +30%",
            "攻撃速度 +25%",
            "最大HP +ハート1個、ハート1個回復",
            "敵を一定数倒すごとにハート半分回復（重ねると必要数が減る）",
            "攻撃が当たると30%の確率で近くの敵に雷が連鎖する",
            "ダメージを受けたとき、周囲の敵に反撃して吹き飛ばす",
            "攻撃時に敵を貫通する斬撃を飛ばす",
            "ローリングの待ち時間 -25%、ローリングで触れた敵にダメージ",
            "クリティカル率 +20%（ダメージ2倍）",
            "コインの獲得量 +50%",
            "部屋ごとに1回、ダメージを無効化する",
            "ジャスト回避の「集中」+2秒、成功時に周囲へ衝撃波",
            "ノーダメージ報酬のコイン +100%"
        };

        public static readonly string[] Icon =
        {
            "r_blade", "r_boots", "r_great", "r_brace", "r_vessel", "r_fang",
            "r_bolt", "r_thorn", "r_wave", "r_feather", "r_crit", "r_purse", "r_amulet",
            "r_mikiri", "r_oath"
        };
    }
}
