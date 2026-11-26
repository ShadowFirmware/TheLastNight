using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TheLastNight
{
    /// <summary>What a new player needs to know: the "how to play" page and the current objective.</summary>
    public static class Guide
    {
        static string K(GameAction a) => "[" + Controls.KeyName(a) + "]";

        /// <summary>Shown after the intro and from the pause menu; uses the player's own key bindings.</summary>
        public static string HowToPlay() =>
            "<b>TU META</b>\n" +
            "Descubre qué le pasó a Lucía y sal de la mansión con vida.\n" +
            (Edition.IsDemo
                ? "•  Busca los <b>recuerdos de Lucía</b> (brillan en <color=#8fb4ff>azul</color>) de la planta baja y el primer piso. Cada uno despierta más a la criatura.\n"
                : "•  Busca los <b>6 recuerdos de Lucía</b> (brillan en <color=#8fb4ff>azul</color>). Cada uno cuenta parte de la historia... y despierta más a la criatura.\n") +
            "•  Las <b>llaves</b> (<color=#ffe14d>amarillo</color>) abren zonas nuevas de la casa.\n" +
            "•  Los <b>documentos</b> (<color=#ff9640>naranja</color>) revelan la verdad completa.\n" +
            (Edition.IsDemo
                ? "•  <b>DEMO:</b> puedes explorar la planta baja, el primer piso y el jardín. Encuentra todos sus recuerdos y documentos para terminarla.\n\n"
                : "•  Escapa por la <b>reja del jardín</b> cuando tengas su llave. Lo que hayas descubierto decide tu final.\n\n") +
            "<b>SOBREVIVIR</b>\n" +
            $"•  Si la criatura aparece, aléjate y <b>escóndete</b> en un ropero o bajo una cama {K(GameAction.Interactuar)}. Si te ve entrar, te encontrará.\n" +
            "•  Tu <b>cordura</b> baja en la oscuridad y cerca de la criatura. Si llega a cero, la casa gana.\n" +
            $"•  Medicinas, velas y fotos de Lucía (<color=#66ff70>verde</color>) la recuperan: guárdalas y úsalas con {K(GameAction.UsarObjeto)}.\n" +
            "•  Correr hace ruido. Ella oye.\n\n" +
            "<b>CONTROLES</b>\n" +
            $"{K(GameAction.Adelante)}{K(GameAction.Izquierda)}{K(GameAction.Atras)}{K(GameAction.Derecha)} moverte   {K(GameAction.Correr)} correr   {K(GameAction.Agacharse)} agacharte   {K(GameAction.Saltar)} saltar\n" +
            $"{K(GameAction.Interactuar)} tomar, leer, abrir, esconderte   {K(GameAction.UsarObjeto)} usar el objeto elegido\n" +
            $"{K(GameAction.Espacio1)}-{K(GameAction.Espacio4)} o la rueda: elegir objeto   {K(GameAction.FotoLucia)} mirar la foto de Lucía   [Esc] pausa";

        /// <summary>What to do next, from the progress of the run (null before a run starts).</summary>
        public static string Objective()
        {
            var s = GameState.Instance;
            if (s == null)
                return null;
            foreach (var k in s.Keys)   // a key whose door is still locked: go and use it
            {
                if (k != "Reja" && Door.All.Any(d => d != null && d.Locked && d.keyId == k && !d.isExit))
                    return $"Usa la {KeyNames.Get(k)} en su puerta.";
            }
            var demo = DemoMode.Instance;
            if (Edition.IsDemo && demo != null)
                return demo.Complete ? "Lo encontraste todo. La casa guarda silencio..."
                     : $"Encuentra los recuerdos y documentos de la casa ({demo.Found}/{demo.Required.Count}). Las llaves abren zonas nuevas.";
            int found = s.Objects.Count;
            bool everything = EndingManager.Instance != null && EndingManager.Instance.KnowsEverything;
            if (s.HasKey("Reja"))
                return everything ? "Lo sabes todo. Escapa por la reja del jardín... o abre el ataúd de Lucía en la cripta."
                     : found < GameState.MainObjects ? $"Ya puedes escapar por la reja del jardín, pero faltan recuerdos de Lucía ({found}/{GameState.MainObjects})."
                     : "Escapa por la reja del jardín. Te faltan documentos para saber toda la verdad.";
            if (found == 0 && s.Keys.Count == 0)
                return "Explora la mansión y encuentra los recuerdos de Lucía (brillan en azul).";
            if (found < GameState.MainObjects)
                return $"Encuentra los recuerdos de Lucía ({found}/{GameState.MainObjects}). Las llaves abren zonas nuevas.";
            return "Tienes los 6 recuerdos. Encuentra la llave de la reja para salir.";
        }
    }

}
