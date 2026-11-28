using FatePilot.Core;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace FatePilot;

// 1.6: GardenPilot through its IPC contract, and the trip home through the travel module.
internal sealed partial class GameRuntime
{
    private bool gardenCareRequested;

    // GardenPilot's state, or null when it is not loaded. Never throws: a broken link reads as "not loaded".
    public static GardenLink? ReadGarden()
    {
        var pi = Services.Plugin;
        try
        {
            var version = pi.GetIpcSubscriber<int>(IntegrationIds.GardenApiVersion);
            if (!version.HasFunction) return null;
            var api = version.InvokeFunc();
            if (api != GardenLink.SupportedApi) return new GardenLink(api, null, 0, "", false, "");
            var deadline = pi.GetIpcSubscriber<DateTime?>(IntegrationIds.GardenNextDeadline).InvokeFunc();
            return new GardenLink(api,
                deadline is { } d ? (d.ToUniversalTime() - DateTime.UtcNow).TotalSeconds : null,
                pi.GetIpcSubscriber<int>(IntegrationIds.GardenReadyCount).InvokeFunc(),
                pi.GetIpcSubscriber<string>(IntegrationIds.GardenSummary).InvokeFunc() ?? "",
                pi.GetIpcSubscriber<bool>(IntegrationIds.GardenIsBusy).InvokeFunc(),
                pi.GetIpcSubscriber<string>(IntegrationIds.GardenStatus).InvokeFunc() ?? "");
        }
        catch (Exception) { return null; }
    }

    // Outside, on a housing plot or in its ward (GardenPilot needs the outdoor housing territory).
    private static unsafe bool AtHousingPlot()
    {
        var housing = HousingManager.Instance();
        return housing != null && housing->OutdoorTerritory != null;
    }

    public bool TravelHome(bool freeCompany)
    {
        var pi = Services.Plugin;
        try
        {
            if (pi.GetIpcSubscriber<bool>(IntegrationIds.TravelIsBusy).InvokeFunc()) return false;
            // The travel module converts these numbers to its own PropertyType / HouseEnterMode enums.
            pi.GetIpcSubscriber<int, int?, object>(IntegrationIds.TravelPropertyShortcut).InvokeAction(freeCompany ? 2 : 1, 1);
            ownsTravelService = true;
            Log(L.T("Módulo de viagens: indo até a porta da {0}, sem entrar.", freeCompany ? L.T("casa da companhia livre") : L.T("sua casa")));
            return true;
        }
        catch (Exception ex) { Log(L.T("Módulo de viagens: {0}", ex.GetBaseException().Message)); return false; }
    }

    public bool GardenStartCare()
    {
        try
        {
            var started = Services.Plugin.GetIpcSubscriber<bool>(IntegrationIds.GardenStartCare).InvokeFunc();
            gardenCareRequested |= started;
            return started;
        }
        catch (Exception ex) { Log("GardenPilot: " + ex.GetBaseException().Message); return false; }
    }

    public void GardenStop()
    {
        gardenCareRequested = false;
        try { Services.Plugin.GetIpcSubscriber<object>(IntegrationIds.GardenStop).InvokeAction(); }
        catch (Exception ex) { Log("GardenPilot: " + ex.GetBaseException().Message); }
    }

    // A session that ends while GardenPilot works on our request stops it too.
    private void EndGarden()
    {
        if (!gardenCareRequested) return;
        gardenCareRequested = false;
        if (ReadGarden() is { Busy: true }) GardenStop();
    }
}
