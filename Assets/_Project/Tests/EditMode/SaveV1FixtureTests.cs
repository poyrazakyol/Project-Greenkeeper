using System.IO;
using Greenkeeper.Core;
using Greenkeeper.EditorTools;
using Greenkeeper.Gameplay;
using Greenkeeper.Pitch;
using NUnit.Framework;
using UnityEditor;

namespace Greenkeeper.Tests
{
    /// <summary>
    /// Two saves written by the format version 1 code (2026-12-28, before M.10d
    /// touched the format; generated state, not a player's file). Every later
    /// build must keep opening them with the same pitch, money and tools. The
    /// files are never regenerated: a failure here means old saves broke.
    /// </summary>
    public class SaveV1FixtureTests
    {
        private const string Folder = "Assets/_Project/Tests/EditMode/";

        private static SaveGame Load(string name)
        {
            var registry = AssetDatabase.LoadAssetAtPath<SaveRegistrySO>(StadiumSceneBuilder.SaveRegistryPath);
            SaveReadResult read = SaveCodec.Load(Path.GetFullPath(Folder + name + ".bytes"), registry.BuildCompatibility(), out SaveGame game);
            Assert.That(read.Ok, Is.True, read.Error.ToString());
            Assert.That(game.SourceVersion, Is.EqualTo(1));
            return game;
        }

        private static uint GridCrc(SaveGame game) => Crc32.Compute(PitchGridSerializer.FieldBytes(game.Cells));

        [Test]
        public void NewCareer_Opens_WithTheSamePitchAndBook()
        {
            SaveGame game = Load("SaveV1_NewCareer");
            Assert.That(GridCrc(game), Is.EqualTo(652265379u));
            Assert.That(game.State.day, Is.EqualTo(1));
            Assert.That(game.State.time01, Is.EqualTo(0.35f));
            Assert.That(game.State.balance, Is.EqualTo(0));
            Assert.That(game.State.mowerId, Is.EqualTo("Tool_PushMower"));
            Assert.That(game.State.mowerHeightStep, Is.EqualTo(3));
            Assert.That(game.State.basketFillL, Is.EqualTo(33f));
            Assert.That(game.State.contractId, Is.EqualTo("Contract_Tier1_Amateur"));
        }

        [Test]
        public void Season_Opens_WithUpgradesLinesAndLog()
        {
            SaveGame game = Load("SaveV1_Season");
            Assert.That(GridCrc(game), Is.EqualTo(227043175u));
            Assert.That(game.State.day, Is.EqualTo(8));
            Assert.That(game.State.balance, Is.EqualTo(750));
            Assert.That(game.State.ownedMask, Is.EqualTo(1));
            Assert.That(game.State.mowerId, Is.EqualTo("Tool_PushMower_Pro"));
            Assert.That(game.State.contractId, Is.EqualTo("Contract_Tier2_ThirdLeague"));
            Assert.That(game.State.season.promotionDay, Is.EqualTo(5));
            Assert.That(game.State.season.matches.Count, Is.EqualTo(3));
            Assert.That(game.Strokes.Count, Is.EqualTo(1));
            Assert.That(game.Strokes[0].Points.Count, Is.EqualTo(60));
            Assert.That(game.Gpu, Is.Not.Null);
        }
    }
}
