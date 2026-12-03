using UnityEngine;

namespace RelicDive
{
    /// <summary>効果音とBGMをすべて波形合成で生成する（音声アセット不要）。</summary>
    public static class Sfx
    {
        const int SR = 44100;
        const float TAU = 6.2831853f;

        static AudioSource src, pickupSrc, music;
        static AudioClip shoot, hit, kill, pickup, levelUp, hurt, dash, boom, warn, win, lose, select, swing, door, error, just, perfect, laser, bgm;
        static float lastShoot, lastHit, lastKill, lastPickup;
        static int chain;
        static readonly System.Random rng = new System.Random(7);

        static float N() { return (float)(rng.NextDouble() * 2.0 - 1.0); }
        static float Ph(float t, float dur, float f0, float f1) { return TAU * (f0 * t + (f1 - f0) * t * t / (2f * dur)); }
        static float Sq(float ph) { return Mathf.Sin(ph) >= 0f ? 1f : -1f; }

        public static void Init(GameObject host)
        {
            src = host.AddComponent<AudioSource>();
            pickupSrc = host.AddComponent<AudioSource>();
            music = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            pickupSrc.playOnAwake = false;
            music.playOnAwake = false;

            if (shoot == null) Build();

            music.clip = bgm;
            music.loop = true;
            music.volume = 0.32f;
            music.Play();
        }

        static void Build()
        {
            shoot = Clip("shoot", 0.07f, (t, u) => Sq(Ph(t, 0.07f, 900f, 300f)) * (1f - u) * 0.22f);
            hit = Clip("hit", 0.05f, (t, u) => N() * (1f - u) * (1f - u) * 0.35f);
            kill = Clip("kill", 0.14f, (t, u) => (N() * 0.5f + Mathf.Sin(Ph(t, 0.14f, 500f, 80f))) * (1f - u) * (1f - u) * 0.45f);
            pickup = Clip("pickup", 0.06f, (t, u) => Mathf.Sin(TAU * 1400f * t) * (1f - u) * 0.28f);
            select = Clip("select", 0.08f, (t, u) => Mathf.Sin(TAU * 880f * t) * (1f - u) * 0.35f);
            hurt = Clip("hurt", 0.25f, (t, u) => (Sq(Ph(t, 0.25f, 140f, 60f)) * 0.4f + N() * 0.2f) * (1f - u));
            warn = Clip("warn", 0.9f, (t, u) => Sq(TAU * ((u * 6f) % 1f < 0.5f ? 440f : 330f) * t) * 0.2f * Mathf.Clamp01((1f - u) * 8f));
            lose = Clip("lose", 0.8f, (t, u) => Sq(Ph(t, 0.8f, 400f, 70f)) * (1f - u) * 0.3f);

            float lpA = 0f;
            dash = Clip("dash", 0.16f, (t, u) => { lpA += 0.3f * (N() - lpA); return lpA * Mathf.Sin(Mathf.PI * u) * 0.9f; });
            float lpC = 0f;
            swing = Clip("swing", 0.11f, (t, u) => { lpC += 0.5f * (N() - lpC); return lpC * Mathf.Sin(Mathf.PI * u) * 0.8f; });
            door = Clip("door", 0.3f, (t, u) => Sq(Ph(t, 0.3f, 90f, 50f)) * (1f - u) * 0.3f + N() * (1f - u) * (1f - u) * 0.15f);
            error = Clip("error", 0.16f, (t, u) => Sq(TAU * 110f * t) * (1f - u) * 0.3f);
            float[] ju = { 1318.5f, 1975.5f, 2637f };
            just = Clip("just", 0.36f, (t, u) => Arp(t, u, ju, 0.07f) * 1.2f);
            float[] pf = { 783.99f, 1046.5f, 1318.5f, 1568f, 2093f };
            perfect = Clip("perfect", 0.6f, (t, u) => Arp(t, u, pf, 0.09f));
            laser = Clip("laser", 0.4f, (t, u) => (Sq(Ph(t, 0.4f, 220f, 180f)) * 0.25f + Mathf.Sin(Ph(t, 0.4f, 1800f, 600f)) * 0.25f + N() * 0.1f) * (1f - u));
            float lpB = 0f;
            boom = Clip("boom", 0.4f, (t, u) =>
            {
                lpB += 0.25f * (N() - lpB);
                return lpB * (1f - u) * (1f - u) * 1.6f + Mathf.Sin(Ph(t, 0.4f, 120f, 40f)) * (1f - u) * 0.5f;
            });

            float[] up4 = { 523.25f, 659.25f, 783.99f, 1046.5f };
            levelUp = Clip("levelup", 0.5f, (t, u) => Arp(t, u, up4, 0.125f));
            float[] up6 = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f, 1568f };
            win = Clip("win", 1.2f, (t, u) => Arp(t, u, up6, 0.2f));

            bgm = BuildMusic();
        }

        static float Arp(float t, float u, float[] notes, float step)
        {
            int k = Mathf.Min(notes.Length - 1, (int)(t / step));
            float lt = t - k * step;
            float f = notes[k];
            return (Mathf.Sin(TAU * f * t) * 0.7f + Sq(TAU * f * t) * 0.12f) * Mathf.Exp(-lt * 5f) * 0.4f;
        }

        static AudioClip Clip(string name, float dur, System.Func<float, float, float> f)
        {
            int n = (int)(SR * dur);
            var d = new float[n];
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(f(i / (float)SR, i / (float)n), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        /// <summary>8小節ループのBGM（Dm - Bb - Gm - A）。ベース、アルペジオ、キック、ハイハット。</summary>
        static AudioClip BuildMusic()
        {
            const float bpm = 100f;
            float beat = 60f / bpm;
            int n = (int)(SR * beat * 32f);
            var d = new float[n];
            float[] roots = { 73.42f, 58.27f, 98f, 110f };
            int[][] tones = { new[] { 0, 3, 7 }, new[] { 0, 4, 7 }, new[] { 0, 3, 7 }, new[] { 0, 4, 7 } };
            int[] pattern = { 0, 1, 2, 1, 2, 1, 0, 2 };
            float lp = 0f;

            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SR;
                float bp = t / beat;
                int chord = ((int)(bp / 8f)) % 4;
                float root = roots[chord];

                float e = bp * 2f;
                float ef = e - Mathf.Floor(e);
                float bass = Mathf.Sin(TAU * root * t) * Mathf.Exp(-ef * 3f) * 0.34f;

                float s = bp * 4f;
                int si = (int)s;
                float sf = s - si;
                int semi = tones[chord][pattern[si % 8]];
                float af = root * 4f * Mathf.Pow(2f, semi / 12f);
                float tri = Mathf.Asin(Mathf.Sin(TAU * af * t)) * 0.6366f;
                float arp = tri * Mathf.Exp(-sf * 5f) * 0.11f;

                float tk = (bp - Mathf.Floor(bp)) * beat;
                float kick = Mathf.Sin(TAU * (50f * tk + 100f * (1f - Mathf.Exp(-25f * tk)) / 25f)) * Mathf.Exp(-tk * 9f) * 0.45f;

                float hat = 0f;
                if (((int)e) % 2 == 1) hat = N() * Mathf.Exp(-ef * beat * 0.5f * 70f) * 0.06f;

                float mix = bass + arp + kick;
                lp += 0.35f * (mix - lp);
                d[i] = Mathf.Clamp(lp + hat, -1f, 1f);
            }
            var c = AudioClip.Create("bgm", n, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        static bool Gate(ref float last, float gap)
        {
            float now = Time.unscaledTime;
            if (now - last < gap) return false;
            last = now;
            return true;
        }

        public static void Shoot() { if (Gate(ref lastShoot, 0.05f)) src.PlayOneShot(shoot, 0.35f); }
        public static void Swing() { src.PlayOneShot(swing, 0.8f); }
        public static void Door() { src.PlayOneShot(door, 1f); }
        public static void Error() { src.PlayOneShot(error, 1f); }
        public static void Just() { src.PlayOneShot(just, 1f); }
        public static void Perfect() { src.PlayOneShot(perfect, 1f); }
        public static void Laser() { src.PlayOneShot(laser, 0.8f); }
        public static void Hit() { if (Gate(ref lastHit, 0.04f)) src.PlayOneShot(hit, 0.5f); }
        public static void Kill() { if (Gate(ref lastKill, 0.05f)) src.PlayOneShot(kill, 0.7f); }
        public static void LevelUp() { src.PlayOneShot(levelUp, 1f); }
        public static void Hurt() { src.PlayOneShot(hurt, 1f); }
        public static void Roll() { src.PlayOneShot(dash, 0.8f); }
        public static void Boom(float vol) { src.PlayOneShot(boom, vol); }
        public static void Warn() { src.PlayOneShot(warn, 1f); }
        public static void Win() { src.PlayOneShot(win, 1f); }
        public static void Lose() { src.PlayOneShot(lose, 1f); }
        public static void Select() { src.PlayOneShot(select, 0.8f); }

        /// <summary>連続で拾うほど音程が上がる。</summary>
        public static void Pickup()
        {
            float now = Time.unscaledTime;
            if (now - lastPickup < 0.03f) return;
            chain = now - lastPickup < 0.4f ? chain + 1 : 0;
            lastPickup = now;
            pickupSrc.pitch = 1f + Mathf.Min(chain, 24) * 0.04f;
            pickupSrc.PlayOneShot(pickup, 0.7f);
        }
    }
}
