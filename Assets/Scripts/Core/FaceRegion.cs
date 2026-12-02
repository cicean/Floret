using System;

namespace Floret
{
    /// <summary>
    /// Estimates where a person's face is from their detected body box, as an ellipse in the Matrix shader's own
    /// coordinates: centre yaw (0..1 around the head), centre tan(pitch), radius in yaw units, radius in tan units.
    /// The detector finds people, not faces, so the face is taken to be the head at the top of the box: about half the
    /// box width wide (never taller than a quarter of the box), and a third taller than it is wide. Pure logic.
    /// </summary>
    public static class FaceRegion
    {
        const float TwoPi = 6.2831853f;
        const float MaxYawSpan = 0.25f;     // more than a quarter turn: the box wrapped around, or it is not a person

        public static float Yaw01(float x, float z) => (float)(Math.Atan2(x, z) / (2.0 * Math.PI) + 0.5);

        public static float TanPitch(float x, float y, float z) => y / Math.Max(1e-4f, (float)Math.Sqrt(x * x + z * z));

        /// <param name="scale">Multiplier for the ellipse size (1 = the estimate above).</param>
        public static bool FromPersonBox(float x0, float y0, float z0, float x1, float y1, float z1, float scale,
            out float centreYaw, out float centreTan, out float radiusYaw, out float radiusTan)
        {
            centreYaw = centreTan = radiusYaw = radiusTan = 0f;
            var ya = Yaw01(x0, z0);
            var yb = Yaw01(x1, z1);
            if (Math.Abs(ya - yb) > MaxYawSpan) return false;

            var yawMin = Math.Min(ya, yb);
            var yawMax = Math.Max(ya, yb);
            var ta = TanPitch(x0, y0, z0);
            var tb = TanPitch(x1, y1, z1);
            var tanMin = Math.Min(ta, tb);
            var tanMax = Math.Max(ta, tb);

            var widthTan = (yawMax - yawMin) * TwoPi;       // box width and height in the same (tan) units
            var heightTan = tanMax - tanMin;
            if (widthTan <= 0f || heightTan <= 0f) return false;

            var headWidth = Math.Min(0.5f * widthTan, 0.26f * heightTan) * scale;
            var headHeight = headWidth * 1.35f;

            centreYaw = (yawMin + yawMax) * 0.5f;
            centreTan = tanMax - headHeight * 0.5f - 0.02f * heightTan;     // the head sits at the top of the box
            radiusYaw = headWidth * 0.5f / TwoPi;
            radiusTan = headHeight * 0.5f;
            return true;
        }

        /// <summary>
        /// The whole detected body (or animal) as a soft ellipse in the same coordinates, slightly larger than the box.
        /// The shader raises the exposure of the code inside it, so people and animals stand out from their surroundings.
        /// </summary>
        public static bool BodyFromBox(float x0, float y0, float z0, float x1, float y1, float z1, float scale,
            out float centreYaw, out float centreTan, out float radiusYaw, out float radiusTan)
        {
            centreYaw = centreTan = radiusYaw = radiusTan = 0f;
            var ya = Yaw01(x0, z0);
            var yb = Yaw01(x1, z1);
            if (Math.Abs(ya - yb) > MaxYawSpan) return false;

            var yawMin = Math.Min(ya, yb);
            var yawMax = Math.Max(ya, yb);
            var ta = TanPitch(x0, y0, z0);
            var tb = TanPitch(x1, y1, z1);
            var tanMin = Math.Min(ta, tb);
            var tanMax = Math.Max(ta, tb);
            if (yawMax <= yawMin || tanMax <= tanMin) return false;

            centreYaw = (yawMin + yawMax) * 0.5f;
            centreTan = (tanMin + tanMax) * 0.5f;
            radiusYaw = (yawMax - yawMin) * 0.5f * scale;       // an ellipse through the box corners would be 1.41x; 1x reads as the box
            radiusTan = (tanMax - tanMin) * 0.5f * scale;
            return true;
        }
    }
}
