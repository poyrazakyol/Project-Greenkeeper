using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.10c: the SSAO switch must survive shader stripping. URP drops the
    /// variants without SSAO when every listed renderer has the feature, and
    /// the pitch then renders black in the build (never in the editor).
    /// </summary>
    public class BuildVariantTests
    {
        [Test]
        public void PipelineAsset_ListsRenderersWithAndWithoutAmbientOcclusion()
        {
            var pipeline = new SerializedObject(
                AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Settings/PC_RPAsset.asset"));
            SerializedProperty renderers = pipeline.FindProperty("m_RendererDataList");
            var featureCounts = new List<int>();
            for (int i = 0; i < renderers.arraySize; i++)
            {
                Object data = renderers.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.IsNotNull(data, $"Renderer {i} is missing.");
                featureCounts.Add(new SerializedObject(data).FindProperty("m_RendererFeatures").arraySize);
            }

            Assert.AreEqual(0, pipeline.FindProperty("m_DefaultRendererIndex").intValue);
            Assert.AreEqual(new[] { 1, 0 }, featureCounts, "Default renderer with SSAO, second one without.");
        }
    }
}
