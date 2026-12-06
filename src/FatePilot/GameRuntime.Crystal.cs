using FatePilot.Core;
using FFXIVClientStructs.FFXIV.Client.Game;
using System.Numerics;

namespace FatePilot;

// 1.8: the Phantom crystal's counters (quest "Final Phantasm") straight from the client's memory.
internal sealed unsafe partial class GameRuntime
{
    // Null when the manager is not available; QuestActive is false when the quest is not accepted.
    // 1.8.2: checked in game, the manager's own quest list (QuestCount) stays empty while the crystal's
    // counters are loaded and right, so the accepted quest (read from the quest list in memory, no
    // native call) is what makes the reading valid. Each side read is guarded on its own: one failing
    // call used to throw away the whole reading.
    public static CrystalState? ReadCrystal()
    {
        QuestCustomTodoManager* manager;
        var raw = new ushort[PhantomCrystal.Slots];
        try
        {
            manager = QuestCustomTodoManager.Instance();
            if (manager == null) return null;
            for (var i = 0; i < raw.Length; i++) raw[i] = manager->Data16[PhantomCrystal.FirstSlot + i];
        }
        catch (Exception) { return null; }
        var tracked = new List<ushort>();
        try
        {
            var count = Math.Min((int)manager->QuestCount, manager->QuestIds.Length);
            for (var i = 0; i < count; i++) tracked.Add(manager->QuestIds[i]);
        }
        catch (Exception) { }
        var accepted = tracked.Contains(PhantomCrystal.QuestId);
        try
        {
            var quests = QuestManager.Instance();
            if (quests != null)
                foreach (var quest in quests->NormalQuests)
                    if (quest.QuestId == PhantomCrystal.QuestId) { accepted = true; break; }
        }
        catch (Exception) { }
        var complete = false;
        if (!accepted)
            try { complete = QuestManager.IsQuestComplete((uint)PhantomCrystal.QuestId + 0x10000); }
            catch (Exception) { }
        return new CrystalState(raw, accepted) { QuestAccepted = accepted, QuestComplete = complete, Tracked = tracked };
    }

    public Vector3? Ground(Vector3 near) => nav.Ground(near);
}
