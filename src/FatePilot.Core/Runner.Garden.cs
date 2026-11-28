namespace FatePilot.Core;

// 1.6: GardenPilot integration. Between FATEs only (never during one, never during a chain wait):
// when the garden's deadline is near, travel home, let GardenPilot tend it, then go back to the route.
// FatePilot never moves or clicks anything while GardenPilot works.
public sealed partial class Runner
{
    private enum GardenStage { None, ToHouse, Caring, ToRoute }
    private GardenStage gardenStage;
    private Destination? gardenResume, gardenTarget;
    private int gardenInstance;
    private bool gardenSawLoading, gardenStarted, gardenNoticeLogged;
    private double gardenCooldownUntil, gardenCareSince;
    // GardenPilot gets this long to finish before it is stopped.
    public const double GardenCareLimit = 600;
    // After a visit (or a failed one), the garden is not checked again for this long.
    public const double GardenCooldown = 900;

    private void ResetGarden()
    {
        gardenStage = GardenStage.None;
        gardenResume = gardenTarget = null;
        gardenInstance = 0;
        gardenSawLoading = gardenStarted = gardenNoticeLogged = false;
        gardenCooldownUntil = gardenCareSince = 0;
    }

    // The garden is due when its deadline (or a ready harvest, reported as "now") falls inside the margin.
    public static bool GardenDue(GardenLink? link, RunOptions o) =>
        o.GardenCare && link is { Compatible: true, SecondsUntilDeadline: { } left } && left <= o.GardenMarginMinutes * 60.0;

    private bool TryGarden(World w, double now)
    {
        if (!options.GardenCare || PendingReturnGoal != ReturnGoal.None || now < gardenCooldownUntil) return false;
        if (w.Garden is not { Compatible: true } garden)
        {
            if (!gardenNoticeLogged)
            {
                gardenNoticeLogged = true;
                runtime.Log(w.Garden == null
                    ? L.T("GardenPilot não está ativo; o cuidado do jardim fica de fora desta sessão.")
                    : L.T("Versão do GardenPilot incompatível com esta versão do FatePilot. Atualize os dois plugins."));
            }
            return false;
        }
        if (!GardenDue(garden, options)) return false;
        if (w.Casting) { Note(L.T("Esperando a ação atual terminar para ir ao jardim.")); return true; }
        gardenResume = options.Route.FirstOrDefault(d => d.TerritoryId == w.Territory) ?? options.Route[0];
        gardenInstance = gardenResume.TerritoryId == w.Territory && w.InstanceCount > 0 ? w.Instance : 0;
        runtime.StopMovement(); runtime.CancelEventInteraction(); runtime.SetCombat(false);
        if (!runtime.TravelHome(options.GardenFreeCompanyHouse))
        {
            gardenCooldownUntil = now + GardenCooldown;
            runtime.Log(L.T("O módulo de viagens recusou a ida para casa; o jardim fica para depois."));
            return false;
        }
        nextInstance = 0;
        gardenStage = GardenStage.ToHouse;
        gardenSawLoading = false;
        Enter(RunState.Gardening, L.T("Indo cuidar do jardim: {0}", garden.Summary), now);
        return true;
    }

    private void TickGarden(World w, double now)
    {
        switch (gardenStage)
        {
            case GardenStage.ToHouse:
                gardenSawLoading |= w.Loading;
                if (now - since > 180) { GardenBack(L.T("Não foi possível chegar ao jardim em 3 minutos."), now); return; }
                if (w.Loading || !w.LoggedIn || w.TravelBusy || w.Casting) return;
                if (!w.AtHousingPlot)
                {
                    if (gardenSawLoading) GardenBack(L.T("A viagem terminou fora do terreno da casa."), now);
                    else if (now - since > 15) GardenBack(L.T("O módulo de viagens não começou a ida para casa."), now);
                    return;
                }
                gardenStage = GardenStage.Caring;
                gardenStarted = false;
                Enter(RunState.Gardening, L.T("Chegou ao jardim; entregando ao GardenPilot."), now);
                return;
            case GardenStage.Caring:
                if (w.Garden is not { Compatible: true } garden) { GardenBack(L.T("GardenPilot deixou de responder."), now); return; }
                if (!gardenStarted)
                {
                    // GardenPilot refuses to start mounted, so land first.
                    if (w.Mounted || w.Flying)
                    {
                        if (Throttle(now, 2)) { transitionUntil = now + 5; runtime.Dismount(); }
                        if (now - since > 25) GardenBack(L.T("Não foi possível desmontar no jardim."), now);
                        return;
                    }
                    if (w.Casting || w.Occupied) return;
                    if (!runtime.GardenStartCare()) { GardenBack(L.T("GardenPilot não começou: {0}", garden.Status), now); return; }
                    gardenStarted = true;
                    gardenCareSince = now;
                    return;
                }
                Status = L.T("Cuidando do jardim: {0}", garden.Status);
                if (now - gardenCareSince > GardenCareLimit)
                {
                    runtime.GardenStop();
                    GardenBack(L.T("O jardim passou de 10 minutos; o GardenPilot foi parado."), now);
                    return;
                }
                // Give GardenPilot a moment to report itself busy before reading "done".
                if (garden.Busy || now - gardenCareSince < 3) return;
                GardenBack(L.T("Jardim: {0}", garden.Status), now);
                return;
            case GardenStage.ToRoute:
                if (w.Loading || !w.LoggedIn || w.TravelBusy) return;
                Teleport(gardenTarget!, w, now);
                return;
        }
    }

    // Back to FATEs (or the end of the session, as chosen), with the reason in the log.
    private void GardenBack(string reason, double now)
    {
        runtime.Log(reason);
        gardenCooldownUntil = now + GardenCooldown;
        if (options.GardenAfter == GardenAfter.EndSession)
        {
            gardenStage = GardenStage.None;
            Finish(L.T("Jardim cuidado; sessão encerrada como escolhido. {0}", reason));
            return;
        }
        gardenTarget = gardenResume ?? options.Route[0];
        if (options.GardenAfter == GardenAfter.NextZone)
        {
            gardenTarget = Selection.NextZone(options.Route, gardenTarget.TerritoryId) ?? gardenTarget;
            gardenInstance = 0;
        }
        gardenStage = GardenStage.ToRoute;
        Enter(RunState.Gardening, L.T("Voltando do jardim para {0}.", gardenTarget.Name), now);
    }

    // After the teleport back: return to the instance the session was in.
    private void ResumeGardenInstance(World w)
    {
        if (gardenStage != GardenStage.ToRoute) return;
        gardenStage = GardenStage.None;
        nextInstance = gardenInstance > 0 && gardenInstance != w.Instance && gardenInstance <= w.InstanceCount ? gardenInstance : 0;
        gardenInstance = 0;
    }
}
