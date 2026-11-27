
namespace TheLastNight
{
    /// <summary>Anything the player can use with E while looking at it.</summary>
    public interface IInteractable
    {
        string Prompt(PlayerInteractor player);
        void Interact(PlayerInteractor player);
    }

    /// <summary>A key's name in the player's language, without article ("llave del sótano", "cellar key").</summary>
    public static class KeyNames
    {
        public static string Get(string id) => Loc.T("keyname." + id, null) ?? Loc.F("keyname.other", id);
    }
}
