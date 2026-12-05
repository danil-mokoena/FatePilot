namespace FatePilot.Core;

// 1.7: goals per route zone — a number of completed FATEs ("5 FATEs in each Dawntrail zone") or an
// item in the bag ("3 Azurite Demiatma from Urqopacha"). A zone that met its goals is skipped; the
// session can end once every zone with a goal is done. Only FATEs confirmed as completed count.
// 1.8: with PhantomCrystal on, the crystal's own counters (read from the game) decide instead.
public sealed partial class Runner
{
    private readonly Dictionary<uint, int> zoneFates = [];
    private IReadOnlyDictionary<uint, int> goalCounts = new Dictionary<uint, int>();
    private CrystalState? crystal;
    // Completed FATEs per zone in this session, for the route card.
    public IReadOnlyDictionary<uint, int> ZoneFates => zoneFates;

    private int Quota(uint territory) => options.FateQuota.GetValueOrDefault(territory);
    private bool CrystalZone(uint territory) => options.PhantomCrystal && PhantomCrystal.Zones.Contains(territory);
    private bool HasGoal(uint territory) => Quota(territory) > 0 || options.ItemGoals.Any(g => g.Territory == territory) || CrystalZone(territory);

    private bool QuotaDone(uint territory)
    {
        if (!HasGoal(territory)) return false;
        if (CrystalZone(territory) && crystal is { QuestActive: true } read)
            return PhantomCrystal.ZoneDone(territory, read.Raw, options.HuntCrystalMonsters);
        var fatesDone = Quota(territory) > 0 && zoneFates.GetValueOrDefault(territory) >= Quota(territory);
        var items = options.ItemGoals.Where(g => g.Territory == territory).ToList();
        var itemsDone = items.Count > 0 && items.All(g => goalCounts.GetValueOrDefault(g.ItemId) >= g.Needed);
        return fatesDone || itemsDone;
    }

    // The next route zone (after the current one, wrapping) whose goals are not met yet.
    private Destination? NextOpenZone(uint territory)
    {
        var route = options.Route;
        if (route.Count == 0) return null;
        var start = route.FindIndex(d => d.TerritoryId == territory);
        for (var i = 1; i <= route.Count; i++)
        {
            var zone = route[(start + i + route.Count) % route.Count];
            if (zone.TerritoryId != territory && !QuotaDone(zone.TerritoryId)) return zone;
        }
        return null;
    }

    private bool AnyGoals => options.FateQuota.Count > 0 || options.ItemGoals.Count > 0 || options.PhantomCrystal;

    // Route order that skips zones whose goals are met (the plain route order without goals).
    private Destination? NextRouteZone(uint territory) =>
        AnyGoals ? NextOpenZone(territory) : Selection.NextZone(options.Route, territory);

    private Destination? FirstRouteZone() =>
        options.Route.FirstOrDefault(d => !QuotaDone(d.TerritoryId)) ?? options.Route.FirstOrDefault();

    private bool TryQuota(World w, double now)
    {
        goalCounts = w.ItemCounts;
        crystal = w.Crystal;
        if (!AnyGoals || options.Route.Count == 0) return false;
        var limited = options.Route.Where(d => HasGoal(d.TerritoryId)).ToList();
        if (limited.Count == 0) return false;
        if (limited.All(d => QuotaDone(d.TerritoryId)))
        {
            if (options.StopWhenQuotasDone) { Finish(L.T("Metas cumpridas em todas as zonas da rota.")); return true; }
            return false;
        }
        if (!QuotaDone(w.Territory)) return false;
        var next = NextOpenZone(w.Territory);
        if (next == null) return false;
        runtime.Log(L.T("Meta desta zona cumprida; seguindo para {0}.", next.Name));
        nextInstance = 0;
        Teleport(next, w, now);
        return true;
    }
}
