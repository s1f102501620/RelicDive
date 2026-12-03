using System.Collections.Generic;
using UnityEngine;

namespace RelicDive
{
    /// <summary>
    /// 絵の生成。Sprites.cs の文字データからドット絵を作り、光や影などのぼかし素材は計算で作る
    /// （画像ファイル不要、インポート設定不要）。
    /// ドット絵は整数倍に拡大してからバイリニア補間で描くので、画面サイズが半端でもピクセルが歪まない。
    /// </summary>
    public static class Art
    {
        public const float PPU = 32f;   // ドット絵 32px = 1ユニット
        const int Up = 4;               // 事前拡大の倍率
        const string A64 = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ#$";

        static Dictionary<string, Sprite> map;
        static Dictionary<Sprite, string> nameOf;
        static Dictionary<Sprite, Sprite> white;
        static Dictionary<string, Sprite[]> frames;
        static Color32[] pal;
        public static Material Mat;

        public static void Init()
        {
            if (map != null && map.Count > 0 && map["px"] != null) return;
            var sh = Shader.Find("Sprites/Default");
            if (sh != null) Mat = new Material(sh);

            string ps = Sprites.Palette;
            pal = new Color32[ps.Length / 8];
            for (int i = 0; i < pal.Length; i++)
                pal[i] = new Color32(Hex(ps, i * 8), Hex(ps, i * 8 + 2), Hex(ps, i * 8 + 4), Hex(ps, i * 8 + 6));

            map = new Dictionary<string, Sprite>();
            nameOf = new Dictionary<Sprite, string>();
            white = new Dictionary<Sprite, Sprite>();
            frames = new Dictionary<string, Sprite[]>();
            foreach (var kv in Sprites.Data)
            {
                var s = Build(kv.Value, false);
                map[kv.Key] = s;
                nameOf[s] = kv.Key;
            }
            BuildSoft();
        }

        static byte Hex(string s, int i) { return System.Convert.ToByte(s.Substring(i, 2), 16); }

        static Sprite Build(string[] rows, bool silhouette)
        {
            int h = rows.Length, w = rows[0].Length / 2;
            var src = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                string row = rows[y];
                for (int x = 0; x < w; x++)
                {
                    char a = row[x * 2];
                    if (a == '.') continue;
                    Color32 c = pal[A64.IndexOf(a) * 64 + A64.IndexOf(row[x * 2 + 1])];
                    if (silhouette) c = new Color32(255, 255, 255, c.a);
                    src[y * w + x] = c;
                }
            }

            // 透明ピクセルに隣の色を入れておく（補間したとき輪郭が黒ずまないように）
            var bled = (Color32[])src.Clone();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (src[y * w + x].a != 0) continue;
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            Color32 o = src[ny * w + nx];
                            if (o.a == 0) continue;
                            r += o.r; g += o.g; b += o.b; n++;
                        }
                    }
                    if (n > 0) bled[y * w + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 0);
                }
            }

            int W = w * Up, H = h * Up;
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                int sy = (h - 1 - y / Up) * w;   // テクスチャは下から上なので反転
                for (int x = 0; x < W; x++) px[y * W + x] = bled[sy + x / Up];
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), PPU * Up, 0, SpriteMeshType.FullRect);
        }

        /// <summary>計算で作る素材。f(x, y) は中心を原点とした -1〜1 の座標を受け取り、色を返す。</summary>
        static void Soft(string name, int w, int h, float ppu, System.Func<float, float, Color> f)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Color c = f((x + 0.5f) / w * 2f - 1f, (y + 0.5f) / h * 2f - 1f);
                    px[y * w + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f),
                        (byte)(Mathf.Clamp01(c.b) * 255f), (byte)(Mathf.Clamp01(c.a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            map[name] = s;
            nameOf[s] = name;
        }

        static float Smooth(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static void BuildSoft()
        {
            // 1ユニット四方の白（パーティクル、線）
            Soft("px", 2, 2, 2f, (x, y) => Color.white);
            // 光（直径2ユニット）
            Soft("glow", 64, 64, 32f, (x, y) =>
            {
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
                return new Color(1f, 1f, 1f, a * a);
            });
            // 足元の影（1 x 0.5 ユニット）
            Soft("shadow", 32, 16, 32f, (x, y) => new Color(0f, 0f, 0.05f, 0.42f * Smooth(1f, 0.45f, Mathf.Sqrt(x * x + y * y))));
            // 画面の四隅を暗くする（24 x 16 ユニット）
            Soft("vignette", 96, 64, 4f, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x * 0.9f + y * y);
                return new Color(0.01f, 0.01f, 0.05f, 0.7f * Smooth(0.6f, 1.25f, d));
            });
            // 塗りつぶした円と輪（半径1ユニット）：攻撃の予告範囲
            Soft("disc", 128, 128, 64f, (x, y) => new Color(1f, 1f, 1f, Smooth(1f, 0.96f, Mathf.Sqrt(x * x + y * y))));
            Soft("ring", 128, 128, 64f, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                return new Color(1f, 1f, 1f, Smooth(0.9f, 0.93f, d) * Smooth(1f, 0.97f, d));
            });
            // ビーム（1ユニット四方、縦方向にぼかし）
            Soft("beam", 32, 32, 32f, (x, y) =>
            {
                float a = Mathf.Clamp01(1f - Mathf.Abs(y));
                float core = Smooth(0.45f, 0.8f, a);
                return new Color(1f, 0.55f + 0.45f * core, 0.25f + 0.75f * core, Smooth(0f, 0.5f, a));
            });
            // 上が濃く下が透明の黒（壁が床に落とす影）
            Soft("grad", 32, 32, 32f, (x, y) => new Color(0f, 0f, 0.04f, Mathf.Clamp01((y + 1f) * 0.5f)));
            // 三日月型の斬撃（半径1ユニット、+X 方向にふくらむ）
            Soft("slash", 128, 128, 64f, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                float d2 = Mathf.Sqrt((x + 0.42f) * (x + 0.42f) + y * y);
                float a = Smooth(1f, 0.94f, d) * Smooth(1.0f, 1.12f, d2) * Smooth(-0.05f, 0.25f, x);
                float edge = Smooth(0.8f, 1f, d);
                return new Color(0.75f + 0.25f * edge, 0.92f + 0.08f * edge, 1f, a * (0.45f + 0.55f * edge));
            });
        }

        public static Sprite Get(string name) { return map[name]; }

        /// <summary>アニメーションのコマ（name_a, name_b, ...）を配列で返す。</summary>
        public static Sprite[] Frames(string name, int count)
        {
            Sprite[] f;
            string key = name + count;
            if (frames.TryGetValue(key, out f)) return f;
            f = new Sprite[count];
            for (int i = 0; i < count; i++) f[i] = map[name + "_" + (char)('a' + i)];
            frames[key] = f;
            return f;
        }

        /// <summary>被弾フラッシュ用の白いシルエット版（最初に使うときに作る）。</summary>
        public static Sprite White(Sprite s)
        {
            Sprite w;
            if (white.TryGetValue(s, out w)) return w;
            string name;
            if (!nameOf.TryGetValue(s, out name) || !Sprites.Data.ContainsKey(name)) return s;
            w = Build(Sprites.Data[name], true);
            white[s] = w;
            return w;
        }
    }
}
