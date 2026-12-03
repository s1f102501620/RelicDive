using System.Collections.Generic;
using UnityEngine;

namespace RelicDive
{
    public enum GState { Title, Play, Relic, Paused, Over, Win, Meta }

    /// <summary>
    /// ゲーム本体。再生開始時に自動で生成されるので、シーンへの配置は不要。
    /// このファイルは全体の進行、プレイヤー、戦闘、アイテム、エフェクトを担当する。
    /// </summary>
    public partial class Game : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("RelicDive");
            DontDestroyOnLoad(go);
            go.AddComponent<Game>();
        }

        GState state = GState.Title;
        Camera cam;
        Pool pool;
        SpriteRenderer playerSr, playerShadow, slashSr, focusGlow, vignette;
        Sprite[] heroIdle, heroRun, coinF;
        Sprite heroAtk, heroRoll;

        Dictionary<int, Room> rooms;
        Room cur;
        int floor = 1;

        readonly List<SpriteRenderer> tiles = new List<SpriteRenderer>(320);
        readonly List<SpriteRenderer> lavaTiles = new List<SpriteRenderer>(16);
        readonly List<SpriteRenderer> props = new List<SpriteRenderer>(16);
        readonly List<Lamp> lamps = new List<Lamp>(16);
        readonly List<Enemy> enemies = new List<Enemy>(32);
        readonly List<Enemy> spawnQueue = new List<Enemy>(16);
        readonly List<Shot> shots = new List<Shot>(128);
        readonly List<Pickup> pickups = new List<Pickup>(64);
        readonly List<Hazard> hazards = new List<Hazard>(16);
        readonly List<Beam> beams = new List<Beam>(8);
        readonly List<FirePatch> fires = new List<FirePatch>(64);
        readonly List<Particle> parts = new List<Particle>(256);
        readonly List<Fade> fades = new List<Fade>(32);
        readonly List<Anim> anims = new List<Anim>(16);
        readonly List<Popup> popups = new List<Popup>(32);

        Vector2 pPos, rollDir;
        Vector2 facing = Vector2.right, aim = Vector2.right;
        int pHp, rollId, shield, reviveLeft;
        float invuln, rollTimer, rollCd, atkCd, slashTimer, walkT, rollElapsed, afterT;
        bool faceLeft, moving, justDone;

        // ジャスト回避とノーダメージ報酬
        float focusTimer, slowTimer, perfectTimer;
        bool roomDamaged;
        int perfectStreak, perfectCount, justCount, rerollLeft;
        string perfectText = "";

        float shake, hitStop, hurtFlash, fade, warnTimer, bannerTimer, endTimer, runTime, noticeTimer;
        string notice = "";
        int kills, roomsCleared, vamp, coins, coinsRun, bossesKilled, soulsGained, pendingDoor = -1, pendingRelic;
        bool pendingStairs, clearAttacks;
        Enemy boss;
        ShopItem shopFocus;

        readonly int[] rel = new int[Relics.Count];
        readonly int[] choices = new int[4];
        readonly int[] exceptBuf = new int[8];
        int choiceCount, choiceWant;

        // ---- レリックと恒久強化から計算されるステータス ----
        bool Focused { get { return focusTimer > 0f; } }
        float Atk { get { return Tune.BaseAttack * (1f + 0.3f * rel[Relics.Blade] + 0.1f * Meta.Lv[Meta.Atk]) * (Focused ? 1f + Tune.FocusAttack : 1f); } }
        float Speed { get { return Tune.MoveSpeed * (1f + 0.15f * rel[Relics.Boots] + 0.05f * Meta.Lv[Meta.Speed]) * (Focused ? 1f + Tune.FocusSpeed : 1f); } }
        float Range { get { return Tune.AttackRange * (1f + 0.3f * rel[Relics.Great]); } }
        float AtkCd { get { return Tune.AttackCooldown / (1f + 0.25f * rel[Relics.Bracelet]); } }
        float CritRate { get { return 0.05f + 0.2f * rel[Relics.Crit]; } }
        float RollCdTime { get { return Tune.RollCooldown * (1f - 0.25f * rel[Relics.Feather]); } }
        float HeartRate { get { return Tune.HeartDrop + 0.04f * Meta.Lv[Meta.Luck]; } }
        int MaxHp { get { return Tune.BaseHp + 2 * rel[Relics.Vessel] + 2 * Meta.Lv[Meta.Hp]; } }

        static int Order(float y) { return 1000 - (int)(y * 50f); }
        static Vector2 Dir(float a) { return new Vector2(Mathf.Cos(a), Mathf.Sin(a)); }
        static float Deg(Vector2 v) { return Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg; }

        /// <summary>攻撃が当たる状態か（出現演出中とすり抜け中は当たらない）。</summary>
        static bool Alive(Enemy e) { return !e.dead && e.spawn <= 0f && !e.phased; }

        void Awake()
        {
            Art.Init();
            Sfx.Init(gameObject);
            Meta.Load();

            // 専用のカメラを作る。場面にもともとあるカメラ（Cinemachine や Pixel Perfect Camera が付いていることもある）は使わず、
            // ゲームの絵は専用のレイヤーに置いて、このカメラだけが一番手前で映す。場面に何があっても見た目が変わらない
            var cgo = new GameObject("RelicDive Camera");
            cgo.transform.SetParent(transform, false);
            cam = cgo.AddComponent<Camera>();
            cam.depth = 100f;
            cam.cullingMask = 1 << Pool.Layer;
            if (FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 0) cgo.AddComponent<AudioListener>();
            cam.orthographic = true;
            cam.orthographicSize = Tune.CamSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.04f, 0.04f, 0.07f);
            cam.transform.position = new Vector3(0f, 0f, -10f);

            pool = new Pool(transform);
            heroIdle = Art.Frames("hero_idle", 2);
            heroRun = Art.Frames("hero_run", 4);
            heroAtk = Art.Get("hero_atk");
            heroRoll = Art.Get("hero_roll");
            coinF = Art.Frames("coin", 4);

            vignette = pool.Get(Art.Get("vignette"), 4000);
            vignette.transform.localScale = new Vector3(0.92f, 0.92f, 1f);
            focusGlow = pool.Get(Art.Get("glow"), -520);
            focusGlow.gameObject.SetActive(false);
            playerShadow = pool.Get(Art.Get("shadow"), -500);
            playerSr = pool.Get(heroIdle[0], 0);
            slashSr = pool.Get(Art.Get("slash"), 3000);
            slashSr.gameObject.SetActive(false);

            NewRun();
            state = GState.Title;
        }

        void NewRun()
        {
            for (int i = 0; i < rel.Length; i++) rel[i] = 0;
            pHp = MaxHp;
            floor = 1;
            kills = 0; roomsCleared = 0; vamp = 0; runTime = 0f;
            coins = 15 * Meta.Lv[Meta.Coins]; coinsRun = 0; bossesKilled = 0; soulsGained = 0;
            reviveLeft = Meta.Lv[Meta.Revive];
            rerollLeft = 1 + Meta.Lv[Meta.Reroll];
            perfectStreak = 0; perfectCount = 0; justCount = 0;
            focusTimer = 0f; slowTimer = 0f; perfectTimer = 0f;
            invuln = 0f; rollTimer = 0f; rollCd = 0f; atkCd = 0f; slashTimer = 0f;
            shake = 0f; hitStop = 0f; hurtFlash = 0f; endTimer = 0f; noticeTimer = 0f;
            facing = Vector2.right; aim = Vector2.right; faceLeft = false;
            playerSr.gameObject.SetActive(true);
            playerShadow.gameObject.SetActive(true);
            BuildFloor();
            pendingRelic = Meta.Lv[Meta.StartRelic] > 0 ? 3 : 0;
            state = GState.Play;
        }

        void BuildFloor()
        {
            Room start;
            rooms = Dungeon.Generate(floor, out start);
            cam.backgroundColor = floor <= 1 ? new Color(0.04f, 0.04f, 0.07f)
                : floor == 2 ? new Color(0.03f, 0.055f, 0.045f) : new Color(0.07f, 0.035f, 0.04f);
            EnterRoom(start, -1);
            bannerTimer = 2.5f;
        }

        void Notice(string text)
        {
            notice = text;
            noticeTimer = 1.6f;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            switch (state)
            {
                case GState.Title:
                    if (In.MetaKey()) { state = GState.Meta; Sfx.Select(); }
                    else if (In.Confirm() || In.Click()) { NewRun(); Sfx.Select(); }
                    break;

                case GState.Play:
                    if (In.Pause()) { state = GState.Paused; break; }
                    if (hitStop > 0f) { hitStop -= dt; break; }
                    Sim(dt);
                    break;

                case GState.Relic:
                    UpdateRelic();
                    break;

                case GState.Paused:
                    if (In.Pause() || In.Confirm()) state = GState.Play;
                    break;

                case GState.Over:
                case GState.Win:
                    endTimer += dt;
                    UpdateParticles(dt);
                    UpdateFades(dt);
                    UpdateAnims(dt);
                    if (endTimer > 1.2f)
                    {
                        if (In.MetaKey()) { NewRun(); state = GState.Meta; Sfx.Select(); }
                        else if (In.Confirm() || In.Click()) { NewRun(); Sfx.Select(); }
                    }
                    break;

                case GState.Meta:
                    UpdateMeta();
                    break;
            }

            shake = Mathf.MoveTowards(shake, 0f, dt * 2f);
            hurtFlash = Mathf.MoveTowards(hurtFlash, 0f, dt * 2.5f);
            fade = Mathf.MoveTowards(fade, 0f, dt * 4f);
            warnTimer -= dt;
            bannerTimer -= dt;
            noticeTimer -= dt;
            perfectTimer -= dt;
            UpdateView();
        }

        void Sim(float dt)
        {
            runTime += dt;
            focusTimer -= dt;

            // ジャスト回避の直後は、敵と弾だけがゆっくりになる
            float edt = dt;
            if (slowTimer > 0f)
            {
                slowTimer -= dt;
                edt = dt * Tune.JustSlowScale;
            }

            UpdatePlayer(dt);
            UpdateEnemies(edt);
            UpdateShots(edt);
            UpdateHazards(edt);
            UpdateBeams(edt);
            UpdateFires(edt);
            UpdatePickups(dt);
            UpdateShop();
            UpdateParticles(dt);
            UpdateFades(dt);
            UpdateAnims(dt);
            UpdatePopups(dt);
            Cleanup();
            if (clearAttacks) { clearAttacks = false; ClearHazards(); }
            CheckClear();

            if (pHp <= 0)
            {
                if (reviveLeft <= 0) { Die(); return; }
                Revive();
            }
            if (pendingRelic > 0) { int n = pendingRelic; pendingRelic = 0; OpenRelic(n); return; }
            if (pendingStairs) { pendingStairs = false; NextFloor(); return; }
            if (pendingDoor >= 0)
            {
                int d = pendingDoor;
                pendingDoor = -1;
                Room next;
                if (rooms.TryGetValue(Dungeon.Key(cur.gx + Dungeon.DX[d], cur.gy + Dungeon.DY[d]), out next))
                    EnterRoom(next, d);
            }
        }

        // ================= プレイヤー =================

        void UpdatePlayer(float dt)
        {
            Vector2 mv = In.Move();
            moving = mv.sqrMagnitude > 0.01f;
            if (moving)
            {
                facing = mv.normalized;
                walkT += dt;
                if (slashTimer <= 0f && Mathf.Abs(mv.x) > 0.1f) faceLeft = mv.x < 0f;
            }
            rollCd -= dt; invuln -= dt; atkCd -= dt; slashTimer -= dt;

            if (rollTimer > 0f)
            {
                rollTimer -= dt;
                rollElapsed += dt;
                Slide(ref pPos, rollDir * Tune.RollSpeed * dt, Tune.PlayerRadius, false);

                afterT -= dt;
                if (afterT <= 0f)
                {
                    afterT = 0.045f;
                    AddFade(heroRoll, pPos + new Vector2(0f, 0.32f), new Color(0.55f, 0.85f, 1f, 0.5f), 0.22f, Order(pPos.y) - 1, Vector3.one, 0f);
                }

                int fs = rel[Relics.Feather];
                if (fs > 0)
                {
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        var e = enemies[i];
                        if (!Alive(e) || e.rollId == rollId) continue;
                        float rr = e.radius + 0.5f;
                        if ((e.pos - pPos).sqrMagnitude < rr * rr)
                        {
                            e.rollId = rollId;
                            HitEnemy(e, Atk * 0.8f * fs, false, rollDir, 5f, false);
                        }
                    }
                }
            }
            else
            {
                float slow = slashTimer > 0f ? 0.5f : 1f;
                Slide(ref pPos, mv * Speed * slow * dt, Tune.PlayerRadius, false);

                if (In.Roll() && rollCd <= 0f)
                {
                    rollDir = facing;
                    rollTimer = Tune.RollTime;
                    rollCd = RollCdTime;
                    rollId++;
                    rollElapsed = 0f;
                    justDone = false;
                    afterT = 0f;
                    Sfx.Roll();
                }
                else
                {
                    int atk = In.Attack();
                    if (atk != 0 && atkCd <= 0f) DoAttack(atk);
                }
            }

            int tx = Mathf.FloorToInt(pPos.x + 8.5f), ty = Mathf.FloorToInt(pPos.y + 5.5f);

            // 溶岩（ローリング中は飛び越えられる）
            if (tx > 0 && ty > 0 && tx < Dungeon.W - 1 && ty < Dungeon.H - 1
                && cur.lava[tx, ty] && rollTimer <= 0f && invuln <= 0f)
                HurtPlayer(1);

            // 扉に入ったら隣の部屋へ
            if (ty >= Dungeon.H - 1 && cur.door[0]) pendingDoor = 0;
            else if (tx >= Dungeon.W - 1 && cur.door[1]) pendingDoor = 1;
            else if (ty <= 0 && cur.door[2]) pendingDoor = 2;
            else if (tx <= 0 && cur.door[3]) pendingDoor = 3;
        }

        Enemy Nearest(Vector2 from, float range, Enemy except)
        {
            Enemy best = null;
            float bestSq = range * range;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!Alive(e) || e == except) continue;
                float sq = (e.pos - from).sqrMagnitude;
                if (sq < bestSq) { bestSq = sq; best = e; }
            }
            return best;
        }

        void DoAttack(int mode)
        {
            Vector2 dir = facing;
            if (mode == 1)
            {
                Vector2 m = In.MousePos();
                Vector2 w = cam.ScreenToWorldPoint(new Vector3(m.x, m.y, 10f));
                Vector2 d = w - pPos;
                if (d.sqrMagnitude > 0.0001f) dir = d.normalized;
            }
            else
            {
                Enemy t = Nearest(pPos, Range + 2f, null);
                if (t != null)
                {
                    Vector2 d = t.pos - pPos;
                    if (d.sqrMagnitude > 0.0001f) dir = d.normalized;
                }
            }
            aim = dir;
            if (Mathf.Abs(dir.x) > 0.1f) faceLeft = dir.x < 0f;
            atkCd = AtkCd;
            slashTimer = Tune.SlashTime;
            Sfx.Swing();
            Slide(ref pPos, dir * 0.2f, Tune.PlayerRadius, false);

            float range = Range;
            bool any = false;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!Alive(e)) continue;
                Vector2 d = e.pos - pPos;
                float dist = d.magnitude;
                if (dist > range + e.radius) continue;
                if (dist > 0.7f + e.radius * 0.5f && Vector2.Dot(d / dist, dir) < 0.3f) continue;
                bool crit = Random.value < CritRate;
                HitEnemy(e, Atk * (crit ? 2f : 1f), crit, dir, 6f, true);
                any = true;
            }

            // 斬撃で赤い弾は打ち消せる。紫の弾・矢・炎（heavy）は消せない
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                if (!s.hostile || s.heavy) continue;
                Vector2 d = s.pos - pPos;
                float dist = d.magnitude;
                if (dist > range || (dist > 0.5f && Vector2.Dot(d / dist, dir) < 0.3f)) continue;
                Spark(s.pos, new Color(1f, 0.5f, 0.5f), 4, 3f, 0.25f);
                RemoveShot(i);
            }

            if (any)
            {
                hitStop = 0.035f;
                shake = Mathf.Max(shake, 0.1f);
            }

            int ws = rel[Relics.Wave];
            if (ws > 0)
            {
                var s = new Shot();
                s.pos = pPos + dir * 0.4f;
                s.vel = dir * 12f;
                s.dmg = Atk * 0.5f * ws;
                s.life = 0.55f;
                s.radius = 0.6f;
                s.hit = new List<Enemy>(4);
                s.fa = s.fb = Art.Get("slash");
                s.sr = pool.Get(s.fa, 2600);
                s.sr.color = new Color(0.7f, 0.95f, 1f, 0.9f);
                s.sr.transform.localRotation = Quaternion.Euler(0f, 0f, Deg(dir));
                s.sr.transform.localScale = new Vector3(0.8f, 0.8f, 1f);
                s.sr.transform.position = s.pos;
                shots.Add(s);
            }
        }

        /// <summary>
        /// 敵の攻撃がプレイヤーに重なったときに呼ぶ。ローリング中ならジャスト回避の判定をし、
        /// 無敵時間でなければダメージを与える。攻撃が命中した扱いなら true。
        /// </summary>
        bool Strike(int dmg)
        {
            if (rollTimer > 0f) { JustDodge(); return false; }
            if (invuln > 0f) return false;
            HurtPlayer(dmg);
            return true;
        }

        /// <summary>ジャスト回避。ローリング開始直後に攻撃をすり抜けると、敵がスローになり「集中」状態になる。</summary>
        void JustDodge()
        {
            if (justDone || rollElapsed > Tune.JustWindow) return;
            justDone = true;
            justCount++;
            slowTimer = Tune.JustSlowTime;
            focusTimer = Tune.FocusTime + 2f * rel[Relics.Mikiri];
            rollCd = 0f;
            Sfx.Just();

            var p = new Popup();
            p.pos = pPos + new Vector2(0f, 1.1f);
            p.text = "JUST!";
            p.life = 0.9f;
            p.size = 44;
            p.color = new Color(0.5f, 0.95f, 1f);
            popups.Add(p);
            AddFade(Art.Get("ring"), pPos, new Color(0.5f, 0.95f, 1f, 0.9f), 0.35f, 2950, Vector3.one * 0.6f, 4f);
            Spark(pPos, new Color(0.6f, 0.95f, 1f), 14, 6f, 0.4f);

            int ms = rel[Relics.Mikiri];
            if (ms > 0)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (!Alive(e)) continue;
                    Vector2 d = e.pos - pPos;
                    float rr = 3f + e.radius;
                    if (d.sqrMagnitude < rr * rr)
                        HitEnemy(e, Atk * 0.8f * ms, false, d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right, 8f, false);
                }
            }
        }

        void HurtPlayer(int dmg)
        {
            // 守りの護符：部屋ごとに決まった回数だけダメージを無効化
            if (shield > 0)
            {
                shield--;
                invuln = 0.6f;
                Spark(pPos, new Color(0.5f, 0.8f, 1f), 12, 5f, 0.4f);
                Sfx.Select();
                Notice("護符がダメージを防いだ");
                return;
            }

            pHp -= dmg;
            roomDamaged = true;
            perfectStreak = 0;
            focusTimer = 0f;
            invuln = Tune.Invuln;
            shake = Mathf.Max(shake, 0.4f);
            hitStop = 0.06f;
            hurtFlash = 1f;
            Sfx.Hurt();
            Spark(pPos, new Color(1f, 0.3f, 0.3f), 8, 5f, 0.4f);

            int ts = rel[Relics.Thorn];
            if (ts > 0)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (!Alive(e)) continue;
                    Vector2 d = e.pos - pPos;
                    float rr = 3f + e.radius;
                    if (d.sqrMagnitude < rr * rr)
                        HitEnemy(e, 15f * ts, false, d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right, 10f, false);
                }
            }
        }

        /// <summary>恒久強化「不死鳥の羽」による復活。周囲の敵を吹き飛ばし、敵弾を消す。</summary>
        void Revive()
        {
            reviveLeft--;
            pHp = Mathf.Min(MaxHp, 4);
            invuln = 2.5f;
            hitStop = 0.3f;
            shake = 0.6f;
            Spark(pPos, new Color(1f, 0.7f, 0.2f), 50, 9f, 0.8f);
            AddFade(Art.Get("ring"), pPos, new Color(1f, 0.7f, 0.2f, 0.9f), 0.5f, 2950, Vector3.one, 5f);
            Sfx.LevelUp();
            Notice("不死鳥の羽で復活！");
            foreach (var e in enemies)
            {
                Vector2 d = e.pos - pPos;
                if (d.sqrMagnitude > 0.0001f) e.knock += d.normalized * 14f * e.knockMul;
            }
            for (int i = shots.Count - 1; i >= 0; i--)
                if (shots[i].hostile) RemoveShot(i);
        }

        // ================= 敵へのダメージ =================

        void HitEnemy(Enemy e, float amount, bool crit, Vector2 dir, float knock, bool melee)
        {
            if (e.dead) return;
            e.hp -= amount;
            e.flash = 0.1f;
            e.knock += dir * knock * e.knockMul;
            if (popups.Count < 30)
            {
                var p = new Popup();
                p.pos = e.pos + new Vector2(Random.Range(-0.2f, 0.2f), e.radius + 0.5f);
                p.text = Mathf.RoundToInt(amount).ToString();
                p.life = 0.5f;
                if (crit) p.size = 34;
                p.color = crit ? new Color(1f, 0.8f, 0.2f) : Color.white;
                popups.Add(p);
            }
            Sfx.Hit();
            Spark(e.pos, Color.white, 3, 3.5f, 0.2f);

            int bs = rel[Relics.Bolt];
            if (melee && bs > 0 && Random.value < 0.3f * bs)
            {
                Enemy o = Nearest(e.pos, 5f, e);
                if (o != null)
                {
                    AddBolt(e.pos, o.pos);
                    HitEnemy(o, amount * 0.6f, false, dir, 2f, false);
                }
            }

            if (e.hp <= 0f) Kill(e);
        }

        static Color DeathColor(EType t)
        {
            switch (t)
            {
                case EType.Slime:
                case EType.Goblin: return new Color(0.4f, 0.85f, 0.3f);
                case EType.Bat:
                case EType.Spider: return new Color(0.6f, 0.4f, 0.85f);
                case EType.Mushroom: return new Color(0.8f, 0.35f, 0.55f);
                case EType.SplitSlime:
                case EType.Mini:
                case EType.Wisp: return new Color(0.35f, 0.6f, 1f);
                case EType.Ghost: return new Color(0.85f, 0.95f, 0.95f);
                case EType.Golem:
                case EType.Knight: return new Color(0.6f, 0.62f, 0.72f);
                case EType.Imp:
                case EType.Dragon: return new Color(0.9f, 0.3f, 0.25f);
                case EType.FireBat:
                case EType.Bomber:
                case EType.Salamander: return new Color(1f, 0.5f, 0.15f);
                case EType.Eye: return new Color(0.9f, 0.6f, 0.5f);
                case EType.King: return new Color(0.9f, 0.3f, 0.5f);
                case EType.Lich: return new Color(0.5f, 0.35f, 0.7f);
                default: return new Color(0.9f, 0.88f, 0.8f);
            }
        }

        void Kill(Enemy e)
        {
            e.dead = true;
            kills++;
            Sfx.Kill();
            Spark(e.pos, DeathColor(e.type), e.boss ? 70 : 9, e.boss ? 9f : 4.5f, e.boss ? 0.9f : 0.4f);
            AddAnim("poof", 4, e.pos + new Vector2(0f, e.yoff), 16f, 2700, e.boss ? 3.2f : 0.8f + e.radius);
            DropCoins(e.pos, e.coins);

            if (e.boss)
            {
                bossesKilled++;
                hitStop = 0.35f;
                shake = 0.9f;
                Sfx.Boom(1f);
                AddFade(Art.Get("ring"), e.pos, new Color(1f, 1f, 1f, 0.9f), 0.6f, 2950, Vector3.one, 9f);
                // ボスが倒れたら手下も消える
                foreach (var o in enemies)
                {
                    if (o.dead) continue;
                    o.dead = true;
                    Spark(o.pos, DeathColor(o.type), 6, 4f, 0.4f);
                }
                foreach (var o in spawnQueue) o.dead = true;
                clearAttacks = true;    // 範囲攻撃などの更新中に呼ばれることがあるので、消すのはフレームの最後にする
            }
            else
            {
                shake = Mathf.Max(shake, 0.08f);
                if (pHp < MaxHp && (e.elite || Random.value < HeartRate)) AddPickup(Pickup.Heart, e.pos);

                if (e.type == EType.SplitSlime)
                {
                    Make(EType.Mini, e.pos + new Vector2(-0.3f, 0f), 0.15f);
                    Make(EType.Mini, e.pos + new Vector2(0.3f, 0f), 0.15f);
                }
                else if (e.type == EType.FireBat)
                {
                    // 倒されると火の玉を1発返してくる
                    Vector2 d = pPos - e.pos;
                    if (d.sqrMagnitude > 0.0001f) HostileShot(e.pos, d.normalized * 5f);
                }
                else if (e.type == EType.Wisp)
                {
                    Radial(e.pos, 4, 4.5f);
                }
            }

            int fs = rel[Relics.Fang];
            if (fs > 0)
            {
                vamp++;
                if (vamp >= 12 - 2 * fs)
                {
                    vamp = 0;
                    if (pHp < MaxHp)
                    {
                        pHp++;
                        Spark(pPos, new Color(1f, 0.3f, 0.4f), 5, 2f, 0.4f);
                    }
                }
            }
        }

        // ================= 弾 =================

        /// <summary>敵弾を撃つ。kind が Normal 以外の弾は斬撃で消せない。</summary>
        void HostileShot(Vector2 pos, Vector2 vel, int kind = Shot.Normal)
        {
            if (shots.Count >= 220) return;
            var s = new Shot();
            s.hostile = true;
            s.heavy = kind != Shot.Normal;
            s.pos = pos; s.vel = vel;
            s.life = 6f;
            if (kind == Shot.Arrow) s.fa = s.fb = Art.Get("arrow");
            else
            {
                var f = Art.Frames(kind == Shot.Heavy ? "heavy" : kind == Shot.Fire ? "fire" : kind == Shot.Spore ? "spore" : "shot", 2);
                s.fa = f[0]; s.fb = f[1];
            }
            s.radius = kind == Shot.Heavy ? 0.26f : kind == Shot.Arrow ? 0.16f : kind == Shot.Fire ? 0.24f : 0.2f;
            s.sr = pool.Get(s.fa, 2500);
            if (kind == Shot.Arrow) s.sr.transform.localRotation = Quaternion.Euler(0f, 0f, Deg(vel));
            else if (kind == Shot.Fire) s.sr.transform.localRotation = Quaternion.Euler(0f, 0f, Deg(vel) + 90f);
            s.sr.transform.position = pos;
            shots.Add(s);
        }

        void Radial(Vector2 pos, int count, float speed, int kind = Shot.Normal)
        {
            float off = Random.value * Mathf.PI * 2f;
            for (int k = 0; k < count; k++)
                HostileShot(pos, Dir(off + k * Mathf.PI * 2f / count) * speed, kind);
        }

        void Fan(Vector2 pos, Vector2 dir, int count, float spread, float speed, int kind = Shot.Normal)
        {
            float a0 = Mathf.Atan2(dir.y, dir.x);
            for (int k = 0; k < count; k++)
                HostileShot(pos, Dir(a0 + (k - (count - 1) * 0.5f) * spread) * speed, kind);
        }

        void RemoveShot(int i)
        {
            pool.Release(shots[i].sr);
            shots[i] = shots[shots.Count - 1];
            shots.RemoveAt(shots.Count - 1);
        }

        void UpdateShots(float dt)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                s.pos += s.vel * dt;
                s.life -= dt;
                bool remove = s.life <= 0f;

                if (!remove && Blocked(s.pos, 0.1f, false))
                {
                    remove = true;
                    Spark(s.pos, !s.hostile ? new Color(0.7f, 0.95f, 1f) : s.heavy ? new Color(0.75f, 0.45f, 1f) : new Color(1f, 0.4f, 0.4f), 3, 2.5f, 0.2f);
                }

                if (!remove && s.hostile)
                {
                    float rr = s.radius + 0.25f;
                    if ((s.pos - pPos).sqrMagnitude < rr * rr && Strike(1)) remove = true;
                    s.sr.sprite = (int)(s.life * 9f) % 2 == 0 ? s.fa : s.fb;
                }
                else if (!remove)
                {
                    for (int j = 0; j < enemies.Count; j++)
                    {
                        var e = enemies[j];
                        if (!Alive(e)) continue;
                        float rr = s.radius + e.radius;
                        if ((e.pos - s.pos).sqrMagnitude >= rr * rr || s.hit.Contains(e)) continue;
                        s.hit.Add(e);
                        HitEnemy(e, s.dmg, false, s.vel.normalized, 3f, false);
                    }
                    var c = s.sr.color; c.a = Mathf.Clamp01(s.life * 4f);
                    s.sr.color = c;
                }

                if (remove) RemoveShot(i);
                else s.sr.transform.position = s.pos;
            }
        }

        // ================= アイテムとコイン =================

        Pickup AddPickup(int kind, Vector2 pos)
        {
            var p = new Pickup();
            p.kind = kind; p.pos = pos;
            Sprite s = kind == Pickup.Heart ? Art.Get("heart_full")
                : kind == Pickup.Chest ? Art.Get(cur.gold ? "chest_gold" : "chest")
                : kind == Pickup.Coin ? coinF[0] : Art.Get("f" + Mathf.Clamp(floor, 1, 3) + "_stairs");
            p.sr = pool.Get(s, kind == Pickup.Stairs ? -900 : Order(pos.y));
            p.sr.transform.position = pos;
            pickups.Add(p);
            return p;
        }

        void DropCoins(Vector2 pos, int n)
        {
            float total = n * (1f + 0.5f * rel[Relics.Purse]);
            int c = (int)total;
            if (Random.value < total - c) c++;
            for (int i = 0; i < c; i++)
            {
                if (pickups.Count >= 120) { GainCoin(); continue; }
                AddPickup(Pickup.Coin, pos).vel = Random.insideUnitCircle * 5f;
            }
        }

        void GainCoin()
        {
            coins++;
            coinsRun++;
        }

        void UpdatePickups(float dt)
        {
            float drag = Mathf.Exp(-6f * dt);
            float now = Time.unscaledTime;
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                var p = pickups[i];
                Vector2 to = pPos - p.pos;
                float sq = to.sqrMagnitude;
                bool take = false;

                if (p.kind == Pickup.Coin)
                {
                    // 飛び散ったあと、近づくか部屋をクリアするとプレイヤーに吸い寄せられる
                    p.pos += p.vel * dt;
                    p.vel *= drag;
                    p.pos = new Vector2(Mathf.Clamp(p.pos.x, -7.3f, 7.3f), Mathf.Clamp(p.pos.y, -4.3f, 4.3f));
                    if (!p.pulled && p.vel.sqrMagnitude < 1f && (cur.cleared || sq < 6.25f)) p.pulled = true;
                    if (p.pulled)
                    {
                        float d = Mathf.Sqrt(sq);
                        p.speed += 40f * dt;
                        float step = p.speed * dt;
                        if (step >= d || d < 0.45f) take = true;
                        else p.pos += to / d * step;
                    }
                    if (take)
                    {
                        GainCoin();
                        Sfx.Pickup();
                    }
                    else
                    {
                        p.sr.sprite = coinF[(int)(now * 10f + i * 1.3f) % 4];
                        p.sr.transform.position = p.pos;
                        p.sr.sortingOrder = Order(p.pos.y);
                    }
                }
                else if (p.kind == Pickup.Heart)
                {
                    p.sr.transform.position = p.pos + new Vector2(0f, 0.1f + Mathf.Sin(now * 5f) * 0.08f);
                    if (sq < 0.5f && pHp < MaxHp)
                    {
                        pHp = Mathf.Min(MaxHp, pHp + 2);
                        Sfx.Pickup();
                        take = true;
                    }
                }
                else if (p.kind == Pickup.Chest)
                {
                    if (sq < 0.7f)
                    {
                        pendingRelic = cur.gold ? 4 : 3;
                        cur.chest = false;
                        cur.gold = false;
                        Spark(p.pos, new Color(1f, 0.85f, 0.3f), 16, 5f, 0.5f);
                        AddAnim("poof", 4, p.pos, 16f, 2700, 1.4f);
                        take = true;
                    }
                }
                else if (sq < 0.4f)
                {
                    pendingStairs = true;
                }

                if (take)
                {
                    pool.Release(p.sr);
                    pickups[i] = pickups[pickups.Count - 1];
                    pickups.RemoveAt(pickups.Count - 1);
                }
            }
        }

        // ================= レリック =================

        void GainRelic(int id)
        {
            rel[id]++;
            if (id == Relics.Vessel) pHp = Mathf.Min(MaxHp, pHp + 2);
            if (id == Relics.Amulet) shield++;
        }

        /// <summary>まだ上限に達していないレリックからランダムに1つ（except の先頭 n 個は除く）。なければ -1。</summary>
        int RandomRelic(int[] except, int n)
        {
            int avail = 0, pick = -1;
            for (int i = 0; i < Relics.Count; i++)
            {
                if (rel[i] >= Relics.Max) continue;
                bool skip = false;
                for (int k = 0; k < n; k++) if (except[k] == i) skip = true;
                if (skip) continue;
                avail++;
                if (Random.Range(0, avail) == 0) pick = i;   // 候補が増えるたびに 1/avail で入れ替える
            }
            return pick;
        }

        /// <summary>選択肢を引く。avoid 個の今の選択肢はできるだけ避ける（選び直し用）。</summary>
        void RollChoices(int want, int avoid)
        {
            for (int i = 0; i < avoid; i++) exceptBuf[i] = choices[i];
            int n = 0;
            for (int k = 0; k < want; k++)
            {
                int id = RandomRelic(exceptBuf, avoid + n);
                if (id < 0)
                {
                    // 候補が足りないときは、今の選択肢からも選ぶ
                    for (int j = 0; j < n; j++) exceptBuf[j] = exceptBuf[avoid + j];
                    avoid = 0;
                    id = RandomRelic(exceptBuf, n);
                    if (id < 0) break;
                }
                exceptBuf[avoid + n] = id;
                n++;
            }
            for (int k = 0; k < n; k++) choices[k] = exceptBuf[avoid + k];
            choiceCount = n;
        }

        void OpenRelic(int want)
        {
            choiceWant = want;
            RollChoices(want, 0);
            if (choiceCount == 0)
            {
                pHp = Mathf.Min(MaxHp, pHp + 2);
                Notice("レリックは全て最大。HPを回復した");
                return;
            }
            state = GState.Relic;
            Sfx.LevelUp();
        }

        void UpdateRelic()
        {
            float k = Screen.height / 1080f;
            float w = Screen.width / k;
            Vector2 m = In.MousePos();
            var v = new Vector2(m.x / k, (Screen.height - m.y) / k);
            bool click = In.Click();

            // 選び直し（1回の冒険で決まった回数だけ）
            if (rerollLeft > 0 && (In.Reroll() || (click && RerollRect(w).Contains(v))))
            {
                rerollLeft--;
                RollChoices(choiceWant, choiceCount);
                Sfx.LevelUp();
                return;
            }

            int c = In.Digit();
            if (c < 0 && click)
            {
                for (int i = 0; i < choiceCount; i++)
                    if (CardRect(i, choiceCount, w).Contains(v)) c = i;
            }
            if (c < 0 || c >= choiceCount) return;

            GainRelic(choices[c]);
            Sfx.Select();
            atkCd = 0.25f;      // 選択時のクリックで即攻撃が出ないようにする
            state = GState.Play;
        }

        static Rect CardRect(int i, int count, float vw)
        {
            float w = count >= 4 ? 410f : 440f, gap = count >= 4 ? 28f : 40f;
            const float h = 360f;
            float total = count * w + (count - 1) * gap;
            return new Rect((vw - total) * 0.5f + i * (w + gap), 360f, w, h);
        }

        static Rect RerollRect(float vw)
        {
            return new Rect(vw * 0.5f - 280f, 760f, 560f, 64f);
        }

        // ================= 恒久強化の画面 =================

        static Rect MetaRect(int i, float vw)
        {
            return new Rect(vw * 0.5f - 600f, 250f + i * 78f, 1200f, 68f);
        }

        void UpdateMeta()
        {
            if (In.Back() || In.MetaKey())
            {
                state = GState.Title;
                Sfx.Select();
                return;
            }
            int c = In.Digit();
            if (c < 0 && In.Click())
            {
                float k = Screen.height / 1080f;
                Vector2 m = In.MousePos();
                var v = new Vector2(m.x / k, (Screen.height - m.y) / k);
                for (int i = 0; i < Meta.Count; i++)
                    if (MetaRect(i, Screen.width / k).Contains(v)) c = i;
            }
            if (c < 0 || c >= Meta.Count) return;
            if (Meta.TryBuy(c)) Sfx.LevelUp();
            else Sfx.Error();
        }

        // ================= 進行 =================

        void NextFloor()
        {
            if (floor >= Tune.Floors) { DoWin(); return; }
            floor++;
            pHp = Mathf.Min(MaxHp, pHp + 2);
            Sfx.Select();
            BuildFloor();
        }

        void EndRun(bool win)
        {
            soulsGained = coinsRun + Tune.BossSouls * bossesKilled + Tune.PerfectSouls * perfectCount + justCount
                + (win ? Tune.WinSouls : 0);
            Meta.Souls += soulsGained;
            int reached = win ? Tune.Floors + 1 : floor;
            if (reached > Meta.BestFloor) Meta.BestFloor = reached;
            if (win) Meta.Wins++;
            Meta.Save();
            endTimer = 0f;
            focusTimer = 0f;
            slowTimer = 0f;
        }

        void Die()
        {
            state = GState.Over;
            EndRun(false);
            Spark(pPos, new Color(0.9f, 0.5f, 0.3f), 40, 7f, 0.9f);
            AddAnim("poof", 4, pPos + new Vector2(0f, 0.3f), 12f, 2700, 1.6f);
            playerSr.gameObject.SetActive(false);
            playerShadow.gameObject.SetActive(false);
            slashSr.gameObject.SetActive(false);
            shake = 0.8f;
            Sfx.Lose();
        }

        void DoWin()
        {
            state = GState.Win;
            EndRun(true);
            Sfx.Win();
        }

        // ================= エフェクト =================

        void Spark(Vector2 pos, Color color, int count, float speed, float life)
        {
            for (int i = 0; i < count; i++)
            {
                if (parts.Count >= 300) return;
                var p = new Particle();
                p.pos = pos;
                p.vel = Random.insideUnitCircle * speed;
                p.maxLife = life * Random.Range(0.6f, 1f);
                p.life = p.maxLife;
                p.color = color;
                p.sr = pool.Get(Art.Get("px"), 2800);
                p.sr.color = color;
                p.sr.transform.position = pos;
                p.sr.transform.localScale = Vector3.one * (Random.value < 0.5f ? 0.0625f : 0.09375f);   // ドット絵の 2px か 3px
                parts.Add(p);
            }
        }

        void UpdateParticles(float dt)
        {
            float drag = Mathf.Exp(-4f * dt);
            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                p.life -= dt;
                if (p.life <= 0f)
                {
                    pool.Release(p.sr);
                    parts[i] = parts[parts.Count - 1];
                    parts.RemoveAt(parts.Count - 1);
                    continue;
                }
                p.pos += p.vel * dt;
                p.vel *= drag;
                var c = p.color; c.a *= Mathf.Clamp01(p.life / p.maxLife * 2f);
                p.sr.color = c;
                p.sr.transform.position = p.pos;
            }
        }

        /// <summary>消えていく絵を出す。grow を付けると広がりながら消える。</summary>
        Fade AddFade(Sprite s, Vector2 pos, Color color, float life, int order, Vector3 scale, float grow)
        {
            var f = new Fade();
            f.life = life; f.maxLife = life; f.color = color; f.grow = grow; f.baseScale = scale;
            f.sr = pool.Get(s, order);
            f.sr.color = color;
            f.sr.transform.position = pos;
            f.sr.transform.localScale = scale;
            fades.Add(f);
            return f;
        }

        void UpdateFades(float dt)
        {
            for (int i = fades.Count - 1; i >= 0; i--)
            {
                var f = fades[i];
                f.life -= dt;
                if (f.life <= 0f)
                {
                    pool.Release(f.sr);
                    fades[i] = fades[fades.Count - 1];
                    fades.RemoveAt(fades.Count - 1);
                    continue;
                }
                float u = 1f - f.life / f.maxLife;
                var c = f.color; c.a *= 1f - u;
                f.sr.color = c;
                if (f.grow != 0f) f.sr.transform.localScale = f.baseScale * (1f + f.grow * u);
            }
        }

        /// <summary>雷の指輪の稲妻。</summary>
        void AddBolt(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            var f = AddFade(Art.Get("px"), (a + b) * 0.5f, new Color(1f, 0.95f, 0.45f), 0.14f, 2900, new Vector3(d.magnitude, 0.08f, 1f), 0f);
            f.sr.transform.localRotation = Quaternion.Euler(0f, 0f, Deg(d));
            Spark(b, new Color(1f, 0.95f, 0.45f), 4, 3f, 0.25f);
        }

        /// <summary>コマアニメを1回再生する（name_a から count コマ）。</summary>
        void AddAnim(string name, int count, Vector2 pos, float fps, int order, float scale)
        {
            if (anims.Count >= 40) return;
            var a = new Anim();
            a.frames = Art.Frames(name, count);
            a.fps = fps;
            a.sr = pool.Get(a.frames[0], order);
            a.sr.transform.position = pos;
            a.sr.transform.localScale = new Vector3(scale, scale, 1f);
            anims.Add(a);
        }

        void UpdateAnims(float dt)
        {
            for (int i = anims.Count - 1; i >= 0; i--)
            {
                var a = anims[i];
                a.t += dt;
                int f = (int)(a.t * a.fps);
                if (f >= a.frames.Length)
                {
                    pool.Release(a.sr);
                    anims[i] = anims[anims.Count - 1];
                    anims.RemoveAt(anims.Count - 1);
                }
                else a.sr.sprite = a.frames[f];
            }
        }

        void UpdatePopups(float dt)
        {
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var p = popups[i];
                p.life -= dt;
                p.pos.y += dt * 1.4f;
                if (p.life <= 0f)
                {
                    popups[i] = popups[popups.Count - 1];
                    popups.RemoveAt(popups.Count - 1);
                }
            }
        }

        // ================= 表示の同期 =================

        void UpdateView()
        {
            float now = Time.unscaledTime;

            // 部屋全体が必ず画面に収まるように、画面の縦横比に合わせてカメラの広さを決める
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.78f;
            cam.orthographicSize = Mathf.Max(Tune.CamSize, 9.1f / aspect);
            Vector2 off = Random.insideUnitCircle * shake * 0.4f;
            cam.transform.position = new Vector3(pPos.x * 0.05f + off.x, pPos.y * 0.05f + off.y, -10f);

            // プレイヤーのコマ
            var tr = playerSr.transform;
            Sprite ps;
            float rot = 0f;
            if (rollTimer > 0f)
            {
                ps = heroRoll;
                int step = (int)((1f - rollTimer / Tune.RollTime) * 4f);
                rot = (faceLeft ? 90f : -90f) * step;     // 90度刻みで回すとドットが崩れない
            }
            else if (slashTimer > 0f) ps = heroAtk;
            else if (moving && state == GState.Play) ps = heroRun[(int)(walkT * 11f) % 4];
            else ps = heroIdle[(int)(now * 2.2f) % 2];
            playerSr.sprite = ps;
            playerSr.flipX = faceLeft;
            playerSr.sortingOrder = Order(pPos.y);
            tr.position = pPos + new Vector2(0f, 0.32f);
            tr.localRotation = Quaternion.Euler(0f, 0f, rot);
            bool blink = state == GState.Play && invuln > 0f && (now * 16f) % 2f < 1f;
            playerSr.color = new Color(1f, 1f, 1f, blink ? 0.35f : 1f);
            playerShadow.transform.position = pPos + new Vector2(0f, -0.28f);
            playerShadow.transform.localScale = new Vector3(0.95f, 0.95f, 1f);

            // 「集中」中の光
            bool glow = Focused && state != GState.Over;
            if (focusGlow.gameObject.activeSelf != glow) focusGlow.gameObject.SetActive(glow);
            if (glow)
            {
                float a = Mathf.Clamp01(focusTimer) * (0.45f + 0.12f * Mathf.Sin(now * 12f));
                focusGlow.color = new Color(0.4f, 0.85f, 1f, a);
                focusGlow.transform.position = pPos + new Vector2(0f, 0.1f);
                focusGlow.transform.localScale = new Vector3(1.5f, 1.5f, 1f);
            }

            // 斬撃：狙った方向を中心に振り抜く
            if (slashTimer > 0f && state != GState.Over)
            {
                float u = 1f - Mathf.Clamp01(slashTimer / Tune.SlashTime);
                float sweep = (faceLeft ? -1f : 1f) * (35f - 70f * u);
                slashSr.gameObject.SetActive(true);
                slashSr.transform.position = pPos + new Vector2(0f, 0.15f);
                slashSr.transform.localRotation = Quaternion.Euler(0f, 0f, Deg(aim) + sweep);
                slashSr.transform.localScale = new Vector3(Range * 1.05f, Range * 1.05f, 1f);
                slashSr.color = Focused ? new Color(0.7f, 1f, 1f, 1f - u * 0.5f) : new Color(1f, 1f, 1f, 1f - u * 0.5f);
            }
            else if (slashSr.gameObject.activeSelf) slashSr.gameObject.SetActive(false);

            // 溶岩のアニメーション
            if (lavaTiles.Count > 0)
            {
                Sprite ls = Art.Get((now * 2.5f) % 2f < 1f ? "lava_a" : "lava_b");
                for (int i = 0; i < lavaTiles.Count; i++) lavaTiles[i].sprite = ls;
            }

            // 松明と溶岩の明かりのゆらぎ
            for (int i = 0; i < lamps.Count; i++)
            {
                var l = lamps[i];
                if (l.flame != null) l.flame.sprite = l.frames[(int)(now * 9f + l.seed) % l.frames.Length];
                float s = l.size * (1f + 0.05f * Mathf.Sin(now * 11f + l.seed * 3f));
                l.glow.transform.localScale = new Vector3(s, s, 1f);
            }

            // ショップの商品をふわふわ浮かせる
            if (cur.shop != null)
            {
                foreach (var it in cur.shop)
                    if (it.icon != null && !it.sold)
                        it.icon.transform.position = it.pos + new Vector2(0f, 0.3f + Mathf.Sin(now * 3f + it.pos.x) * 0.06f);
            }
        }
    }
}
