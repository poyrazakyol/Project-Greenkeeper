using System.IO;
using Greenkeeper.Core;
using Greenkeeper.Core.Events;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Tools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.5b data assets: contract chain Tier 1 → Tier 2, the grade multiplier
    /// curve, the shop catalog (one strictly better upgrade per tool), the
    /// Mower Pro visual and the pacing (Mower Pro affordable within three
    /// A-grade matches). Also pins the scene wiring by object name.
    /// </summary>
    public class EconomyAssetTests
    {
        private static ContractSO Tier1 => AssetDatabase.LoadAssetAtPath<ContractSO>(StadiumSceneBuilder.ContractTier1Path);
        private static ContractSO Tier2 => AssetDatabase.LoadAssetAtPath<ContractSO>(StadiumSceneBuilder.ContractTier2Path);
        private static ShopCatalogSO Catalog => AssetDatabase.LoadAssetAtPath<ShopCatalogSO>(StadiumSceneBuilder.ShopCatalogPath);

        [Test]
        public void ContractChain_Tier1PromotesToTier2_Tier2IsTop()
        {
            Assert.IsNotNull(Tier1);
            Assert.IsNotNull(Tier2, "Tier 2 contract missing — run the scene builder.");
            Assert.AreSame(Tier2, Tier1.nextContract);
            Assert.IsNull(Tier2.nextContract);
            Assert.AreEqual(1, Tier1.Tier);
            Assert.AreEqual(2, Tier2.Tier);
            Assert.AreEqual(InspectionGrade.B, Tier1.promotionMinGrade);
            // M.8.5 decision 8 (Poyraz): 3 → 2, so the 13-day season fits two T1 matches.
            Assert.AreEqual(2, Tier1.promotionMatchesRequired);
            Assert.AreNotEqual(Tier1.clubName, Tier2.clubName);
            Assert.Greater(Tier2.baseMatchFee, Tier1.baseMatchFee);
        }

        [Test]
        public void GradeMultipliers_CoverEveryGrade_MonotoneBestToWorst()
        {
            foreach (ContractSO c in new[] { Tier1, Tier2 })
            {
                Assert.AreEqual(6, c.gradeMultipliers.Length, c.name);
                for (int i = 1; i < c.gradeMultipliers.Length; i++)
                {
                    Assert.LessOrEqual(c.gradeMultipliers[i], c.gradeMultipliers[i - 1], $"{c.name} [{i}]");
                }
                Assert.AreEqual(1f, MatchIncome.MultiplierFor(c.gradeMultipliers, InspectionGrade.B), 1e-5f);
                Assert.AreEqual(0f, MatchIncome.MultiplierFor(c.gradeMultipliers, InspectionGrade.F), 1e-5f);
            }
        }

        [Test]
        public void ToInfo_CarriesFeeAndPromotionFlag()
        {
            ContractInfo info = Tier2.ToInfo(10, isPromotion: true);
            Assert.AreEqual(Tier2.baseMatchFee, info.BaseMatchFee);
            Assert.IsTrue(info.IsPromotion);
            Assert.AreEqual(2, info.Tier);
            Assert.AreEqual(10, info.StartDay);
        }

        [Test]
        public void Catalog_OneUpgradePerTool()
        {
            Assert.IsNotNull(Catalog, "Shop catalog missing — run the scene builder.");
            Assert.AreEqual(3, Catalog.Count);
            Assert.IsInstanceOf<ToolDefinitionSO>(Catalog.Get(0).upgrade);
            Assert.IsInstanceOf<LinerToolDefinitionSO>(Catalog.Get(1).upgrade);
            Assert.IsInstanceOf<HoseToolDefinitionSO>(Catalog.Get(2).upgrade);
            for (int i = 0; i < Catalog.Count; i++)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(Catalog.Get(i).displayName));
                Assert.Greater(ShopCatalogSO.PriceOf(Catalog.Get(i).upgrade), 0);
                Assert.AreEqual(1, ShopCatalogSO.UnlockTierOf(Catalog.Get(i).upgrade));
            }
        }

        [Test]
        public void Upgrades_StrictlyBetterThanTheirBase()
        {
            var mower = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionAssetPath);
            var mowerPro = (ToolDefinitionSO)Catalog.Get(0).upgrade;
            Assert.Greater(mowerPro.mowWidthM, mower.mowWidthM);
            Assert.Greater(mowerPro.basketCapacityL, mower.basketCapacityL);
            Assert.Greater(mowerPro.moveSpeedMultiplier, mower.moveSpeedMultiplier);
            CollectionAssert.AreEqual(mower.cutHeightStepsMm, mowerPro.cutHeightStepsMm, "same cut steps");
            // M.8.5 decision 5: mowing pace base ×1.5 / Pro ×1.9 (sprint is locked while mowing).
            Assert.AreEqual(1.5f, mower.moveSpeedMultiplier, 1e-5f);

            var liner = AssetDatabase.LoadAssetAtPath<LinerToolDefinitionSO>(StadiumSceneBuilder.LinerDefinitionAssetPath);
            var linerPro = (LinerToolDefinitionSO)Catalog.Get(1).upgrade;
            Assert.Greater(linerPro.moveSpeedMultiplier, liner.moveSpeedMultiplier);
            Assert.Less(linerPro.paintFadeMultiplier, liner.paintFadeMultiplier);
            Assert.AreEqual(1f, liner.paintFadeMultiplier, 1e-5f);

            var hose = AssetDatabase.LoadAssetAtPath<HoseToolDefinitionSO>(StadiumSceneBuilder.HoseDefinitionAssetPath);
            var hosePro = (HoseToolDefinitionSO)Catalog.Get(2).upgrade;
            Assert.AreEqual(hose.pressureStepsLPerSec.Length, hosePro.pressureStepsLPerSec.Length);
            for (int i = 0; i < hose.pressureStepsLPerSec.Length; i++)
            {
                Assert.Greater(hosePro.pressureStepsLPerSec[i], hose.pressureStepsLPerSec[i], $"step {i}");
            }
            Assert.Greater(hosePro.maxRangeM, hose.maxRangeM);
        }

        [Test]
        public void MowerPro_SameMeshProMaterial()
        {
            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StadiumSceneBuilder.MowerPrefabPath);
            var proPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StadiumSceneBuilder.MowerProPrefabPath);
            var baseMaterial = AssetDatabase.LoadAssetAtPath<Material>(StadiumSceneBuilder.MowerMaterialPath);
            var proMaterial = AssetDatabase.LoadAssetAtPath<Material>(StadiumSceneBuilder.MowerProMaterialPath);
            Assert.IsNotNull(proPrefab);
            Assert.IsNotNull(proMaterial);
            Assert.AreSame(basePrefab, PrefabUtility.GetCorrespondingObjectFromSource(proPrefab), "Pro is a variant of PF_PushMower");

            MeshFilter[] baseMeshes = basePrefab.GetComponentsInChildren<MeshFilter>(true);
            MeshFilter[] proMeshes = proPrefab.GetComponentsInChildren<MeshFilter>(true);
            Assert.AreEqual(baseMeshes.Length, proMeshes.Length);
            for (int i = 0; i < baseMeshes.Length; i++)
            {
                Assert.AreSame(baseMeshes[i].sharedMesh, proMeshes[i].sharedMesh);
            }

            bool usesPro = false;
            foreach (Renderer r in proPrefab.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    Assert.AreNotSame(baseMaterial, m, "no slot keeps the green body material");
                    usesPro |= m == proMaterial;
                }
            }
            Assert.IsTrue(usesPro);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<Texture2D>(StadiumSceneBuilder.MowerProAlbedoPath),
                proMaterial.GetTexture("_BaseMap"));
        }

        [Test]
        public void Recolor_GreenBodyBecomesRed_AccentsAndRubberKept()
        {
            Color32 forestGreen = new Color32(30, 120, 70, 255);
            Color32 orange = new Color32(240, 120, 30, 255);
            Color32 charcoal = new Color32(35, 38, 42, 255);

            Color32 red = MowerProRecolor.GreenToRed(forestGreen);
            Assert.Greater(red.r, red.g * 2, "body turns red");
            Assert.Greater(red.r, red.b * 2);
            Assert.AreEqual(orange, MowerProRecolor.GreenToRed(orange));
            Assert.AreEqual(charcoal, MowerProRecolor.GreenToRed(charcoal));
            Assert.IsTrue(MowerProRecolor.IsBodyGreen(forestGreen));
            Assert.IsFalse(MowerProRecolor.IsBodyGreen(orange));
        }

        [Test]
        public void Pacing_MowerProAffordableWithinThreeAMatches()
        {
            var ledger = new EconomyLedger();
            int price = ShopCatalogSO.PriceOf(Catalog.Get(0).upgrade);
            int matches = 0;
            while (ledger.Balance < price && matches < 10)
            {
                ledger.SettleMatch(InspectionGrade.A, Tier1.baseMatchFee, Tier1.gradeMultipliers,
                    Tier1.promotionMinGrade, Tier1.promotionMatchesRequired, true);
                matches++;
            }
            Assert.LessOrEqual(matches, 3, $"Mower Pro ({price} ₺) needs {matches} A matches");
            Assert.AreEqual(PurchaseResult.Ok, ledger.TryPurchase(0, Catalog.Count, price, 1, Tier1.Tier));
        }

        [Test]
        public void EconomyChannels_Exist()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<EconomyEventChannelSO>(StadiumSceneBuilder.EconomyChannelPath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<IntEventChannelSO>(StadiumSceneBuilder.PurchaseRequestedChannelPath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<ToolUpgradeEventChannelSO>(StadiumSceneBuilder.ToolUpgradedChannelPath));
        }

        [Test]
        public void StadiumScene_HasEconomyObjects()
        {
            string scene = File.ReadAllText(Path.GetFullPath("Assets/_Project/Scenes/Stadium.unity"));
            foreach (string name in new[] { "EconomyController", "UI_Shop", "UI_Hud", "Debug_EconomyHud", "Debug_HudToggle" })
            {
                StringAssert.Contains("m_Name: " + name, scene, name);
            }
        }
    }
}
