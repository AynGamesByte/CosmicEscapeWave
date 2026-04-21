using UnityEngine;

public sealed class PetEgg : MonoBehaviour
{
    [SerializeField] private PetEggData eggData;
    [SerializeField] private bool useLegacyTrigger = true;

    public PetEggData EggData => eggData;

    private void OnTriggerEnter(Collider other)
    {
        if (!useLegacyTrigger)
            return;

        if (!IsPlayer(other))
            return;

        OpenShop();
    }

    public void OpenShop()
    {
        if (eggData == null || PetShopUI.Instance == null)
            return;

        PetShopUI.Instance.Open(eggData);
    }

    private static bool IsPlayer(Collider other)
    {
        return other != null && other.GetComponentInParent<PlayerInteractor>() != null;
    }
}
