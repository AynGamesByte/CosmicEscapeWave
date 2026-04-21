using UnityEngine;

public static class SceneObjectLookup
{
    public static T FindSceneObjectIncludingInactive<T>() where T : Object
    {
        T[] all = Resources.FindObjectsOfTypeAll<T>();
        for (int i = 0; i < all.Length; i++)
        {
            T candidate = all[i];
            if (candidate == null)
                continue;

            if (candidate is Component component)
            {
                if (component.gameObject.scene.rootCount == 0)
                    continue;

                return candidate;
            }

            if (candidate is GameObject gameObject)
            {
                if (gameObject.scene.rootCount == 0)
                    continue;

                return candidate;
            }
        }

        return null;
    }
}
