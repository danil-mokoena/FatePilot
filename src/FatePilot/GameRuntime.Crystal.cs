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
    private const int Data16Offset = 0x12;

    public static CrystalState? ReadCrystal()
    {
        QuestCustomTodoManager* manager;
        var raw = new ushort[PhantomCrystal.Slots];
        try
        {
            manager = QuestCustomTodoManager.Instance();
            if (manager == null) return null;
            // 1.8.3: ClientStructs declares Data16 with 10 entries, but the crystal uses 11 (slots 4-10;
            // checked in game memory: slot 10 holds the last FATE pair, right before Flags at 0x28).
            // Indexing the Span threw on slot 10 and the whole reading was lost, so read the
            // ushorts straight from Data16's offset.
            var data16 = (ushort*)((byte*)manager + Data16Offset);
            for (var i = 0; i < raw.Length; i++) raw[i] = data16[PhantomCrystal.FirstSlot + i];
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
        // Counters already filled in can only come from an accepted crystal.
        if (raw.Any(v => v != 0)) accepted = true;
        var complete = false;
        if (!accepted)
            try { complete = QuestManager.IsQuestComplete((uint)PhantomCrystal.QuestId + 0x10000); }
            catch (Exception) { }
        return new CrystalState(raw, accepted) { QuestAccepted = accepted, QuestComplete = complete, Tracked = tracked };
    }

    public Vector3? Ground(Vector3 near) => nav.Ground(near);
}
