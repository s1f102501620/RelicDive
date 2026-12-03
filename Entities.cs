using System.Collections.Generic;
using UnityEngine;

namespace RelicDive
{
    public enum EType
    {
        Slime, Bat, Mage, Spider, Mushroom, Goblin,          // 1階
        Skeleton, Ghost, SplitSlime, Mini, Archer, Wisp, Knight, // 2階
        Imp, Golem, FireBat, Bomber, Salamander, Eye,        // 3階
        King, Lich, Dragon                                   // ボス
    }

    public class Enemy
    {
        public EType type;
        public Vector2 pos, knock, dir, from, target;
        public float hp, maxHp, radius, speed, knockMul = 1f, scale = 1f, yoff = 0.15f;
        public float flash, timer, t2, spawn, phase, z;
        public int dmg, coins, state, counter, bursts, rollId;
        public bool dead, flying, boss, elite;
        public bool phased;      // すり抜け中（攻撃が当たらず、触れてもダメージなし）
        public bool attacking;   // 体当たり中（ローリングですり抜けるとジャスト回避になる）
        public bool warn;        // 予備動作中（頭上に「！」を出す）
        public Sprite fa, fb;
        public SpriteRenderer sr, shadow, mark, aura, bang;
    }

    public class Shot
    {
        public const int Normal = 0, Heavy = 1, Arrow = 2, Fire = 3, Spore = 4;
        public Vector2 pos, vel;
        public float dmg, life, radius;
        public bool hostile;
        public bool heavy;       // 斬撃で消せない
        public List<Enemy> hit;
        public Sprite fa, fb;
        public SpriteRenderer sr;
    }

    public class Pickup
    {
        public const int Heart = 0, Chest = 1, Stairs = 2, Coin = 3;
        public int kind;
        public Vector2 pos, vel;
        public bool pulled;
        public float speed;
        public SpriteRenderer sr;
    }

    /// <summary>予告つきの範囲攻撃（爆弾、隕石、薙ぎ払い）。円が出てから一定時間後に範囲内へダメージ。</summary>
    public class Hazard
    {
        public Vector2 pos, from;
        public float timer, total, radius;
        public Enemy owner;          // 発動前に持ち主が倒れたら不発になる
        public bool sweep;           // 薙ぎ払い（見た目が違う）
        public bool suicide;         // 発動時に持ち主も消える（自爆）
        public SpriteRenderer fill, ring, proj;
    }

    /// <summary>直線の予告線。laser なら予告のあと実際にビームが出る。</summary>
    public class Beam
    {
        public Enemy owner;
        public Vector2 pos, dir;
        public float len, tele, fire, t;
        public bool laser, fired;
        public SpriteRenderer sr;
    }

    /// <summary>地面に残る炎。</summary>
    public class FirePatch
    {
        public Vector2 pos;
        public float life;
        public SpriteRenderer sr;
    }

    public class Particle
    {
        public Vector2 pos, vel;
        public float life, maxLife;
        public Color color;
        public SpriteRenderer sr;
    }

    /// <summary>消えていく絵（残像、広がる輪、稲妻）。</summary>
    public class Fade
    {
        public float life, maxLife, grow;
        public Color color;
        public Vector3 baseScale;
        public SpriteRenderer sr;
    }

    /// <summary>1回だけ再生するコマアニメ（撃破時の煙など）。</summary>
    public class Anim
    {
        public Sprite[] frames;
        public float t, fps;
        public SpriteRenderer sr;
    }

    public class Popup
    {
        public Vector2 pos;
        public string text;
        public float life;
        public int size = 26;
        public Color color;
    }

    /// <summary>壁の松明や溶岩の明かり。</summary>
    public class Lamp
    {
        public SpriteRenderer flame, glow;
        public Sprite[] frames;
        public float seed, size;
    }

    /// <summary>SpriteRenderer のオブジェクトプール。</summary>
    public class Pool
    {
        /// <summary>ゲームの絵を置くレイヤー（31番。普段は使われていない番号）。専用カメラはこのレイヤーだけを映す。</summary>
        public const int Layer = 31;

        readonly Stack<SpriteRenderer> free = new Stack<SpriteRenderer>();
        readonly Transform root;

        public Pool(Transform root) { this.root = root; }

        public SpriteRenderer Get(Sprite sprite, int order)
        {
            SpriteRenderer sr;
            if (free.Count > 0)
            {
                sr = free.Pop();
                sr.gameObject.SetActive(true);
            }
            else
            {
                var go = new GameObject("s");
                go.layer = Layer;
                go.transform.SetParent(root, false);
                sr = go.AddComponent<SpriteRenderer>();
                if (Art.Mat != null) sr.sharedMaterial = Art.Mat;
            }
            sr.sprite = sprite;
            sr.color = Color.white;
            sr.flipX = false;
            sr.sortingOrder = order;
            sr.transform.localRotation = Quaternion.identity;
            sr.transform.localScale = Vector3.one;
            return sr;
        }

        public void Release(SpriteRenderer sr)
        {
            if (sr == null) return;
            sr.gameObject.SetActive(false);
            free.Push(sr);
        }
    }
}
