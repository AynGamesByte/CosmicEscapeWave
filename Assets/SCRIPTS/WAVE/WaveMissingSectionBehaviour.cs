using UnityEngine;

public sealed class WaveMissingSectionBehaviour : WaveBehaviour
{
    [SerializeField] private GameObject[] sections;
    [SerializeField] private bool randomizeMissingSection = true;
    [SerializeField] private int fixedMissingSectionIndex = -1;

    private int _hiddenSectionIndex = -1;

    protected override void OnWaveInit(Wave.InitData data)
    {
        SetSectionsActive(true);

        _hiddenSectionIndex = PickHiddenSectionIndex();
        if (sections == null || _hiddenSectionIndex < 0 || _hiddenSectionIndex >= sections.Length)
            return;

        GameObject section = sections[_hiddenSectionIndex];
        if (section != null)
            section.SetActive(false);
    }

    protected override void OnWaveReset()
    {
        SetSectionsActive(true);
        _hiddenSectionIndex = -1;
    }

    private int PickHiddenSectionIndex()
    {
        if (sections == null || sections.Length == 0)
            return -1;

        if (!randomizeMissingSection)
            return Mathf.Clamp(fixedMissingSectionIndex, 0, sections.Length - 1);

        int validCount = 0;
        for (int i = 0; i < sections.Length; i++)
        {
            if (sections[i] != null)
                validCount++;
        }

        if (validCount == 0)
            return -1;

        int pick = Random.Range(0, validCount);
        for (int i = 0; i < sections.Length; i++)
        {
            if (sections[i] == null)
                continue;

            if (pick == 0)
                return i;

            pick--;
        }

        return -1;
    }

    private void SetSectionsActive(bool active)
    {
        if (sections == null)
            return;

        for (int i = 0; i < sections.Length; i++)
        {
            if (sections[i] != null)
                sections[i].SetActive(active);
        }
    }
}
