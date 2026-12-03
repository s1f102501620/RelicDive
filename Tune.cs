namespace RelicDive
{
    /// <summary>ゲームバランスの調整値。</summary>
    public static class Tune
    {
        public const int Floors = 3;            // このフロア数のボスを倒すとクリア
        public const int BaseHp = 6;            // ハート半分 = 1
        public const float MoveSpeed = 5.5f;
        public const float PlayerRadius = 0.3f;
        public const float BaseAttack = 10f;
        public const float AttackRange = 1.7f;
        public const float AttackCooldown = 0.38f;
        public const float SlashTime = 0.14f;
        public const float RollSpeed = 11f;
        public const float RollTime = 0.28f;
        public const float RollCooldown = 0.8f;
        public const float Invuln = 1.0f;
        public const float HeartDrop = 0.08f;
        public const float FloorHpScale = 0.25f; // フロアごとの雑魚敵HP増加率
        public const float CamSize = 6.2f;

        // ジャスト回避：ローリング開始からこの秒数以内に攻撃をすり抜けると成功
        public const float JustWindow = 0.2f;
        public const float JustSlowTime = 0.6f;   // スローになる時間（実時間）
        public const float JustSlowScale = 0.3f;  // スロー中の敵と弾の速さ
        public const float FocusTime = 5f;        // 成功後の強化「集中」の時間
        public const float FocusAttack = 0.5f;    // 集中中の攻撃力 +50%
        public const float FocusSpeed = 0.2f;     // 集中中の移動速度 +20%

        // ノーダメージ報酬
        public const int PerfectCoins = 6;        // + フロア数 x 3、連続で +2 ずつ（最大 +8）
        public const int PerfectSouls = 2;

        // エリート敵
        public const float EliteChance = 0.12f;
        public const float EliteHp = 2.5f;

        // ボス（フロア1, 2, 3）
        public static readonly float[] BossHp = { 320f, 600f, 900f };
        public static readonly string[] BossName = { "スライムキング", "リッチ", "炎竜" };
        public const int BossCoins = 25;
        public const int BossSouls = 30;
        public const int WinSouls = 100;

        // ショップ
        public const int HeartPrice = 15;
        public const int RelicPrice = 35;       // + フロア数 x 10
    }
}
