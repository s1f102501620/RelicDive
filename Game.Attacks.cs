using UnityEngine;

namespace RelicDive
{
    /// <summary>斬撃で消せない攻撃：予告つきの範囲攻撃、ビーム、地面に残る炎。</summary>
    public partial class Game
    {
        // ================= 予告つきの範囲攻撃（爆弾、隕石、薙ぎ払い、自爆） =================

        Hazard AddHazard(Vector2 pos, float delay, float radius, Enemy owner = null, bool sweep = false)
        {
            var h = new Hazard();
            h.pos = pos; h.from = pos; h.timer = delay; h.total = delay; h.radius = radius;
            h.owner = owner; h.sweep = sweep;
            Color c = sweep ? new Color(0.8f, 0.6f, 1f) : new Color(1f, 0.3f, 0.2f);
            h.fill = pool.Get(Art.Get("disc"), -700);
            h.fill.color = new Color(c.r, c.g, c.b, 0.25f);
            h.fill.transform.position = pos;
            h.fill.transform.localScale = Vector3.one * 0.01f;
            h.ring = pool.Get(Art.Get("ring"), -690);
            h.ring.color = new Color(c.r, c.g, c.b, 0.9f);
            h.ring.transform.position = pos;
            h.ring.transform.localScale = Vector3.one * radius;
            hazards.Add(h);
            return h;
        }

        void FreeHazard(Hazard h)
        {
            pool.Release(h.fill); pool.Release(h.ring); pool.Release(h.proj);
        }

        /// <summary>範囲攻撃、ビーム、炎をすべて消す（部屋のクリア時やボス撃破時）。</summary>
        void ClearHazards()
        {
            foreach (var h in hazards) FreeHazard(h);
            foreach (var b in beams) pool.Release(b.sr);
            foreach (var f in fires) pool.Release(f.sr);
            hazards.Clear(); beams.Clear(); fires.Clear();
        }

        void UpdateHazards(float dt)
        {
            for (int i = hazards.Count - 1; i >= 0; i--)
            {
                var h = hazards[i];
                bool remove = false;
                if (h.owner != null && h.owner.dead)
                {
                    remove = true;      // 持ち主が先に倒れたら不発
                }
                else
                {
                    h.timer -= dt;
                    float u = 1f - Mathf.Clamp01(h.timer / h.total);
                    if (h.timer > 0f)
                    {
                        // 内側の円が外枠いっぱいまで広がったら発動
                        var c = h.fill.color; c.a = 0.2f + 0.25f * u;
                        h.fill.color = c;
                        h.fill.transform.localScale = Vector3.one * (h.radius * Mathf.Max(0.02f, u));
                        var rc = h.ring.color; rc.a = (Time.unscaledTime * (6f + u * 14f)) % 1f < 0.5f ? 1f : 0.6f;
                        h.ring.color = rc;
                        if (h.proj != null)
                            h.proj.transform.position = Vector2.Lerp(h.from, h.pos, u) + new Vector2(0f, Mathf.Sin(Mathf.PI * u) * 1.8f);
                    }
                    else
                    {
                        Detonate(h);
                        remove = true;
                    }
                }

                if (remove)
                {
                    FreeHazard(h);
                    hazards[i] = hazards[hazards.Count - 1];
                    hazards.RemoveAt(hazards.Count - 1);
                }
            }
        }

        void Detonate(Hazard h)
        {
            if (h.sweep)
            {
                AddFade(Art.Get("ring"), h.pos, new Color(0.9f, 0.8f, 1f, 1f), 0.22f, 2900, Vector3.one * (h.radius * 0.5f), 1f);
                Spark(h.pos, new Color(0.85f, 0.7f, 1f), 14, 9f, 0.25f);
                Sfx.Swing();
                shake = Mathf.Max(shake, 0.2f);
            }
            else
            {
                AddFade(Art.Get("glow"), h.pos, new Color(1f, 0.6f, 0.2f, 0.9f), 0.3f, 2900, Vector3.one * (h.radius * 1.6f), 0.4f);
                AddFade(Art.Get("ring"), h.pos, new Color(1f, 0.85f, 0.4f, 0.9f), 0.25f, 2901, Vector3.one * (h.radius * 0.6f), 0.8f);
                AddAnim("poof", 4, h.pos, 16f, 2700, h.radius * 1.3f);
                Spark(h.pos, new Color(1f, 0.55f, 0.15f), 16, 7f, 0.45f);
                Spark(h.pos, new Color(1f, 0.9f, 0.4f), 6, 3f, 0.3f);
                shake = Mathf.Max(shake, 0.25f);
                Sfx.Boom(0.4f);
            }

            float rr = h.radius + 0.15f;
            if ((h.pos - pPos).sqrMagnitude < rr * rr) Strike(1);

            if (h.suicide && h.owner != null && !h.owner.dead)
            {
                h.owner.coins = 0;
                h.owner.hp = 0f;
                Kill(h.owner);
            }
        }

        // ================= ビーム（骨の射手の予告線、炎の目のレーザー） =================

        void AddBeam(Enemy owner, float tele, float fire, bool laser)
        {
            var b = new Beam();
            b.owner = owner; b.tele = tele; b.fire = fire; b.laser = laser;
            b.sr = pool.Get(Art.Get("beam"), 2400);
            b.sr.color = new Color(1f, 1f, 1f, 0f);
            beams.Add(b);
        }

        /// <summary>壁に当たるまでの長さ（岩は越える）。</summary>
        float RayLength(Vector2 pos, Vector2 dir)
        {
            float len = 0f;
            while (len < 26f && !Blocked(pos + dir * len, 0.02f, true)) len += 0.2f;
            return len;
        }

        void UpdateBeams(float dt)
        {
            float now = Time.unscaledTime;
            for (int i = beams.Count - 1; i >= 0; i--)
            {
                var b = beams[i];
                b.t += dt;
                bool firing = b.laser && b.t >= b.tele;
                if (b.owner.dead || b.t >= b.tele + b.fire)
                {
                    pool.Release(b.sr);
                    beams[i] = beams[beams.Count - 1];
                    beams.RemoveAt(beams.Count - 1);
                    continue;
                }

                b.pos = b.owner.pos + new Vector2(0f, b.owner.z * 0.5f);
                b.dir = b.owner.dir;
                b.len = RayLength(b.pos, b.dir);
                float width;
                if (firing)
                {
                    if (!b.fired)
                    {
                        b.fired = true;
                        Sfx.Laser();
                        shake = Mathf.Max(shake, 0.2f);
                    }
                    width = 0.75f * (0.85f + 0.15f * Mathf.Sin(now * 60f));
                    b.sr.color = Color.white;

                    // 線分とプレイヤーの距離で判定
                    Vector2 rel2 = pPos - b.pos;
                    float along = Mathf.Clamp(Vector2.Dot(rel2, b.dir), 0f, b.len);
                    if ((rel2 - b.dir * along).sqrMagnitude < 0.45f * 0.45f) Strike(1);
                    Spark(b.pos + b.dir * b.len, new Color(1f, 0.7f, 0.3f), 1, 4f, 0.2f);
                }
                else
                {
                    // 予告線：発射が近づくほど濃く、速く点滅する
                    float u = b.t / b.tele;
                    width = 0.1f + 0.08f * u;
                    b.sr.color = new Color(1f, 0.25f, 0.25f, (0.35f + 0.5f * u) * ((now * (8f + 16f * u)) % 1f < 0.6f ? 1f : 0.5f));
                }
                var tr = b.sr.transform;
                tr.position = b.pos + b.dir * (b.len * 0.5f);
                tr.localRotation = Quaternion.Euler(0f, 0f, Deg(b.dir));
                tr.localScale = new Vector3(b.len, width, 1f);
            }
        }

        // ================= 地面に残る炎（サラマンダー） =================

        void AddFire(Vector2 pos, float life)
        {
            if (fires.Count >= 60) return;
            var f = new FirePatch();
            f.pos = pos; f.life = life;
            f.sr = pool.Get(Art.Get("flame_a"), Order(pos.y - 0.2f));
            f.sr.transform.position = pos + new Vector2(0f, 0.15f);
            fires.Add(f);
        }

        void UpdateFires(float dt)
        {
            float now = Time.unscaledTime;
            Sprite[] fr = Art.Frames("flame", 2);
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                var f = fires[i];
                f.life -= dt;
                if (f.life <= 0f)
                {
                    pool.Release(f.sr);
                    fires[i] = fires[fires.Count - 1];
                    fires.RemoveAt(fires.Count - 1);
                    continue;
                }
                f.sr.sprite = fr[(int)(now * 9f + i) % 2];
                float s = Mathf.Clamp01(f.life * 2f);
                f.sr.transform.localScale = new Vector3(0.6f + 0.4f * s, s, 1f);
                if (f.life > 0.3f && rollTimer <= 0f && invuln <= 0f && (f.pos - pPos).sqrMagnitude < 0.5f * 0.5f) HurtPlayer(1);
            }
        }
    }
}
