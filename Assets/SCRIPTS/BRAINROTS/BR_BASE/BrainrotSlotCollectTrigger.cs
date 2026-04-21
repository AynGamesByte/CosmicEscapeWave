using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class BrainrotSlotCollectTrigger : MonoBehaviour
{
    [SerializeField] private BrainrotSlot slot;

    private int _playerColliderCount;

    private void Awake()
    {
        if (slot == null)
            slot = GetComponentInParent<BrainrotSlot>();

        EnsureTrigger();
    }

    private void OnTriggerEnter(Collider other)
    {
        PlayerInteractor player = GetPlayer(other);
        if (player == null)
            return;

        _playerColliderCount++;
        if (_playerColliderCount != 1)
            return;

        TryCollectOnce(player);
    }

    private void OnTriggerExit(Collider other)
    {
        PlayerInteractor player = GetPlayer(other);
        if (player == null)
            return;

        _playerColliderCount = Mathf.Max(0, _playerColliderCount - 1);
        if (_playerColliderCount > 0)
            return;

        // player fully left; next enter can collect again
    }

    private void TryCollectOnce(PlayerInteractor player)
    {
        if (player == null)
            return;
        if (slot == null)
            return;
        if (!slot.IsPlayerOwned)
            return;
        if (slot.Current == null)
            return;
        if (slot.GetCollectableAmount() <= 0)
            return;

        long collected = slot.CollectStored();
        if (collected > 0)
        {
            MoneyCollectAudioService.PlayCollect();
            MoneyCollectFeedbackService.Play(slot, player, collected);
        }
    }

    private static PlayerInteractor GetPlayer(Collider other)
    {
        if (other == null)
            return null;

        return other.GetComponentInParent<PlayerInteractor>();
    }

    private void EnsureTrigger()
    {
        var box = GetComponent<BoxCollider>();
        if (!box)
            box = gameObject.AddComponent<BoxCollider>();

        box.isTrigger = true;
    }
}
