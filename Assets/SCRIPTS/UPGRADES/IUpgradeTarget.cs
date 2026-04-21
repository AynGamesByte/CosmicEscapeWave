public interface IUpgradeTarget
{
    int GetLevel();
    void SetLevel(int level);
    void ApplyConfig(UpgradeConfig config);
}
