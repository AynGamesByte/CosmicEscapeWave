using UnityEngine;

public class BillboardToCamera : MonoBehaviour, IWorldUiLateUpdatable
{
    [SerializeField] private bool lockX = false;
    [SerializeField] private bool lockY = false;
    [SerializeField] private bool lockZ = false;

    private void OnEnable()
    {
        WorldUiUpdateSystem.RegisterLate(this);
    }

    private void OnDisable()
    {
        WorldUiUpdateSystem.UnregisterLate(this);
    }

    public void WorldUiLateUpdate(Camera camera)
    {
        if (camera == null)
            return;

        Vector3 dir = transform.position - camera.transform.position;
        if (dir.sqrMagnitude < 0.0001f)
            return;

        Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
        Vector3 e = rot.eulerAngles;

        Vector3 cur = transform.rotation.eulerAngles;
        if (lockX) e.x = cur.x;
        if (lockY) e.y = cur.y;
        if (lockZ) e.z = cur.z;

        transform.rotation = Quaternion.Euler(e);
    }
}
