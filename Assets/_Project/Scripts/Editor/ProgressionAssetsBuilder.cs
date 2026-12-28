using System.Linq;
using Greenkeeper.Gameplay;
using Greenkeeper.Tools;
using UnityEditor;
using UnityEngine;
using Offer = Greenkeeper.Gameplay.ShopCatalogSO.Offer;

namespace Greenkeeper.EditorTools
{
    /// <summary>
    /// M.10d data: weather and event profiles, the second equipment steps and
    /// the nine shop offers. Create-if-missing: once an asset exists it is the
    /// authority and is tuned by hand (Docs/BALANCE.md has the reasons).
    /// Offers 0–2 keep their places, old saves name them by index.
    /// </summary>
    public static class ProgressionAssetsBuilder
    {
        private const string Data = "Assets/_Project/Data/";
        public const string WeatherPath = Data + "Weather_Default.asset";
        public const string EventsPath = Data + "DayEvents_Default.asset";
        public const string StadiumMowerPath = Data + "Tool_StadiumMower.asset";
        public const string LaserLinerPath = Data + "Tool_LaserLiner.asset";
        public const string RainGunPath = Data + "Tool_RainGun.asset";
        public const string WideForkPath = Data + "Tool_WideFork.asset";
        public const string SprinklerPairPath = Data + "Sprinkler_Pair.asset";
        public const string SprinklerFourPath = Data + "Sprinkler_Four.asset";
        public const string FuelPath = Data + "Fuel_Default.asset";
        public const int OfferCount = 9;

        [MenuItem("Greenkeeper/Data/Create Missing M.10d Assets")]
        public static void Ensure()
        {
            Create<WeatherProfileSO>(WeatherPath, null, _ => { });
            Create<DayEventProfileSO>(EventsPath, null, _ => { });

            Create(StadiumMowerPath, StadiumSceneBuilder.MowerProDefinitionPath, (ToolDefinitionSO m) =>
            {
                m.toolName = "Stadium Reel Mower";
                m.mowWidthM = 1.2f;
                m.basketCapacityL = 160f;
                m.moveSpeedMultiplier = 1.8f;
                m.modelPrefab = null; // SM_Mower_Stadium (M.10e)
                m.unlockTier = 2;
                m.price = 3200f;
            });
            Create(LaserLinerPath, StadiumSceneBuilder.LinerProDefinitionPath, (LinerToolDefinitionSO l) =>
            {
                l.toolName = "Laser Liner";
                l.snapToGuideM = 0.1f;
                l.guidanceStrength01 = 1f;
                l.moveSpeedMultiplier = 1.7f;
                l.unlockTier = 2;
                l.price = 1500f;
            });
            Create(RainGunPath, StadiumSceneBuilder.HoseProDefinitionPath, (HoseToolDefinitionSO h) =>
            {
                h.toolName = "Rain Gun";
                h.coneRadiusM = 3.5f;
                h.maxRangeM = 14f;
                h.unlockTier = 2;
                h.price = 1400f;
            });
            Create(WideForkPath, StadiumSceneBuilder.RepairDefinitionPath, (RepairToolDefinitionSO f) =>
            {
                f.toolName = "Wide Fork";
                f.repairRadiusM = 1.6f;
                f.repairRatePerSec = 360f;
                f.maxRangeM = 4.5f;
                f.drainRadiusM = 2.6f;
                f.unlockTier = 1;
                f.price = 400f;
            });
            Create<SprinklerDefinitionSO>(SprinklerPairPath, null, s =>
            {
                s.count = 2;
                s.unlockTier = 1;
                s.price = 800f;
            });
            Create(SprinklerFourPath, SprinklerPairPath, (SprinklerDefinitionSO s) =>
            {
                s.count = 4;
                s.unlockTier = 2;
                s.price = 1200f;
            });

            // The three tanks side by side: 90 / 130 / 300 s of cutting (Docs/BALANCE.md).
            Create(FuelPath, null, (FuelTanksSO f) => f.tanks = new[]
            {
                Tank(StadiumSceneBuilder.MowerDefinitionAssetPath, 90f),
                Tank(StadiumSceneBuilder.MowerProDefinitionPath, 130f),
                Tank(StadiumMowerPath, 300f)
            });

            EnsureOffers();
            AssetDatabase.SaveAssets();
        }

        private static FuelTanksSO.Tank Tank(string mowerPath, float seconds) => new FuelTanksSO.Tank
        {
            mower = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(mowerPath), seconds = seconds
        };

        /// <summary>Appends the offers the catalog does not have yet.</summary>
        private static void EnsureOffers()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ShopCatalogSO>(StadiumSceneBuilder.ShopCatalogPath);
            if (catalog.Count >= OfferCount)
            {
                return;
            }
            var offers = catalog.offers.Take(3).ToList();
            offers.Add(Make("Geniş Çatal", "Tek batırışta 0,9 yerine 1,6 m onarır, su birikintisini de daha geniş boşaltır.", WideForkPath, -1));
            offers.Add(Make("Fıskiye (2 adet)", "Yere koy, çevresini kendi sular. Toplamayı unutma: fazla kalırsa orayı su basar.", SprinklerPairPath, -1));
            offers.Add(Make("Silindirli Stadyum Makinesi", "1,20 m şerit, en net desen, büyük sepet ve depo.", StadiumMowerPath, 0));
            offers.Add(Make("Lazerli Çizgi Arabası", "Çizgiye 10 cm yaklaşınca kendi hizalanır, daha hızlı sürülür.", LaserLinerPath, 1));
            offers.Add(Make("Yağmurlama Tabancası", "3,5 m yarıçaplı sulama, 14 m menzil.", RainGunPath, 2));
            offers.Add(Make("Fıskiye (2 adet daha)", "Toplam dört fıskiye: sahanın yarısı kendi kendine sulanır.", SprinklerFourPath, 4));
            catalog.offers = offers.ToArray();
            EditorUtility.SetDirty(catalog);
        }

        private static Offer Make(string name, string description, string path, int requires) => new Offer
        {
            displayName = name,
            description = description,
            upgrade = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path),
            requiresOffer = requires
        };

        private static void Create<T>(string path, string templatePath, System.Action<T> setUp) where T : ScriptableObject
        {
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
            {
                return;
            }
            T asset = templatePath != null
                ? Object.Instantiate(AssetDatabase.LoadAssetAtPath<T>(templatePath))
                : ScriptableObject.CreateInstance<T>();
            setUp(asset);
            AssetDatabase.CreateAsset(asset, path);
        }
    }
}
