using System.Numerics;

namespace FatePilot.Core;

public enum RunState { Stopped, Selecting, Mounting, Moving, Landing, Syncing, Fighting, Waiting, HubApproach, InstanceChange, Teleporting, Finished, Faulted, StartingEvent, Restocking, Defending, Gateway, Paused, SwitchingJob, Repairing, Retrying, ToTrader, Buying, Gardening, Hunting }
// 1.6: GardenPilot (same author) as seen through its IPC contract; World.Garden is null when it is not loaded.
public sealed record GardenLink(int ApiVersion, double? SecondsUntilDeadline, int ReadyCount, string Summary, bool Busy, string Status)
{
    public const int SupportedApi = 1;
    public bool Compatible => ApiVersion == SupportedApi;
}
public enum GardenAfter { SameZone, NextZone, EndSession }
public enum NotifyKind { Stopped, Goal, PriorityFate, Problem, Tell }
public enum EventState { Other, Preparing = 3, Running = 4, Ending = 5, Ended = 7, Failed = 8 }
public enum FateKind { Unknown, Combat, Collection, Defense, Escort }
public enum ObjectiveRole { Starter, Recipient, Escort, Pickup }
public sealed record ObjectiveActor(ulong Id, ushort FateId, ObjectiveRole Role, Vector3 Position, float Hitbox = 0);

public sealed record Destination(uint TerritoryId, uint AetheryteId, string Name);
public sealed record AetherytePoint(Destination Destination, Vector3 Position);
public sealed record FateInfo(ushort Id, string Name, uint TerritoryId, EventState State, int Level,
    int MaxLevel, int Progress, float SecondsLeft, Vector3 Position, float Radius, bool IsCombat, bool Bonus, long StartedAt)
{
    public FateKind Kind { get; init; }
    public FateKind EffectiveKind => Kind == FateKind.Unknown && IsCombat ? FateKind.Combat : Kind;
    public bool CanStart { get; init; }
    // 1.5: chain group shared by the FATEs of one sequence (0 = not part of a chain).
    public uint Chain { get; init; }
    public int HeldItems { get; init; }
    public int HandedIn { get; init; }
    public string? ObjectiveDiagnostic { get; init; }
}
public readonly record struct FateKey(uint Territory, int Instance, ushort Id, long StartedAt);
public sealed record EnemyInfo(ulong Id, ushort FateId, Vector3 Position, float Hitbox, bool TargetingPlayer)
{
    public uint NameId { get; init; }
    // 1.8: BNpcBase id (recognises the Phantom crystal's monsters).
    public uint BaseId { get; init; }
    // 1.3.2: who this enemy is attacking (0 = nobody), so FATE NPCs under attack get defended.
    public ulong TargetId { get; init; }
    // The enemy is attacking a friendly NPC (not a player).
    public bool AttackingNpc { get; init; }
}

public sealed class RunOptions
{
    public List<Destination> Route { get; set; } = [];
    public bool RotateInstances { get; set; } = true;
    // 1.5: teleport to a closer aetheryte of the zone when it beats flying there (200 yalms per teleport).
    public bool TeleportToCloserAetheryte { get; set; } = true;
    // 1.5: after a chain FATE, wait this long for the next one of the same chain (0 = off).
    public int ChainWaitSeconds { get; set; } = 30;
    public bool UseMount { get; set; } = true;
    public bool UseFlight { get; set; } = true;
    public bool PreferBonus { get; set; } = true;
    public bool PrioritizeForlorn { get; set; } = true;
    public bool IncludeCollection { get; set; } = true;
    public int CollectionBatchSize { get; set; } = 7;
    public bool IncludeEscort { get; set; } = true;
    public bool ExcludeGroupBosses { get; set; } = true;
    public int LevelAbovePlayer { get; set; } = 3;
    public int MaximumProgress { get; set; } = 85;
    public int MinimumSecondsLeft { get; set; } = 90;
    public int IdleSeconds { get; set; } = 30;
    public int ReturnAfterFates { get; set; } = 10;
    public int ReturnAfterGemstones { get; set; }
    public int ReturnAfterMinutes { get; set; }
    public bool AvoidGemstoneCap { get; set; }
    public int GemstoneCapReserve { get; set; } = 200;
    public bool HasReturnGoal => ReturnAfterFates > 0 || ReturnAfterGemstones > 0 || ReturnAfterMinutes > 0 || AvoidGemstoneCap || ReturnWhenBagSlotsBelow > 0 || ReturnWhenDurabilityBelow > 0 || (UseJobQueue && JobQueue.Count > 0);
    public Destination? ReturnDestination { get; set; }
    // Optional city with a gemstone trader, used when the return is caused by gemstones.
    public Destination? GemstoneDestination { get; set; }
    public List<ushort> ExcludedFates { get; set; } = [];
    // FATEs chosen from the Achievements page: picked first whenever they are eligible.
    public List<ushort> PriorityFates { get; set; } = [];
    // 0.7: weigh bonus FATEs against distance, wait where FATEs usually appear, time budget per zone.
    public bool PreferRewards { get; set; }
    public int BonusWorthYalms { get; set; } = 200;
    public bool IdleToHotspot { get; set; } = true;
    public int MinutesPerZone { get; set; }
    // 0.8: notifications (game chat sound + local chat line) and automatic retry.
    public bool NotifySound { get; set; } = true;
    public int NotifySoundEffect { get; set; } = 6;
    public bool NotifyChat { get; set; } = true;
    public bool NotifyOnStop { get; set; } = true;
    public bool NotifyOnGoal { get; set; } = true;
    public bool NotifyOnPriorityFate { get; set; } = true;
    public bool NotifyOnProblem { get; set; } = true;
    public bool NotifyOnTell { get; set; } = true;
    public bool AutoRetry { get; set; } = true;
    public int MaxRetries { get; set; } = 2;
    // 1.0: rebuild the route when the job's real level changes; walk to the gemstone trader after a gemstone return.
    public bool FollowLevelRoute { get; set; }
    public bool VisitGemstoneTrader { get; set; } = true;
    // 1.1: items to buy with gemstones, in order. Each one is a goal: farm, buy, back to FATEs.
    public List<GemstoneOrder> PurchaseQueue { get; set; } = [];
    // 1.2: pick the trader's menu, find the item in the shop and confirm the exchange.
    public bool AutoBuyGemstones { get; set; } = true;
    public bool UseTickets { get; set; }
    public bool PayGilWhenTicketsRunOut { get; set; }
    public int TicketMinimumFare { get; set; }
    public int MaximumTeleportGil { get; set; }
    public bool RestockGreens { get; set; }
    public bool SummonChocobo { get; set; } = true;
    public int GreensThreshold { get; set; } = 10;
    public int GreensTarget { get; set; } = 99;
    public int GreensGilLimit { get; set; } = 10000;

    // 0.5 upkeep: bag/durability return limits, self-repair, food, job queue.
    public int ReturnWhenBagSlotsBelow { get; set; }
    public int ReturnWhenDurabilityBelow { get; set; }
    public bool SelfRepair { get; set; }
    public int RepairBelowPercent { get; set; } = 30;
    public bool UseFood { get; set; }
    public uint FoodItemId { get; set; }
    public bool FoodHq { get; set; }
    public int FoodRefreshMinutes { get; set; } = 5;
    public bool UseJobQueue { get; set; }
    public List<JobGoal> JobQueue { get; set; } = [];

    // 1.6: between FATEs, go home and let GardenPilot tend the garden when its deadline is near.
    public bool GardenCare { get; set; }
    public int GardenMarginMinutes { get; set; } = 30;
    public bool GardenFreeCompanyHouse { get; set; }
    public GardenAfter GardenAfter { get; set; } = GardenAfter.SameZone;

    // 1.7: FATEs to complete in each route zone this session (territory → count; missing or 0 = no limit).
    // A zone that met its quota is left for the next one; optionally the session ends once all are met.
    public Dictionary<uint, int> FateQuota { get; set; } = [];
    public bool StopWhenQuotasDone { get; set; }
    // 1.7: item goals per route zone (relic items): the zone is done once the bag holds enough.
    public List<ZoneItemGoal> ItemGoals { get; set; } = [];
    // 1.8: route goals come from the Phantom crystal as read from the game (FATE counters, and the
    // monsters too when HuntCrystalMonsters is on). FateQuota stays as the fallback if it can't be read.
    public bool PhantomCrystal { get; set; }
    public bool HuntCrystalMonsters { get; set; }
    // 1.8.1: FatesFirst hunts between FATEs (and a missing monster in sight before heading to a FATE);
    // MonstersFirst clears the zone's monsters before its FATEs.
    public CrystalHuntOrder HuntOrder { get; set; } = CrystalHuntOrder.FatesFirst;

    public void Validate()
    {
        FateQuota ??= [];
        ItemGoals ??= [];
        if (ItemGoals.Any(g => g == null || g.ItemId == 0 || g.Needed is < 1 or > 999))
            throw new InvalidOperationException(L.T("As metas de itens por zona contêm valores inválidos."));
        if (FateQuota.Values.Any(q => q is < 0 or > 999))
            throw new InvalidOperationException(L.T("A cota de FATEs por zona deve ficar entre 0 e 999."));
        if (StopWhenQuotasDone && !Route.Any(d => FateQuota.GetValueOrDefault(d.TerritoryId) > 0 || ItemGoals.Any(g => g.Territory == d.TerritoryId)
            || (PhantomCrystal && Core.PhantomCrystal.Zones.Contains(d.TerritoryId))))
            throw new InvalidOperationException(L.T("Para encerrar ao cumprir as cotas, defina a cota de pelo menos uma zona da rota."));
        if (GardenMarginMinutes is < 0 or > 720)
            throw new InvalidOperationException(L.T("A margem do jardim deve ficar entre 0 e 720 minutos."));
        if (GardenCare && Route.Count == 0)
            throw new InvalidOperationException(L.T("Adicione uma zona à rota para voltar depois de cuidar do jardim."));
        if (TicketMinimumFare < 0 || MaximumTeleportGil < 0)
            throw new InvalidOperationException(L.T("Os limites de gastos não podem ser negativos."));
        if (CollectionBatchSize is < 1 or > 99)
            throw new InvalidOperationException(L.T("O lote de coleta deve ter entre 1 e 99 itens."));
        if (ChainWaitSeconds is < 0 or > 120 || IdleSeconds < 10 || MinimumSecondsLeft < 0 || LevelAbovePlayer < 0 || MaximumProgress is < 1 or > 100 || ReturnAfterFates < 0)
            throw new InvalidOperationException(L.T("Os filtros de FATEs contêm valores inválidos."));
        if (ReturnAfterGemstones is < 0 or > 1000000 || ReturnAfterMinutes is < 0 or > 10080 || GemstoneCapReserve is < 0 or > 1000000)
            throw new InvalidOperationException(L.T("As metas de gemstones, tempo ou reserva contêm valores inválidos."));
        if (HasReturnGoal && ReturnDestination == null)
            throw new InvalidOperationException(L.T("Escolha uma cidade de retorno para usar as metas da sessão."));
        if (RestockGreens && (GreensThreshold is < 0 or > 998 || GreensTarget <= GreensThreshold || GreensTarget > 999 || GreensGilLimit <= 0))
            throw new InvalidOperationException(L.T("Reposição: use um estoque de 1 a 999, maior que o mínimo, e um orçamento positivo."));
        if (RestockGreens && Route.Count == 0)
            throw new InvalidOperationException(L.T("Adicione uma zona à rota para retornar após comprar Gysahl Greens."));
        if (Route.Any(x => x.TerritoryId == 0 || x.AetheryteId == 0) || Route.Select(x => x.TerritoryId).Distinct().Count() != Route.Count)
            throw new InvalidOperationException(L.T("Escolha um aetheryte por zona, sem repetir zonas."));
        if (ReturnWhenBagSlotsBelow is < 0 or > 140 || ReturnWhenDurabilityBelow is < 0 or > 99 || RepairBelowPercent is < 1 or > 99 || FoodRefreshMinutes is < 1 or > 60)
            throw new InvalidOperationException(L.T("Os limites de bolsa, durabilidade, reparo ou comida contêm valores inválidos."));
        if (MinutesPerZone is < 0 or > 600 || BonusWorthYalms is < 0 or > 2000)
            throw new InvalidOperationException(L.T("O tempo por zona ou o peso do bônus contém valores inválidos."));
        if (NotifySoundEffect is < 1 or > 16 || MaxRetries is < 0 or > 5)
            throw new InvalidOperationException(L.T("O som do aviso ou o número de tentativas contém valores inválidos."));
        if (UseFood && FoodItemId == 0)
            throw new InvalidOperationException(L.T("Escolha uma comida da bolsa ou desative o uso de comida."));
        if (PurchaseQueue.Any(o => o.ItemId == 0 || o.Cost is < 1 or > 100000 || o.Quantity is < 1 or > 999 || o.Bought < 0))
            throw new InvalidOperationException(L.T("A fila de compras contém itens inválidos."));
        if (PurchaseQueue.Any(o => o.Bought < o.Quantity) && GemstoneTraders.In((GemstoneDestination ?? ReturnDestination)?.TerritoryId ?? 0) == null)
            throw new InvalidOperationException(L.T("Para usar a fila de compras, escolha em Inventário a cidade para trocar gemstones."));
        if (UseJobQueue && (JobQueue.Count == 0 || JobQueue.Any(j => j.TargetLevel is < 1 or > 100 || j.Job is 0 or (>= 8 and <= 18))))
            throw new InvalidOperationException(L.T("A fila de classes precisa de gearsets de combate com nível-alvo entre 1 e 100."));
    }
}

// One step of the per-level job queue: play this gearset until its job reaches TargetLevel.
// Cities with a bicolor gemstone trader (territory → aetheryte), checked in game data.
public static class GemstoneTraders
{
    public static readonly IReadOnlyDictionary<uint, uint> Cities = new Dictionary<uint, uint>
    {
        [819] = 133,   // The Crystarium
        [820] = 134,   // Eulmore
        [962] = 182,   // Old Sharlayan
        [963] = 183,   // Radz-at-Han
        [1185] = 216,  // Tuliyollal
        [1186] = 217,  // Solution Nine
    };
    public static bool Has(Destination d) => Cities.TryGetValue(d.TerritoryId, out var a) && a == d.AetheryteId;

    // The bicolor gemstone trader of each city and field zone (ENpc id and Level position from the
    // client's sheets). The position is only a navigation hint; the NPC itself is revalidated in game.
    public sealed record Trader(uint Territory, uint NpcId, Vector3 Position);
    private static readonly Dictionary<uint, Trader> traders = new Trader[]
    {
        new(813, 1027385, new(701.898f, 21.796f, -45.908f)), new(814, 1027497, new(-482.859f, 417.190f, -629.042f)),
        new(815, 1027892, new(-541.649f, 45.457f, -217.395f)), new(816, 1027665, new(-253.926f, 40.324f, 466.046f)),
        new(817, 1027709, new(323.079f, 33.763f, -162.036f)), new(818, 1027766, new(586.613f, 348.980f, -173.632f)),
        new(819, 1027998, new(-6.760f, -7.700f, 118.517f)), new(820, 1027538, new(-32.822f, 84.184f, 49.302f)),
        new(956, 1037484, new(423.562f, 166.283f, -423.983f)), new(957, 1037635, new(218.646f, 4.764f, 658.839f)),
        new(958, 1037724, new(-426.858f, 22.363f, 430.132f)), new(959, 1037793, new(19.638f, -132.952f, -460.746f)),
        new(960, 1038004, new(468.980f, 437.002f, 330.620f)), new(961, 1037909, new(146.861f, 10.386f, 100.747f)),
        new(962, 1037055, new(78.367f, 5.142f, -36.784f)), new(963, 1037304, new(-4.756f, 0.900f, -52.845f)),
        new(1185, 1048383, new(-23.903f, -10.000f, 105.344f)), new(1186, 1049082, new(-198.779f, 0.900f, -4.331f)),
        new(1187, 1048628, new(301.503f, -172.282f, -484.550f)), new(1188, 1048778, new(-200.336f, 6.300f, -522.772f)),
        new(1189, 1048933, new(-381.561f, 23.536f, -436.932f)), new(1190, 1049283, new(357.748f, -1.491f, 469.419f)),
        new(1191, 1049438, new(-258.373f, 30.000f, -594.195f)), new(1192, 1049528, new(30.320f, 53.200f, 802.792f)),
    }.ToDictionary(t => t.Territory);

    public static Trader? In(uint territory) => traders.GetValueOrDefault(territory);
}

// One entry of the gemstone purchase queue (cost per unit, read from the client's shop data).
public sealed class GemstoneOrder
{
    public uint ItemId { get; set; }
    public string Name { get; set; } = "";
    public uint Icon { get; set; }
    public int Cost { get; set; }
    public int Quantity { get; set; } = 1;
    public int Bought { get; set; }
    public int Remaining => Math.Max(0, Quantity - Bought);
}

// One tick of the automatic purchase: what it is doing, whether it handed over to the player
// (Manual, with the reason in Note) and whether the trader's windows are all closed again.
public sealed record GemstoneBuyStep(string Note, bool Manual = false, bool Closed = false);

public sealed class JobGoal
{
    public int Gearset { get; set; }
    public uint Job { get; set; }
    public string Name { get; set; } = "";
    public int TargetLevel { get; set; } = 100;
}

public sealed record SessionSummary(int Completed, int Unconfirmed, int Gemstones, double Seconds, long Gil, int GreensUsed, int FoodUsed, int Repairs, int JobSwitches, string Reason, DateTime EndedAt);

// Immutable snapshots: never retain Dalamud game-object wrappers across frames.
public sealed record World
{
    public bool LoggedIn { get; init; }
    public bool Dead { get; init; }
    public bool Restricted { get; init; }
    public bool Loading { get; init; }
    public bool Occupied { get; init; }
    public bool Casting { get; init; }
    public bool InCombat { get; init; }
    public bool Mounted { get; init; }
    public bool Flying { get; init; }
    public bool CanFly { get; init; }
    public bool Synced { get; init; }
    public ushort CurrentFate { get; init; }
    public int Level { get; init; }
    public uint Job { get; init; }
    public uint Territory { get; init; }
    public int Instance { get; init; }
    public int InstanceCount { get; init; }
    public bool CanChangeInstance { get; init; }
    public Vector3 Position { get; init; }
    // Facing, in radians (0 = south / +Z), used only to draw the player arrow on the map.
    public float Rotation { get; init; }
    public Vector3? NearbyAetheryte { get; init; }
    // 1.5: unlocked aetherytes of the current zone with their positions (teleport-aware travel).
    public IReadOnlyList<AetherytePoint> ZoneAetherytes { get; init; } = [];
    public bool TravelBusy { get; init; }
    public bool NavReady { get; init; }
    public bool NavBusy { get; init; }
    public string? NavError { get; init; }
    public IReadOnlyList<FateInfo> Fates { get; init; } = [];
    public IReadOnlyList<EnemyInfo> Enemies { get; init; } = [];
    public IReadOnlyList<ObjectiveActor> Objectives { get; init; } = [];
    public bool OwnEventInteraction { get; init; }
    public bool EventInteractionPending { get; init; }
    public bool DialogueOpen { get; init; }
    public string? EventInteractionError { get; init; }
    // 1.4: tank or melee job (fights at 2.5 yalms); everything else fights from 20.
    public bool MeleeJob { get; init; }
    public string? InteractionDiagnostic { get; init; }
    public int Gemstones { get; init; }
    public int GemstoneCap { get; init; }
    public TrackerWorld? CurrentWorld { get; init; }
    public GreensInventory GreensInventory { get; init; } = new(false, 0, 0, 0);
    public float? CompanionSecondsLeft { get; init; }
    public bool CanSummonChocobo { get; init; }
    public VendorActor? GreensVendor { get; init; }
    public VendorActor? GemstoneTrader { get; init; }
    // Bag counts of the items in the purchase queue (to see a purchase arrive).
    public IReadOnlyDictionary<uint, int> ItemCounts { get; init; } = new Dictionary<uint, int>();
    public GreensShopState GreensShop { get; init; }
    public string? GreensShopError { get; init; }
    public int FreeBagSlots { get; init; } = -1;
    public int MinDurability { get; init; } = -1;
    public float? FoodSecondsLeft { get; init; }
    public int FoodCount { get; init; }
    public bool CanUseFood { get; init; }
    public bool CanSelfRepair { get; init; }
    public bool RepairBusy { get; init; }
    // 1.6: GardenPilot's state (null = not loaded) and whether the player stands on a housing plot outside.
    public GardenLink? Garden { get; init; }
    public bool AtHousingPlot { get; init; }
    // 1.6.2: why the ability module took control back (null = we still hold it).
    public string? ControlLost { get; init; }
    // 1.8: the Phantom crystal's counters (null = not readable).
    public CrystalState? Crystal { get; init; }
}

public interface IRuntime
{
    void Begin(RunOptions options);
    void UpdateOptions(RunOptions options);
    void End();
    void Move(Vector3 position, bool fly);
    void StopMovement();
    void Mount();
    void Dismount();
    void Sync();
    void SetCombat(bool enabled);
    void Target(ulong id);
    void Teleport(Destination destination);
    void ConfirmTeleport();
    // 1.4: while the character is dead, accept the game's return-to-home-point (or raise) prompt.
    void AcceptRespawn();
    void ChangeInstance(int instance);
    void AethernetTeleport(uint shardId);
    void Log(string message);
    void Interact(ObjectiveActor actor);
    void AdvanceEventInteraction();
    void CancelEventInteraction();
    void OpenGreensShop(VendorActor actor);
    void AdvanceGreensShop();
    void BuyGreens(GreensPurchase purchase);
    void CloseGreensShop();
    bool UseGysahlGreens();
    // Release / retake game control without losing session counters (pause, job switch).
    void Suspend();
    void ResumeSession();
    bool EquipGearset(int index);
    bool UseFood(uint itemId, bool hq);
    bool StartRepair();
    void Notify(NotifyKind kind, string message);
    // Starts a conversation with the verified gemstone trader; nothing in the conversation is clicked.
    void TalkTo(VendorActor trader);
    // Buys up to quantity of the item in the trader's open conversation; 0 closes the trader's windows.
    GemstoneBuyStep BuyGemstones(uint itemId, string name, int quantity);
    // 1.6: travel to the player's (or the free company's) house, stopping outside at the door.
    bool TravelHome(bool freeCompany);
    // 1.6: GardenPilot's care run (tend + harvest) and its immediate stop.
    bool GardenStartCare();
    void GardenStop();
    // 1.8: a reachable point on the navigation mesh near (x, z), at any height (null = none).
    Vector3? Ground(Vector3 near);
}
