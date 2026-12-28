using System.Collections.Generic;
using System.Text;
using Greenkeeper.Core;
using UnityEngine;

namespace Greenkeeper.Gameplay
{
    /// <summary>
    /// Format 1 → 2 (M.10d): adds what weather, events, fuel and sprinklers
    /// need. An old career has no seed; it gets one from its own bytes, so the
    /// same file always opens to the same forecast. Its day goes on calm
    /// (plan day 0 = drawn on load), the tank is full, nothing stands on the
    /// pitch. Pitch, lines, money and tools are not touched.
    /// </summary>
    public sealed class SaveMigrationV1 : ISaveMigration
    {
        public int FromVersion => 1;

        public void Apply(SaveContainer container)
        {
            if (!container.TryGet(SaveCodec.StateId, out byte[] bytes))
            {
                return; // the codec reports the missing section
            }
            var state = JsonUtility.FromJson<SaveStateDto>(Encoding.UTF8.GetString(bytes));
            state.careerSeed = Crc32.Compute(bytes) | 1u;
            state.today = default;
            state.tomorrow = default;
            state.moistureTime01 = state.time01;
            state.fuelSeconds = SaveStateDto.FullTank;
            state.sprinklerId = "";
            state.sprinklers = new List<SavePointDto>();
            state.moleHeaps = new List<SavePointDto>();
            container.Set(SaveCodec.StateId, Encoding.UTF8.GetBytes(JsonUtility.ToJson(state)));
        }
    }
}
