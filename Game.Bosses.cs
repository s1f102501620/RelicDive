using UnityEngine;

namespace RelicDive
{
    /// <summary>ボス3体のAI。赤い弾は斬って消せるが、紫の弾・炎・隕石は消せない。</summary>
    public partial class Game
    {
        // ================= 1階：スライムキング =================

        /// <summary>ジャンプ着地で全方位弾（赤と紫が混ざる）、または扇状の連射。3回に1回スライムを呼ぶ。</summary>
        Vector2 KingAI(Enemy e, Vector2 dir, float dt)
        {
            e.timer -= dt;
            switch (e.state)
            {
                case 0:
                    if (e.timer <= 0f)
                    {
                        e.counter++;
                        if (e.counter % 3 == 0)
                        {
                            // 呼び出された手下はコインを落とさない
                            Make(EType.Slime, new Vector2(Mathf.Clamp(e.pos.x - 1.5f, -6.5f, 6.5f), e.pos.y), 0.5f).coins = 0;
                            Make(EType.Slime, new Vector2(Mathf.Clamp(e.pos.x + 1.5f, -6.5f, 6.5f), e.pos.y), 0.5f).coins = 0;
                        }
                        if (Random.value < 0.5f)
                        {
                            e.state = 1;
                            e.timer = 0.9f;
                            e.from = e.pos;
                            e.target = new Vector2(Mathf.Clamp(pPos.x, -6f, 6f), Mathf.Clamp(pPos.y, -3.2f, 3.2f));
                            Sfx.Roll();
                        }
                        else
                        {
                            e.state = 2;
                            e.timer = 0.3f;
                            e.bursts = 3;
                        }
                    }
                    return dir * e.speed;

                case 1:
                    float u = 1f - Mathf.Clamp01(e.timer / 0.9f);
                    e.pos = Vector2.Lerp(e.from, e.target, u);
                    e.z = Mathf.Sin(Mathf.PI * u) * 3f;
                    if (e.timer <= 0f)
                    {
                        e.z = 0f;
                        Radial(e.pos, 7, 5f);
                        Radial(e.pos, 5, 3.6f, Shot.Heavy);
                        AddFade(Art.Get("ring"), e.pos, new Color(1f, 0.5f, 0.7f, 0.8f), 0.35f, -650, Vector3.one, 3f);
                        shake = Mathf.Max(shake, 0.5f);
                        Sfx.Boom(0.7f);
                        Spark(e.pos, new Color(0.9f, 0.3f, 0.5f), 16, 6f, 0.4f);
                        e.state = 0;
                        e.timer = 1.4f;
                    }
                    return Vector2.zero;

                default:
                    if (e.timer <= 0f)
                    {
                        Fan(e.pos, dir, 5, 0.22f, 6f);
                        Sfx.Shoot();
                        e.bursts--;
                        e.timer = 0.4f;
                        if (e.bursts <= 0)
                        {
                            e.state = 0;
                            e.timer = 1.3f;
                        }
                    }
                    return Vector2.zero;
            }
        }

        // ================= 2階：リッチ =================

        int CountType(EType t)
        {
            int c = 0;
            foreach (var o in enemies) if (!o.dead && o.type == t) c++;
            foreach (var o in spawnQueue) if (o.type == t) c++;
            return c;
        }

        /// <summary>瞬間移動からの狙い撃ち（消せない弾）、回転する弾幕、スケルトン召喚を順に使う。HP半分で弾幕の腕が増える。</summary>
        Vector2 LichAI(Enemy e, Vector2 dir, float dist, float dt)
        {
            e.timer -= dt;
            bool rage = e.hp < e.maxHp * 0.5f;
            switch (e.state)
            {
                case 0:
                    if (e.timer <= 0f)
                    {
                        e.counter++;
                        int pick = e.counter % 3;
                        if (pick == 0 && CountType(EType.Skeleton) < 3)
                        {
                            Make(EType.Skeleton, new Vector2(Mathf.Clamp(e.pos.x - 1.5f, -6.5f, 6.5f), e.pos.y), 0.6f).coins = 0;
                            Make(EType.Skeleton, new Vector2(Mathf.Clamp(e.pos.x + 1.5f, -6.5f, 6.5f), e.pos.y), 0.6f).coins = 0;
                            Spark(e.pos, new Color(0.5f, 1f, 0.5f), 14, 5f, 0.5f);
                            Sfx.Warn();
                            e.timer = 1.2f;
                        }
                        else if (pick == 1)
                        {
                            e.state = 1;
                            e.timer = 0.45f;
                            e.phased = true;
                            Spark(e.pos, new Color(0.5f, 0.3f, 0.7f), 14, 5f, 0.4f);
                            Sfx.Roll();
                        }
                        else
                        {
                            e.state = 3;
                            e.timer = 2.4f;
                            e.t2 = 0f;
                            e.phase = Random.value * 6.28f;
                        }
                    }
                    // 距離を保ちながら横に漂う
                    Vector2 drift = new Vector2(-dir.y, dir.x) * 0.8f;
                    if (dist > 6f) drift += dir;
                    else if (dist < 3.5f) drift -= dir;
                    return drift * e.speed;

                case 1: // 消えている
                    if (e.timer <= 0f)
                    {
                        Vector2 p = e.pos;
                        for (int tries = 0; tries < 20; tries++)
                        {
                            p = new Vector2(Random.Range(-6f, 6f), Random.Range(-3.2f, 3.2f));
                            if ((p - pPos).sqrMagnitude > 12f) break;
                        }
                        e.pos = p;
                        e.state = 2;
                        e.timer = 0.4f;
                        Spark(e.pos, new Color(0.5f, 0.3f, 0.7f), 14, 5f, 0.4f);
                    }
                    return Vector2.zero;

                case 2: // 現れて狙い撃ち
                    e.warn = true;
                    if (e.timer <= 0f)
                    {
                        e.phased = false;
                        Fan(e.pos, dir, rage ? 5 : 3, 0.2f, 7f, Shot.Heavy);
                        Sfx.Shoot();
                        e.state = 0;
                        e.timer = rage ? 0.8f : 1.2f;
                    }
                    return Vector2.zero;

                default: // 回転する弾幕
                    e.t2 -= dt;
                    int arms = rage ? 3 : 2;
                    while (e.t2 <= 0f)
                    {
                        e.t2 += 0.1f;
                        e.phase += 0.33f;
                        for (int k = 0; k < arms; k++)
                            HostileShot(e.pos, Dir(e.phase + k * Mathf.PI * 2f / arms) * 4.5f);
                        Sfx.Shoot();
                    }
                    if (e.timer <= 0f)
                    {
                        e.state = 0;
                        e.timer = rage ? 0.9f : 1.3f;
                    }
                    return Vector2.zero;
            }
        }

        // ================= 3階：炎竜 =================

        /// <summary>首を振る炎のブレス（消せない）、予告つきの隕石、壁まで走る突進を順に使う。HP半分で隕石が増える。</summary>
        Vector2 DragonAI(Enemy e, Vector2 dir, float dt)
        {
            e.timer -= dt;
            bool rage = e.hp < e.maxHp * 0.5f;
            switch (e.state)
            {
                case 0:
                    if (e.timer <= 0f)
                    {
                        e.counter++;
                        int pick = e.counter % 3;
                        if (pick == 1) { e.state = 1; e.timer = 0.5f; }
                        else if (pick == 2) { e.state = 3; e.timer = 0.4f; }
                        else { e.state = 4; e.timer = 0.6f; }
                    }
                    return dir * e.speed;

                case 1: // ブレスの溜め
                    e.warn = true;
                    if (e.timer <= 0f)
                    {
                        e.state = 2;
                        e.timer = 1.6f;
                        e.t2 = 0f;
                        e.phase = Mathf.Atan2(dir.y, dir.x);
                    }
                    return Vector2.zero;

                case 2: // ブレス：狙った方向を中心に首を振る
                    e.t2 -= dt;
                    while (e.t2 <= 0f)
                    {
                        e.t2 += 0.07f;
                        float u = 1f - Mathf.Clamp01(e.timer / 1.6f);
                        float a = e.phase + Mathf.Sin(u * Mathf.PI * 2f) * 0.55f + Random.Range(-0.06f, 0.06f);
                        HostileShot(e.pos + new Vector2(0f, 0.3f), Dir(a) * 7f, Shot.Fire);
                        Sfx.Shoot();
                    }
                    if (e.timer <= 0f)
                    {
                        e.state = 0;
                        e.timer = rage ? 0.9f : 1.4f;
                    }
                    return Vector2.zero;

                case 3: // 隕石
                    if (e.timer <= 0f)
                    {
                        int cnt = rage ? 9 : 6;
                        for (int k = 0; k < cnt; k++)
                        {
                            Vector2 p = k == 0 ? pPos
                                : k < 3 ? pPos + Random.insideUnitCircle * 2.5f
                                : new Vector2(Random.Range(-7f, 7f), Random.Range(-4f, 4f));
                            p = new Vector2(Mathf.Clamp(p.x, -7f, 7f), Mathf.Clamp(p.y, -4f, 4f));
                            AddHazard(p, 1f + k * 0.12f, 1.3f);
                        }
                        Sfx.Warn();
                        e.state = 0;
                        e.timer = rage ? 1.2f : 1.7f;
                    }
                    return Vector2.zero;

                case 4: // 突進の溜め
                    e.warn = true;
                    e.dir = dir;
                    if (e.timer <= 0f)
                    {
                        e.state = 5;
                        e.timer = 0.9f;
                        Sfx.Roll();
                    }
                    return -dir * 1.2f;

                default: // 突進：壁にぶつかると全方位に弾
                    e.attacking = true;
                    Vector2 before = e.pos;
                    float step = 13f * dt;
                    Slide(ref e.pos, e.dir * step, 0.45f, false);
                    bool hitWall = (e.pos - before).magnitude < step * 0.9f;
                    if (hitWall || e.timer <= 0f)
                    {
                        if (hitWall)
                        {
                            Radial(e.pos, 12, 5f);
                            shake = Mathf.Max(shake, 0.5f);
                            Sfx.Boom(0.7f);
                            Spark(e.pos, new Color(1f, 0.5f, 0.2f), 16, 6f, 0.4f);
                        }
                        e.state = 0;
                        e.timer = rage ? 0.9f : 1.3f;
                    }
                    return Vector2.zero;
            }
        }
    }
}
