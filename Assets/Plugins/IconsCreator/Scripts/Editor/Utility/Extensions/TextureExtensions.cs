using UnityEngine;

namespace IconsCreationTool.Editor.Utility.Extensions
{
    public static class TextureExtensions
    {
        public static Texture2D Resize(this Texture2D texture, int targetSize)
        {
            FilterMode filterMode = texture.filterMode;

            RenderTexture temporaryRenderTexture = RenderTexture.GetTemporary(targetSize, targetSize);
            RenderTexture.active = temporaryRenderTexture;

            Graphics.Blit(texture, temporaryRenderTexture);

            Texture2D resizedTexture = new Texture2D(targetSize, targetSize);
            resizedTexture.filterMode = filterMode;

            resizedTexture.ReadPixels(new Rect(0, 0, targetSize, targetSize), 0, 0);
            resizedTexture.Apply();

            RenderTexture.ReleaseTemporary(temporaryRenderTexture);

            return resizedTexture;
        }


        public static void ApplyOutline(this Texture2D texture, Color color, int thickness, int alphaThreshold)
        {
            if (!texture)
            {
                return;
            }

            int width = texture.width;
            int height = texture.height;
            int total = width * height;

            Color32[] source = texture.GetPixels32();
            Color32[] result = new Color32[total];
            System.Array.Copy(source, result, total);

            bool[] opaque = new bool[total];
            byte threshold = (byte)Mathf.Clamp(alphaThreshold, 0, 255);

            for (int i = 0; i < total; i++)
            {
                opaque[i] = source[i].a > threshold;
            }

            Color32 outlineColor = (Color32)color;
            outlineColor.a = 255;

            int radius = Mathf.Max(1, thickness);
            int radiusSquared = radius * radius;

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int current = y * width + x;
                    if (opaque[current])
                    {
                        continue;
                    }

                    bool nearOpaque = false;
                    for (int oy = -radius; oy <= radius && !nearOpaque; oy++)
                    {
                        int ny = y + oy;
                        if (ny < 0 || ny >= height)
                        {
                            continue;
                        }

                        for (int ox = -radius; ox <= radius; ox++)
                        {
                            if ((ox * ox + oy * oy) > radiusSquared)
                            {
                                continue;
                            }

                            int nx = x + ox;
                            if (nx < 0 || nx >= width)
                            {
                                continue;
                            }

                            if (!opaque[ny * width + nx])
                            {
                                continue;
                            }

                            nearOpaque = true;
                            break;
                        }
                    }

                    if (nearOpaque)
                    {
                        result[current] = outlineColor;
                    }
                }
            }

            texture.SetPixels32(result);
            texture.Apply(false, false);
        }
    }
}
