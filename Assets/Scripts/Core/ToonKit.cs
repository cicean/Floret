namespace Floret
{
    /// <summary>Where a cartoon character's face goes on a recognised thing, by COCO class (0 = person).</summary>
    public readonly struct ToonKit
    {
        /// <summary>Face centre as a fraction of the box (x to the right, y up) and the face radius as a fraction of the smaller box side.</summary>
        public readonly float FaceX, FaceY, FaceSize;
        public readonly bool Person;

        ToonKit(float x, float y, float size, bool person = false) { FaceX = x; FaceY = y; FaceSize = size; Person = person; }

        /// <summary>The kit for a COCO class id; every id from 0 to 79 (and anything else) has one.</summary>
        public static ToonKit For(int classId)
        {
            switch (classId)
            {
                case 0: return new ToonKit(0.5f, 0.87f, 0.17f, true);          // person: the head is at the top of the box
                case 39: return new ToonKit(0.5f, 0.62f, 0.30f);                // bottle: tall, face on the body
                case 40: case 41: return new ToonKit(0.5f, 0.58f, 0.30f);      // wine glass, cup
                case 45: return new ToonKit(0.5f, 0.52f, 0.30f);                // bowl
                case 56: return new ToonKit(0.5f, 0.74f, 0.20f);                // chair: face on the back
                case 57: return new ToonKit(0.5f, 0.62f, 0.22f);                // couch
                case 58: return new ToonKit(0.5f, 0.42f, 0.22f);                // potted plant: face on the pot
                case 62: case 63: return new ToonKit(0.5f, 0.55f, 0.20f);      // tv, laptop: face on the screen
                case 73: return new ToonKit(0.5f, 0.58f, 0.24f);                // book
                case 74: return new ToonKit(0.5f, 0.60f, 0.30f);                // clock
                default:
                    if (classId >= 14 && classId <= 23) return new ToonKit(0.5f, 0.66f, 0.22f);   // animals and birds
                    return new ToonKit(0.5f, 0.60f, 0.26f);
            }
        }
    }
}
