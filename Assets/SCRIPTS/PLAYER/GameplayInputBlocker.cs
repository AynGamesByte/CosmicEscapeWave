using UnityEngine;
using YG;

public static class GameplayInputBlocker
{
    public static bool IsBlocked
    {
        get
        {
            if (Time.timeScale <= 0f)
                return true;

            try
            {
                return YG2.isPauseGame;
            }
            catch
            {
                return false;
            }
        }
    }
}
