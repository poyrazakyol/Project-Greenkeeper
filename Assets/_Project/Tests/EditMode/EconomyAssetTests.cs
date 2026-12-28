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
        public void Catalog_NineOffers_FirstThreeKeepTheirPlaces()
        {
            // Old saves name offers by index (EconomyLedger.OwnedMask).
            Assert.IsNotNull(Catalog, "Shop catalog missing — run the scene builder.");
            Assert.AreEqual(ProgressionAssetsBuilder.OfferCount, Catalog.Count);
            Assert.IsInstanceOf<ToolDefinitionSO>(Catalog.Get(0).upgrade);
            Assert.IsInstanceOf<LinerToolDefinitionSO>(Catalog.Get(1).upgrade);
            Assert.IsInstanceOf<HoseToolDefinitionSO>(Catalog.Get(2).upgrade);
            for (int i = 0; i < Catalog.Count; i++)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(Catalog.Get(i).displayName));
                Assert.Greater(ShopCatalogSO.PriceOf(Catalog.Get(i).upgrade), 0);
                Assert.That(ShopCatalogSO.UnlockTierOf(Catalog.Get(i).upgrade), Is.InRange(1, 2));
                Assert.AreEqual(i < 5 ? 1 : 2, ShopCatalogSO.UnlockTierOf(Catalog.Get(i).upgrade), $"offer {i}");
            }
        }

        [Test]
        public void Catalog_UpperSteps_NeedTheOneBefore_OfTheSameKind()
        {
            CollectionAssert.AreEqual(new[] { -1, -1, -1, -1, -1, 0, 1, 2, 4 },
                System.Array.ConvertAll(Catalog.offers, o => o.requiresOffer));
            for (int i = 0; i < Catalog.Count; i++)
            {
                int before = Catalog.Get(i).requiresOffer;
                if (before >= 0)
                {
                    Assert.AreEqual(Catalog.Get(before).upgrade.GetType(), Catalog.Get(i).upgrade.GetType());
                    Assert.Greater(ShopCatalogSO.UnlockTierOf(Catalog.Get(i).upgrade), ShopCatalogSO.UnlockTierOf(Catalog.Get(before).upgrade));
                }
            }
        }

        /// <summary>Poyraz: no "only 15 % faster" upgrades; every step covers visibly more ground or does something new.</summary>
        [Test]
        public void EveryStep_IsSeenOnThePitch()
        {
            var mower = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionAssetPath);
            var wide = (ToolDefinitionSO)Catalog.Get(0).upgrade;
            var stadium = (ToolDefinitionSO)Catalog.Get(5).upgrade;
            Assert.GreaterOrEqual(wide.mowWidthM, mower.mowWidthM * 1.4f);
            Assert.GreaterOrEqual(stadium.mowWidthM, wide.mowWidthM * 1.4f);
            var fuel = AssetDatabase.LoadAssetAtPath<FuelTanksSO>(ProgressionAssetsBuilder.FuelPath);
            Assert.Greater(fuel.SecondsFor(mower), fuel.warningSeconds, "the first warning comes while there is time to walk");
            Assert.Greater(fuel.SecondsFor(wide), fuel.SecondsFor(mower));
            Assert.Greater(fuel.SecondsFor(stadium), fuel.SecondsFor(wide));

            var hose = AssetDatabase.LoadAssetAtPath<HoseToolDefinitionSO>(StadiumSceneBuilder.HoseDefinitionAssetPath);
            var hosePro = (HoseToolDefinitionSO)Catalog.Get(2).upgrade;
            var rainGun = (HoseToolDefinitionSO)Catalog.Get(7).upgrade;
            Assert.GreaterOrEqual(hosePro.coneRadiusM, hose.coneRadiusM * 1.25f);
            Assert.GreaterOrEqual(rainGun.coneRadiusM, hosePro.coneRadiusM * 1.25f);

            var fork = AssetDatabase.LoadAssetAtPath<RepairToolDefinitionSO>(StadiumSceneBuilder.RepairDefinitionPath);
            Assert.GreaterOrEqual(((RepairToolDefinitionSO)Catalog.Get(3).upgrade).repairRadiusM, fork.repairRadiusM * 1.4f);
            Assert.Greater(((LinerToolDefinitionSO)Catalog.Get(6).upgrade).snapToGuideM, 0f, "the laser liner steers");
            Assert.Greater(((SprinklerDefinitionSO)Catalog.Get(8).upgrade).count, ((SprinklerDefinitionSO)Catalog.Get(4).upgrade).count);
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
