using UnityEngine;

[DisallowMultipleComponent]
public sealed class QuestButtonUI : MonoBehaviour
{
    [SerializeField] private QuestManager questManager;
    [SerializeField] private UIFxSpinPulse attentionFx;

    private void Awake()
    {
        if (questManager == null)
            questManager = QuestManager.Instance != null
                ? QuestManager.Instance
                : SceneObjectLookup.FindSceneObjectIncludingInactive<QuestManager>();

        if (attentionFx == null)
            attentionFx = GetComponent<UIFxSpinPulse>();
    }

    private void OnEnable()
    {
        if (questManager == null)
            questManager = QuestManager.Instance != null
                ? QuestManager.Instance
                : SceneObjectLookup.FindSceneObjectIncludingInactive<QuestManager>();

        if (attentionFx == null)
            attentionFx = GetComponent<UIFxSpinPulse>();

        if (questManager != null)
            questManager.Changed += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        if (questManager != null)
            questManager.Changed -= Refresh;

        RefreshAttentionState(false);
    }

    public void Refresh()
    {
        RefreshAttentionState(questManager != null && questManager.HasAnyClaimableQuest);
    }

    private void RefreshAttentionState(bool hasClaimableQuest)
    {
        if (attentionFx == null)
            return;

        attentionFx.SetPlaying(hasClaimableQuest);
    }
}
