using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class BrainrotSpawnZoneAnnouncementTrigger : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private BrainrotSpawnVolume spawnVolume;
    [SerializeField] private BrainrotZoneAnnouncementUI announcementUi;

    [Header("Player")]
    [SerializeField] private Transform playerRoot;
    [SerializeField] private bool autoFindPlayer = true;

    [Header("Fallback")]
    [SerializeField] private BrainrotRarity fallbackRarity = BrainrotRarity.Common;

    private BoxCollider _trigger;
    private bool _playerInside;

    private void Awake()
    {
        _trigger = GetComponent<BoxCollider>();
        _trigger.isTrigger = true;

        if (spawnVolume == null)
            spawnVolume = GetComponent<BrainrotSpawnVolume>();

        if (announcementUi == null)
            announcementUi = BrainrotZoneAnnouncementUI.Instance;
        if (announcementUi == null)
            announcementUi = FindObjectOfType<BrainrotZoneAnnouncementUI>(true);

        if (autoFindPlayer && playerRoot == null)
        {
            PlayerController player = FindObjectOfType<PlayerController>();
            if (player != null)
                playerRoot = player.transform.root;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayerCollider(other) || _playerInside)
            return;

        _playerInside = true;
        if (announcementUi != null)
            announcementUi.ShowZone(GetZoneRarity(), this);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayerCollider(other))
            return;

        if (!IsPlayerInsideZone())
        {
            _playerInside = false;
            if (announcementUi != null)
                announcementUi.HideZone(this);
        }
    }

    private bool IsPlayerCollider(Collider other)
    {
        if (other == null || playerRoot == null)
            return false;

        return other.transform.root == playerRoot;
    }

    private bool IsPlayerInsideZone()
    {
        if (_trigger == null || playerRoot == null)
            return false;

        return _trigger.bounds.Contains(playerRoot.position);
    }

    private BrainrotRarity GetZoneRarity()
    {
        return spawnVolume != null ? spawnVolume.spawnRarity : fallbackRarity;
    }

    private void OnValidate()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        if (box != null)
            box.isTrigger = true;
    }
}
