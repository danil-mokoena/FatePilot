namespace FatePilot.Core;

// 1.7: relic steps whose items drop from FATEs in a specific zone. Item and territory ids checked
// against the game data (XIVAPI); zones and quantities from the community wiki (consolegameswiki).
public sealed record RelicItem(uint ItemId, uint Territory, int Needed);
public sealed record RelicStep(string Id, string Expansion, string Relic, string Quest, string Requirement, IReadOnlyList<RelicItem> Items);

public static class RelicCatalog
{
    public static readonly IReadOnlyList<RelicStep> Steps =
    [
        new("zodiac-atma", "A Realm Reborn", "Zodiac", "Up in Arms",
            "Equipe uma arma Zenith. Cada FATE concluído na zona tem 20% de chance de dar a Atma.",
            [
                new(7858, 180, 1),  // Atma of the Lion — Outer La Noscea
                new(7853, 139, 1),  // Atma of the Water-bearer — Upper La Noscea
                new(7856, 134, 1),  // Atma of the Ram — Middle La Noscea
                new(7862, 138, 1),  // Atma of the Crab — Western La Noscea
                new(7859, 135, 1),  // Atma of the Fish — Lower La Noscea
                new(7855, 145, 1),  // Atma of the Bull — Eastern Thanalan
                new(7861, 141, 1),  // Atma of the Scales — Central Thanalan
                new(7857, 140, 1),  // Atma of the Twins — Western Thanalan
                new(7852, 146, 1),  // Atma of the Scorpion — Southern Thanalan
                new(7860, 154, 1),  // Atma of the Archer — North Shroud
                new(7854, 152, 1),  // Atma of the Goat — East Shroud
                new(7851, 148, 1),  // Atma of the Maiden — Central Shroud
            ]),
        new("phantom-demiatma", "Dawntrail", "Phantom", "Arcane Artistry",
            "Só cai com a missão Arcane Artistry ativa.",
            [
                new(47744, 1187, 3), // Azurite Demiatma — Urqopacha
                new(47745, 1188, 3), // Verdigris Demiatma — Kozama'uka
                new(47746, 1189, 3), // Malachite Demiatma — Yak T'el
                new(47747, 1190, 3), // Realgar Demiatma — Shaaloani
                new(47748, 1191, 3), // Caput Mortuum Demiatma — Heritage Found
                new(47749, 1192, 3), // Orpiment Demiatma — Living Memory
            ]),
    ];

    // Phantom crystal step: each crystal names 5 of the 6 Dawntrail zones, 5 FATEs in each.
    // The game does not expose which ones, so the player ticks them.
    public static readonly IReadOnlyList<uint> PhantomCrystalZones = [1187, 1188, 1189, 1190, 1191, 1192];
    public const int PhantomCrystalZoneCount = 5;
    public const int PhantomCrystalFates = 5;

    public static Dictionary<uint, int> CrystalQuota(IEnumerable<uint> zones) =>
        zones.Where(PhantomCrystalZones.Contains).Distinct().ToDictionary(z => z, _ => PhantomCrystalFates);

    // The items of a step still missing, given the bag counts.
    public static List<RelicItem> Missing(RelicStep step, Func<uint, int> count) =>
        step.Items.Where(i => count(i.ItemId) < i.Needed).ToList();

    // Route goals for what is missing: one zone per item, done once the bag holds enough.
    public static List<ZoneItemGoal> Goals(RelicStep step, Func<uint, int> count) =>
        Missing(step, count).Select(i => new ZoneItemGoal { Territory = i.Territory, ItemId = i.ItemId, Needed = i.Needed }).ToList();
}

// 1.7: a route zone is done once the bag holds Needed of ItemId (e.g. a relic item from its FATEs).
public sealed class ZoneItemGoal
{
    public uint Territory { get; set; }
    public uint ItemId { get; set; }
    public int Needed { get; set; }
}
