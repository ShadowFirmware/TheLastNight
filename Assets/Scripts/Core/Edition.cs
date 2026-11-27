namespace TheLastNight
{
    /// <summary>
    /// Full game or demo. The demo is the same project built with the scripting define TLN_DEMO
    /// (BuildTools.BuildDemo): only the ground and first floors (and the garden) can be explored; the basement,
    /// the attic and the mausoleum's underground are closed, and finding every memory and document of those two
    /// floors ends it with an invitation to buy the game or support it (DemoMode).
    /// </summary>
    public static class Edition
    {
#if TLN_DEMO
        const bool Compiled = true;
#else
        const bool Compiled = false;
#endif
        /// <summary>Tests turn the demo on inside the editor (SmokeTest.RunDemo).</summary>
        public static bool ForceDemo;

        public static bool IsDemo => Compiled || ForceDemo;

        /// <summary>
        /// The game's store / donation page, opened from the end of the demo. Empty: no link is offered.
        /// </summary>
        public const string StoreUrl = "https://shadowfirmware.itch.io/the-last-night";
    }
}
