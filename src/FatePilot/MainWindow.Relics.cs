using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using FatePilot.Core;
using Lumina.Excel.Sheets;

namespace FatePilot;

// 1.7: Relics page — relic steps whose items drop from FATEs of one zone each. Shows what the bag
// holds against what each step needs and builds a route that visits only the zones still missing.
internal sealed partial class MainWindow
{
    private string? relicNotice;

    private static string ItemName(uint itemId) =>
        Services.Data.GetExcelSheet<Item>().GetRowOrDefault(itemId)?.Name.ExtractText() is { Length: > 0 } name ? name : itemId.ToString();

    private string TerritoryName(uint territory) =>
        zones.FirstOrDefault(z => z.TerritoryId == territory)?.Name
        ?? Services.Data.GetExcelSheet<TerritoryType>().GetRowOrDefault(territory)?.PlaceName.ValueNullable?.Name.ExtractText()
        ?? territory.ToString();

    private void DrawRelics()
    {
        if (relicNotice != null) { ImGui.TextColored(Gold, relicNotice); ImGui.Spacing(); }
        foreach (var step in RelicCatalog.Steps) DrawRelicStep(step);
        DrawPhantomCrystal();
        BeginCard("relicHelp");
        CardTitle(FontAwesomeIcon.InfoCircle, L.T("Como funciona"));
        ImGui.TextWrapped(L.T("Os itens de cada etapa caem de FATEs de uma zona específica. \"Montar rota\" coloca na rota só as zonas que ainda faltam, com a meta de cada uma: ao juntar os itens daquela zona, o FatePilot segue para a próxima, e a sessão termina quando tudo estiver na bolsa."));
        ImGui.TextWrapped(L.T("A missão da etapa precisa estar ativa e os requisitos dela cumpridos; o FatePilot não verifica isso por você."));
        EndCard();
    }

    private void DrawRelicStep(RelicStep step)
    {
        BeginCard("relic" + step.Id);
        var first = step.Items[0].ItemId;
        GameIcon(ItemIcon(first), 22); ImGui.SameLine(); ImGui.AlignTextToFramePadding();
        ImGui.TextColored(Gold, $"{step.Relic} · {step.Expansion}");
        ImGui.TextDisabled(L.T("Missão: {0}", step.Quest));
        ImGui.TextWrapped(L.T(step.Requirement));
        ImGui.Spacing();
        int Count(uint id) => EventInteraction.ItemCount(id);
        if (ImGui.BeginTable("items" + step.Id, 3, ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.RowBg, new System.Numerics.Vector2(CardWidth(), 0)))
        {
            ImGui.TableSetupColumn("item", ImGuiTableColumnFlags.WidthStretch, 3);
            ImGui.TableSetupColumn("zone", ImGuiTableColumnFlags.WidthStretch, 2);
            ImGui.TableSetupColumn("count", ImGuiTableColumnFlags.WidthFixed, 90 * ImGuiHelpers.GlobalScale);
            foreach (var item in step.Items)
            {
                var have = Count(item.ItemId);
                ImGui.TableNextRow();
                ImGui.TableNextColumn(); GameIcon(ItemIcon(item.ItemId), 20); ImGui.SameLine(); ImGui.AlignTextToFramePadding(); ImGui.TextUnformatted(ItemName(item.ItemId));
                ImGui.TableNextColumn(); ImGui.AlignTextToFramePadding();
                var unlocked = Destinations.Any(d => d.TerritoryId == item.Territory);
                if (unlocked) ImGui.TextUnformatted(TerritoryName(item.Territory));
                else ImGui.TextDisabled(L.T("{0} (sem aetheryte)", TerritoryName(item.Territory)));
                ImGui.TableNextColumn();
                Chip($"{Math.Min(have, item.Needed)}/{item.Needed}", have >= item.Needed ? Success : Gold);
            }
            ImGui.EndTable();
        }
        var missing = RelicCatalog.Missing(step, Count);
        ImGui.Spacing();
        if (missing.Count == 0) { ImGui.TextColored(Success, L.T("Tudo na bolsa para esta etapa.")); EndCard(); return; }
        ImGui.BeginDisabled(runner.IsRunning);
        PushPrimaryButton();
        var build = ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Route, L.T("Montar rota com o que falta") + "###build" + step.Id);
        ImGui.PopStyleColor(4);
        ImGui.EndDisabled();
        if (runner.IsRunning && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(L.T("Pare a sessão para trocar a rota."));
        Help(L.T("Substitui a rota pelas zonas que faltam, com a meta de itens de cada uma, e liga \"Encerrar a sessão quando todas as cotas forem cumpridas\"."));
        if (build) BuildRelicRoute(step, Count);
        EndCard();
    }

    // 1.8: Phantom crystal (quest "Final Phantasm"). Read from the game when the quest is active:
    // zones still open are ticked for you, with the FATE and monster progress of each. Otherwise the
    // player ticks the zones by hand and FatePilot counts the FATEs of the session (5 per zone).
    private readonly HashSet<uint> crystalZones = [];
    private bool crystalPrefilled;

    private void DrawPhantomCrystal()
    {
        BeginCard("relicCrystal");
        CardTitle(FontAwesomeIcon.Gem, L.T("Phantom · cristal (Dawntrail)"));
        var read = GameRuntime.ReadCrystal();
        var live = read is { QuestActive: true };
        if (live && !crystalPrefilled)
        {
            crystalPrefilled = true;
            crystalZones.Clear();
            foreach (var zone in PhantomCrystal.Zones.Where(z => PhantomCrystal.ZoneOpen(z, read!.Raw))) crystalZones.Add(zone);
        }
        if (live)
            ImGui.TextWrapped(L.T("Progresso lido do jogo (missão Final Phantasm). As zonas que ainda faltam já vêm marcadas; desmarque as que o seu cristal não pede."));
        else
        {
            ImGui.TextWrapped(L.T("Cada cristal pede {0} FATEs com nota máxima (ouro) por zona de Dawntrail. Marque as zonas que ainda faltam no seu cristal (Martial Memories).", PhantomCrystal.FatesNeeded));
            ImGui.TextColored(Gold, CrystalProblem(read));
            ImGui.TextDisabled(L.T("Enquanto isso, o FatePilot conta os FATEs desta sessão e a caça aos monstros fica parada."));
        }
        ImGui.Spacing();
        foreach (var territory in PhantomCrystal.Zones)
        {
            var on = crystalZones.Contains(territory);
            var unlocked = Destinations.Any(d => d.TerritoryId == territory);
            var label = unlocked ? TerritoryName(territory) : L.T("{0} (sem aetheryte)", TerritoryName(territory));
            if (ImGui.Checkbox(label + "###crystal" + territory, ref on))
            {
                if (on) crystalZones.Add(territory); else crystalZones.Remove(territory);
            }
            if (!live) continue;
            var tasks = PhantomCrystal.In(territory).ToList();
            var fate = tasks.First(t => t.Kind == CrystalTaskKind.Fate);
            var kills = tasks.Where(t => t.Kind == CrystalTaskKind.Kill).ToList();
            var fates = PhantomCrystal.Progress(fate, read!.Raw);
            var slain = kills.Count(t => PhantomCrystal.Done(t, read.Raw));
            ImGui.SameLine(260 * ImGuiHelpers.GlobalScale);
            Chip(L.T("FATEs {0}/{1}", fates, PhantomCrystal.FatesNeeded), fates >= PhantomCrystal.FatesNeeded ? Success : Gold);
            ImGui.SameLine();
            Chip(L.T("Monstros {0}/{1}", slain, kills.Count), slain >= kills.Count ? Success : Gold);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(string.Join("\n", kills.Select(k => (PhantomCrystal.Done(k, read.Raw) ? "✓ " : "· ") + k.Name)));
        }
        ImGui.Spacing();
        var o = config.Options;
        var hunt = o.HuntCrystalMonsters;
        if (ImGui.Checkbox(L.T("Caçar os monstros do cristal") + "###huntCrystal", ref hunt)) { o.HuntCrystalMonsters = hunt; SaveSettings(); }
        Help(L.T("O FatePilot vai até onde cada monstro que falta costuma aparecer, reconhece o monstro pelo jogo e luta com ele. Um monstro que falta e está à vista (até 50 yalms) é abatido antes de seguir para o FATE. Precisa da leitura do cristal."));
        if (hunt)
        {
            ImGui.Indent();
            if (ImGui.RadioButton(L.T("FATEs primeiro (caça entre um FATE e outro)") + "###huntFates", o.HuntOrder == CrystalHuntOrder.FatesFirst)) { o.HuntOrder = CrystalHuntOrder.FatesFirst; SaveSettings(); }
            if (ImGui.RadioButton(L.T("Monstros primeiro (mesmo com FATE ativo)") + "###huntMobs", o.HuntOrder == CrystalHuntOrder.MonstersFirst)) { o.HuntOrder = CrystalHuntOrder.MonstersFirst; SaveSettings(); }
            Help(L.T("Com os monstros primeiro, o FatePilot termina os monstros que faltam na zona antes de fazer os FATEs dela. Um monstro que não aparece perto do ponto conhecido fica para depois (5 minutos) e os FATEs seguem."));
            if (ImGui.RadioButton(L.T("Só os monstros (sem FATEs)") + "###huntOnly", o.HuntOrder == CrystalHuntOrder.MonstersOnly)) { o.HuntOrder = CrystalHuntOrder.MonstersOnly; SaveSettings(); }
            Help(L.T("Não faz FATEs. Ao iniciar, o FatePilot monta sozinho a rota com as zonas de Dawntrail onde ainda falta algum monstro (a rota da página Rota não é usada), caça os que faltam em cada zona, segue para a próxima e encerra a sessão quando todos forem abatidos."));
            if (o.HuntOrder == CrystalHuntOrder.MonstersOnly)
            {
                if (!live) ImGui.TextColored(Gold, L.T("Sem a leitura do cristal, a caça só de monstros não começa."));
                else
                {
                    var hunt2 = PhantomCrystal.HuntRoute(read!.Raw, Destinations);
                    ImGui.TextDisabled(hunt2.Count == 0
                        ? L.T("Nenhum monstro falta nas zonas com aetheryte desbloqueado.")
                        : L.T("Ao iniciar: {0}.", string.Join(" → ", hunt2.Select(d => TerritoryName(d.TerritoryId)))));
                }
            }
            ImGui.Unindent();
        }
        if (o.PhantomCrystal)
        {
            var use = true;
            if (ImGui.Checkbox(L.T("A rota usa o progresso do cristal como meta") + "###useCrystal", ref use) && !use) { o.PhantomCrystal = false; SaveSettings(); }
        }
        if (live) ImGui.TextDisabled(L.T("Leitura do jogo: {0}", string.Join(" ", read!.Raw.Select(v => v.ToString("X4")))));
        ImGui.Spacing();
        var ready = crystalZones.Count > 0;
        if (!ready) ImGui.TextColored(Gold, L.T("Marque pelo menos uma zona."));
        ImGui.BeginDisabled(runner.IsRunning || !ready);
        PushPrimaryButton();
        var build = ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Route, L.T("Montar rota do cristal") + "###buildCrystal");
        ImGui.PopStyleColor(4);
        ImGui.EndDisabled();
        if (runner.IsRunning && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(L.T("Pare a sessão para trocar a rota."));
        Help(L.T("Substitui a rota pelas zonas marcadas e liga \"Encerrar a sessão quando todas as cotas forem cumpridas\". Com a leitura do cristal, cada zona termina quando o jogo contar os 5 FATEs (e os monstros, se a caça estiver ligada); sem ela, quando a sessão concluir 5 FATEs na zona."));
        if (build) BuildCrystalRoute();
        EndCard();
    }

    // 1.8.1: why the crystal can't be read, in the player's terms.
    private static string CrystalProblem(CrystalState? read) => read switch
    {
        null => L.T("Não foi possível ler o progresso de missões do jogo."),
        { QuestComplete: true } => L.T("A missão Final Phantasm já foi concluída neste personagem."),
        { QuestAccepted: true } => L.T("A missão Final Phantasm está aceita, mas o jogo ainda não carregou o progresso do cristal. Abra o cristal (Martial Memories) uma vez ou troque de zona. Missões com progresso carregado: {0}.",
            read.Tracked.Count == 0 ? "—" : string.Join(", ", read.Tracked)),
        _ => L.T("A missão Final Phantasm não está aceita neste personagem. Aceite-a para que o FatePilot leia o cristal."),
    };

    private void BuildCrystalRoute()
    {
        var route = new List<Destination>();
        var locked = new List<string>();
        foreach (var territory in PhantomCrystal.Zones.Where(crystalZones.Contains))
        {
            if (Destinations.FirstOrDefault(d => d.TerritoryId == territory) is { } destination) route.Add(destination);
            else locked.Add(TerritoryName(territory));
        }
        if (route.Count == 0) { relicNotice = L.T("Nenhuma zona que falta tem aetheryte desbloqueado: {0}.", string.Join(", ", locked)); return; }
        var o = config.Options;
        o.Route = route;
        o.ItemGoals = [];
        o.FateQuota = RelicCatalog.CrystalQuota(route.Select(d => d.TerritoryId));
        o.PhantomCrystal = true;
        o.StopWhenQuotasDone = true;
        RouteEditedByHand();
        o.FollowLevelRoute = false;
        SaveSettings();
        relicNotice = locked.Count == 0
            ? L.T("Rota montada: {0} zonas para {1}.", route.Count, "Phantom")
            : L.T("Rota montada: {0} zonas para {1}. Sem aetheryte desbloqueado (fora da rota): {2}.", route.Count, "Phantom", string.Join(", ", locked));
        page = Page.Route;
    }
    private void BuildRelicRoute(RelicStep step, Func<uint, int> count)
    {
        var goals = RelicCatalog.Goals(step, count);
        var route = new List<Destination>();
        var locked = new List<string>();
        foreach (var territory in goals.Select(g => g.Territory).Distinct())
        {
            if (Destinations.FirstOrDefault(d => d.TerritoryId == territory) is { } destination) route.Add(destination);
            else locked.Add(TerritoryName(territory));
        }
        if (route.Count == 0) { relicNotice = L.T("Nenhuma zona que falta tem aetheryte desbloqueado: {0}.", string.Join(", ", locked)); return; }
        var o = config.Options;
        o.Route = route;
        o.ItemGoals = goals.Where(g => route.Any(d => d.TerritoryId == g.Territory)).ToList();
        o.FateQuota = [];
        o.PhantomCrystal = false;
        o.StopWhenQuotasDone = true;
        RouteEditedByHand();
        o.FollowLevelRoute = false;
        SaveSettings();
        relicNotice = locked.Count == 0
            ? L.T("Rota montada: {0} zonas para {1}.", route.Count, step.Relic)
            : L.T("Rota montada: {0} zonas para {1}. Sem aetheryte desbloqueado (fora da rota): {2}.", route.Count, step.Relic, string.Join(", ", locked));
        page = Page.Route;
    }
}
