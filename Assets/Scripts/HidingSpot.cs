using UnityEngine;

namespace TheLastNight
{
    /// <summary>Wardrobe or under-bed hiding place. The monster only finds you if it saw you get in.</summary>
    public class HidingSpot : MonoBehaviour, IInteractable
    {
        public Transform exitPoint;
        public bool underBed;

        public Vector3 EyePosition
        {
            get
            {
                var bounds = GetComponentInChildren<Renderer>().bounds;
                Vector3 eye = bounds.center;
                eye.y = bounds.min.y + (underBed ? 0.22f : 1.5f);
                return eye;
            }
        }

        public string Prompt(PlayerInteractor player) => underBed ? "E - Esconderse debajo de la cama" : "E - Esconderse en el ropero";

        public void Interact(PlayerInteractor player) => player.Controller.Hide(this);
    }
}
