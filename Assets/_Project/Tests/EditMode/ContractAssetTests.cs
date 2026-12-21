using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using NUnit.Framework;
using UnityEditor;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.5a data assets exist and are wired: the Tier 1 contract points at the
    /// Tier 1 league and the default calendar (every 3 days, first on day 3);
    /// the damage profile carries TDD §7's zone densities.
    /// </summary>
    public class ContractAssetTests
    {
        [Test]
        public void Tier1Contract_IsWiredToTier1LeagueAndCalendar()
        {
            var contract = AssetDatabase.LoadAssetAtPath<ContractSO>(StadiumSceneBuilder.ContractTier1Path);
            Assert.IsNotNull(contract, "Contract asset missing — run the scene builder.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(contract.clubName));
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<LeagueStandardSO>(StadiumSceneBuilder.LeagueTier1Path),
                contract.league);
            Assert.AreEqual(AssetDatabase.LoadAssetAtPath<SeasonCalendarSO>(StadiumSceneBuilder.SeasonCalendarPath),
                contract.calendar);
            Assert.AreEqual(1, contract.league.tier);
        }

        [Test]
        public void DefaultCalendar_FirstMatchOnDay2_ThenEveryThirdDay()
        {
            // M.8.5 item 4: firstMatchOffsetDays 2 → 1 (first match on day 2, was day 3).
            var contract = AssetDatabase.LoadAssetAtPath<ContractSO>(StadiumSceneBuilder.ContractTier1Path);
            ContractInfo info = contract.ToInfo(1);
            Assert.AreEqual(2, MatchCalendar.FirstMatchDay(info));
            Assert.AreEqual(3, info.MatchIntervalDays);
            Assert.AreEqual(contract.league.leagueName, info.LeagueName);
            Assert.AreEqual(1, info.Tier);
        }

        [Test]
        public void DamageProfile_ZoneDensitiesFollowTdd7()
        {
            var profile = AssetDatabase.LoadAssetAtPath<MatchDamageProfileSO>(StadiumSceneBuilder.MatchDamageProfilePath);
            Assert.IsNotNull(profile);
            Assert.AreEqual(1.0f, profile.goalMouthDensity, 1e-4f);
            Assert.AreEqual(0.8f, profile.corridorDensity, 1e-4f);
            Assert.AreEqual(0.5f, profile.wingDensity, 1e-4f);
            Assert.AreEqual(0.3f, profile.cornerDensity, 1e-4f);
        }

        [Test]
        public void ContractAndMatchChannels_Exist()
        {
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Core.Events.ContractEventChannelSO>(StadiumSceneBuilder.ContractOfferedChannelPath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Core.Events.ContractEventChannelSO>(StadiumSceneBuilder.ContractAcceptedChannelPath));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Core.Events.MatchFinishedEventChannelSO>(StadiumSceneBuilder.MatchFinishedChannelPath));
        }
    }
}
