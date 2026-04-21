using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PlayerInteractor : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private InputActionReference interactAction;
    [SerializeField] private InputActionReference quickSellAction;
    [SerializeField] private bool useKeyboardFallbackForQuickSell = true;

    [Header("Physics")]
    [SerializeField] private bool autoSetupPhysics = true;
    [SerializeField] private float triggerRadius = 2f;
    [SerializeField] private Vector3 triggerCenter = Vector3.zero;
    [SerializeField] private float maxPetPickupRadiusBonus = 3f;

    [Header("Hold")]
    [SerializeField] private float holdSeconds = 1f;
    [SerializeField] private float quickSellHoldSeconds = 1f;
    [SerializeField] private float minPetHoldSeconds = 0.15f;

    public BrainrotCarrier Carrier { get; private set; }
    public Interactable Current { get; private set; }

    public bool IsHolding => _holding;
    public float HoldProgress01 => _holding
        ? Mathf.Clamp01(_holdTimer / GetEffectiveHoldSeconds())
        : 0f;
    public Interactable HoldTarget => _holdTarget;

    public bool IsQuickSellHolding => _quickSellHolding;
    public float QuickSellHoldProgress01 => _quickSellHolding
        ? Mathf.Clamp01(_quickSellTimer / Mathf.Max(0.01f, quickSellHoldSeconds))
        : 0f;
    public BrainrotSlot QuickSellHoldTarget => _quickSellTarget;

    private readonly Dictionary<Interactable, int> _nearby = new Dictionary<Interactable, int>();
    private readonly List<Interactable> _cleanupBuffer = new List<Interactable>(8);

    private bool _holding;
    private float _holdTimer;
    private Interactable _holdTarget;

    private bool _quickSellHolding;
    private float _quickSellTimer;
    private BrainrotSlot _quickSellTarget;
    private SphereCollider _triggerSphere;
    private float _appliedTriggerRadius = -1f;
    private PetInventory _petInventory;

    private void Awake()
    {
        Carrier = ResolveCarrier();
        _triggerSphere = GetComponent<SphereCollider>();

        if (autoSetupPhysics)
            EnsurePhysics();

        TryBindPetInventory();
        RefreshTriggerRadiusIfNeeded(true);
    }

    private void OnEnable()
    {
        TryBindPetInventory();
        RefreshTriggerRadiusIfNeeded(true);

        if (interactAction != null && interactAction.action != null)
        {
            interactAction.action.Enable();
            interactAction.action.started += OnInteractStarted;
            interactAction.action.canceled += OnInteractCanceled;
        }

        if (quickSellAction != null && quickSellAction.action != null)
        {
            quickSellAction.action.Enable();
            quickSellAction.action.started += OnQuickSellStarted;
            quickSellAction.action.canceled += OnQuickSellCanceled;
        }
    }

    private void OnDisable()
    {
        UnbindPetInventory();

        if (interactAction != null && interactAction.action != null)
        {
            interactAction.action.started -= OnInteractStarted;
            interactAction.action.canceled -= OnInteractCanceled;
            interactAction.action.Disable();
        }

        if (quickSellAction != null && quickSellAction.action != null)
        {
            quickSellAction.action.started -= OnQuickSellStarted;
            quickSellAction.action.canceled -= OnQuickSellCanceled;
            quickSellAction.action.Disable();
        }

        CancelHold();
        CancelQuickSellHold();
        Current = null;
        _nearby.Clear();
    }

    private void Update()
    {
        TryBindPetInventory();
        RefreshTriggerRadiusIfNeeded();
        RefreshCurrentInteractable();
        HandleQuickSellFallbackInput();
        UpdateHold();
        UpdateQuickSellHold();
    }

    private void OnTriggerEnter(Collider other)
    {
        Interactable interactable = ExtractInteractable(other);
        if (interactable == null)
            return;

        if (_nearby.TryGetValue(interactable, out int count))
            _nearby[interactable] = count + 1;
        else
            _nearby.Add(interactable, 1);
    }

    private void OnTriggerExit(Collider other)
    {
        Interactable interactable = ExtractInteractable(other);
        if (interactable == null)
            return;

        if (!_nearby.TryGetValue(interactable, out int count))
            return;

        count--;
        if (count <= 0)
            _nearby.Remove(interactable);
        else
            _nearby[interactable] = count;
    }

    public void BeginInteractHold()
    {
        if (Current == null || !Current.CanInteract(this))
            return;

        CancelQuickSellHold();

        _holding = true;
        _holdTimer = 0f;
        _holdTarget = Current;
    }

    public void EndInteractHold()
    {
        CancelHold();
    }

    public void BeginQuickSellHold()
    {
        BrainrotSlot slot = Current as BrainrotSlot;
        if (slot == null || !slot.CanQuickSellInPlace())
            return;

        CancelHold();

        _quickSellHolding = true;
        _quickSellTimer = 0f;
        _quickSellTarget = slot;
    }

    public void EndQuickSellHold()
    {
        CancelQuickSellHold();
    }

    private void OnInteractStarted(InputAction.CallbackContext _)
    {
        BeginInteractHold();
    }

    private void OnInteractCanceled(InputAction.CallbackContext _)
    {
        EndInteractHold();
    }

    private void OnQuickSellStarted(InputAction.CallbackContext _)
    {
        BeginQuickSellHold();
    }

    private void OnQuickSellCanceled(InputAction.CallbackContext _)
    {
        EndQuickSellHold();
    }

    private void UpdateHold()
    {
        if (!_holding)
            return;

        if (_holdTarget == null || _holdTarget != Current || !_holdTarget.CanInteract(this))
        {
            CancelHold();
            return;
        }

        _holdTimer += Time.deltaTime;
        if (_holdTimer < GetEffectiveHoldSeconds())
            return;

        Interactable target = _holdTarget;
        CancelHold();
        target.Interact(this);
    }

    private void UpdateQuickSellHold()
    {
        if (!_quickSellHolding)
            return;

        if (_quickSellTarget == null ||
            _quickSellTarget != Current ||
            _quickSellTarget.Current == null ||
            !_quickSellTarget.CanQuickSellInPlace())
        {
            CancelQuickSellHold();
            return;
        }

        _quickSellTimer += Time.deltaTime;
        if (_quickSellTimer < Mathf.Max(0.01f, quickSellHoldSeconds))
            return;

        BrainrotSlot slot = _quickSellTarget;
        CancelQuickSellHold();
        slot.TrySellInPlace();
    }

    private void CancelHold()
    {
        _holding = false;
        _holdTimer = 0f;
        _holdTarget = null;
    }

    private void CancelQuickSellHold()
    {
        _quickSellHolding = false;
        _quickSellTimer = 0f;
        _quickSellTarget = null;
    }

    private void HandleQuickSellFallbackInput()
    {
        if (!useKeyboardFallbackForQuickSell)
            return;

        if (quickSellAction != null && quickSellAction.action != null)
            return;

        if (Keyboard.current == null)
            return;

        if (Keyboard.current.fKey.wasPressedThisFrame)
            BeginQuickSellHold();

        if (Keyboard.current.fKey.wasReleasedThisFrame)
            EndQuickSellHold();
    }

    private void RefreshCurrentInteractable()
    {
        _cleanupBuffer.Clear();

        Interactable best = null;
        float bestDistanceSq = float.MaxValue;
        Vector3 origin = transform.position;

        foreach (var pair in _nearby)
        {
            Interactable interactable = pair.Key;

            if (interactable == null || !interactable.isActiveAndEnabled || pair.Value <= 0)
            {
                _cleanupBuffer.Add(interactable);
                continue;
            }

            float distanceSq = (interactable.transform.position - origin).sqrMagnitude;
            if (distanceSq < bestDistanceSq)
            {
                bestDistanceSq = distanceSq;
                best = interactable;
            }
        }

        for (int i = 0; i < _cleanupBuffer.Count; i++)
        {
            Interactable interactable = _cleanupBuffer[i];
            if (interactable != null)
                _nearby.Remove(interactable);
        }

        if (Current == best)
            return;

        Current = best;

        if (_holding && _holdTarget != Current)
            CancelHold();

        if (_quickSellHolding && _quickSellTarget != Current)
            CancelQuickSellHold();
    }

    private Interactable ExtractInteractable(Collider other)
    {
        if (other == null)
            return null;

        Transform otherTransform = other.transform;
        if (otherTransform == transform || otherTransform.IsChildOf(transform))
            return null;

        return other.GetComponentInParent<Interactable>();
    }

    private void EnsurePhysics()
    {
        SphereCollider sphere = _triggerSphere;
        if (sphere == null)
        {
            sphere = GetComponent<SphereCollider>();
            if (sphere == null)
                sphere = gameObject.AddComponent<SphereCollider>();
        }

        sphere.isTrigger = true;
        sphere.center = triggerCenter;
        _triggerSphere = sphere;
        RefreshTriggerRadiusIfNeeded(true);

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null)
            rb = gameObject.AddComponent<Rigidbody>();

        rb.isKinematic = true;
        rb.useGravity = false;
    }

    private BrainrotCarrier ResolveCarrier()
    {
        BrainrotCarrier direct = GetComponent<BrainrotCarrier>();
        if (direct != null)
            return direct;

        BrainrotCarrier inParent = GetComponentInParent<BrainrotCarrier>();
        if (inParent != null)
            return inParent;

        return GetComponentInChildren<BrainrotCarrier>(true);
    }

    private void TryBindPetInventory()
    {
        PetInventory instance = PetInventory.Instance;
        if (_petInventory == instance)
            return;

        UnbindPetInventory();
        _petInventory = instance;
        if (_petInventory != null)
            _petInventory.Changed += OnPetInventoryChanged;
    }

    private void UnbindPetInventory()
    {
        if (_petInventory == null)
            return;

        _petInventory.Changed -= OnPetInventoryChanged;
        _petInventory = null;
    }

    private void OnPetInventoryChanged()
    {
        RefreshTriggerRadiusIfNeeded(true);
    }

    private void RefreshTriggerRadiusIfNeeded(bool force = false)
    {
        if (_triggerSphere == null)
            _triggerSphere = GetComponent<SphereCollider>();

        if (_triggerSphere == null)
            return;

        float bonus = Mathf.Clamp(PetInventory.CurrentPickupRadiusBonus, 0f, Mathf.Max(0f, maxPetPickupRadiusBonus));
        float targetRadius = Mathf.Max(0.1f, triggerRadius + bonus);
        if (!force && Mathf.Approximately(_appliedTriggerRadius, targetRadius))
            return;

        _triggerSphere.radius = targetRadius;
        _appliedTriggerRadius = targetRadius;
    }

    private float GetEffectiveHoldSeconds()
    {
        float reduction = Mathf.Max(0f, PetInventory.CurrentPickupHoldTimeReduction);
        float minimum = Mathf.Max(0.01f, minPetHoldSeconds);
        return Mathf.Max(minimum, holdSeconds - reduction);
    }
}
