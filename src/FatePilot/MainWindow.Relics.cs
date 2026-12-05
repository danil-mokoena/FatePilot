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

    // Phantom crystal: the player ticks the 5 Dawntrail zones the crystal names; 5 FATEs in each.
    private readonly HashSet<uint> crystalZones = [];

    private void DrawPhantomCrystal()
    {
        BeginCard("relicCrystal");
        CardTitle(FontAwesomeIcon.Gem, L.T("Phantom · cristal (Dawntrail)"));
        ImGui.TextWrapped(L.T("Cada cristal pede {0} FATEs com nota máxima (ouro) em {1} das 6 zonas de Dawntrail. Marque só as zonas que ainda faltam no seu cristal (Martial Memories).", RelicCatalog.PhantomCrystalFates, RelicCatalog.PhantomCrystalZoneCount));
        ImGui.TextDisabled(L.T("O FatePilot conta FATEs concluídos, mas não consegue ler a nota. Se algum não sair ouro, aumente a cota da zona na página Rota."));
        ImGui.Spacing();
        foreach (var territory in RelicCatalog.PhantomCrystalZones)
        {
            var on = crystalZones.Contains(territory);
            var unlocked = Destinations.Any(d => d.TerritoryId == territory);
            var label = unlocked ? TerritoryName(territory) : L.T("{0} (sem aetheryte)", TerritoryName(territory));
            if (ImGui.Checkbox(label + "###crystal" + territory, ref on))
            {
                if (on) crystalZones.Add(territory); else crystalZones.Remove(territory);
            }
        }
        ImGui.Spacing();
        var ready = crystalZones.Count is > 0 and <= RelicCatalog.PhantomCrystalZoneCount;
        if (crystalZones.Count == 0) ImGui.TextColored(Gold, L.T("Marque pelo menos uma zona."));
        else if (!ready) ImGui.TextColored(Gold, L.T("Um cristal pede no máximo {0} zonas.", RelicCatalog.PhantomCrystalZoneCount));
        ImGui.BeginDisabled(runner.IsRunning || !ready);
        PushPrimaryButton();
        var build = ImGuiComponents.IconButtonWithText(FontAwesomeIcon.Route, L.T("Montar rota do cristal") + "###buildCrystal");
        ImGui.PopStyleColor(4);
        ImGui.EndDisabled();
        if (runner.IsRunning && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(L.T("Pare a sessão para trocar a rota."));
        Help(L.T("Substitui a rota pelas zonas marcadas, com cota de {0} FATEs em cada uma, e liga \"Encerrar a sessão quando todas as cotas forem cumpridas\". A contagem começa no Start.", RelicCatalog.PhantomCrystalFates));
        if (build) BuildCrystalRoute();
        EndCard();
    }

    private void BuildCrystalRoute()
    {
        var route = new List<Destination>();
        var locked = new List<string>();
        foreach (var territory in RelicCatalog.PhantomCrystalZones.Where(crystalZones.Contains))
        {
            if (Destinations.FirstOrDefault(d => d.TerritoryId == territory) is { } destination) route.Add(destination);
            else locked.Add(TerritoryName(territory));
        }
        if (route.Count == 0) { relicNotice = L.T("Nenhuma zona que falta tem aetheryte desbloqueado: {0}.", string.Join(", ", locked)); return; }
        var o = config.Options;
        o.Route = route;
        o.ItemGoals = [];
        o.FateQuota = RelicCatalog.CrystalQuota(route.Select(d => d.TerritoryId));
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
