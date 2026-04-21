using System.Collections.Generic;
using UnityEngine;

public class VipGate : MonoBehaviour
{
    [Header("Blocking Colliders")]
    [SerializeField] private Collider[] blockColliders;

    [Header("Visuals")]
    [SerializeField] private GameObject[] vipLabelObjects;

    [Header("Source")]
    [SerializeField] private PlayerEntitlements entitlements;

    private void Awake()
    {
        EnsureReferences();
        ApplyVipState();
    }

    private void Start()
    {
        // One extra apply after all scene scripts finished initialization.
        ApplyVipState();
    }

    private void OnEnable()
    {
        EnsureReferences();
        if (entitlements != null)
            entitlements.VipChanged += OnVipChanged;

        ApplyVipState();
    }

    private void OnDisable()
    {
        if (entitlements != null)
            entitlements.VipChanged -= OnVipChanged;
    }

    private void OnVipChanged(bool _)
    {
        ApplyVipState();
    }

    private void ApplyVipState()
    {
        EnsureReferences();

        bool open = entitlements != null && entitlements.IsVip;
        if (blockColliders != null)
        {
            for (int i = 0; i < blockColliders.Length; i++)
            {
                Collider c = blockColliders[i];
                if (c == null)
                    continue;

                c.enabled = !open;
            }
        }

        if (vipLabelObjects == null)
            return;

        for (int i = 0; i < vipLabelObjects.Length; i++)
        {
            GameObject label = vipLabelObjects[i];
            if (label == null)
                continue;

            label.SetActive(!open);
        }
    }

    private void EnsureReferences()
    {
        if (entitlements == null)
            entitlements = FindObjectOfType<PlayerEntitlements>();

        if (blockColliders == null || blockColliders.Length == 0)
        {
            Collider own = GetComponent<Collider>();
            if (own != null)
                blockColliders = new[] { own };
        }

        if (vipLabelObjects == null || vipLabelObjects.Length == 0)
            vipLabelObjects = FindVipLabelsFallback();
    }

    private GameObject[] FindVipLabelsFallback()
    {
        List<GameObject> found = new List<GameObject>();
        Transform[] all = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == transform)
                continue;

            if (t.name == "VIP_Text")
                found.Add(t.gameObject);
        }

        return found.ToArray();
    }
}
