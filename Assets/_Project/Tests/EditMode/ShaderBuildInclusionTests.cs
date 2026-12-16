using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Greenkeeper.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.6 polish: shaders that runtime code only reaches through
    /// Shader.Find are stripped from player builds unless they are in
    /// GraphicsSettings' Always Included Shaders. Guards the listed sync/fade
    /// shaders and scans runtime scripts so a new Shader.Find-only shader
    /// cannot slip in unnoticed.
    /// </summary>
    public class ShaderBuildInclusionTests
    {
        private static HashSet<string> AlwaysIncludedShaderNames()
        {
            Object graphicsSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0];
            var serialized = new SerializedObject(graphicsSettings);
            SerializedProperty list = serialized.FindProperty("m_AlwaysIncludedShaders");
            var names = new HashSet<string>();
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is Shader shader)
                {
                    names.Add(shader.name);
                }
            }
            return names;
        }

        [Test]
        public void SyncAndFadeShaders_AreAlwaysIncluded()
        {
            HashSet<string> included = AlwaysIncludedShaderNames();
            foreach (string name in StadiumSceneBuilder.AlwaysIncludedProjectShaders)
            {
                Assert.IsNotNull(Shader.Find(name), $"Shader '{name}' missing from the project.");
                Assert.IsTrue(included.Contains(name),
                    $"'{name}' is not in Always Included Shaders — run Greenkeeper/Build Stadium Scene.");
            }
        }

        [Test]
        public void EveryShaderFindOnlyShader_ShipsInBuilds()
        {
            HashSet<string> included = AlwaysIncludedShaderNames();
            // "Shader.Find("X")" not used as the fallback of a serialized field ("_field != null ? _field : Shader.Find(...)").
            var find = new Regex("Shader\\.Find\\(\"([^\"]+)\"\\)");
            var fallback = new Regex("!= null \\? _\\w+ : Shader\\.Find");
            string root = Path.Combine(Application.dataPath, "_Project/Scripts");
            var missing = new List<string>();
            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string normalized = file.Replace('\\', '/');
                if (normalized.Contains("/Editor/"))
                {
                    continue; // editor tooling never ships
                }
                foreach (string line in File.ReadAllLines(file))
                {
                    if (fallback.IsMatch(line))
                    {
                        continue;
                    }
                    foreach (Match m in find.Matches(line))
                    {
                        string name = m.Groups[1].Value;
                        if (!included.Contains(name))
                        {
                            missing.Add($"{Path.GetFileName(file)}: {name}");
                        }
                    }
                }
            }
            Assert.IsEmpty(missing, "Shader.Find-only shaders not in Always Included Shaders: " + string.Join(", ", missing));
        }
    }
}
