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
            var count = Math.Min((int)manager->QuestCount, manager->QuestIds.Length);
            var tracked = new List<ushort>();
            for (var i = 0; i < count; i++) tracked.Add(manager->QuestIds[i]);
            var active = tracked.Contains(PhantomCrystal.QuestId);
            var raw = new ushort[PhantomCrystal.Slots];
            for (var i = 0; i < raw.Length; i++) raw[i] = manager->Data16[PhantomCrystal.FirstSlot + i];
            var quests = QuestManager.Instance();
            var accepted = active || (quests != null && quests->IsQuestAccepted((ushort)PhantomCrystal.QuestId));
            var complete = QuestManager.IsQuestComplete((ushort)PhantomCrystal.QuestId);
            return new CrystalState(raw, active) { QuestAccepted = accepted, QuestComplete = complete, Tracked = tracked };
        }
        catch (Exception) { return null; }
    }

    public Vector3? Ground(Vector3 near) => nav.Ground(near);
}
