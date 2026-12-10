namespace Floret
{
    /// <summary>
    /// Decides whether the headset's environment depth must run. Only the filter that is on decides (Matrix and Minecraft draw
    /// from depth; HUD, Terminator and Cuphead are flat 2D and leave it off), and the raw view never needs it. The filter
    /// controller applies this every frame, so a filter switch can never leave depth in the wrong state (an old overlay's
    /// OnDestroy runs at the end of the frame, after the new overlay was created, and used to switch depth off again).
    /// </summary>
    public static class DepthPolicy
    {
        public static bool Wanted(bool filterNeedsDepth, bool rawView) => filterNeedsDepth && !rawView;
    }
}
