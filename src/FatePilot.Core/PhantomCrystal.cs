using System.Numerics;

namespace FatePilot.Core;

// 1.8: the Phantom weapon's last step (quest "Final Phantasm", Martial Memories window). In each
// Dawntrail zone the crystal asks for 4 monsters slain and 5 FATEs with the highest rating.
// Everything below comes from the client's sheets: PhantomWeaponExTodoDetails (zone, counter, text),
// ExtendedQuestCounter (where each counter lives), QuestCustomTodo row 71041 (slots 4-10 of
// QuestCustomTodoManager.Data16) and QuestExtendedTodoBnpc (monster base id per counter).
// Spawn spots are map coordinates from the community wiki (consolegameswiki), a hint only: the
// monster itself is recognised in game by its base id.
public enum CrystalTaskKind { Kill, Fate }

public sealed record CrystalTask(int Counter, uint Territory, CrystalTaskKind Kind, string Name = "", uint BaseId = 0,
    uint[]? NameIds = null, float MapX = 0, float MapY = 0)
{
    public int Needed => Kind == CrystalTaskKind.Kill ? 1 : PhantomCrystal.FatesNeeded;
    // World X/Z of the spawn hint (Dawntrail maps: size factor 100, no offset); Y is found on the mesh.
    public Vector3 Spawn => new(MapProjection.FromMapCoordinate(MapX, 100, 0), 0, MapProjection.FromMapCoordinate(MapY, 100, 0));
    // Base id first (the counter's own monster); the name ids cover a variant with another base id.
    public bool Matches(EnemyInfo e) => Kind == CrystalTaskKind.Kill && e.FateId == 0 && (e.BaseId == BaseId || NameIds?.Contains(e.NameId) == true);
}

// The crystal's counters as read from the game: Raw[i] = QuestCustomTodoManager.Data16[4 + i].
// QuestActive: the crystal's counters are loaded (the quest is in the client's progress list).
// 1.8.1: QuestAccepted/QuestComplete/Tracked tell the player why it isn't, when it isn't.
public sealed record CrystalState(IReadOnlyList<ushort> Raw, bool QuestActive)
{
    public bool QuestAccepted { get; init; } = QuestActive;
    public bool QuestComplete { get; init; }
    public IReadOnlyList<ushort> Tracked { get; init; } = [];
}

// 1.8.1: when the crystal's monsters are hunted. 1.8.2: MonstersOnly does no FATE at all and builds
// its own route from the zones whose monsters are missing.
public enum CrystalHuntOrder { FatesFirst, MonstersFirst, MonstersOnly }

public static class PhantomCrystal
{
    public const ushort QuestId = 5505;        // Final Phantasm (Quest 71041 - 0x10000)
    public const int FirstSlot = 4, Slots = 7, FatesNeeded = 5;

    public static readonly IReadOnlyList<uint> Zones = [1187, 1188, 1189, 1190, 1191, 1192];

    private static CrystalTask Kill(int counter, uint zone, string name, uint baseId, uint[] nameIds, float x, float y) =>
        new(counter, zone, CrystalTaskKind.Kill, name, baseId, nameIds, x, y);

    public static readonly IReadOnlyList<CrystalTask> Tasks =
    [
        Kill(40, 1187, "Turali ratel", 17475, [13089], 31.6f, 15.2f),
        Kill(41, 1187, "megamaguey", 17466, [13080], 18.0f, 12.7f),
        Kill(42, 1187, "longjaw", 17482, [13096], 24.2f, 21.6f),
        Kill(43, 1187, "Chirwagur engraver", 17525, [12916, 13099], 23.0f, 33.4f),
        new(64, 1187, CrystalTaskKind.Fate),
        Kill(44, 1188, "uolon", 17230, [12931], 16.2f, 9.0f),
        Kill(45, 1188, "ocelot", 17239, [12941], 32.7f, 14.5f),
        Kill(46, 1188, "paper wasp", 17245, [12949], 36.3f, 35.8f),
        Kill(47, 1188, "lesser apollyon", 17227, [12943], 11.5f, 22.9f),
        new(65, 1188, CrystalTaskKind.Fate),
        Kill(48, 1189, "vawtsaral br'aax", 17255, [12956], 13.0f, 10.0f),
        Kill(49, 1189, "t'ohsoq", 17259, [12960], 35.2f, 13.8f),
        Kill(50, 1189, "branchbearer", 17251, [12964], 17.2f, 25.2f),
        Kill(51, 1189, "blue leafkin", 17254, [12966], 7.1f, 25.4f),
        new(66, 1189, CrystalTaskKind.Fate),
        Kill(52, 1190, "tumbleclaw", 17269, [12972], 30.6f, 34.5f),
        Kill(53, 1190, "ceratoraptor", 17272, [12989, 13590], 28.1f, 13.3f),
        Kill(54, 1190, "rroneek", 17275, [12991, 13548, 13588], 21.8f, 10.2f),
        Kill(55, 1190, "nopalitender", 17270, [12973], 23.6f, 34.2f),
        new(67, 1190, CrystalTaskKind.Fate),
        Kill(56, 1191, "cauahealoa", 17500, [13116], 27.9f, 27.6f),
        Kill(57, 1191, "katobleps", 17497, [13113], 34.5f, 11.9f),
        Kill(58, 1191, "gomphotherium", 17488, [13104], 15.1f, 15.0f),
        Kill(59, 1191, "woolback", 17494, [13110], 14.9f, 33.3f),
        new(68, 1191, CrystalTaskKind.Fate),
        Kill(60, 1192, "acrocat", 17505, [13121], 31.4f, 35.2f),
        Kill(61, 1192, "matchlock scorpion", 17513, [13129], 26.9f, 4.7f),
        Kill(62, 1192, "everlasting yew", 17520, [13136], 18.6f, 24.2f),
        Kill(63, 1192, "fluid soul", 17508, [13124], 10.2f, 36.3f),
        new(69, 1192, CrystalTaskKind.Fate),
    ];

    public static IEnumerable<CrystalTask> In(uint territory) => Tasks.Where(t => t.Territory == territory);

    // Kill counters (5-63) are single bits, 16 per slot. The FATE counters (64-69) share a slot two
    // by two, one byte each (max 0x0505); the first zone of each pair is read from the low byte.
    public static int Progress(CrystalTask task, IReadOnlyList<ushort> raw)
    {
        if (raw.Count < Slots) return 0;
        if (task.Kind == CrystalTaskKind.Kill)
        {
            var bit = task.Counter - 5;
            return (raw[bit / 16] >> (bit % 16)) & 1;
        }
        var index = task.Counter - 64;
        var value = raw[4 + index / 2];
        return Math.Min(FatesNeeded, index % 2 == 0 ? value & 0xFF : value >> 8);
    }

    public static bool Done(CrystalTask task, IReadOnlyList<ushort> raw) => Progress(task, raw) >= task.Needed;

    // A zone is done when its FATEs are done and, if monsters are hunted, its monsters too.
    public static bool ZoneDone(uint territory, IReadOnlyList<ushort> raw, bool hunt) =>
        In(territory).Where(t => hunt || t.Kind == CrystalTaskKind.Fate).All(t => Done(t, raw));

    public static bool ZoneOpen(uint territory, IReadOnlyList<ushort> raw) => In(territory).Any(t => !Done(t, raw));

    public static bool MonstersLeft(uint territory, IReadOnlyList<ushort> raw) =>
        In(territory).Any(t => t.Kind == CrystalTaskKind.Kill && !Done(t, raw));

    // 1.8.2: the route of the "monsters only" hunt: one unlocked aetheryte per zone with a monster
    // missing, in the crystal's zone order.
    public static List<Destination> HuntRoute(IReadOnlyList<ushort> raw, IEnumerable<Destination> unlocked)
    {
        var all = unlocked.ToList();
        return Zones.Where(z => MonstersLeft(z, raw))
            .Select(z => all.FirstOrDefault(d => d.TerritoryId == z))
            .OfType<Destination>().ToList();
    }
}
