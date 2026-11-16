namespace Floret
{
    /// <summary>
    /// Which filter is active and whether the raw (unfiltered) view is showing. Pure logic, no Unity objects,
    /// so it can be tested in edit mode (spec: live-filter-rendering, "Filter switching" and "Raw view comparison").
    /// </summary>
    public class FilterSelection
    {
        public int Count { get; }
        public int Index { get; private set; }
        public bool Raw { get; private set; }

        public FilterSelection(int count, int startIndex = 0)
        {
            Count = count < 0 ? 0 : count;
            Index = Count == 0 ? 0 : Wrap(startIndex);
        }

        int Wrap(int i) => ((i % Count) + Count) % Count;

        /// <summary>Advance to the next filter, wrapping to the first after the last. Leaves raw view.</summary>
        public void Next()
        {
            Raw = false;
            if (Count > 0) Index = Wrap(Index + 1);
        }

        /// <summary>Switch raw view on or off. The selected filter is kept, so turning raw off restores it.</summary>
        public void ToggleRaw() => Raw = !Raw;
    }
}
