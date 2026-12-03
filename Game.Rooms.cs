using UnityEngine;

namespace RelicDive
{
    /// <summary>部屋の構築と移動、当たり判定、ノーダメージ報酬、ショップ、敵の出現。</summary>
    public partial class Game
    {
        // ================= 部屋 =================

        void FreeEnemy(Enemy e)
        {
            pool.Release(e.sr); pool.Release(e.shadow); pool.Release(e.mark); pool.Release(e.aura); pool.Release(e.bang);
            e.mark = null; e.aura = null; e.bang = null;
        }

        void ClearRoomEntities()
        {
            foreach (var e in enemies) FreeEnemy(e);
            foreach (var e in spawnQueue) FreeEnemy(e);
            foreach (var s in shots) pool.Release(s.sr);
            foreach (var p in pickups) pool.Release(p.sr);
            foreach (var p in parts) pool.Release(p.sr);
            foreach (var f in fades) pool.Release(f.sr);
            foreach (var a in anims) pool.Release(a.sr);
            foreach (var p in props) pool.Release(p);
            enemies.Clear(); spawnQueue.Clear(); shots.Clear(); pickups.Clear();
            parts.Clear(); fades.Clear(); anims.Clear(); popups.Clear(); props.Clear();
            ClearHazards();
            if (cur != null && cur.shop != null)
                foreach (var it in cur.shop) it.icon = null;
            boss = null;
            shopFocus = null;
            pendingDoor = -1; pendingStairs = false; pendingRelic = 0; clearAttacks = false;
        }

        /// <summary>fromDir は通ってきた扉の向き（0 上, 1 右, 2 下, 3 左）。-1 なら部屋の中央に出る。</summary>
        void EnterRoom(Room room, int fromDir)
        {
            ClearRoomEntities();
            cur = room;
            room.visited = true;

            if (fromDir == 0) pPos = new Vector2(0f, -4f);
            else if (fromDir == 1) pPos = new Vector2(-7f, 0f);
            else if (fromDir == 2) pPos = new Vector2(0f, 4f);
            else if (fromDir == 3) pPos = new Vector2(7f, 0f);
            else pPos = new Vector2(0f, -1f);

            BuildTiles();
            if (room.chest) AddPickup(Pickup.Chest, Vector2.zero);
            if (room.stairs) AddPickup(Pickup.Stairs, new Vector2(0f, 3f));
            if (room.shop != null) BuildShop(room);
            if (!room.cleared) SpawnEnemies(room);
            roomDamaged = false;
            shield = rel[Relics.Amulet];
            fade = 1f;
            rollTimer = 0f;
            slowTimer = 0f;
        }

        bool IsDoor(int tx, int ty)
        {
            return (tx == 8 && ty == Dungeon.H - 1 && cur.door[0]) || (tx == Dungeon.W - 1 && ty == 5 && cur.door[1])
                || (tx == 8 && ty == 0 && cur.door[2]) || (tx == 0 && ty == 5 && cur.door[3]);
        }

        SpriteRenderer Tile(Sprite s, Vector2 pos, int order)
        {
            var sr = pool.Get(s, order);
            sr.transform.position = pos;
            tiles.Add(sr);
            return sr;
        }

        void AddLamp(SpriteRenderer flame, Sprite[] frames, Vector2 pos, Color color, float size, int order)
        {
            var l = new Lamp();
            l.flame = flame; l.frames = frames; l.size = size; l.seed = pos.x * 1.7f + pos.y * 2.3f + 10f;
            l.glow = Tile(Art.Get("glow"), pos, order);
            l.glow.color = color;
            lamps.Add(l);
        }

        /// <summary>
        /// 部屋の見た目を組み立てる。フロアごとに床と壁を変え（1 石の地下牢, 2 墓地, 3 火口）、
        /// 壁の影、松明、床の飾りを重ねて立体感を出す。
        /// </summary>
        void BuildTiles()
        {
            foreach (var t in tiles) pool.Release(t);
            tiles.Clear();
            lavaTiles.Clear();
            lamps.Clear();

            int theme = Mathf.Clamp(floor, 1, 3);
            string th = "f" + theme + "_";
            Sprite wallA = Art.Get(th + "wallf_a"), wallB = Art.Get(th + "wallf_b"), cap = Art.Get(th + "wallc");
            Sprite[] floors = Art.Frames(th + "floor", 3);
            Sprite rock = Art.Get(th + "rock"), lava = Art.Get("lava_a");
            string dn = cur.cleared ? "open" : "closed";
            Sprite doorF = Art.Get(th + "doorf_" + dn), doorC = Art.Get(th + "doorc_" + dn);

            for (int ty = 0; ty < Dungeon.H; ty++)
            {
                for (int tx = 0; tx < Dungeon.W; tx++)
                {
                    var pos = new Vector2(tx - 8f, ty - 5f);
                    bool edge = tx == 0 || ty == 0 || tx == Dungeon.W - 1 || ty == Dungeon.H - 1;
                    bool top = ty == Dungeon.H - 1;
                    bool isDoor = edge && IsDoor(tx, ty);
                    bool isLava = !edge && cur.lava[tx, ty];
                    int hash = (((tx * 73856093) ^ (ty * 19349663) ^ (cur.gx * 83492791) ^ (cur.gy * 2971)) & 0x7fffffff) >> 3;   // タイルごとにばらつく値
                    Sprite s;
                    if (isDoor) s = top ? doorF : doorC;
                    else if (top) s = hash % 4 == 0 ? wallB : wallA;      // 奥の壁は正面が見える
                    else if (edge) s = cap;                              // 手前と左右の壁は上面だけ見える
                    else if (isLava) s = lava;
                    else s = floors[hash % 6 == 0 ? 1 : hash % 9 == 1 ? 2 : 0];

                    var sr = Tile(s, pos, -1000);
                    if (isDoor && (tx == 0 || tx == Dungeon.W - 1)) sr.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    if (isLava)
                    {
                        lavaTiles.Add(sr);
                        AddLamp(null, null, pos, new Color(1f, 0.5f, 0.15f, 0.28f), 1.5f, -930);
                    }

                    if (!edge && cur.solid[tx, ty])
                    {
                        var sh = Tile(Art.Get("shadow"), pos + new Vector2(0.1f, -0.36f), -940);
                        sh.transform.localScale = new Vector3(1.5f, 1.3f, 1f);
                        Tile(rock, pos + new Vector2(0f, 0.08f), Order(pos.y - 0.3f));
                    }
                }
            }

            // 壁が床に落とす影（光は左上から）
            var st = Tile(Art.Get("grad"), new Vector2(0f, 4.05f), -950);
            st.transform.localScale = new Vector3(15f, 0.9f, 1f);
            st.color = new Color(1f, 1f, 1f, 0.6f);
            var sl = Tile(Art.Get("grad"), new Vector2(-7.2f, 0f), -950);
            sl.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            sl.transform.localScale = new Vector3(9f, 0.6f, 1f);
            sl.color = new Color(1f, 1f, 1f, 0.45f);

            // 床の飾り（ひび、骨、草など）。部屋ごとに同じ配置になるよう乱数の種を固定する
            var rnd = new System.Random(cur.gx * 73 + cur.gy * 131 + floor * 17 + 5);
            Sprite[] decs = Art.Frames(th + "dec", 3);
            for (int i = 0; i < 9; i++)
            {
                int tx = rnd.Next(1, Dungeon.W - 1), ty = rnd.Next(1, Dungeon.H - 1);
                float ox = (float)rnd.NextDouble() * 0.5f - 0.25f, oy = (float)rnd.NextDouble() * 0.5f - 0.25f;
                Sprite d = decs[rnd.Next(0, 3)];
                if (cur.solid[tx, ty] || cur.lava[tx, ty]) continue;
                Tile(d, new Vector2(tx - 8f + ox, ty - 5f + oy), -980);
            }

            // 奥の壁の松明
            Sprite[] torch = Art.Frames(th + "torch", 3);
            Color lc = theme == 1 ? new Color(1f, 0.72f, 0.35f, 0.2f)
                : theme == 2 ? new Color(0.35f, 1f, 0.85f, 0.17f) : new Color(1f, 0.45f, 0.25f, 0.2f);
            for (int tx = 3; tx <= 13; tx += 5)
            {
                if (tx == 8 && cur.door[0]) continue;
                var pos = new Vector2(tx - 8f, 5.1f);
                var fl = Tile(torch[0], pos, -940);
                AddLamp(fl, torch, pos + new Vector2(0f, -0.1f), lc, 3.6f, 3900);
            }
        }

        void CheckClear()
        {
            if (cur.cleared || enemies.Count > 0 || spawnQueue.Count > 0) return;
            cur.cleared = true;
            roomsCleared++;
            Sfx.Door();
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                if (!shots[i].hostile) continue;
                Spark(shots[i].pos, new Color(1f, 0.5f, 0.5f), 3, 2f, 0.25f);
                RemoveShot(i);
            }
            ClearHazards();

            // ノーダメージ報酬：コイン、金の宝箱（4択）、冒険終了時のソウル。連続すると増える
            cur.gold = !roomDamaged;
            if (!roomDamaged)
            {
                perfectStreak++;
                perfectCount++;
                int bonus = (Tune.PerfectCoins + 3 * floor + 2 * Mathf.Min(perfectStreak - 1, 4)) * (1 + rel[Relics.Oath]);
                if (cur.type == RoomType.Boss) bonus *= 2;
                DropCoins(Vector2.zero, bonus);
                perfectText = "コイン +" + bonus + "　金の宝箱（4択）" + (perfectStreak > 1 ? "　" + perfectStreak + " 連続！" : "");
                perfectTimer = 2.6f;
                Sfx.Perfect();
                AddFade(Art.Get("ring"), pPos, new Color(1f, 0.85f, 0.3f, 0.9f), 0.5f, 2950, Vector3.one * 0.5f, 6f);
            }

            BuildTiles();
            cur.chest = true;
            AddPickup(Pickup.Chest, Vector2.zero);
            if (cur.type == RoomType.Boss)
            {
                cur.stairs = true;
                AddPickup(Pickup.Stairs, new Vector2(0f, 3f));
            }
        }

        // ================= 当たり判定（タイルとの矩形判定） =================

        bool Solid(int tx, int ty, bool fly)
        {
            if (tx < 0 || ty < 0 || tx >= Dungeon.W || ty >= Dungeon.H) return true;
            if (tx == 0 || ty == 0 || tx == Dungeon.W - 1 || ty == Dungeon.H - 1)
                return !(cur.cleared && IsDoor(tx, ty));
            return !fly && cur.solid[tx, ty];
        }

        bool Blocked(Vector2 p, float r, bool fly)
        {
            int x0 = Mathf.FloorToInt(p.x - r + 8.5f), x1 = Mathf.FloorToInt(p.x + r + 8.5f);
            int y0 = Mathf.FloorToInt(p.y - r + 5.5f), y1 = Mathf.FloorToInt(p.y + r + 5.5f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (Solid(x, y, fly)) return true;
            return false;
        }

        /// <summary>X と Y を別々に動かすことで、壁に沿って滑るように移動させる。</summary>
        void Slide(ref Vector2 pos, Vector2 d, float r, bool fly)
        {
            var nx = new Vector2(pos.x + d.x, pos.y);
            if (!Blocked(nx, r, fly)) pos = nx;
            var ny = new Vector2(pos.x, pos.y + d.y);
            if (!Blocked(ny, r, fly)) pos = ny;
        }

        // ================= ショップ =================

        void BuildShop(Room room)
        {
            var ms = pool.Get(Art.Get("shadow"), -500);
            ms.transform.position = new Vector3(0f, 1.85f, 0f);
            ms.transform.localScale = new Vector3(1.1f, 1.1f, 1f);
            props.Add(ms);
            var m = pool.Get(Art.Get("merchant"), Order(2.2f));
            m.transform.position = new Vector3(0.1f, 2.45f, 0f);
            props.Add(m);

            int used = 0;
            foreach (var it in room.shop)
            {
                if (it.sold) continue;
                if (it.kind == ShopItem.Relic)
                {
                    // 入荷するレリックは入室時に決める（すでに上限のものは並べない）
                    if (it.relic < 0 || rel[it.relic] >= Relics.Max) it.relic = RandomRelic(exceptBuf, used);
                    if (it.relic < 0) { it.kind = ShopItem.Heart; it.price = Tune.HeartPrice; }
                    else exceptBuf[used++] = it.relic;
                }
                var ped = pool.Get(Art.Get("pedestal"), -800);
                ped.transform.position = it.pos + new Vector2(0f, -0.25f);
                props.Add(ped);
                it.icon = pool.Get(Art.Get(it.kind == ShopItem.Heart ? "heart_full" : Relics.Icon[it.relic]), Order(it.pos.y));
                it.icon.transform.position = it.pos + new Vector2(0f, 0.3f);
                props.Add(it.icon);
            }
        }

        void UpdateShop()
        {
            shopFocus = null;
            if (cur.shop == null) return;
            float best = 1.2f;
            foreach (var it in cur.shop)
            {
                if (it.sold) continue;
                float sq = (it.pos - pPos).sqrMagnitude;
                if (sq < best) { best = sq; shopFocus = it; }
            }
            if (shopFocus == null || !In.Interact()) return;

            var item = shopFocus;
            if (coins < item.price)
            {
                Sfx.Error();
                Notice("コインが足りない");
                return;
            }
            if (item.kind == ShopItem.Heart && pHp >= MaxHp)
            {
                Sfx.Error();
                Notice("HPは満タン");
                return;
            }
            coins -= item.price;
            item.sold = true;
            if (item.icon != null) item.icon.gameObject.SetActive(false);
            if (item.kind == ShopItem.Heart) pHp = Mathf.Min(MaxHp, pHp + 2);
            else
            {
                GainRelic(item.relic);
                Notice(Relics.Name[item.relic] + " を手に入れた");
            }
            Spark(item.pos, new Color(1f, 0.85f, 0.3f), 14, 5f, 0.5f);
            Sfx.LevelUp();
            shopFocus = null;
        }

        // ================= 敵の出現 =================

        // フロアごとの出現テーブル（種類と重み）。深い部屋でだけ出る敵は minDepth で指定する
        static readonly EType[][] SpawnType =
        {
            new[] { EType.Slime, EType.Bat, EType.Spider, EType.Mushroom, EType.Mage, EType.Goblin },
            new[] { EType.Skeleton, EType.Ghost, EType.SplitSlime, EType.Archer, EType.Wisp, EType.Knight, EType.Mage, EType.Spider },
            new[] { EType.Imp, EType.Golem, EType.FireBat, EType.Bomber, EType.Salamander, EType.Eye, EType.Knight, EType.Archer, EType.Skeleton }
        };
        static readonly int[][] SpawnWeight =
        {
            new[] { 30, 20, 18, 12, 10, 10 },
            new[] { 20, 16, 14, 14, 14, 8, 8, 6 },
            new[] { 16, 9, 15, 15, 13, 10, 7, 8, 7 }
        };
        static readonly int[][] SpawnMinDepth =
        {
            new[] { 0, 0, 0, 1, 2, 2 },
            new[] { 0, 0, 0, 1, 0, 2, 0, 0 },
            new[] { 0, 1, 0, 0, 0, 1, 2, 0, 0 }
        };

        EType PickEnemy(int depth)
        {
            int f = Mathf.Clamp(floor, 1, 3) - 1;
            int total = 0;
            for (int i = 0; i < SpawnType[f].Length; i++)
                if (depth >= SpawnMinDepth[f][i]) total += SpawnWeight[f][i];
            int r = Random.Range(0, total);
            for (int i = 0; i < SpawnType[f].Length; i++)
            {
                if (depth < SpawnMinDepth[f][i]) continue;
                r -= SpawnWeight[f][i];
                if (r < 0) return SpawnType[f][i];
            }
            return SpawnType[f][0];
        }

        void SpawnEnemies(Room room)
        {
            if (room.type == RoomType.Boss)
            {
                EType bt = floor <= 1 ? EType.King : floor == 2 ? EType.Lich : EType.Dragon;
                boss = Make(bt, new Vector2(0f, 2f), 1.2f);
                warnTimer = 2.5f;
                Sfx.Warn();
                return;
            }

            int count = Mathf.Min(9, 2 + room.depth + floor);
            for (int i = 0; i < count; i++)
            {
                EType t = PickEnemy(room.depth);
                Vector2 pos = Vector2.zero;
                for (int tries = 0; tries < 40; tries++)
                {
                    int tx = Random.Range(1, Dungeon.W - 1), ty = Random.Range(1, Dungeon.H - 1);
                    pos = new Vector2(tx - 8f, ty - 5f);
                    if (!room.solid[tx, ty] && !room.lava[tx, ty] && (pos - pPos).sqrMagnitude > 16f) break;
                }
                var e = Make(t, pos, 0.7f + i * 0.05f);
                if ((floor >= 2 || room.depth >= 3) && Random.value < Tune.EliteChance) MakeElite(e);
            }
        }

        /// <summary>エリート敵：大きくて硬く、コインを多く落とし、倒すと必ずハートを落とす。</summary>
        void MakeElite(Enemy e)
        {
            e.elite = true;
            e.hp *= Tune.EliteHp;
            e.maxHp = e.hp;
            e.radius *= 1.2f;
            e.scale = 1.25f;
            e.coins *= 3;
            e.knockMul *= 0.6f;
            e.aura = pool.Get(Art.Get("glow"), -550);
            e.aura.color = new Color(1f, 0.8f, 0.2f, 0f);
        }

        static void Stat(Enemy e, float hp, float speed, float radius, int dmg, int coins, string sprite)
        {
            e.hp = hp; e.speed = speed; e.radius = radius; e.dmg = dmg; e.coins = coins;
            e.fa = Art.Get(sprite + "_a");
            e.fb = Art.Get(sprite + "_b");
        }

        Enemy Make(EType t, Vector2 pos, float delay)
        {
            var e = new Enemy();
            e.type = t; e.pos = pos; e.spawn = delay;
            e.counter = Random.value < 0.5f ? 1 : -1;
            switch (t)
            {
                case EType.Slime: Stat(e, 20f, 4.4f, 0.4f, 1, 1, "slime"); e.timer = Random.Range(0.2f, 0.8f); break;
                case EType.Bat: Stat(e, 10f, 3f, 0.32f, 1, 1, "bat"); e.flying = true; e.phase = Random.value * 6f; break;
                case EType.Mage: Stat(e, 20f, 1.8f, 0.38f, 1, 2, "mage"); e.timer = Random.Range(1.2f, 2.4f); e.yoff = 0.3f; break;
                case EType.Spider: Stat(e, 14f, 7f, 0.32f, 1, 1, "spider"); e.timer = Random.Range(0.2f, 0.6f); break;
                case EType.Mushroom: Stat(e, 26f, 0.8f, 0.4f, 1, 2, "mush"); e.timer = Random.Range(1.2f, 2.6f); e.yoff = 0.25f; break;
                case EType.Goblin: Stat(e, 22f, 3f, 0.36f, 1, 2, "goblin"); e.timer = Random.Range(1.2f, 2.4f); e.yoff = 0.3f; break;
                case EType.Skeleton: Stat(e, 35f, 2.2f, 0.38f, 1, 2, "skel"); e.timer = Random.Range(0.5f, 1.5f); e.yoff = 0.3f; break;
                case EType.Ghost: Stat(e, 24f, 2.4f, 0.4f, 1, 2, "ghost"); e.flying = true; e.timer = Random.Range(1.5f, 2.5f); break;
                case EType.SplitSlime: Stat(e, 30f, 3.8f, 0.45f, 1, 2, "bslime"); e.timer = Random.Range(0.2f, 0.8f); break;
                case EType.Mini: Stat(e, 8f, 5f, 0.25f, 1, 1, "mini"); e.timer = Random.Range(0.1f, 0.4f); e.yoff = 0.05f; break;
                case EType.Archer: Stat(e, 22f, 2f, 0.36f, 1, 3, "archer"); e.timer = Random.Range(1f, 2.2f); e.yoff = 0.3f; break;
                case EType.Wisp: Stat(e, 12f, 4.2f, 0.28f, 1, 2, "wisp"); e.flying = true; e.timer = Random.Range(1.5f, 3f); break;
                case EType.Knight: Stat(e, 80f, 1.9f, 0.5f, 2, 5, "knight"); e.knockMul = 0.4f; e.timer = 1f; e.yoff = 0.35f; break;
                case EType.Imp: Stat(e, 28f, 3.2f, 0.36f, 1, 3, "imp"); e.timer = Random.Range(1f, 2f); e.flying = true; break;
                case EType.Golem: Stat(e, 110f, 1.3f, 0.62f, 2, 5, "golem"); e.knockMul = 0.3f; e.timer = 1f; e.yoff = 0.25f; break;
                case EType.FireBat: Stat(e, 16f, 4f, 0.32f, 1, 2, "fbat"); e.flying = true; e.phase = Random.value * 6f; break;
                case EType.Bomber: Stat(e, 18f, 4.2f, 0.34f, 1, 2, "bomber"); e.yoff = 0.2f; break;
                case EType.Salamander: Stat(e, 30f, 7.5f, 0.4f, 1, 3, "sala"); e.timer = Random.Range(0.6f, 1.4f); e.knockMul = 0.7f; break;
                case EType.Eye: Stat(e, 34f, 1.2f, 0.4f, 1, 4, "eye"); e.flying = true; e.timer = Random.Range(1.5f, 3f); break;
                case EType.King: Stat(e, Tune.BossHp[0], 1f, 0.85f, 2, Tune.BossCoins, "king"); e.timer = 1.5f; e.yoff = 0.2f; break;
                case EType.Lich: Stat(e, Tune.BossHp[1], 1.6f, 0.8f, 2, Tune.BossCoins, "lich"); e.flying = true; e.timer = 1.5f; e.yoff = 0.55f; break;
                default: Stat(e, Tune.BossHp[2], 1.2f, 1.3f, 2, Tune.BossCoins, "dragon"); e.timer = 1.5f; e.yoff = 0.25f; break;
            }
            e.boss = t == EType.King || t == EType.Lich || t == EType.Dragon;
            if (e.boss) e.knockMul = 0.08f;
            else e.hp *= 1f + Tune.FloorHpScale * (floor - 1);
            e.maxHp = e.hp;
            e.mark = pool.Get(Art.Get("summon"), -600);
            e.mark.transform.position = pos;
            e.shadow = pool.Get(Art.Get("shadow"), -500);
            e.shadow.color = new Color(1f, 1f, 1f, 0f);
            e.sr = pool.Get(e.fa, Order(pos.y));
            e.sr.color = new Color(1f, 1f, 1f, 0f);
            e.sr.transform.position = pos;
            spawnQueue.Add(e);
            return e;
        }

        void Flush()
        {
            if (spawnQueue.Count == 0) return;
            enemies.AddRange(spawnQueue);
            spawnQueue.Clear();
        }
    }
}
