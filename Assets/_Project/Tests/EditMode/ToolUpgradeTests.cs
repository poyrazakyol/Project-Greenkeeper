using System.Collections.Generic;
using Greenkeeper.EditorTools;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.5b shop upgrades: SetDefinition swaps a tool's stats in place
    /// (basket clippings, cut height and recorded strokes survive), and an
    /// upgrade without its own model keeps the base tool's model
    /// (ToolVisualResolver) — so a liner model arriving next block is not
    /// lost when Liner Pro is bought.
    /// </summary>
    public class ToolUpgradeTests
    {
        private StadiumDefinitionSO _stadium;
        private PitchGrid _grid;
        private readonly List<Object> _created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _stadium = ScriptableObject.CreateInstance<StadiumDefinitionSO>();
            _grid = PitchGrid.CreateCentered(_stadium, Allocator.Persistent);
            var cells = _grid.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                CellState cell = cells[i];
                cell.GrassHeightMm = (half)45f;
                cell.Health = 70;
                cells[i] = cell;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _grid.Dispose();
            foreach (Object o in _created)
            {
                Object.DestroyImmediate(o);
            }
            _created.Clear();
            Object.DestroyImmediate(_stadium);
        }

        private T Create<T>() where T : ScriptableObject
        {
            var so = ScriptableObject.CreateInstance<T>();
            _created.Add(so);
            return so;
        }

        private ToolContext ContextAt(Vector3 p)
        {
            return new ToolContext(p, Vector3.forward, new Ray(p + Vector3.up, Vector3.forward),
                _grid, (StampRequest _) => { });
        }

        [Test]
        public void Mower_SetDefinition_KeepsClippingsAndCutHeight()
        {
            var baseDef = Create<ToolDefinitionSO>();
            baseDef.cutHeightStepsMm = new[] { 10f, 15f, 20f, 25f, 30f };
            baseDef.defaultStepIndex = 3; // 25 mm
            baseDef.basketCapacityL = 50f;
            var mower = new MowerTool(baseDef);
            mower.OnEquip(ContextAt(Vector3.zero));
            mower.OnUseHeld(ContextAt(Vector3.zero), 0.016f);
            mower.OnUseHeld(ContextAt(new Vector3(0f, 0f, 3f)), 0.016f);
            float fillLiters = mower.BasketFill01 * baseDef.basketCapacityL;
            Assert.Greater(fillLiters, 0f, "setup: the sweep should have produced clippings");

            var pro = Create<ToolDefinitionSO>();
            pro.cutHeightStepsMm = new[] { 20f, 25f, 30f, 35f };
            pro.defaultStepIndex = 0;
            pro.basketCapacityL = 80f;
            mower.SetDefinition(pro);

            Assert.AreSame(pro, mower.Definition);
            Assert.AreEqual(25f, mower.CurrentCutHeightMm, "cut height stays at the nearest new step");
            Assert.AreEqual(fillLiters, mower.BasketFill01 * pro.basketCapacityL, 1e-3f, "clippings kept");
        }

        [Test]
        public void Mower_SetDefinition_ClampsBasketToSmallerCapacity()
        {
            var baseDef = Create<ToolDefinitionSO>();
            baseDef.basketCapacityL = 0.01f; // fills at once
            var mower = new MowerTool(baseDef);
            mower.OnEquip(ContextAt(Vector3.zero));
            mower.OnUseHeld(ContextAt(Vector3.zero), 0.016f);
            mower.OnUseHeld(ContextAt(new Vector3(0f, 0f, 3f)), 0.016f);
            Assert.IsTrue(mower.BasketFull);

            var other = Create<ToolDefinitionSO>();
            other.basketCapacityL = 0.005f;
            mower.SetDefinition(other);
            Assert.AreEqual(1f, mower.BasketFill01, 1e-5f);
        }

        [Test]
        public void Liner_SetDefinition_KeepsRecordedStrokes()
        {
            var baseDef = Create<LinerToolDefinitionSO>();
            var liner = new LinerTool(baseDef);
            liner.OnEquip(ContextAt(Vector3.zero));
            liner.OnUseHeld(ContextAt(Vector3.zero), 0.016f);
            liner.OnUseHeld(ContextAt(new Vector3(0f, 0f, 2f)), 0.016f);
            liner.OnUseReleased(ContextAt(new Vector3(0f, 0f, 2f)));
            Assert.AreEqual(1, liner.Strokes.Count);
            int points = liner.Strokes[0].Points.Count;

            var pro = Create<LinerToolDefinitionSO>();
            pro.paintFadeMultiplier = 0.5f;
            liner.SetDefinition(pro);

            Assert.AreSame(pro, liner.LinerDefinition);
            Assert.AreEqual(1, liner.Strokes.Count);
            Assert.AreEqual(points, liner.Strokes[0].Points.Count);
        }

        [Test]
        public void Hose_SetDefinition_ClampsPressureStep()
        {
            var baseDef = Create<HoseToolDefinitionSO>();
            baseDef.pressureStepsLPerSec = new[] { 2f, 5f, 9f };
            baseDef.defaultStepIndex = 2;
            var hose = new HoseTool(baseDef);
            Assert.AreEqual(9f, hose.CurrentFlowLPerSec);

            var pro = Create<HoseToolDefinitionSO>();
            pro.pressureStepsLPerSec = new[] { 3f, 7f, 12f };
            hose.SetDefinition(pro);
            Assert.AreEqual(12f, hose.CurrentFlowLPerSec, "same step, new pressure table");

            var tiny = Create<HoseToolDefinitionSO>();
            tiny.pressureStepsLPerSec = new[] { 4f };
            hose.SetDefinition(tiny);
            Assert.AreEqual(4f, hose.CurrentFlowLPerSec);
        }

        [Test]
        public void SetDefinition_NullIsIgnored()
        {
            var mowerDef = Create<ToolDefinitionSO>();
            var mower = new MowerTool(mowerDef);
            mower.SetDefinition(null);
            Assert.AreSame(mowerDef, mower.Definition);
        }

        [Test]
        public void VisualResolver_UpgradeWithoutModelKeepsBaseModel()
        {
            var baseModel = new GameObject("BaseModel");
            var upgradeModel = new GameObject("UpgradeModel");
            try
            {
                Assert.AreSame(baseModel, ToolVisualResolver.Resolve(null, baseModel));
                Assert.AreSame(upgradeModel, ToolVisualResolver.Resolve(upgradeModel, baseModel));
                Assert.IsNull(ToolVisualResolver.Resolve(null, null), "both empty → placeholder");
            }
            finally
            {
                Object.DestroyImmediate(baseModel);
                Object.DestroyImmediate(upgradeModel);
            }
        }

        [Test]
        public void RealProAssets_ResolveToExpectedModels()
        {
            var liner = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(StadiumSceneBuilder.LinerDefinitionAssetPath);
            var linerPro = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(StadiumSceneBuilder.LinerProDefinitionPath);
            var hose = AssetDatabase.LoadAssetAtPath<HoseToolDefinitionSO>(StadiumSceneBuilder.HoseDefinitionAssetPath);
            var hosePro = AssetDatabase.LoadAssetAtPath<HoseToolDefinitionSO>(StadiumSceneBuilder.HoseProDefinitionPath);
            var mower = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionAssetPath);
            var mowerPro = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(StadiumSceneBuilder.MowerProDefinitionPath);
            Assert.IsNotNull(linerPro, "Pro assets missing — run the scene builder.");

            Assert.IsNull(linerPro.modelPrefab, "Liner Pro brings no model of its own");
            Assert.IsNull(hosePro.modelPrefab, "Hose Pro brings no model of its own");
            Assert.AreSame(liner.modelPrefab, ToolVisualResolver.Resolve(linerPro.modelPrefab, liner.modelPrefab));
            Assert.AreSame(hose.modelPrefab, ToolVisualResolver.Resolve(hosePro.modelPrefab, hose.modelPrefab));

            // Simulate the liner model arriving next block: Pro must keep it.
            var futureLinerModel = new GameObject("FutureLinerModel");
            try
            {
                Assert.AreSame(futureLinerModel, ToolVisualResolver.Resolve(linerPro.modelPrefab, futureLinerModel));
            }
            finally
            {
                Object.DestroyImmediate(futureLinerModel);
            }

            var proPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StadiumSceneBuilder.MowerProPrefabPath);
            Assert.IsNotNull(proPrefab);
            Assert.AreSame(proPrefab, ToolVisualResolver.Resolve(mowerPro.modelPrefab, mower.modelPrefab));
        }

        [Test]
        public void MowerProPrefab_ModelWidenedToMatchCut()
        {
            var mowerPro = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(StadiumSceneBuilder.MowerProDefinitionPath);
            var proPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StadiumSceneBuilder.MowerProPrefabPath);
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StadiumSceneBuilder.MowerPrefabPath);
            Transform proModel = proPrefab.transform.Find("Model");
            Transform baseModel = basePrefab.transform.Find("Model");
            Assert.IsNotNull(proModel);
            Assert.AreEqual(0.8f, mowerPro.mowWidthM, 1e-5f);
            // M.10d: the model follows the wider cut with the worn / clean pair (next part).
            Assert.AreEqual(baseModel.localScale.x * 1.2f, proModel.localScale.x, 1e-4f);
            Assert.AreEqual(baseModel.localScale.y, proModel.localScale.y, 1e-5f);
            Assert.AreEqual(baseModel.localScale.z, proModel.localScale.z, 1e-5f);
        }
    }
}
