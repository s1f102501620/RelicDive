using UnityEngine;

namespace RelicDive
{
    /// <summary>死んでも残る恒久強化。冒険で得たソウルを消費して解放する（PlayerPrefs に保存）。</summary>
    public static class Meta
    {
        public const int Hp = 0, Atk = 1, Speed = 2, Coins = 3, Luck = 4, Haggle = 5, StartRelic = 6, Revive = 7, Reroll = 8, Count = 9;

        public static readonly string[] Name =
        {
            "体力", "筋力", "俊足", "蓄え", "幸運", "目利き", "旅立ちの宝", "不死鳥の羽", "賢者の知恵"
        };

        public static readonly string[] Desc =
        {
            "最大HP +ハート1個",
            "攻撃力 +10%",
            "移動速度 +5%",
            "開始時のコイン +15",
            "ハートのドロップ率 +4%",
            "ショップの価格 -10%",
            "冒険の開始時にレリックを1つ選べる",
            "力尽きたとき、1回だけハート2個で復活する",
            "レリックの選び直し +1回（最初から1回は使える）"
        };

        public static readonly int[] Max = { 3, 5, 3, 3, 3, 3, 1, 1, 2 };
        public static readonly int[] BaseCost = { 60, 40, 40, 30, 30, 40, 150, 200, 80 };

        public static readonly int[] Lv = new int[Count];
        public static int Souls, BestFloor, Wins;

        public static void Load()
        {
            Souls = PlayerPrefs.GetInt("RD_Souls", 0);
            BestFloor = PlayerPrefs.GetInt("RD_BestFloor", 0);
            Wins = PlayerPrefs.GetInt("RD_Wins", 0);
            for (int i = 0; i < Count; i++) Lv[i] = Mathf.Min(Max[i], PlayerPrefs.GetInt("RD_M" + i, 0));
        }

        public static void Save()
        {
            PlayerPrefs.SetInt("RD_Souls", Souls);
            PlayerPrefs.SetInt("RD_BestFloor", BestFloor);
            PlayerPrefs.SetInt("RD_Wins", Wins);
            for (int i = 0; i < Count; i++) PlayerPrefs.SetInt("RD_M" + i, Lv[i]);
            PlayerPrefs.Save();
        }

        /// <summary>次のレベルの価格。レベルが上がるほど高くなる。</summary>
        public static int Cost(int i) { return BaseCost[i] * (Lv[i] + 1); }

        public static bool TryBuy(int i)
        {
            if (i < 0 || i >= Count || Lv[i] >= Max[i] || Souls < Cost(i)) return false;
            Souls -= Cost(i);
            Lv[i]++;
            Save();
            return true;
        }
    }
}
