namespace FatePilot.Core;

// 1.6.2: the session survives a job change and the ability module taking control back.
// Changing to another combat job adopts it (new movement preset and rotation lease for that job);
// a revoked lease is taken again, unless it keeps being revoked, which means someone wants it back.
public sealed partial class Runner
{
    private readonly List<double> retakes = [];
    // More revocations than this within RetakeWindow seconds stop the session.
    public const int MaxRetakes = 3;
    public const double RetakeWindow = 600;

    // While the character is dead, reviving or changing job, the control checks must not stop the
    // session: the runner takes control again right after.
    public bool InControlTransition(World w) => IsRunning && (reviving || w.Dead || (w.Job != 0 && w.Job != sessionJob));

    private static bool CombatJob(uint job) => job is not (0 or (>= 8 and <= 18));

    // A job change the player made during the session.
    private bool HandleJobChange(World w, double now)
    {
        if (w.Job == 0 || w.Job == sessionJob || State is RunState.Paused or RunState.SwitchingJob or RunState.Retrying or RunState.Buying) return false;
        if (!CombatJob(w.Job)) { Stop(L.T("A classe mudou para uma classe sem combate. Troque para uma classe de combate e inicie de novo."), true); return true; }
        if (w.Casting || w.Loading) { Status = L.T("Classe trocada; esperando para retomar o controle."); return true; }
        if (!Retake(L.T("Classe trocada; controle retomado na nova classe."), now)) return true;
        sessionJob = w.Job;
        return true;
    }

    // The ability module revoked the lease (job change, death, its own reasons): take it again.
    private bool HandleControlLost(World w, double now)
    {
        if (w.ControlLost == null || State is RunState.Paused || reviving) return false;
        retakes.RemoveAll(t => now - t > RetakeWindow);
        if (retakes.Count >= MaxRetakes)
        {
            Stop(L.T("O módulo de habilidades revogou o controle {0} vezes em 10 minutos. Sessão parada para não disputar com você: {1}", MaxRetakes + 1, w.ControlLost), true);
            return true;
        }
        retakes.Add(now);
        Retake(L.T("O módulo de habilidades revogou o controle ({0}); controle retomado.", w.ControlLost), now);
        return true;
    }

    // Release and take control again: a fresh rotation lease and a movement preset for the current job.
    private bool Retake(string message, double now)
    {
        try { runtime.Suspend(); } catch (Exception ex) { runtime.Log(ex.GetBaseException().Message); }
        try { runtime.ResumeSession(); }
        catch (Exception ex) { Stop(L.T("Não foi possível retomar o controle: {0}", ex.GetBaseException().Message), true); return false; }
        runtime.Log(message);
        Status = message;
        lastAction = now - 10;
        return true;
    }
}
