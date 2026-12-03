using UnityEngine;

namespace RelicDive
{
    /// <summary>雑魚敵19種のAIと、敵の見た目の更新。</summary>
    public partial class Game
    {
        void UpdateEnemies(float dt)
        {
            Flush();
            int n = enemies.Count;
            float knockDecay = Mathf.Exp(-9f * dt);

            for (int i = 0; i < n; i++)
            {
                var e = enemies[i];
                if (e.dead) continue;
                e.flash -= dt;
                if (e.spawn > 0f) { e.spawn -= dt; continue; }
                e.warn = false;
                e.attacking = false;

                Vector2 to = pPos - e.pos;
                float dist = to.magnitude;
                Vector2 dir = dist > 0.001f ? to / dist : Vector2.right;
                Vector2 move;

                switch (e.type)
                {
                    case EType.Slime: move = SlimeAI(e, dir, dt, 0.45f, 0.35f, 0.8f); break;
                    case EType.SplitSlime: move = SlimeAI(e, dir, dt, 0.5f, 0.4f, 0.9f); break;
                    case EType.Mini: move = SlimeAI(e, dir, dt, 0.3f, 0.15f, 0.4f); break;
                    case EType.Bat:
                    case EType.FireBat: move = BatAI(e, dir, dt); break;
                    case EType.Mage: move = MageAI(e, dir, dist, dt); break;
                    case EType.Spider: move = SpiderAI(e, dir, dt); break;
                    case EType.Mushroom: move = MushroomAI(e, dir, dt); break;
                    case EType.Goblin: move = GoblinAI(e, dir, dist, dt); break;
                    case EType.Skeleton: move = SkeletonAI(e, dir, dist, dt); break;
                    case EType.Ghost: move = GhostAI(e, dir, dt); break;
                    case EType.Archer: move = ArcherAI(e, dir, dist, dt); break;
                    case EType.Wisp: move = WispAI(e, dir, dist, dt); break;
                    case EType.Knight: move = KnightAI(e, dir, dist, dt); break;
                    case EType.Imp: move = ImpAI(e, dir, dist, dt); break;
                    case EType.Golem: move = GolemAI(e, dir, dist, dt); break;
                    case EType.Bomber: move = BomberAI(e, dir, dist); break;
                    case EType.Salamander: move = SalamanderAI(e, dir, dt); break;
                    case EType.Eye: move = EyeAI(e, dir, dist, dt); break;
                    case EType.King: move = KingAI(e, dir, dt); break;
                    case EType.Lich: move = LichAI(e, dir, dist, dt); break;
                    default: move = DragonAI(e, dir, dt); break;
                }
                if (e.dead) continue;

                Slide(ref e.pos, (move + e.knock) * dt, Mathf.Min(e.radius * 0.8f, 0.45f), e.flying);
                e.knock *= knockDecay;

                // 接触ダメージ。体当たり中の敵をローリングですり抜けるとジャスト回避になる
                if (!e.phased && e.z < 1f && dist < e.radius + Tune.PlayerRadius)
                {
                    if (rollTimer > 0f) { if (e.attacking) JustDodge(); }
                    else if (invuln <= 0f) HurtPlayer(e.dmg);
                }
            }

            // 同じ種類（地上同士、飛行同士）の重なりを解消
            for (int i = 0; i < n; i++)
            {
                var a = enemies[i];
                if (a.dead || a.spawn > 0f || a.boss || a.phased) continue;
                for (int j = i + 1; j < n; j++)
                {
                    var b = enemies[j];
                    if (b.dead || b.spawn > 0f || b.boss || b.phased || a.flying != b.flying) continue;
                    Vector2 d = b.pos - a.pos;
                    float min = a.radius + b.radius;
                    float sq = d.sqrMagnitude;
                    if (sq >= min * min || sq < 0.000001f) continue;
                    float len = Mathf.Sqrt(sq);
                    Vector2 push = d / len * ((min - len) * 0.5f);
                    Slide(ref a.pos, -push, Mathf.Min(a.radius * 0.8f, 0.45f), a.flying);
                    Slide(ref b.pos, push, Mathf.Min(b.radius * 0.8f, 0.45f), b.flying);
                }
            }
        }

        // ---------------- 1階 ----------------

        /// <summary>スライム系：休む → 跳ねる を繰り返す。</summary>
        Vector2 SlimeAI(Enemy e, Vector2 dir, float dt, float hop, float restMin, float restMax)
        {
            e.timer -= dt;
            if (e.state == 0)
            {
                if (e.timer <= 0f)
                {
                    e.state = 1;
                    e.timer = hop;
                    e.dir = Dir(Mathf.Atan2(dir.y, dir.x) + Random.Range(-0.35f, 0.35f));
                }
                return Vector2.zero;
            }
            e.attacking = true;
            e.z = Mathf.Sin(Mathf.PI * (1f - Mathf.Clamp01(e.timer / hop))) * 0.4f;
            if (e.timer <= 0f)
            {
                e.state = 0;
                e.timer = Random.Range(restMin, restMax);
                e.z = 0f;
            }
            return e.dir * e.speed;
        }

        /// <summary>コウモリ系：蛇行しながら近づく。岩を飛び越える。</summary>
        Vector2 BatAI(Enemy e, Vector2 dir, float dt)
        {
            e.phase += dt;
            e.z = 0.35f;
            e.attacking = true;
            Vector2 perp = new Vector2(-dir.y, dir.x);
            return (dir + perp * (Mathf.Sin(e.phase * 4f) * 0.8f)).normalized * e.speed;
        }

        /// <summary>ドクロ魔導士：距離を保って赤い弾（斬れる）を撃つ。</summary>
        Vector2 MageAI(Enemy e, Vector2 dir, float dist, float dt)
        {
            e.timer -= dt;
            if (e.timer <= 0f)
            {
                e.timer = Mathf.Max(1.2f, 2.4f - 0.3f * floor);
                HostileShot(e.pos, dir * 5.5f);
                Sfx.Shoot();
            }
            if (dist < 4f) return -dir * e.speed;
            if (dist > 6.5f) return dir * e.speed;
            return Vector2.zero;
        }

        /// <summary>クモ：止まっては素早く走る。走る向きがばらつくので動きを読みにくい。</summary>
        Vector2 SpiderAI(Enemy e, Vector2 dir, float dt)
        {
            e.timer -= dt;
            if (e.state == 0)
            {
                if (e.timer <= 0f)
                {
                    e.state = 1;
                    e.timer = 0.26f;
                    e.dir = Dir(Mathf.Atan2(dir.y, dir.x) + Random.Range(-0.9f, 0.9f));
                }
                return Vector2.zero;
            }
            e.attacking = true;
            if (e.timer <= 0f) { e.state = 0; e.timer = Random.Range(0.18f, 0.5f); }
            return e.dir * e.speed;
        }

        /// <summary>キノコ：ほぼ動かず、ふくらんでから胞子（消せない弾）を全方位にゆっくり飛ばす。</summary>
        Vector2 MushroomAI(Enemy e, Vector2 dir, float dt)
        {
            e.timer -= dt;
            if (e.state == 0)
            {
                if (e.timer <= 0f) { e.state = 1; e.timer = 0.55f; }
                return dir * e.speed;
            }
            e.warn = true;
            if (e.timer <= 0f)
            {
                Radial(e.pos, 6, 2.8f, Shot.Spore);
                Spark(e.pos, new Color(0.8f, 0.55f, 1f), 8, 3f, 0.4f);
                Sfx.Shoot();
                e.state = 0;
                e.timer = 3f;
            }
            return Vector2.zero;
        }

        /// <summary>ゴブリン：距離を取り、プレイヤーの足元に爆弾を投げる（赤い円が出てから爆発）。</summary>
        Vector2 GoblinAI(Enemy e, Vector2 dir, float dist, float dt)
        {
            e.timer -= dt;
            if (e.state == 1)
            {
                e.warn = true;
                if (e.timer <= 0f)
                {
                    var h = AddHazard(pPos, 0.9f, 1.25f, null, false);
                    h.from = e.pos;
                    h.proj = pool.Get(Art.Get("bomb"), 2600);
                    e.state = 0;
                    e.timer = 2.6f;
                }
                return Vector2.zero;
            }
            if (e.timer <= 0f && dist < 9f) { e.state = 1; e.timer = 0.35f; }
            if (dist < 3.2f) return -dir * e.speed;
            if (dist > 5.5f) return dir * e.speed;
            return new Vector2(-dir.y, dir.x) * (e.speed * 0.5f * e.counter);
        }

        // ---------------- 2階 ----------------

        /// <summary>スケルトン：歩いて近づき、構えてから直線に突進する。</summary>
        Vector2 SkeletonAI(Enemy e, Vector2 dir, float dist, float dt)
        {
            e.timer -= dt;
            switch (e.state)
            {
                case 0:
                    if (dist < 5f && e.timer <= 0f) { e.state = 1; e.timer = 0.4f; }
                    return dir * e.speed;
                case 1:
                    e.warn = true;
                    e.dir = dir;
                    if (e.timer <= 0f) { e.state = 2; e.timer = 0.35f; }
                    return Vector2.zero;
                default:
                    e.attacking = true;
                    if (e.timer <= 0f) { e.state = 0; e.timer = 1.6f; }
                    return e.dir * 9f;
            }
        }

        /// <summary>ゴースト：実体化して近づく → 透明になって回り込む（透明中は攻撃が当たらない）。</summary>
        Vector2 GhostAI(Enemy e, Vector2 dir, float dt)
        {
            e.timer -= dt;
            e.phase += dt;
            e.z = 0.25f + Mathf.Sin(e.phase * 3f) * 0.08f;
            if (e.timer <= 0f)
            {
                e.phased = !e.phased;
                e.timer = e.phased ? 1.4f : 2.6f;
                e.counter = Random.value < 0.5f ? 1 : -1;
            }
            if (!e.phased) { e.attacking = true; return dir * e.speed; }
            Vector2 perp = new Vector2(-dir.y, dir.x) * e.counter;
            return (perp + dir * 0.4f).normalized * (e.speed * 1.6f);
        }

        /// <summary>骨の射手：予告線で狙いをつけてから、速い矢（消せない）を放つ。</summary>
        Vector2 ArcherAI(Enemy e, Vector2 dir, float dist, float dt)
        {
            e.timer -= dt;
            if (e.state == 1)
            {
                e.warn = true;
                if (e.timer > 0.2f) e.dir = dir;      // 放つ直前に狙いが固定される
                if (e.timer <= 0f)
                {
                    HostileShot(e.pos, e.dir * 12f, Shot.Arrow);
                    Sfx.Shoot();
                    e.state = 0;
                    e.timer = 2.4f;
                }
                return Vector2.zero;
            }
            if (e.timer <= 0f)
            {
                e.state = 1;
                e.timer = 0.75f;
                e.dir = dir;
                AddBeam(e, 0.75f, 0f, false);
            }
            if (dist < 4.5f) return -dir * e.speed;
            if (dist > 7.5f) return dir * e.speed;
            return Vector2.zero;
        }

        /// <summary>鬼火：プレイヤーの周りを回り、ときどき突っ込んでくる。倒すと弾を4方向に散らす。</summary>
        Vector2 WispAI(Enemy e, Vector2 dir, float dist, float dt)
        {
            e.timer -= dt;
            e.phase += dt;
            e.z = 0.3f + Mathf.Sin(e.phase * 4f) * 0.06f;
            if (e.state == 1)
            {
                e.attacking = true;
                if (e.timer <= 0f) { e.state = 0; e.timer = Random.Range(1.8f, 3f); }
                return e.dir * 9f;
            }
            if (e.state == 2)
            {
                e.warn = true;
                e.dir = dir;
                if (e.timer <= 0f) { e.state = 1; e.timer = 0.45f; }
                return Vector2.zero;
            }
            if (e.timer <= 0f) { e.state = 2; e.timer = 0.3f; }
            Vector2 perp = new Vector2(-dir.y, dir.x) * e.counter;
            Vector2 radial = dist > 3.6f ? dir : dist < 2.8f ? -dir : Vector2.zero;
            return (perp + radial * 0.8f).normalized * e.speed;
        }

        /// <summary>黒騎士：硬い。近づくと剣を振りかぶり、周囲を薙ぎ払う（円の外へ逃げるか、ローリングで回避）。</summary>
        Vector2 KnightAI(Enemy e, Vector2 dir, float dist, float dt)
        {
            e.timer -= dt;
            if (e.state == 1)
            {
                e.warn = true;
                if (e.timer <= 0f) { e.state = 0; e.timer = 1.6f; }
                return Vector2.zero;
            }
            if (dist < 2.3f && e.timer <= 0f)
            {
                e.state = 1;
                e.timer = 0.75f;
                AddHazard(e.pos, 0.65f, 2.1f, e, true);
            }
            return dir * e.speed;
        }

        // ---------------- 3階 ----------------

        /// <summary>インプ：プレイヤーの周りを回りながら3方向に撃つ。中央の1発は消せない弾。</summary>
        Vector2 ImpAI(Enemy e, Vector2 dir, float dist, float dt)
        {
            e.timer -= dt;
            e.phase += dt;
            e.z = 0.2f;
            if (e.phase > 2.5f) { e.phase = 0f; e.counter = -e.counter; }
            if (e.timer <= 0f)
            {
                e.timer = 1.8f;
                float a = Mathf.Atan2(dir.y, dir.x);
                HostileShot(e.pos, Dir(a - 0.28f) * 6f);
                HostileShot(e.pos, dir * 6f, Shot.Heavy);
                HostileShot(e.pos, Dir(a + 0.28f) * 6f);
                Sfx.Shoot();
            }
            Vector2 radial = dist > 5.5f ? dir : dist < 3.5f ? -dir : Vector2.zero;
            Vector2 perp = new Vector2(-dir.y, dir.x) * e.counter;
            return (radial + perp * 0.9f).normalized * e.speed;
        }

        /// <summary>ゴーレム：遅いが硬い。近づくと腕を振り上げ、地面を叩いて全方位に弾を飛ばす。</summary>
        Vector2 GolemAI(Enemy e, Vector2 dir, float dist, float dt)
        {
            e.timer -= dt;
            if (e.state == 0)
            {
                if (dist < 2.6f && e.timer <= 0f) { e.state = 1; e.timer = 0.6f; }
                return dir * e.speed;
            }
            e.warn = true;
            if (e.timer <= 0f)
            {
                Radial(e.pos, 10, 4.5f);
                shake = Mathf.Max(shake, 0.3f);
                Sfx.Boom(0.5f);
                Spark(e.pos, new Color(0.7f, 0.7f, 0.75f), 12, 5f, 0.35f);
                AddFade(Art.Get("ring"), e.pos, new Color(0.8f, 0.8f, 0.9f, 0.7f), 0.3f, -650, Vector3.one * 0.6f, 3f);
                e.state = 0;
                e.timer = 2.5f;
            }
            return Vector2.zero;
        }

        /// <summary>ボム：走り寄って自爆する。点火から爆発までに倒せば不発になる。</summary>
        Vector2 BomberAI(Enemy e, Vector2 dir, float dist)
        {
            if (e.state == 1)
            {
                e.warn = true;
                return Vector2.zero;
            }
            if (dist < 1.5f)
            {
                e.state = 1;
                AddHazard(e.pos, 0.75f, 1.7f, e, false).suicide = true;
            }
            return dir * e.speed;
        }

        /// <summary>サラマンダー：溜めてから一直線に走り抜け、通った跡に炎を残す。</summary>
        Vector2 SalamanderAI(Enemy e, Vector2 dir, float dt)
        {
            e.timer -= dt;
            if (e.state == 0)
            {
                if (e.timer < 0.35f) e.warn = true;
                if (e.timer <= 0f) { e.state = 1; e.timer = 0.55f; e.dir = dir; e.t2 = 0f; }
                return Vector2.zero;
            }
            e.attacking = true;
            e.t2 -= dt;
            if (e.t2 <= 0f) { e.t2 = 0.07f; AddFire(e.pos, 2.4f); }
            if (e.timer <= 0f) { e.state = 0; e.timer = Random.Range(0.9f, 1.5f); }
            return e.dir * e.speed;
        }

        /// <summary>炎の目：予告線でゆっくり狙いを追い、固定した直後にビームを放つ（消せない）。</summary>
        Vector2 EyeAI(Enemy e, Vector2 dir, float dist, float dt)
        {
            e.timer -= dt;
            e.phase += dt;
            e.z = 0.3f + Mathf.Sin(e.phase * 2.5f) * 0.08f;
            if (e.state == 1)
            {
                e.warn = e.timer > 0.45f;
                if (e.timer > 0.7f) e.dir = (e.dir + dir * (3.5f * dt)).normalized;   // 狙いを追う速さには限りがある
                if (e.timer <= 0f) { e.state = 0; e.timer = 2.6f; }
                return Vector2.zero;
            }
            if (e.timer <= 0f)
            {
                e.state = 1;
                e.timer = 1.4f;
                e.dir = dir;
                AddBeam(e, 0.95f, 0.45f, true);
            }
            if (dist < 3.5f) return -dir * e.speed;
            if (dist > 6f) return dir * e.speed;
            return new Vector2(-dir.y, dir.x) * (e.speed * e.counter);
        }

        // ---------------- 見た目 ----------------

        /// <summary>現在の行動に合わせて表示するコマを選ぶ。true で2コマ目。</summary>
        bool AltFrame(Enemy e, float now, int i)
        {
            switch (e.type)
            {
                case EType.Slime:
                case EType.SplitSlime:
                case EType.Mini: return e.state == 0 && (now * 2.5f + i * 0.37f) % 1f < 0.5f;
                case EType.Bat:
                case EType.FireBat: return (e.phase * 10f) % 2f < 1f;
                case EType.Mage: return e.timer < 0.45f;
                case EType.Spider: return e.state == 1 && (now * 16f) % 2f < 1f;
                case EType.Skeleton:
                case EType.Mushroom:
                case EType.Goblin:
                case EType.Archer:
                case EType.Knight:
                case EType.Golem:
                case EType.Eye: return e.state == 1;
                case EType.Ghost: return (e.phase * 3f) % 2f < 1f;
                case EType.Wisp: return (e.phase * 8f) % 2f < 1f;
                case EType.Imp: return e.timer < 0.3f || (e.phase * 6f) % 2f < 1f;
                case EType.Bomber: return e.state == 1 && (now * 14f) % 2f < 1f;
                case EType.Salamander: return e.state == 1 ? (now * 14f) % 2f < 1f : (now * 3f + i) % 2f < 1f;
                case EType.King: return e.state == 2 || (e.state == 0 && e.timer > 1f) || (now * 2f) % 1f < 0.3f;
                case EType.Lich: return e.state >= 2;
                default: return e.state == 1 || e.state == 2 || e.state == 4;
            }
        }

        /// <summary>倒された敵を回収し、残りの見た目（コマ、位置、影、描画順、出現演出）を更新する。</summary>
        void Cleanup()
        {
            float now = Time.unscaledTime;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                var e = enemies[i];
                if (e.dead)
                {
                    if (e == boss) boss = null;
                    FreeEnemy(e);
                    enemies[i] = enemies[enemies.Count - 1];
                    enemies.RemoveAt(enemies.Count - 1);
                    continue;
                }

                Sprite frame = AltFrame(e, now, i) ? e.fb : e.fa;
                e.sr.sprite = e.flash > 0f ? Art.White(frame) : frame;

                float sc = e.scale, alpha = 1f;
                if (e.spawn > 0f)
                {
                    // 出現演出：魔法陣が現れ、その上に浮かび上がる
                    float u = Mathf.Clamp01(1f - e.spawn / 0.6f);
                    alpha = u * 0.85f;
                    sc *= 0.6f + 0.4f * u;
                    if (e.mark != null)
                    {
                        float ms = (e.radius * 2f + 0.5f) / 1.25f * (0.9f + 0.1f * Mathf.Sin(now * 12f));
                        e.mark.transform.position = e.pos + new Vector2(0f, -e.radius * 0.5f);
                        e.mark.transform.localScale = new Vector3(ms, ms * 0.6f, 1f);
                        e.mark.color = new Color(1f, 1f, 1f, Mathf.Clamp01(e.spawn * 4f));
                    }
                }
                else
                {
                    if (e.mark != null) { pool.Release(e.mark); e.mark = null; }
                    if (e.phased) alpha = 0.22f;
                }

                var tr = e.sr.transform;
                tr.position = e.pos + new Vector2(0f, e.yoff * e.scale + e.z);
                tr.localScale = e.flash > 0f ? new Vector3(sc * 1.1f, sc * 0.92f, 1f) : new Vector3(sc, sc, 1f);
                e.sr.sortingOrder = Order(e.pos.y);
                e.sr.flipX = !e.boss && pPos.x < e.pos.x;
                e.sr.color = new Color(1f, 1f, 1f, alpha);

                float ss = e.radius * 2.7f * Mathf.Clamp(1f - e.z * 0.15f, 0.5f, 1f);
                e.shadow.transform.position = e.pos + new Vector2(0f, -e.radius * 0.75f);
                e.shadow.transform.localScale = new Vector3(ss, ss, 1f);
                e.shadow.color = new Color(1f, 1f, 1f, e.phased ? 0.3f : alpha);

                if (e.aura != null)
                {
                    float asz = e.radius * 3.4f * (1f + 0.08f * Mathf.Sin(now * 6f + i));
                    e.aura.transform.position = e.pos + new Vector2(0f, e.yoff * 0.5f);
                    e.aura.transform.localScale = new Vector3(asz, asz, 1f);
                    e.aura.color = new Color(1f, 0.8f, 0.2f, 0.55f * alpha);
                }

                // 予備動作中は頭上に「！」
                if (e.warn && e.spawn <= 0f)
                {
                    if (e.bang == null) e.bang = pool.Get(Art.Get("exclaim"), 2950);
                    e.bang.transform.position = e.pos + new Vector2(0f, e.yoff + e.radius * 1.5f + 0.55f + e.z + Mathf.Abs(Mathf.Sin(now * 14f)) * 0.08f);
                }
                else if (e.bang != null) { pool.Release(e.bang); e.bang = null; }
            }
            Flush();
        }
    }
}
