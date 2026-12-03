using System.Collections.Generic;
using UnityEngine;

namespace RelicDive
{
    public enum RoomType { Start, Normal, Treasure, Shop, Boss }

    public class ShopItem
    {
        public const int Heart = 0, Relic = 1;
        public int kind, relic = -1, price;
        public bool sold;
        public Vector2 pos;
        public SpriteRenderer icon;   // 部屋にいる間だけ有効
    }

    public class Room
    {
        public int gx, gy, depth, links;
        public RoomType type = RoomType.Normal;
        public bool cleared, visited, chest, stairs, gold;   // gold = ノーダメージ報酬の金の宝箱（4択）
        public readonly bool[] door = new bool[4];                      // 0 上, 1 右, 2 下, 3 左
        public readonly bool[,] solid = new bool[Dungeon.W, Dungeon.H]; // 岩などの障害物
        public readonly bool[,] lava = new bool[Dungeon.W, Dungeon.H];  // 踏むとダメージ（ローリング中は無効）
        public List<ShopItem> shop;
    }

    /// <summary>フロアの自動生成。部屋を木構造で伸ばし、最も遠い部屋をボス部屋、行き止まりを宝箱部屋とショップにする。</summary>
    public static class Dungeon
    {
        public const int W = 17, H = 11;
        public static readonly int[] DX = { 0, 1, 0, -1 };
        public static readonly int[] DY = { 1, 0, -1, 0 };

        public static int Key(int gx, int gy) { return (gx + 50) * 100 + (gy + 50); }

        public static Dictionary<int, Room> Generate(int floor, out Room start)
        {
            Dictionary<int, Room> rooms = null;
            List<Room> list = null;
            start = null;

            // ボス・宝箱・ショップ用に行き止まりが3つ以上できるまで作り直す
            for (int attempt = 0; attempt < 40; attempt++)
            {
                rooms = new Dictionary<int, Room>();
                list = new List<Room>();
                start = new Room();
                start.type = RoomType.Start;
                start.cleared = true;
                rooms[Key(0, 0)] = start;
                list.Add(start);

                int target = 8 + floor;
                for (int guard = 0; guard < 2000 && list.Count < target; guard++)
                {
                    Room from = list[Random.Range(0, list.Count)];
                    int d = Random.Range(0, 4);
                    int nx = from.gx + DX[d], ny = from.gy + DY[d];
                    if (rooms.ContainsKey(Key(nx, ny))) continue;
                    int neighbors = 0;
                    for (int k = 0; k < 4; k++) if (rooms.ContainsKey(Key(nx + DX[k], ny + DY[k]))) neighbors++;
                    if (neighbors != 1) continue;                       // ループを作らない
                    if (from == start && start.links >= 2) continue;    // スタート地点から枝を出しすぎない

                    var r = new Room();
                    r.gx = nx; r.gy = ny; r.depth = from.depth + 1;
                    from.door[d] = true; r.door[(d + 2) % 4] = true;
                    from.links++; r.links++;
                    rooms[Key(nx, ny)] = r;
                    list.Add(r);
                }

                int leafCount = 0;
                foreach (var r in list) if (r != start && r.links == 1) leafCount++;
                if (leafCount >= 3) break;
            }

            // 最も深い部屋をボス部屋に（木構造なので必ず行き止まり）
            Room bossRoom = list[list.Count - 1];
            foreach (var r in list) if (r.depth > bossRoom.depth) bossRoom = r;
            bossRoom.type = RoomType.Boss;

            var leaves = new List<Room>();
            foreach (var r in list) if (r.links == 1 && r.type == RoomType.Normal) leaves.Add(r);
            for (int i = leaves.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                var tmp = leaves[i]; leaves[i] = leaves[j]; leaves[j] = tmp;
            }
            if (leaves.Count > 0)
            {
                var t = leaves[0];
                t.type = RoomType.Treasure;
                t.cleared = true;
                t.chest = true;
            }
            if (leaves.Count > 1)
            {
                var s = leaves[1];
                s.type = RoomType.Shop;
                s.cleared = true;
                s.shop = new List<ShopItem>();
                float cut = 1f - 0.1f * Meta.Lv[Meta.Haggle];
                for (int i = 0; i < 3; i++)
                {
                    var it = new ShopItem();
                    it.kind = i == 0 ? ShopItem.Heart : ShopItem.Relic;
                    int basePrice = i == 0 ? Tune.HeartPrice : Tune.RelicPrice + floor * 10;
                    it.price = Mathf.Max(1, Mathf.RoundToInt(basePrice * cut));
                    it.pos = new Vector2(-3f + i * 3f, -0.5f);
                    s.shop.Add(it);
                }
            }

            foreach (var r in list) if (r.type == RoomType.Normal) Layout(r, floor);
            return rooms;
        }

        static bool Lane(int x, int y)
        {
            return x == 8 || y == 5 || (Mathf.Abs(x - 8) <= 1 && Mathf.Abs(y - 5) <= 1);
        }

        static void Put(Room r, int x, int y) { r.solid[x, y] = true; }

        /// <summary>障害物の配置。扉からの通路（x=8 と y=5）と中央は必ず空ける。3階では溶岩も置く。</summary>
        static void Layout(Room r, int floor)
        {
            switch (Random.Range(0, 5))
            {
                case 1:
                    Put(r, 4, 3); Put(r, 12, 3); Put(r, 4, 7); Put(r, 12, 7);
                    break;
                case 2:
                    Put(r, 5, 4); Put(r, 6, 4); Put(r, 10, 4); Put(r, 11, 4);
                    Put(r, 5, 6); Put(r, 6, 6); Put(r, 10, 6); Put(r, 11, 6);
                    break;
                case 3:
                    Put(r, 2, 2); Put(r, 3, 2); Put(r, 2, 3); Put(r, 14, 2); Put(r, 13, 2); Put(r, 14, 3);
                    Put(r, 2, 8); Put(r, 3, 8); Put(r, 2, 7); Put(r, 14, 8); Put(r, 13, 8); Put(r, 14, 7);
                    break;
                case 4:
                    for (int i = 0; i < 6; i++)
                    {
                        int x = Random.Range(2, 15), y = Random.Range(2, 9);
                        if (!Lane(x, y)) Put(r, x, y);
                    }
                    break;
            }

            if (floor < 3) return;
            for (int i = 0; i < 4; i++)
            {
                int x = Random.Range(2, 14), y = Random.Range(2, 9);
                for (int k = 0; k < 2; k++)
                    if (!Lane(x + k, y) && !r.solid[x + k, y]) r.lava[x + k, y] = true;
            }
        }
    }
}
