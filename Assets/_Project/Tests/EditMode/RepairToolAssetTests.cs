using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using Greenkeeper.Tools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// M.6 data + wiring: the divot fork asset holds sane values (no money,
    /// re-laid turf shorter than the default cut and inside the fresh-tint band, health floor = stadium start
    /// health), the growth profile carries the regrowth/erosion block, and
    /// the Player prefab wires the fork definition and its audio.
    /// </summary>
    public class RepairToolAssetTests
    {
        private static RepairToolDefinitionSO Fork =>
            AssetDatabase.LoadAssetAtPath<RepairToolDefinitionSO>(StadiumSceneBuilder.RepairDefinitionPath);

        [Test]
        public void DivotFork_HasSaneValues()
        {
            RepairToolDefinitionSO fork = Fork;
            Assert.IsNotNull(fork, "Divot fork asset missing — run the scene builder.");
            Assert.That(fork.price, Is.EqualTo(0f), "Repair costs time, not money (M.6).");
            Assert.That(fork.repairRadiusM, Is.InRange(0.3f, 1.2f));
            Assert.That(fork.repairRatePerSec, Is.GreaterThan(0f));
            Assert.That(fork.maxRangeM, Is.InRange(2f, 6f));
            Assert.That(fork.regrowthNights, Is.GreaterThan(0));

            var mower = AssetDatabase.LoadAssetAtPath<ToolDefinitionSO>(StadiumSceneBuilder.MowerDefinitionAssetPath);
            Assert.That(fork.regrowHeightMm, Is.LessThan(mower.cutHeightStepsMm[mower.defaultStepIndex]),
                "Re-laid turf must read shorter than the default cut.");
            var grass = AssetDatabase.LoadAssetAtPath<GrassRenderSettingsSO>("Assets/_Project/Data/GrassRender_Default.asset");
            Assert.That(fork.regrowHeightMm, Is.LessThan(grass.freshTintZeroMm),
                "Re-laid turf must start inside the fresh-tint band so it reads as new turf.");

            var stadium = AssetDatabase.LoadAssetAtPath<StadiumDefinitionSO>("Assets/_Project/Data/Stadium_Default.asset");
            Assert.That(fork.healthFloorOnRepair, Is.EqualTo((int)stadium.initialHealth),
                "Repair heals neglect back to the stadium's starting health.");

            var pokeWav = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/SFX_Fork_Poke.wav");
            Assert.IsNotNull(pokeWav, "SFX_Fork_Poke.wav missing.");
            Assert.AreSame(pokeWav, fork.pokeClip, "The authored poke sound replaces the procedural fallback.");
            Assert.That(pokeWav.length, Is.LessThan(0.23f), "Poke clip is trimmed to ~0.222 s.");
        }

        [Test]
        public void GrowthProfile_HasRegrowthAndErosion()
        {
            var growth = AssetDatabase.LoadAssetAtPath<GrassGrowthProfileSO>(StadiumSceneBuilder.GrowthProfileAssetPath);
            Assert.IsNotNull(growth);
            Assert.That(growth.regrowthGrowthMultiplier, Is.GreaterThan(1f));
            ErosionParams p = growth.ToErosionParams();
            Assert.That(p.MinDamage, Is.InRange(1, 100));
            Assert.That(p.DamagePerNight, Is.GreaterThan(0f));
            Assert.That(p.HealthLossAtFullDamage, Is.GreaterThan(0f));
        }

        [Test]
        public void PlayerPrefab_WiresForkAndAudio()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab");
            Assert.IsNotNull(prefab);
            var tools = prefab.GetComponent<ToolController>();
            Assert.IsNotNull(tools);
            var serialized = new SerializedObject(tools);
            Assert.AreSame(Fork, serialized.FindProperty("_repairDefinition").objectReferenceValue);
            Assert.IsNotNull(prefab.GetComponent<RepairAudio>(), "Divot fork feedback audio missing on the Player.");
            var audioSerialized = new SerializedObject(prefab.GetComponent<RepairAudio>());
            Assert.IsNotNull(audioSerialized.FindProperty("_progressChannel").objectReferenceValue,
                "Fork audio must hear OnRepairProgress for the completion chime.");
            var burst = prefab.GetComponent<RepairBurstFx>();
            Assert.IsNotNull(burst, "Repair burst particles missing on the Player.");
            Assert.IsNotNull(new SerializedObject(burst).FindProperty("_particleMaterial").objectReferenceValue,
                "Burst material must be a referenced asset (ships in builds).");
        }
    }
}
