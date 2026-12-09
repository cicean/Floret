namespace Floret
{
    /// <summary>How the Matrix filter lays its code on the real scene on a given headset.</summary>
    public enum MatrixSurfaceMode
    {
        /// <summary>Per-pixel surface geometry from the Meta environment depth (Quest 3 / 3S): the full surface look.</summary>
        DepthSurface,
        /// <summary>No supported way to place the code on surfaces: the filter draws nothing and says why.</summary>
        Unsupported,
    }

    /// <summary>
    /// Chooses the Matrix surface mode for the headset the app runs on. Only the Quest 3 family is supported today.
    /// Extension point for other hardware (Quest 2, Quest Pro, other devices): add a MatrixSurfaceMode value, return it
    /// here for that headset, and give MatrixRain a branch that feeds the shader its surface source (for example a virtual
    /// room built from the floor level and the Guardian boundary). Nothing else needs to know the device.
    /// </summary>
    public static class MatrixDeviceProfile
    {
        public static MatrixSurfaceMode Resolve()
        {
            switch (OVRPlugin.GetSystemHeadsetType())
            {
                case OVRPlugin.SystemHeadset.Meta_Quest_3:
                case OVRPlugin.SystemHeadset.Meta_Quest_3S:
                    return MatrixSurfaceMode.DepthSurface;
                default:
                    return MatrixSurfaceMode.Unsupported;
            }
        }

        public static string UnsupportedNotice => "Matrix needs a Quest 3 or Quest 3S";
    }
}
