using UnityEngine;

public class ObbyBlockyAnimManual : MonoBehaviour
{
    [Header("Assign bones here (rig_* transforms)")]
    public Transform body;   // ObbyGame_Char_M_rig_body (или что-то похожее)
    public Transform head;   // optional
    public Transform armL;   // например ...rig_arm_l_2
    public Transform armR;   // ...rig_arm_r_2
    public Transform legL;   // ...rig_leg_l_2
    public Transform legR;   // ...rig_leg_r_2

    [Header("State")]
    public float speed = 0f;     // можешь в Play менять руками для теста
    public bool grounded = true;

    [Header("Tuning")]
    public float maxSpeed = 6f;
    public float walkSwingDeg = 26f;
    public float runSwingDeg = 38f;
    public float walkFreq = 6f;
    public float runFreq = 9f;
    public float bodyBobWalk = 0.02f;
    public float bodyBobRun = 0.04f;

    Quaternion _body0, _head0, _armL0, _armR0, _legL0, _legR0;
    Vector3 _bodyPos0;
    float _seed;

    void Awake()
    {
        _seed = Random.value * 1000f;

        if (body) { _body0 = body.localRotation; _bodyPos0 = body.localPosition; }
        if (head) _head0 = head.localRotation;
        if (armL) _armL0 = armL.localRotation;
        if (armR) _armR0 = armR.localRotation;
        if (legL) _legL0 = legL.localRotation;
        if (legR) _legR0 = legR.localRotation;
    }

    void LateUpdate()
    {
        // Нормализуем скорость 0..1
        float k = (maxSpeed <= 0.01f) ? 0f : Mathf.Clamp01(speed / maxSpeed);
        bool moving = k > 0.05f;

        // Плавно от walk к run
        float runK = Mathf.Clamp01((k - 0.5f) / 0.5f);
        float swing = Mathf.Lerp(walkSwingDeg, runSwingDeg, runK);
        float freq = Mathf.Lerp(walkFreq, runFreq, runK);

        float t = Time.time + _seed;
        float s = Mathf.Sin(t * freq);

        if (!moving)
        {
            // Idle: лёгкое покачивание
            float idle = Mathf.Sin(t * 1.2f) * 6f;
            Apply(armL, _armL0, idle, 0, 0);
            Apply(armR, _armR0, -idle, 0, 0);
            Apply(legL, _legL0, 0, 0, 0);
            Apply(legR, _legR0, 0, 0, 0);

            if (body)
            {
                body.localPosition = _bodyPos0 + Vector3.up * (0.01f * Mathf.Abs(idle / 6f));
                body.localRotation = _body0;
            }
            if (head) head.localRotation = _head0;
            return;
        }

        float armPitch = swing * s;
        float legPitch = swing * -s;

        // “воздух” поза
        if (!grounded)
        {
            armPitch = Mathf.Lerp(armPitch, -25f, 0.8f);
            legPitch = Mathf.Lerp(legPitch, 10f, 0.8f);
        }

        Apply(armL, _armL0, armPitch, 0, 0);
        Apply(armR, _armR0, -armPitch, 0, 0);
        Apply(legL, _legL0, legPitch, 0, 0);
        Apply(legR, _legR0, -legPitch, 0, 0);

        if (body)
        {
            float bobAmp = Mathf.Lerp(bodyBobWalk, bodyBobRun, runK) * k;
            body.localPosition = _bodyPos0 + Vector3.up * (bobAmp * Mathf.Abs(s));
            body.localRotation = _body0;
        }

        if (head) head.localRotation = _head0;
    }

    void Apply(Transform bone, Quaternion baseRot, float x, float y, float z)
    {
        if (!bone) return;
        bone.localRotation = baseRot * Quaternion.Euler(x, y, z);
    }

    // удобно дергать снаружи
    public void SetSpeed(float v) => speed = v;
    public void SetGrounded(bool g) => grounded = g;
}
