using UnityEngine;

[RequireComponent(typeof(Animator))]
public class PlayerAnimatorDriver : MonoBehaviour
{
    [Header("Links")]
    [SerializeField] private Animator animator;
    [SerializeField] private CharacterController characterController;

    [Header("Animator Params")]
    [SerializeField] private string speedParam = "Speed";
    [SerializeField] private string jumpParam = "Jump";

    [Header("Speed")]
    [SerializeField] private float maxMoveSpeed = 24f;
    [SerializeField] private float speedDamp = 0f;
    [SerializeField] private float minMoveSpeedToAnimate = 0.05f;

    [Header("Jump")]
    [SerializeField] private float groundedGrace = 0.05f;

    [Header("Run Animation Speed")]
    [SerializeField] private bool scaleRunAnimationByMoveSpeed = true;
    [SerializeField] private string runStatePath = "Base Layer.RUN";
    [SerializeField] private float runStateBaseSpeed = 0.8f;
    [SerializeField] private float runMoveSpeedMin = 24f;
    [SerializeField] private float runMoveSpeedMax = 274f;
    [SerializeField] private float runAnimSpeedMin = 0.8f;
    [SerializeField] private float runAnimSpeedMax = 3f;

    private float _lastGroundedTime;
    private int _speedHash;
    private int _jumpHash;
    private int _runStatePathHash;
    private bool _hasSpeedParam;
    private bool _hasJumpParam;
    private float _defaultAnimatorSpeed = 1f;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (characterController == null)
            characterController = GetComponentInParent<CharacterController>();

        if (characterController == null)
            Debug.LogWarning("PlayerAnimatorDriver: CharacterController not found in parents.");

        _defaultAnimatorSpeed = animator != null ? animator.speed : 1f;
        CacheParameterHashes();
    }

    private void OnValidate()
    {
        if (string.IsNullOrWhiteSpace(speedParam))
            speedParam = "Speed";
        if (string.IsNullOrWhiteSpace(jumpParam))
            jumpParam = "Jump";
        if (string.IsNullOrWhiteSpace(runStatePath))
            runStatePath = "Base Layer.RUN";

        runStateBaseSpeed = Mathf.Max(0.01f, runStateBaseSpeed);
        runMoveSpeedMin = Mathf.Max(0f, runMoveSpeedMin);
        runMoveSpeedMax = Mathf.Max(runMoveSpeedMin + 0.01f, runMoveSpeedMax);
        runAnimSpeedMin = Mathf.Max(0f, runAnimSpeedMin);
        runAnimSpeedMax = Mathf.Max(runAnimSpeedMin, runAnimSpeedMax);
    }

    private void CacheParameterHashes()
    {
        _speedHash = Animator.StringToHash(speedParam);
        _jumpHash = Animator.StringToHash(jumpParam);
        _runStatePathHash = Animator.StringToHash(runStatePath);
        _hasSpeedParam = HasAnimatorParameter(speedParam, AnimatorControllerParameterType.Float);
        _hasJumpParam = HasAnimatorParameter(jumpParam, AnimatorControllerParameterType.Bool);

        // Backward compatibility for older controllers where bool was named "jump".
        if (!_hasJumpParam && jumpParam == "Jump")
        {
            jumpParam = "jump";
            _jumpHash = Animator.StringToHash(jumpParam);
            _hasJumpParam = HasAnimatorParameter(jumpParam, AnimatorControllerParameterType.Bool);
        }
    }

    private bool HasAnimatorParameter(string name, AnimatorControllerParameterType type)
    {
        if (animator == null || string.IsNullOrEmpty(name)) return false;

        var parameters = animator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].name == name && parameters[i].type == type)
                return true;
        }

        return false;
    }

    private void LateUpdate()
    {
        if (animator == null || characterController == null) return;

        Vector3 v = characterController.velocity;
        float horizontalSpeed = new Vector3(v.x, 0f, v.z).magnitude;
        if (horizontalSpeed < minMoveSpeedToAnimate)
            horizontalSpeed = 0f;

        float speed01 = maxMoveSpeed > 0f ? Mathf.Clamp01(horizontalSpeed / maxMoveSpeed) : 0f;

        if (_hasSpeedParam)
        {
            if (speedDamp > 0f)
                animator.SetFloat(_speedHash, speed01, speedDamp, Time.deltaTime);
            else
                animator.SetFloat(_speedHash, speed01);
        }

        if (characterController.isGrounded)
            _lastGroundedTime = Time.time;

        bool inAir = Time.time - _lastGroundedTime > groundedGrace;

        if (_hasJumpParam)
            animator.SetBool(_jumpHash, inAir);

        UpdateRunAnimationSpeed(horizontalSpeed);
    }

    private void UpdateRunAnimationSpeed(float horizontalSpeed)
    {
        if (animator == null)
            return;

        float targetAnimatorSpeed = _defaultAnimatorSpeed;
        if (scaleRunAnimationByMoveSpeed && IsInRunState())
        {
            float t = Mathf.InverseLerp(runMoveSpeedMin, runMoveSpeedMax, Mathf.Max(0f, horizontalSpeed));
            float targetRunAnimSpeed = Mathf.Lerp(runAnimSpeedMin, runAnimSpeedMax, t);
            targetAnimatorSpeed = targetRunAnimSpeed / Mathf.Max(0.01f, runStateBaseSpeed);
        }

        animator.speed = targetAnimatorSpeed;
    }

    private bool IsInRunState()
    {
        var state = animator.GetCurrentAnimatorStateInfo(0);
        return state.fullPathHash == _runStatePathHash;
    }
}
