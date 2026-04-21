using UnityEngine;

public sealed class BrainrotPooledVisualState : MonoBehaviour
{
    private Renderer[] _renderers;
    private ParticleSystem[] _particleSystems;
    private MaterialPropertyBlock _clearBlock;

    public void Restore()
    {
        EnsureCache();
        _clearBlock ??= new MaterialPropertyBlock();
        _clearBlock.Clear();

        for (int i = 0; i < _renderers.Length; i++)
        {
            Renderer renderer = _renderers[i];
            if (renderer == null)
                continue;

            renderer.enabled = true;
            renderer.SetPropertyBlock(_clearBlock);
        }

        for (int i = 0; i < _particleSystems.Length; i++)
        {
            ParticleSystem ps = _particleSystems[i];
            if (ps == null)
                continue;

            ps.Clear(true);
            ps.Play(true);
        }
    }

    private void EnsureCache()
    {
        if (_renderers == null)
            _renderers = GetComponentsInChildren<Renderer>(true);

        if (_particleSystems == null)
            _particleSystems = GetComponentsInChildren<ParticleSystem>(true);
    }
}
