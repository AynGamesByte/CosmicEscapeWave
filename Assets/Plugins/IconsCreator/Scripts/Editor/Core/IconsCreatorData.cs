using System.Collections.Generic;
using System.Linq;
using IconsCreationTool.Editor.Utility.Extensions;
using UnityEngine;

namespace IconsCreationTool.Editor.Core
{
    public struct IconsCreatorData
    {
        public int Size { get; }
        public float Padding { get; }
        public string Prefix { get; }
        public string Suffix { get; }
        public IconBackgroundData BackgroundData { get; }
        public GameObject[] Targets { get; }
        public bool RenderShadows { get; }
        public Vector3 RotationEuler { get; }
        public bool UseOutline { get; }
        public Color OutlineColor { get; }
        public int OutlineThickness { get; }
        public int OutlineAlphaThreshold { get; }


        public IconsCreatorData(int size, float padding, string prefix, string suffix,
            IconBackgroundData backgroundData, List<Object> targets, bool renderShadows,
            Vector3 rotationEuler, bool useOutline, Color outlineColor, int outlineThickness, int outlineAlphaThreshold)
        {
            Size = size;
            Padding = padding;
            Prefix = prefix;
            Suffix = suffix;
            BackgroundData = backgroundData;
            Targets = targets.ExtractAllGameObjects().Where(g => g.HasVisibleMesh()).ToArray();
            RenderShadows = renderShadows;
            RotationEuler = rotationEuler;
            UseOutline = useOutline;
            OutlineColor = outlineColor;
            OutlineThickness = outlineThickness;
            OutlineAlphaThreshold = outlineAlphaThreshold;
        }
    }
}
