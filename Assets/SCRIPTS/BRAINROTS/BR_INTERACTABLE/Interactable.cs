using UnityEngine;

public abstract class Interactable : MonoBehaviour
{
    public abstract string Prompt { get; }
    public virtual bool CanInteract(PlayerInteractor player) => true;
    public abstract void Interact(PlayerInteractor player);
}
