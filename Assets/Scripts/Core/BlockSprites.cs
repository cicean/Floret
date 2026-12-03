using UnityEngine;

namespace Floret
{
    /// <summary>
    /// Minecraft-style stand-ins for detected objects: for a COCO class, a small relief picture made of blocks.
    /// Sample(classId, u, v) answers, for a point of the object's box (u 0..1 left to right, v 0..1 bottom to top),
    /// which palette block sits there and how many cubes deep the column is (toward the back). Pure logic, tested.
    /// </summary>
    public static class BlockSprites
    {
        // Palette indices (colours are in MinecraftObjects).
        public const int None = -1, Grass = 0, Leaves = 1, Dirt = 2, Planks = 3, Sand = 4, Stone = 5, Clay = 6, Water = 7,
            Red = 8, Yellow = 9, Orange = 10, Purple = 11, Cyan = 12, Pink = 13, DarkPlanks = 14, Black = 15, White = 16,
            DarkStone = 17, Skin = 18, Blue = 19, Gray = 20, Brown = 21;
        public const int PaletteSize = 22;

        public struct Cell
        {
            public int Block, Depth;
            public bool Solid => Block >= 0;
            public Cell(int block, int depth) { Block = block; Depth = depth; }
        }

        static readonly Cell Empty = new Cell(None, 0);

        public enum Kind { Person, Screen, Laptop, Cup, Bottle, Bowl, Keyboard, Phone, Book, Chair, Couch, Bed, Table, Plant, Clock, Appliance, Food, Animal, Vehicle, Generic }

        public static Kind KindOf(int coco)
        {
            switch (coco)
            {
                case 0: return Kind.Person;
                case 62: return Kind.Screen;
                case 63: return Kind.Laptop;
                case 40: case 41: case 75: return Kind.Cup;
                case 39: return Kind.Bottle;
                case 45: return Kind.Bowl;
                case 66: return Kind.Keyboard;
                case 64: case 65: case 67: return Kind.Phone;
                case 73: return Kind.Book;
                case 56: return Kind.Chair;
                case 57: return Kind.Couch;
                case 59: return Kind.Bed;
                case 60: return Kind.Table;
                case 58: return Kind.Plant;
                case 74: return Kind.Clock;
                case 61: case 68: case 69: case 70: case 71: case 72: return Kind.Appliance;
                case 46: case 47: case 48: case 49: case 50: case 51: case 52: case 53: case 54: case 55: return Kind.Food;
                case 14: case 15: case 16: case 17: case 18: case 19: case 20: case 21: case 22: case 23: case 77: return Kind.Animal;
                case 1: case 2: case 3: case 4: case 5: case 6: case 7: case 8: return Kind.Vehicle;
                default: return Kind.Generic;
            }
        }

        static float Hash(float x, float y) { var s = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f; return s - Mathf.Floor(s); }
        static bool In(float v, float a, float b) => v >= a && v <= b;
        static bool Disc(float u, float v, float cu, float cv, float r) => (u - cu) * (u - cu) + (v - cv) * (v - cv) <= r * r;

        public static Cell Sample(int coco, float u, float v)
        {
            switch (KindOf(coco))
            {
                case Kind.Person: return Person(u, v);
                case Kind.Screen: return Screen(u, v);
                case Kind.Laptop: return Laptop(u, v);
                case Kind.Cup: return Cup(u, v);
                case Kind.Bottle: return Bottle(u, v);
                case Kind.Bowl: return Bowl(u, v);
                case Kind.Keyboard: return Keyboard(u, v);
                case Kind.Phone: return Phone(u, v);
                case Kind.Book: return Book(u, v);
                case Kind.Chair: return Chair(u, v);
                case Kind.Couch: return Couch(u, v);
                case Kind.Bed: return Bed(u, v);
                case Kind.Table: return Table(u, v);
                case Kind.Plant: return Plant(u, v);
                case Kind.Clock: return Clock(u, v);
                case Kind.Appliance: return Appliance(u, v);
                case Kind.Food: return Food(coco, u, v);
                case Kind.Animal: return Animal(coco, u, v);
                case Kind.Vehicle: return Vehicle(coco, u, v);
                default: return Generic(u, v);
            }
        }

        // Steve-like: head with hair and eyes, cyan shirt, blue trousers, grey shoes.
        static Cell Person(float u, float v)
        {
            if (v > 0.76f)
            {
                if (!In(u, 0.3f, 0.7f)) return Empty;
                if (v > 0.92f) return new Cell(Brown, 3);
                if (In(v, 0.82f, 0.88f) && (In(u, 0.34f, 0.44f) || In(u, 0.56f, 0.66f))) return new Cell(In(u, 0.4f, 0.5f) || In(u, 0.6f, 0.7f) ? Blue : White, 3);
                return new Cell(Skin, 3);
            }
            if (v > 0.38f)
            {
                if (In(u, 0.3f, 0.7f)) return new Cell(Cyan, 2);
                if (In(u, 0.12f, 0.3f) || In(u, 0.7f, 0.88f)) return new Cell(v > 0.6f ? Cyan : Skin, 2);
                return Empty;
            }
            if (In(u, 0.3f, 0.7f) && Mathf.Abs(u - 0.5f) > 0.02f) return new Cell(v < 0.07f ? Stone : Blue, 2);
            return Empty;
        }

        static Cell Screen(float u, float v)
        {
            if (v < 0.08f) return In(u, 0.38f, 0.62f) ? new Cell(DarkStone, 2) : Empty;
            if (v < 0.16f) return In(u, 0.22f, 0.78f) ? new Cell(DarkStone, 2) : Empty;
            var border = u < 0.07f || u > 0.93f || v < 0.22f || v > 0.93f;
            if (border) return new Cell(Black, 2);
            return new Cell((u + v) % 0.5f < 0.12f ? Cyan : Water, 1);
        }

        static Cell Laptop(float u, float v)
        {
            if (v >= 0.36f)
            {
                var border = u < 0.07f || u > 0.93f || v > 0.95f || v < 0.42f;
                return border ? new Cell(Black, 1) : new Cell((u + v) % 0.5f < 0.12f ? Cyan : Water, 1);
            }
            if (v >= 0.3f) return new Cell(DarkStone, 1);
            if (v < 0.04f) return new Cell(Gray, 3);
            var key = In(v, 0.1f, 0.26f) && In(u, 0.08f, 0.92f) && (u * 14f) % 1f < 0.7f && (v * 9f) % 1f < 0.7f;
            return new Cell(key ? DarkStone : Gray, key ? 4 : 3);
        }

        static Cell Cup(float u, float v)
        {
            var half = 0.22f + 0.06f * v;
            if (Mathf.Abs(u - 0.45f) <= half) return new Cell(v > 0.9f ? Clay : White, 3);
            if (u > 0.45f + half && u < 0.88f && In(v, 0.25f, 0.72f) && (u > 0.78f || v < 0.35f || v > 0.62f)) return new Cell(White, 1);
            return Empty;
        }

        static Cell Bottle(float u, float v)
        {
            if (v > 0.93f) return In(u, 0.4f, 0.6f) ? new Cell(Gray, 2) : Empty;
            if (v > 0.68f) return In(u, 0.4f, 0.6f) ? new Cell(Leaves, 2) : Empty;
            if (!In(u, 0.24f, 0.76f)) return Empty;
            return new Cell(In(v, 0.25f, 0.5f) ? White : Leaves, 3);
        }

        static Cell Bowl(float u, float v)
        {
            var e = (u - 0.5f) / 0.5f;
            var f = (v - 1f) / 0.95f;
            if (e * e + f * f > 1f) return Empty;
            if (v < 0.1f && !In(u, 0.32f, 0.68f)) return Empty;
            return new Cell(v > 0.8f ? White : Clay, 3);
        }

        static Cell Keyboard(float u, float v)
        {
            var key = (u * 14f) % 1f < 0.72f && (v * 5f) % 1f < 0.72f;
            return new Cell(key ? DarkStone : Gray, key ? 2 : 1);
        }

        static Cell Phone(float u, float v)
        {
            if (u < 0.1f || u > 0.9f || v < 0.06f || v > 0.94f) return new Cell(Black, 1);
            return new Cell(v > 0.2f && v < 0.82f ? Cyan : Black, 1);
        }

        static Cell Book(float u, float v)
        {
            if (v < 0.09f) return new Cell(White, 2);
            if (In(v, 0.55f, 0.72f) && In(u, 0.2f, 0.8f)) return new Cell(Yellow, 2);
            return new Cell(u < 0.08f ? DarkPlanks : Red, 2);
        }

        static Cell Chair(float u, float v)
        {
            if (v > 0.52f) return In(u, 0.12f, 0.88f) ? new Cell(Planks, 1) : Empty;
            if (v > 0.34f) return new Cell(Planks, 3);
            return (u < 0.2f || u > 0.8f) ? new Cell(DarkPlanks, 1) : Empty;
        }

        static Cell Couch(float u, float v)
        {
            if (v < 0.12f) return (u < 0.12f || u > 0.88f) ? new Cell(DarkPlanks, 1) : Empty;
            if (u < 0.12f || u > 0.88f) return v < 0.62f ? new Cell(Brown, 4) : Empty;
            if (v > 0.5f) return new Cell(Red, 2);
            return new Cell(u < 0.5f ? Red : Pink, 4);
        }

        static Cell Bed(float u, float v)
        {
            if (v < 0.22f) return new Cell(Planks, 4);
            if (u < 0.08f) return v < 0.8f ? new Cell(DarkPlanks, 4) : Empty;
            if (v > 0.6f) return Empty;
            return new Cell(u < 0.32f ? White : Red, 3);
        }

        static Cell Table(float u, float v)
        {
            if (v > 0.78f) return new Cell(Planks, 4);
            return (u < 0.1f || u > 0.9f) ? new Cell(DarkPlanks, 1) : Empty;
        }

        static Cell Plant(float u, float v)
        {
            if (v < 0.34f) return In(u, 0.26f, 0.74f) ? new Cell(Orange, 3) : Empty;
            if (v < 0.42f) return In(u, 0.44f, 0.56f) ? new Cell(Leaves, 1) : Empty;
            var e = (u - 0.5f) / 0.5f;
            var f = (v - 0.7f) / 0.3f;
            if (e * e + f * f > 1f) return Empty;
            return new Cell(Hash(Mathf.Floor(u * 10f), Mathf.Floor(v * 10f)) > 0.5f ? Leaves : Grass, 2);
        }

        static Cell Clock(float u, float v)
        {
            var r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
            if (r > 0.5f) return Empty;
            if (r > 0.4f) return new Cell(DarkPlanks, 2);
            var hands = (Mathf.Abs(u - 0.5f) < 0.05f && v > 0.5f) || (Mathf.Abs(v - 0.5f) < 0.05f && u > 0.5f && u < 0.75f);
            return new Cell(hands ? Black : Yellow, 1);
        }

        static Cell Appliance(float u, float v)
        {
            if (v < 0.05f) return (u < 0.1f || u > 0.9f) ? new Cell(DarkStone, 1) : Empty;
            if (In(u, 0.1f, 0.68f) && In(v, 0.22f, 0.8f)) return new Cell(Black, 1);
            if (In(u, 0.8f, 0.86f) && In(v, 0.3f, 0.7f)) return new Cell(DarkStone, 5);
            return new Cell(Gray, 4);
        }

        static Cell Food(int coco, float u, float v)
        {
            if (!Disc(u, v, 0.5f, 0.5f, 0.48f)) return Empty;
            switch (coco)
            {
                case 47: return new Cell(Red, 3);
                case 49: return new Cell(Orange, 3);
                case 46: return new Cell(Yellow, 2);
                case 50: return new Cell(Hash(Mathf.Floor(u * 8f), Mathf.Floor(v * 8f)) > 0.5f ? Leaves : Grass, 3);
                case 51: return new Cell(Orange, 2);
                case 54: return Disc(u, v, 0.5f, 0.5f, 0.14f) ? Empty : new Cell(Pink, 2);
                case 53: return new Cell(Hash(Mathf.Floor(u * 9f), Mathf.Floor(v * 9f)) > 0.8f ? Red : Orange, 1);
                case 55: return new Cell(v > 0.6f ? Pink : White, 3);
                case 48: return new Cell(Sand, 3);
                default: return new Cell(Dirt, 3);
            }
        }

        static Cell Animal(int coco, float u, float v)
        {
            int body;
            switch (coco)
            {
                case 15: body = Orange; break;
                case 18: case 19: case 22: body = White; break;
                case 21: body = DarkPlanks; break;
                case 20: body = Gray; break;
                case 23: body = Yellow; break;
                case 14: body = Cyan; break;
                default: body = Brown; break;
            }
            Cell c;
            if (v < 0.28f) c = (In(u, 0.12f, 0.24f) || In(u, 0.34f, 0.46f) || In(u, 0.58f, 0.7f) || In(u, 0.76f, 0.86f)) ? new Cell(body, 1) : Empty;
            else if (v < 0.7f && In(u, 0.08f, 0.8f)) c = new Cell(body, 3);
            else if (In(v, 0.4f, 0.92f) && In(u, 0.74f, 1f)) c = new Cell(body, 3);
            else return Empty;
            if (c.Solid && coco == 19 && Hash(Mathf.Floor(u * 8f), Mathf.Floor(v * 8f)) > 0.65f) c.Block = Black;
            if (c.Solid && coco == 22 && (int)(u * 12f) % 2 == 0) c.Block = Black;
            if (c.Solid && coco == 23 && Hash(Mathf.Floor(u * 8f), Mathf.Floor(v * 8f)) > 0.7f) c.Block = Dirt;
            if (c.Solid && In(v, 0.7f, 0.8f) && In(u, 0.88f, 0.94f)) c.Block = Black;     // an eye
            return c;
        }

        static Cell Vehicle(int coco, float u, float v)
        {
            var body = coco == 5 ? Yellow : (coco == 7 ? Blue : (coco == 3 || coco == 1 ? DarkStone : Red));
            if (Disc(u, v, 0.22f, 0.14f, 0.14f) || Disc(u, v, 0.78f, 0.14f, 0.14f)) return new Cell(Black, 2);
            if (In(v, 0.16f, 0.55f)) return new Cell(body, 3);
            if (In(v, 0.55f, 0.85f) && In(u, 0.2f, 0.8f)) return new Cell(Cyan, 2);
            return Empty;
        }

        // Anything else: the classic grass block.
        static Cell Generic(float u, float v)
        {
            if (v > 0.78f) return new Cell(Grass, 4);
            return new Cell(Hash(Mathf.Floor(u * 8f), Mathf.Floor(v * 8f)) > 0.82f ? Stone : Dirt, 4);
        }
    }
}
