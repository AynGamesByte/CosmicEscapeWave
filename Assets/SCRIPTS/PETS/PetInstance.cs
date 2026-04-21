using UnityEngine;

public sealed class PetInstance : MonoBehaviour
{
    public PetData Data { get; private set; }

    public void Init(PetData petData)
    {
        Data = petData;
    }
}
