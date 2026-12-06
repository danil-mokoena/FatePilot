using System.Numerics;

namespace FatePilot.Core;

// 1.8: the Phantom crystal's "Slay a ..." monsters: fly to the monster's spawn area, recognise it by
// its base id, fight it with the same Engage as FATE enemies, and read the crystal's counter to know
// it counted. A monster not found around its spawn area is set aside for 5 minutes. By default they
// are hunted while no eligible FATE is up (a FATE that shows up ends the hunt), plus, since 1.8.1, a
// missing one in sight is taken before heading to a FATE; HuntOrder.MonstersFirst clears them first.
public sealed partial class Runner
{
    private CrystalTask? huntTask;
    private Vector3? huntSpot;
    private int huntSearch;
    private double huntSpotSince, lastHuntFateCheck;
    private readonly Dictionary<int, double> huntSkipUntil = [];
    public CrystalTask? HuntTarget => huntTask;
    private const float HuntSearchRadius = 45f;

    private void ResetHunt() { huntTask = null; huntSpot = null; huntSkipUntil.Clear(); }

    private IEnumerable<CrystalTask> MissingMonsters(World w, double now) =>
        options.HuntCrystalMonsters && crystal is { QuestActive: true } read && (MonstersOnly || options.Route.Any(d => d.TerritoryId == w.Territory))
            ? PhantomCrystal.In(w.Territory).Where(t => t.Kind == CrystalTaskKind.Kill && !PhantomCrystal.Done(t, read.Raw)
                && huntSkipUntil.GetValueOrDefault(t.Counter) <= now)
            : [];

    // 1.8.1: a missing monster this close is taken on the way, even with a FATE up.
    private const float HuntInPassingRange = 50f;
    private bool huntInPassing;
    private bool MonstersFirst => options.HuntOrder is CrystalHuntOrder.MonstersFirst or CrystalHuntOrder.MonstersOnly;
    private bool MonstersOnly => options.HuntCrystalMonsters && options.HuntOrder == CrystalHuntOrder.MonstersOnly;

    // 1.8.2: "monsters only": no FATE. Hunt this zone's missing monsters, then the next route zone
    // that still has one, and end the session when none is left. The plugin fills the route.
    private void SelectMonstersOnly(World w, double now)
    {
        crystal = w.Crystal;
        if (crystal is not { QuestActive: true } read)
        { Stop(L.T("A caça só de monstros precisa da leitura do cristal (missão Final Phantasm aceita)."), true); return; }
        var left = options.Route.Where(d => PhantomCrystal.MonstersLeft(d.TerritoryId, read.Raw)).ToList();
        if (left.Count == 0) { Finish(L.T("Todos os monstros do cristal foram abatidos.")); return; }
        bool Ready(Destination d) => PhantomCrystal.In(d.TerritoryId).Any(t => t.Kind == CrystalTaskKind.Kill
            && !PhantomCrystal.Done(t, read.Raw) && huntSkipUntil.GetValueOrDefault(t.Counter) <= now);
        Destination? Next() => left.Where(d => d.TerritoryId != w.Territory).FirstOrDefault(Ready);
        if (left.All(d => d.TerritoryId != w.Territory))
        {
            var target = Next() ?? left[0];
            runtime.Log(L.T("Caça do cristal: seguindo para {0}.", target.Name));
            nextInstance = 0;
            Teleport(target, w, now);
            return;
        }
        if (TrySummonCompanion(w, now)) return;
        if (!w.NavReady)
        {
            Note(L.T("Esperando o módulo de navegação carregar o mapa desta zona…"));
            if (now - since > 180) Stop(L.T("módulo de navegação não carregou a malha desta zona em 180 segundos."), true);
            return;
        }
        if (TryHunt(w, now)) return;
        // This zone's missing monsters were all set aside for a while: another zone, or wait here.
        if (Next() is { } other)
        {
            runtime.Log(L.T("Caça do cristal: seguindo para {0}.", other.Name));
            nextInstance = 0;
            Teleport(other, w, now);
            return;
        }
        var wait = huntSkipUntil.Values.Where(t => t > now).DefaultIfEmpty(now).Min() - now;
        if (State != RunState.Waiting) Enter(RunState.Waiting, L.T("Aguardando os monstros que faltam reaparecerem."), now);
        Status = L.T("Aguardando os monstros que faltam reaparecerem ({0} s).", (int)Math.Ceiling(wait));
    }

    // inPassing: only a missing monster already in sight within HuntInPassingRange.
    private bool TryHunt(World w, double now, bool inPassing = false)
    {
        if (PendingReturnGoal != ReturnGoal.None || !w.NavReady || w.InCombat) return false;
        crystal = w.Crystal;
        var missing = MissingMonsters(w, now).ToList();
        if (missing.Count == 0) return false;
        bool InSight(CrystalTask t) => w.Enemies.Any(e => t.Matches(e) && (!inPassing || Vector3.Distance(w.Position, e.Position) <= HuntInPassingRange));
        // One already in sight first, then the closest spawn area.
        var task = missing.FirstOrDefault(InSight);
        if (task == null && inPassing) return false;
        task ??= missing.MinBy(t => Vector2.Distance(new(w.Position.X, w.Position.Z), new(t.Spawn.X, t.Spawn.Z)))!;
        huntInPassing = inPassing;
        huntTask = task; huntSpot = null; huntSearch = 0; huntSpotSince = now; lastHuntFateCheck = now;
        lastPosition = w.Position; lastMotion = now;
        Enter(RunState.Hunting, L.T("Caçando {0} para o cristal.", task.Name), now);
        return true;
    }

    private void EndHunt(string message, double now)
    {
        huntTask = null; huntSpot = null;
        runtime.StopMovement();
        runtime.SetCombat(false);
        Enter(RunState.Selecting, message, now);
    }

    private void SkipHunt(string reason, double now)
    {
        if (huntTask != null) huntSkipUntil[huntTask.Counter] = now + 300;
        EndHunt(reason, now);
    }

    private void TickHunt(World w, double now)
    {
        crystal = w.Crystal;
        if (huntTask is not { } task || crystal is not { QuestActive: true } read) { EndHunt(L.T("Leitura do cristal indisponível; voltando aos FATEs."), now); return; }
        if (PhantomCrystal.Done(task, read.Raw))
        {
            runtime.Log(L.T("Cristal: {0} abatido.", task.Name));
            EndHunt(L.T("Monstro do cristal contado; verificando o próximo."), now);
            return;
        }
        if (PendingReturnGoal != ReturnGoal.None) { EndHunt(SessionGoals.Label(PendingReturnGoal), now); return; }
        // FATEs first: they expire, the monsters come back. Not for a monster taken in passing (it is
        // close, the FATE waits) nor when the player put the monsters first.
        if (!huntInPassing && !MonstersFirst && !w.InCombat && now - lastHuntFateCheck >= 5)
        {
            lastHuntFateCheck = now;
            if (Selection.Choose(w, options, excludedUntil, now) is { } fate)
            {
                huntTask = null; huntSpot = null;
                runtime.StopMovement(); runtime.SetCombat(false);
                runtime.Log(L.T("FATE apareceu durante a caça: {0}.", fate.Name));
                BeginFate(fate, w, now);
                return;
            }
        }
        if (huntInPassing && now - since > 120) { SkipHunt(L.T("{0} não foi abatido em 2 minutos; seguindo para o FATE.", task.Name), now); return; }
        if (now - since > 600) { SkipHunt(L.T("{0} não foi abatido em 10 minutos; tentando outro alvo.", task.Name), now); return; }

        var threat = w.Enemies.Where(e => e.TargetingPlayer).MinBy(e => Vector3.Distance(w.Position, e.Position));
        var mob = threat ?? w.Enemies.Where(task.Matches).MinBy(e => Vector3.Distance(w.Position, e.Position));
        if (mob != null)
        {
            var distance = Vector3.Distance(w.Position, mob.Position);
            if (distance > 30 && !w.InCombat)
            {
                runtime.SetCombat(false);
                if (Throttle(now, 2)) Go(w, mob.Position);
                Status = L.T("Indo até {0}.", task.Name);
                return;
            }
            if (w.Mounted || w.Flying)
            {
                if (Throttle(now, 2)) { transitionUntil = now + 5; runtime.StopMovement(); runtime.Dismount(); }
                Status = L.T("Pousando para lutar.");
                return;
            }
            Engage(w, mob, now);
            if (mob == threat && !task.Matches(mob)) Status = L.T("Defendendo durante a caça.");
            else Status = L.T("Caçando {0} para o cristal.", task.Name);
            return;
        }
        runtime.SetCombat(false);
        if (w.InCombat) { Note(L.T("Em combate sem alvo visível; aguardando.")); return; }
        // Taken in passing and gone from sight: back to the FATE, no search.
        if (huntInPassing) { EndHunt(L.T("{0} saiu de vista; voltando ao FATE.", task.Name), now); return; }

        // Nothing in sight: the spawn area, then a few points around it.
        huntSpot ??= Spot(w, task.Spawn);
        if (huntSpot is not { } spot) { SkipHunt(L.T("Sem caminho até a área de {0}.", task.Name), now); return; }
        if (Vector3.Distance(w.Position, lastPosition) > 2) { lastPosition = w.Position; lastMotion = now; }
        var flat = Vector2.Distance(new(w.Position.X, w.Position.Z), new(spot.X, spot.Z));
        if (flat > 20)
        {
            if (options.UseMount && !w.Mounted && flat > 60 && now - huntSpotSince < 8)
            {
                if (!w.Casting && Throttle(now, 3)) { transitionUntil = now + 5; runtime.Mount(); }
                Note(L.T("Montando para ir até a área de {0}.", task.Name));
                return;
            }
            if (!w.NavBusy && Throttle(now, 3)) Go(w, spot);
            Note(L.T("Indo até a área onde {0} aparece.", task.Name));
            if (now - lastMotion > 30) SkipHunt(L.T("Sem progresso até a área de {0}.", task.Name), now);
            return;
        }
        if (w.NavBusy) return;
        if (huntSearch >= 4) { SkipHunt(L.T("{0} não foi encontrado perto do ponto conhecido; tentando de novo em 5 minutos.", task.Name), now); return; }
        var angle = huntSearch * MathF.PI / 2;
        huntSearch++;
        huntSpot = Spot(w, task.Spawn + new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle)) * HuntSearchRadius) ?? spot;
        huntSpotSince = now;
        Note(L.T("Procurando {0} pela área ({1}/4).", task.Name, huntSearch));
    }

    private Vector3? Spot(World w, Vector3 flat) => runtime.Ground(new Vector3(flat.X, w.Position.Y, flat.Z));

    private void Go(World w, Vector3 target)
    {
        try { runtime.Move(target, options.UseFlight && w.CanFly && w.Mounted); }
        catch (InvalidOperationException ex) { runtime.Log(L.T("Navegação: {0}", ex.Message)); }
    }
}
