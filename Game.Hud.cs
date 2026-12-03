using UnityEngine;

namespace RelicDive
{
    /// <summary>HUDと各画面の描画。1920x1080相当の仮想座標で描き、画面サイズに合わせて拡縮する。</summary>
    public partial class Game
    {
        GUIStyle st;
        Font fontR, fontB;
        float vw, guiK;

        static readonly Color Gold = new Color(1f, 0.82f, 0.3f);
        static readonly Color Dim = new Color(0.78f, 0.82f, 0.92f);
        static readonly Color Soul = new Color(0.5f, 0.78f, 1f);
        static readonly Color Cyan = new Color(0.5f, 0.95f, 1f);
        static readonly Color Bad = new Color(1f, 0.42f, 0.42f);
        static readonly Color Purple = new Color(0.8f, 0.55f, 1f);
        static readonly Color Panel = new Color(0.03f, 0.03f, 0.08f, 0.82f);
        static readonly Color Ink = new Color(0.05f, 0.05f, 0.1f, 0.92f);

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (st == null)
            {
                // 同梱した日本語フォント（Resources フォルダ）を使う。ブラウザ版はPCのフォントを使えないため
                fontR = Resources.Load<Font>("RelicDiveFont-Regular");
                fontB = Resources.Load<Font>("RelicDiveFont-Bold");
                if (fontR == null)
                    fontR = Font.CreateDynamicFontFromOSFont(
                        new[] { "Yu Gothic UI", "Meiryo", "Hiragino Sans", "Hiragino Kaku Gothic ProN", "Noto Sans CJK JP", "Arial" }, 32);
                st = new GUIStyle();
                st.font = fontR;
                st.richText = false;
                st.clipping = TextClipping.Overflow;
            }
            guiK = Screen.height / 1080f;
            vw = Screen.width / guiK;
            GUI.matrix = Matrix4x4.Scale(new Vector3(guiK, guiK, 1f));

            switch (state)
            {
                case GState.Title: DrawTitle(); break;
                case GState.Play: DrawHud(); break;
                case GState.Relic: DrawHud(); DrawRelic(); break;
                case GState.Paused: DrawHud(); DrawPause(); break;
                case GState.Over: DrawEnd(false); break;
                case GState.Win: DrawEnd(true); break;
                case GState.Meta: DrawMeta(); break;
            }
            if (fade > 0f) Box(0, 0, vw, 1080f, new Color(0f, 0f, 0f, fade));
            GUI.color = Color.white;
        }

        void Box(float x, float y, float w, float h, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        }

        /// <summary>縁取りつきのパネル。</summary>
        void Frame(float x, float y, float w, float h, Color border, Color fill)
        {
            Box(x - 5f, y - 5f, w + 10f, h + 10f, new Color(0f, 0f, 0f, 0.55f));
            Box(x - 3f, y - 3f, w + 6f, h + 6f, border);
            Box(x, y, w, h, fill);
            Box(x, y, w, 2f, new Color(1f, 1f, 1f, 0.08f));
        }

        void Icon(string name, float x, float y, float w, float h)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x, y, w, h), Art.Get(name).texture);
        }

        /// <summary>文字。outline を付けると4方向に縁取りして、どんな背景でも読めるようにする。</summary>
        void Text(string s, float x, float y, float w, float h, int size, Color c,
            TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = false, bool wrap = false, bool outline = false)
        {
            st.fontSize = size;
            st.alignment = anchor;
            // 太字は太字用のフォントで描く（ない場合だけ疑似的な太字にする）
            st.font = bold && fontB != null ? fontB : fontR;
            st.fontStyle = bold && fontB == null ? FontStyle.Bold : FontStyle.Normal;
            st.wordWrap = wrap;
            GUI.color = Color.white;
            st.normal.textColor = new Color(0f, 0f, 0.04f, c.a * 0.85f);
            if (outline)
            {
                float o = Mathf.Max(2f, size * 0.06f);
                GUI.Label(new Rect(x - o, y, w, h), s, st);
                GUI.Label(new Rect(x + o, y, w, h), s, st);
                GUI.Label(new Rect(x, y - o, w, h), s, st);
                GUI.Label(new Rect(x, y + o, w, h), s, st);
            }
            GUI.Label(new Rect(x + 2f, y + 2f, w, h), s, st);
            st.normal.textColor = c;
            GUI.Label(new Rect(x, y, w, h), s, st);
        }

        static string Clock(float sec)
        {
            int t = Mathf.Max(0, (int)sec);
            return string.Format("{0}:{1:00}", t / 60, t % 60);
        }

        /// <summary>ワールド座標を仮想画面座標に変換する。</summary>
        Vector2 ToGui(Vector2 world)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            return new Vector2(sp.x / guiK, (Screen.height - sp.y) / guiK);
        }

        void DrawHud()
        {
            // ジャスト回避のスロー中は画面を青く
            if (slowTimer > 0f) Box(0, 0, vw, 1080f, new Color(0.2f, 0.6f, 1f, 0.1f * Mathf.Clamp01(slowTimer * 4f)));

            // ダメージ数値
            for (int i = 0; i < popups.Count; i++)
            {
                var p = popups[i];
                Vector2 g = ToGui(p.pos);
                var c = p.color; c.a = Mathf.Clamp01(p.life * 4f);
                Text(p.text, g.x - 100f, g.y - 24f, 200f, 48f, p.size, c, TextAnchor.MiddleCenter, true, false, true);
            }

            DrawShop();

            if (hurtFlash > 0f) Box(0, 0, vw, 1080f, new Color(1f, 0.1f, 0.15f, 0.22f * hurtFlash));

            // ハートと護符
            int hearts = MaxHp / 2;
            for (int i = 0; i < hearts; i++)
            {
                int v = pHp - i * 2;
                Icon(v >= 2 ? "heart_full" : v == 1 ? "heart_half" : "heart_empty", 26f + i * 58f, 24f, 54f, 50f);
            }
            for (int i = 0; i < shield; i++) Icon("r_amulet", 32f + (hearts + i) * 58f, 28f, 44f, 44f);

            // コイン
            Icon("coin_a", 28f, 86f, 40f, 40f);
            Text(coins.ToString(), 76f, 84f, 200f, 44f, 32, Gold, TextAnchor.MiddleLeft, true, false, true);

            // 所持レリック
            float rx = 28f;
            for (int i = 0; i < Relics.Count; i++)
            {
                if (rel[i] == 0) continue;
                Icon(Relics.Icon[i], rx, 138f, 44f, 44f);
                if (rel[i] > 1) Text("x" + rel[i], rx + 26f, 162f, 40f, 24f, 20, Color.white, TextAnchor.MiddleLeft, true, false, true);
                rx += 60f;
            }

            // 「集中」の残り時間
            if (Focused)
            {
                float fmax = Tune.FocusTime + 2f * rel[Relics.Mikiri];
                Icon("r_mikiri", 28f, 196f, 40f, 40f);
                Text("集中", 76f, 192f, 100f, 30f, 22, Cyan, TextAnchor.MiddleLeft, true, false, true);
                Box(76f, 222f, 184f, 12f, Ink);
                Box(78f, 224f, 180f * Mathf.Clamp01(focusTimer / fmax), 8f, Cyan);
            }

            Text("B" + floor + "F", vw * 0.5f - 200f, 18f, 400f, 50f, 38, Color.white, TextAnchor.MiddleCenter, true, false, true);

            // ノーダメージ報酬の状態
            if (!cur.cleared)
            {
                string s = roomDamaged ? "被弾：ノーダメージ報酬なし" : "ノーダメージ継続中" + (perfectStreak > 0 ? "（" + perfectStreak + " 連続）" : "");
                Text(s, vw * 0.5f - 300f, 64f, 600f, 30f, 22, roomDamaged ? new Color(0.6f, 0.62f, 0.7f) : Gold, TextAnchor.MiddleCenter, false, false, true);
            }
            DrawMap();

            if (boss != null && boss.spawn <= 0f)
            {
                float w = 800f, x = vw * 0.5f - w * 0.5f;
                Text(Tune.BossName[Mathf.Clamp(floor, 1, 3) - 1], x, 956f, w, 36f, 28, Color.white, TextAnchor.MiddleCenter, true, false, true);
                Frame(x, 998f, w, 22f, new Color(0.75f, 0.7f, 0.6f), Ink);
                Box(x, 998f, w * Mathf.Clamp01(boss.hp / boss.maxHp), 22f, DeathColor(boss.type));
                Box(x, 998f, w * Mathf.Clamp01(boss.hp / boss.maxHp), 6f, new Color(1f, 1f, 1f, 0.25f));
                Box(x + w * 0.5f - 1f, 995f, 2f, 28f, new Color(1f, 1f, 1f, 0.6f));   // 半分の目印（ここから行動が激しくなる）
            }

            if (warnTimer > 0f && (Time.unscaledTime * 4f) % 1f < 0.6f)
            {
                Box(0, 250f, vw, 110f, new Color(1f, 0f, 0.1f, 0.25f));
                Text("WARNING", 0, 250f, vw, 110f, 80, new Color(1f, 0.3f, 0.3f), TextAnchor.MiddleCenter, true, false, true);
            }
            else if (perfectTimer > 0f)
            {
                float a = Mathf.Clamp01(perfectTimer * 1.5f);
                Box(0, 262f, vw, 150f, new Color(0.25f, 0.18f, 0f, 0.45f * a));
                Text("NO DAMAGE!", 0, 262f, vw, 100f, 76, new Color(1f, 0.85f, 0.3f, a), TextAnchor.MiddleCenter, true, false, true);
                Text(perfectText, 0, 358f, vw, 44f, 30, new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter, false, false, true);
            }
            else if (bannerTimer > 0f)
            {
                float a = Mathf.Clamp01(bannerTimer);
                string place = floor <= 1 ? "石の地下牢" : floor == 2 ? "忘れられた墓地" : "灼熱の火口";
                Text("地下 " + floor + " 階", 0, 290f, vw, 110f, 76, new Color(1f, 1f, 1f, a), TextAnchor.MiddleCenter, true, false, true);
                Text(place, 0, 400f, vw, 50f, 34, new Color(1f, 0.82f, 0.3f, a), TextAnchor.MiddleCenter, false, false, true);
                if (floor == 1 && roomsCleared == 0)
                    Text("扉を抜けて部屋を進み、ボスを探せ", 0, 460f, vw, 50f, 28, new Color(0.78f, 0.82f, 0.92f, a), TextAnchor.MiddleCenter, false, false, true);
            }

            if (noticeTimer > 0f)
                Text(notice, 0, 700f, vw, 50f, 34, new Color(1f, 1f, 1f, Mathf.Clamp01(noticeTimer * 2f)), TextAnchor.MiddleCenter, true, false, true);
        }

        /// <summary>ショップの価格表示と、近くの商品の説明。</summary>
        void DrawShop()
        {
            if (cur.shop == null) return;
            Vector2 mg = ToGui(new Vector2(0f, 3.6f));
            Text("いらっしゃい！", mg.x - 150f, mg.y - 20f, 300f, 40f, 26, Color.white, TextAnchor.MiddleCenter, false, false, true);

            foreach (var it in cur.shop)
            {
                if (it.sold) continue;
                Vector2 g = ToGui(it.pos + new Vector2(0f, -0.85f));
                Icon("coin_a", g.x - 44f, g.y - 16f, 32f, 32f);
                Text(it.price.ToString(), g.x - 6f, g.y - 18f, 80f, 36f, 28, coins >= it.price ? Gold : Bad, TextAnchor.MiddleLeft, true, false, true);
            }

            if (shopFocus == null) return;
            var f = shopFocus;
            string name = f.kind == ShopItem.Heart ? "回復のハート" : Relics.Name[f.relic];
            string desc = f.kind == ShopItem.Heart ? "ハートを1個回復する" : Relics.Desc[f.relic];
            float w = 900f, x = vw * 0.5f - w * 0.5f;
            Frame(x, 850f, w, 130f, new Color(0.6f, 0.5f, 0.25f), Panel);
            Text(name, x, 858f, w, 44f, 34, Gold, TextAnchor.MiddleCenter, true);
            Text(desc, x + 20f, 902f, w - 40f, 34f, 24, Dim);
            Text("E キーで購入（" + f.price + " コイン）", x, 938f, w, 34f, 24, coins >= f.price ? Color.white : Bad);
        }

        /// <summary>ミニマップ。訪れた部屋と、その隣の部屋だけを表示する。</summary>
        void DrawMap()
        {
            float cx = vw - 190f, cy = 120f;
            Frame(cx - 150f, cy - 92f, 300f, 184f, new Color(0.35f, 0.38f, 0.5f), new Color(0.02f, 0.02f, 0.06f, 0.7f));
            foreach (var r in rooms.Values)
            {
                bool known = r.visited;
                if (!known)
                {
                    for (int d = 0; d < 4 && !known; d++)
                    {
                        Room nb;
                        if (r.door[d] && rooms.TryGetValue(Dungeon.Key(r.gx + Dungeon.DX[d], r.gy + Dungeon.DY[d]), out nb) && nb.visited)
                            known = true;
                    }
                }
                if (!known) continue;
                float x = cx + (r.gx - cur.gx) * 34f - 14f, y = cy - (r.gy - cur.gy) * 24f - 9f;
                if (x < cx - 146f || x > cx + 118f || y < cy - 88f || y > cy + 70f) continue;

                Color c = r.visited ? new Color(0.55f, 0.6f, 0.8f) : new Color(0.28f, 0.3f, 0.42f);
                if (r.type == RoomType.Boss) c = r.visited ? new Color(0.9f, 0.35f, 0.4f) : new Color(0.55f, 0.2f, 0.25f);
                else if (r.chest) c = Gold;
                else if (r.type == RoomType.Shop) c = r.visited ? new Color(0.4f, 0.85f, 0.5f) : new Color(0.25f, 0.5f, 0.3f);
                if (r == cur) Box(x - 3f, y - 3f, 34f, 24f, Color.white);
                Box(x, y, 28f, 18f, c);
                Box(x, y, 28f, 3f, new Color(1f, 1f, 1f, 0.2f));
            }
            Text("赤：ボス　緑：店　金：宝箱", cx - 150f, cy + 98f, 300f, 26f, 18, Dim, TextAnchor.MiddleCenter, false, false, true);
        }

        void DrawRelic()
        {
            Box(0, 0, vw, 1080f, Panel);
            bool gold = choiceWant >= 4;
            Text(gold ? "金の宝箱：レリックを選択" : "レリックを選択", 0, 190f, vw, 80f, 62, Gold, TextAnchor.MiddleCenter, true);
            Text(gold ? "ノーダメージ報酬で選択肢が4つに増えた　　1〜4 キー、またはクリック" : "1 / 2 / 3 キー、またはクリック",
                0, 278f, vw, 44f, 28, Dim);

            Vector2 m = In.MousePos();
            var mv = new Vector2(m.x / guiK, (Screen.height - m.y) / guiK);
            for (int i = 0; i < choiceCount; i++)
            {
                int id = choices[i];
                Rect r = CardRect(i, choiceCount, vw);
                bool hover = r.Contains(mv);
                Frame(r.x, r.y, r.width, r.height, hover ? Gold : new Color(0.5f, 0.45f, 0.3f),
                    hover ? new Color(0.14f, 0.15f, 0.27f) : new Color(0.07f, 0.08f, 0.16f));
                Text("[" + (i + 1) + "]", r.x, r.y + 10f, r.width, 34f, 24, Dim);
                float ix = r.x + r.width * 0.5f - 56f;
                Box(ix - 8f, r.y + 46f, 128f, 128f, new Color(0f, 0f, 0f, 0.35f));
                Icon(Relics.Icon[id], ix, r.y + 54f, 112f, 112f);
                Text(Relics.Name[id], r.x, r.y + 180f, r.width, 54f, 38, Gold, TextAnchor.MiddleCenter, true);
                string lv = rel[id] == 0 ? "NEW!" : "所持 " + rel[id] + " → " + (rel[id] + 1);
                Text(lv, r.x, r.y + 232f, r.width, 32f, 24, rel[id] == 0 ? Cyan : Color.white);
                Text(Relics.Desc[id], r.x + 24f, r.y + 270f, r.width - 48f, 86f, 23, Dim, TextAnchor.UpperCenter, false, true);
            }

            // 選び直し
            Rect rr = RerollRect(vw);
            if (rerollLeft > 0)
            {
                bool hover = rr.Contains(mv);
                Frame(rr.x, rr.y, rr.width, rr.height, hover ? Cyan : new Color(0.3f, 0.5f, 0.6f), hover ? new Color(0.1f, 0.2f, 0.28f) : new Color(0.05f, 0.1f, 0.16f));
                Text("R キー：選び直す（残り " + rerollLeft + " 回）", rr.x, rr.y, rr.width, rr.height, 28, Cyan, TextAnchor.MiddleCenter, true);
            }
            else Text("選び直しは使い切った", rr.x, rr.y, rr.width, rr.height, 24, new Color(0.5f, 0.52f, 0.6f));
        }

        void DrawPause()
        {
            Box(0, 0, vw, 1080f, Panel);
            Text("PAUSE", 0, 130f, vw, 100f, 80, Color.white, TextAnchor.MiddleCenter, true);
            Text("Esc / P で再開", 0, 230f, vw, 44f, 28, Dim);
            float y = 300f;
            for (int i = 0; i < Relics.Count; i++)
            {
                if (rel[i] == 0) continue;
                Icon(Relics.Icon[i], vw * 0.5f - 560f, y, 40f, 40f);
                Text(Relics.Name[i] + " x" + rel[i], vw * 0.5f - 500f, y, 240f, 40f, 26, Gold, TextAnchor.MiddleLeft, true);
                Text(Relics.Desc[i], vw * 0.5f - 240f, y, 900f, 40f, 22, Dim, TextAnchor.MiddleLeft);
                y += 46f;
            }
        }

        void DrawTitle()
        {
            Box(0, 0, vw, 1080f, new Color(0.03f, 0.03f, 0.08f, 0.76f));
            Text("RELIC DIVE", 0, 130f, vw, 160f, 130, Gold, TextAnchor.MiddleCenter, true, false, true);
            Text("レリックを集めて地下" + Tune.Floors + "階のボスを倒せ", 0, 296f, vw, 50f, 34, Color.white);

            float x = vw * 0.5f - 620f;
            Frame(x, 380f, 1240f, 300f, new Color(0.35f, 0.38f, 0.5f), new Color(0.03f, 0.03f, 0.08f, 0.6f));
            Text("移動：WASD / 矢印キー　　攻撃：左クリック（カーソルの方向） または J / Z（近くの敵へ自動）", x, 392f, 1240f, 40f, 25, Dim);
            Text("ローリング（無敵）：Space / 右クリック　　ショップで購入：E　　ポーズ：Esc", x, 432f, 1240f, 40f, 25, Dim);
            Icon("shot_a", x + 60f, 486f, 44f, 44f);
            Text("赤い弾は斬って消せる", x + 116f, 486f, 400f, 44f, 26, Bad, TextAnchor.MiddleLeft, true);
            Icon("heavy_a", x + 600f, 482f, 52f, 52f);
            Text("紫の弾・矢・炎・ビームは消せない", x + 664f, 486f, 560f, 44f, 26, Purple, TextAnchor.MiddleLeft, true);
            Text("ジャスト回避：攻撃が当たる直前にローリング → 敵がスローになり、5秒間「集中」（攻撃力と速度アップ）",
                x, 548f, 1240f, 40f, 25, Cyan);
            Text("ノーダメージで部屋をクリア → コインのボーナスと金の宝箱（レリック4択）。連続するほど増える",
                x, 588f, 1240f, 40f, 25, Gold);
            Text("レリックの選択肢は、1回の冒険につき1回だけ選び直せる（R キー）", x, 628f, 1240f, 40f, 25, Dim);

            if (Meta.BestFloor > 0 || Meta.Wins > 0)
            {
                string best = Meta.BestFloor > Tune.Floors ? "全フロア踏破" : "最高到達 地下 " + Meta.BestFloor + " 階";
                Text(best + "　　クリア回数 " + Meta.Wins, 0, 716f, vw, 40f, 26, Dim);
            }
            Icon("soul", vw * 0.5f - 250f, 762f, 44f, 44f);
            Text("ソウル " + Meta.Souls + "　　M キーで強化", vw * 0.5f - 196f, 762f, 500f, 44f, 30, Soul, TextAnchor.MiddleLeft, true);

            if ((Time.unscaledTime * 1.5f) % 1f < 0.65f)
                Text("Space または クリックでスタート", 0, 870f, vw, 60f, 40, Color.white, TextAnchor.MiddleCenter, true, false, true);
        }

        /// <summary>恒久強化の画面。</summary>
        void DrawMeta()
        {
            Box(0, 0, vw, 1080f, new Color(0.03f, 0.03f, 0.08f, 0.94f));
            Text("強化", 0, 50f, vw, 80f, 64, Soul, TextAnchor.MiddleCenter, true);
            Text("冒険で得たソウルで、死んでも残る強化を解放する", 0, 128f, vw, 40f, 26, Dim);
            Icon("soul", vw * 0.5f - 110f, 180f, 48f, 48f);
            Text(Meta.Souls.ToString(), vw * 0.5f - 50f, 180f, 300f, 48f, 40, Soul, TextAnchor.MiddleLeft, true);

            Vector2 m = In.MousePos();
            var mv = new Vector2(m.x / guiK, (Screen.height - m.y) / guiK);
            for (int i = 0; i < Meta.Count; i++)
            {
                Rect r = MetaRect(i, vw);
                bool maxed = Meta.Lv[i] >= Meta.Max[i];
                bool can = !maxed && Meta.Souls >= Meta.Cost(i);
                bool hover = r.Contains(mv);
                Frame(r.x, r.y, r.width, r.height, hover ? Soul : new Color(0.25f, 0.3f, 0.45f),
                    hover ? new Color(0.13f, 0.15f, 0.27f) : new Color(0.07f, 0.08f, 0.15f));
                Text("[" + (i + 1) + "]", r.x + 16f, r.y, 60f, r.height, 24, Dim, TextAnchor.MiddleLeft);
                Text(Meta.Name[i], r.x + 80f, r.y, 240f, r.height, 32, Color.white, TextAnchor.MiddleLeft, true);

                // レベルの目盛り
                for (int k = 0; k < Meta.Max[i]; k++)
                    Box(r.x + 330f + k * 30f, r.y + 24f, 22f, 20f, k < Meta.Lv[i] ? Soul : new Color(0.2f, 0.22f, 0.32f));

                Text(Meta.Desc[i], r.x + 500f, r.y, 520f, r.height, 23, Dim, TextAnchor.MiddleLeft);
                if (maxed) Text("MAX", r.x + r.width - 180f, r.y, 160f, r.height, 30, Gold, TextAnchor.MiddleRight, true);
                else
                {
                    Icon("soul", r.x + r.width - 150f, r.y + 16f, 36f, 36f);
                    Text(Meta.Cost(i).ToString(), r.x + r.width - 108f, r.y, 100f, r.height, 30, can ? Soul : Bad, TextAnchor.MiddleLeft, true);
                }
            }
            Text("数字キーまたはクリックで解放　　Esc / M で戻る", 0, 250f + Meta.Count * 78f + 14f, vw, 44f, 28, Dim);
        }

        void DrawEnd(bool win)
        {
            Box(0, 0, vw, 1080f, new Color(0.03f, 0.03f, 0.08f, Mathf.Clamp01(endTimer) * 0.8f));
            Text(win ? "CLEAR!" : "GAME OVER", 0, 170f, vw, 150f, 120,
                win ? Gold : new Color(1f, 0.3f, 0.4f), TextAnchor.MiddleCenter, true, false, true);
            Text(win ? "全フロア踏破" : "地下 " + floor + " 階で力尽きた", 0, 350f, vw, 60f, 44, Color.white, TextAnchor.MiddleCenter, true);
            Text("タイム " + Clock(runTime) + "　　撃破 " + kills + "　　クリアした部屋 " + roomsCleared + "　　倒したボス " + bossesKilled,
                0, 430f, vw, 44f, 30, Dim);
            Text("ノーダメージの部屋 " + perfectCount + "　　ジャスト回避 " + justCount, 0, 476f, vw, 44f, 30, Gold);

            float n = 0f;
            for (int i = 0; i < Relics.Count; i++) if (rel[i] > 0) n++;
            float rx = vw * 0.5f - n * 31f;
            for (int i = 0; i < Relics.Count; i++)
            {
                if (rel[i] == 0) continue;
                Icon(Relics.Icon[i], rx, 546f, 48f, 48f);
                if (rel[i] > 1) Text("x" + rel[i], rx + 28f, 574f, 40f, 24f, 20, Color.white, TextAnchor.MiddleLeft, true, false, true);
                rx += 62f;
            }

            Icon("soul", vw * 0.5f - 230f, 640f, 48f, 48f);
            Text("ソウル +" + soulsGained + "（合計 " + Meta.Souls + "）", vw * 0.5f - 172f, 640f, 600f, 48f, 36, Soul, TextAnchor.MiddleLeft, true);

            if (endTimer > 1.2f)
            {
                if ((Time.unscaledTime * 1.5f) % 1f < 0.65f)
                    Text("Space または クリックでリトライ", 0, 770f, vw, 60f, 40, Color.white, TextAnchor.MiddleCenter, true, false, true);
                Text("M キーで強化", 0, 840f, vw, 44f, 30, Soul);
            }
        }
    }
}
