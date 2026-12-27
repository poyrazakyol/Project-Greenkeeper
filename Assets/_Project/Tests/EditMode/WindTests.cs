using Greenkeeper.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>M.10b wind: right shader and motion on the props, fixed edges on cloth and nets.</summary>
    public class WindTests
    {
        private static Material FindMaterial(string name) =>
            AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets(name + " t:Material")[0]));

        [TestCase("M_Leaf", "_GK_WIND_LEAF")]
        [TestCase("M_FlagOrange", "_GK_WIND_FLAG")]
        [TestCase("M_GoalNet", "_GK_WIND_NET")]
        public void WindMaterials_UseTheWindShader_AndKeepTheLitProperties(string materialName, string keyword)
        {
            Material material = FindMaterial(materialName);
            Assert.That(material.shader.name, Is.EqualTo(StadiumPropBuilder.WindShaderName), "run the scene builder");
            Assert.IsTrue(material.IsKeywordEnabled(keyword));
            Assert.IsTrue(material.HasProperty("_BaseColor"), "tree tints need it");
        }

        [Test]
        public void GoalNet_StaysBlended_AndCastsNoShadow()
        {
            Material net = FindMaterial("M_GoalNet");
            Assert.That(net.renderQueue, Is.EqualTo(3000));
            Assert.That(net.GetFloat("_ZWrite"), Is.EqualTo(0f));
            Assert.IsFalse(net.GetShaderPassEnabled("ShadowCaster"));
            Assert.IsFalse(net.GetShaderPassEnabled("DepthNormals"));
        }

        [TestCase("Greenkeeper/PropWind")]
        [TestCase("Greenkeeper/GrassBlade")]
        [TestCase("Greenkeeper/PitchGround")]
        [TestCase("Greenkeeper/StadiumGround")]
        public void Shaders_CompileWithoutErrors(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            Assert.IsNotNull(shader);
            Assert.IsFalse(ShaderUtil.ShaderHasError(shader), shaderName);
        }

        [Test]
        public void CornerFlag_IsTiedToThePole_AndFreeAtTheTip()
        {
            Mesh mesh = LoadMesh("SM_CornerFlag");
            Vector3[] vertices = mesh.vertices;
            Color32[] colors = mesh.colors32;
            Assert.That(colors.Length, Is.EqualTo(vertices.Length));
            int cloth = 0;
            foreach (int i in mesh.GetTriangles(1))
            {
                float expected = vertices[i].x / 0.42f;
                Assert.That(colors[i].r / 255f, Is.EqualTo(expected).Within(0.01f));
                cloth++;
            }
            Assert.That(cloth, Is.GreaterThan(12), "cloth is cut into strips");
        }

        [Test]
        public void GoalNet_IsPinnedOnTheGround()
        {
            Mesh mesh = LoadMesh("SM_Goal");
            Vector3[] vertices = mesh.vertices;
            Color32[] colors = mesh.colors32;
            float most = 0f;
            foreach (int i in mesh.GetTriangles(1))
            {
                if (vertices[i].y < 0.001f)
                {
                    Assert.That(colors[i].r, Is.EqualTo(0), "net edge on the ground must not slide");
                }
                most = Mathf.Max(most, colors[i].r / 255f);
            }
            Assert.That(most, Is.GreaterThan(0.9f), "the middle hangs free");
        }

        private static Mesh LoadMesh(string name)
        {
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Mesh"))
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid));
                if (mesh != null && mesh.name == name)
                {
                    return mesh;
                }
            }
            Assert.Fail(name + " missing");
            return null;
        }
    }
}
