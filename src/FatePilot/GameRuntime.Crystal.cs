using FatePilot.Core;
using FFXIVClientStructs.FFXIV.Client.Game;
using System.Numerics;

namespace FatePilot;

// 1.8: the Phantom crystal's counters (quest "Final Phantasm") straight from the client's memory.
internal sealed unsafe partial class GameRuntime
{
    // Null when the manager is not available; QuestActive is false when the quest is not in it.
    public static CrystalState? ReadCrystal()
    {
        try
        {
            var manager = QuestCustomTodoManager.Instance();
            if (manager == null) return null;
            var active = false;
            var count = Math.Min((int)manager->QuestCount, manager->QuestIds.Length);
            for (var i = 0; i < count; i++) if (manager->QuestIds[i] == PhantomCrystal.QuestId) active = true;
            var raw = new ushort[PhantomCrystal.Slots];
            for (var i = 0; i < raw.Length; i++) raw[i] = manager->Data16[PhantomCrystal.FirstSlot + i];
            return new CrystalState(raw, active);
        }
        catch (Exception) { return null; }
    }

    public Vector3? Ground(Vector3 near) => nav.Ground(near);
}
