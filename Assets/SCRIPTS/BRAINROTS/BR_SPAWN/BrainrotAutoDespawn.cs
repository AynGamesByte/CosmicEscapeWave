using System.Collections;
using UnityEngine;

public class BrainrotAutoDespawn : MonoBehaviour
{
    private Coroutine _routine;
    private float _despawnAt = -1f;

    public float RemainingSeconds => _despawnAt < 0f ? 0f : Mathf.Max(0f, _despawnAt - Time.time);

    public void StartTimer(float seconds)
    {
        seconds = Mathf.Max(0.01f, seconds);
        _despawnAt = Time.time + seconds;

        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(Routine(seconds));
    }

    private IEnumerator Routine(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (this) Destroy(gameObject);
    }
}
