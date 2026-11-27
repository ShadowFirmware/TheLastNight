using System.Linq;

namespace TheLastNight
{
    /// <summary>What a new player needs to know: the "how to play" page and the current objective.</summary>
    public static class Guide
    {
        static string K(GameAction a) => "[" + Controls.KeyName(a) + "]";

        /// <summary>Shown after the intro and from the pause menu; uses the player's own key bindings.</summary>
        public static string HowToPlay() =>
            Loc.T("howto.goal") + "\n" +
            Loc.T(Edition.IsDemo ? "howto.memories.demo" : "howto.memories") + "\n" +
            Loc.T("howto.keys") + "\n" +
            Loc.T("howto.documents") + "\n" +
            Loc.T(Edition.IsDemo ? "howto.demo" : "howto.escape") + "\n\n" +
            Loc.T("howto.survive") + "\n" +
            Loc.F("howto.hide", K(GameAction.Interactuar)) + "\n" +
            Loc.T("howto.sanity") + "\n" +
            Loc.F("howto.resources", K(GameAction.UsarObjeto)) + "\n" +
            Loc.T("howto.run") + "\n\n" +
            Loc.T("howto.controls") + "\n" +
            Loc.F("howto.line1", K(GameAction.Adelante), K(GameAction.Izquierda), K(GameAction.Atras), K(GameAction.Derecha),
                  K(GameAction.Correr), K(GameAction.Agacharse), K(GameAction.Saltar)) + "\n" +
            Loc.F("howto.line2", K(GameAction.Interactuar), K(GameAction.UsarObjeto)) + "\n" +
            Loc.F("howto.line3", K(GameAction.Espacio1), K(GameAction.Espacio4), K(GameAction.FotoLucia));

        /// <summary>What to do next, from the progress of the run (null before a run starts).</summary>
        public static string Objective()
        {
            var s = GameState.Instance;
            if (s == null)
                return null;
            foreach (var k in s.Keys)   // a key whose door is still locked: go and use it
            {
                if (k != "Reja" && Door.All.Any(d => d != null && d.Locked && d.keyId == k && !d.isExit))
                    return Loc.F("goal.useKey", KeyNames.Get(k));
            }
            var demo = DemoMode.Instance;
            if (Edition.IsDemo && demo != null)
                return demo.Complete ? Loc.T("goal.demoDone") : Loc.F("goal.demo", demo.Found, demo.Required.Count);
            int found = s.Objects.Count;
            bool everything = EndingManager.Instance != null && EndingManager.Instance.KnowsEverything;
            if (s.HasKey("Reja"))
                return everything ? Loc.T("goal.everything")
                     : found < GameState.MainObjects ? Loc.F("goal.missingMemories", found, GameState.MainObjects)
                     : Loc.T("goal.missingDocuments");
            if (found == 0 && s.Keys.Count == 0)
                return Loc.T("goal.start");
            if (found < GameState.MainObjects)
                return Loc.F("goal.memories", found, GameState.MainObjects);
            return Loc.T("goal.gateKey");
        }
    }

}
