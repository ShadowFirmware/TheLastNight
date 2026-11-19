using System.Collections.Generic;

namespace TheLastNight
{
    /// <summary>Anything the player can use with E while looking at it.</summary>
    public interface IInteractable
    {
        string Prompt(PlayerInteractor player);
        void Interact(PlayerInteractor player);
    }

    public static class KeyNames
    {
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "Despacho", "llave del despacho" },
            { "Sotano", "llave del sótano" },
            { "Nino", "llave del cuarto del niño" },
            { "Atico", "llave del ático" },
            { "Reja", "llave de la reja" },
        };

        public static string Get(string id) => Names.TryGetValue(id, out var n) ? n : "llave " + id;
    }
}
