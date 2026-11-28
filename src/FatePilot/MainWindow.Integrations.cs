using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using FatePilot.Core;

namespace FatePilot;

// 1.6: Integrations page — GardenPilot (same author) and the garden breaks between FATEs.
internal sealed partial class MainWindow
{
    private void DrawIntegrations()
    {
        var o = config.Options;
        var garden = GameRuntime.ReadGarden();
        var scale = ImGuiHelpers.GlobalScale;

        BeginCard("gardenLink");
        CardTitle(FontAwesomeIcon.Seedling, "GardenPilot");
        if (garden == null)
        {
            Chip(L.T("Não instalado"), Muted);
            ImGui.TextWrapped(L.T("Instale e ative o GardenPilot para o FatePilot pausar os FATEs e cuidar do seu jardim. Cada plugin continua funcionando sozinho."));
        }
        else if (!garden.Compatible)
        {
            Chip(L.T("Versão incompatível"), Danger);
            ImGui.TextWrapped(L.T("O GardenPilot usa a versão {0} da integração e este FatePilot conhece a {1}. Atualize o plugin mais antigo; até lá, nada é chamado.", garden.ApiVersion, GardenLink.SupportedApi));
        }
        else
        {
            Chip(L.T("Conectado"), Success);
            ImGui.SameLine();
            ImGui.TextWrapped(garden.Summary);
            ImGui.TextDisabled(garden.SecondsUntilDeadline switch
            {
                null => L.T("Nenhum prazo conhecido. Cuide do jardim uma vez com o GardenPilot para ele aprender os prazos."),
                <= 0 => L.T("O jardim precisa de cuidado agora ({0} colheitas prontas).", garden.ReadyCount),
                { } s => L.T("Próximo cuidado em {0} ({1} colheitas prontas).", FormatDuration(s), garden.ReadyCount),
            });
            if (garden.Busy) ImGui.TextWrapped(L.T("GardenPilot trabalhando: {0}", garden.Status));
        }
        EndCard();

        BeginCard("gardenBreaks");
        CardTitle(FontAwesomeIcon.History, L.T("Pausas para o jardim"));
        ImGui.BeginDisabled(garden is not { Compatible: true } && !o.GardenCare);
        var care = o.GardenCare;
        if (ImGui.Checkbox(L.T("Cuidar do jardim durante a sessão de FATEs"), ref care)) { o.GardenCare = care; SaveSettings(); }
        ImGui.EndDisabled();
        Help(L.T("Só entre um FATE e outro: nunca no meio de um FATE nem durante a espera de uma cadeia."));
        ImGui.BeginDisabled(!o.GardenCare);
        var margin = o.GardenMarginMinutes;
        ImGui.SetNextItemWidth(220 * scale);
        if (ImGui.SliderInt(L.T("Margem antes do prazo"), ref margin, 0, 240, L.T("%d min"))) { o.GardenMarginMinutes = margin; SaveSettings(); }
        Help(L.T("O FatePilot vai ao jardim quando faltar esse tempo para o prazo do GardenPilot. Colheita pronta conta como prazo agora."));
        var house = o.GardenFreeCompanyHouse ? 1 : 0;
        string[] houses = [L.T("Sua casa"), L.T("Casa da companhia livre")];
        ImGui.SetNextItemWidth(220 * scale);
        if (ImGui.Combo(L.T("Jardim em"), ref house, houses, houses.Length)) { o.GardenFreeCompanyHouse = house == 1; SaveSettings(); }
        var after = (int)o.GardenAfter;
        string[] afters = [L.T("Voltar para a mesma zona e instância"), L.T("Seguir para a próxima zona da rota"), L.T("Encerrar a sessão")];
        ImGui.SetNextItemWidth(220 * scale);
        if (ImGui.Combo(L.T("Depois do jardim"), ref after, afters, afters.Length)) { o.GardenAfter = (GardenAfter)after; SaveSettings(); }
        ImGui.EndDisabled();
        EndCard();

        BeginCard("gardenHow");
        CardTitle(FontAwesomeIcon.InfoCircle, L.T("Como a pausa funciona"));
        ImGui.TextWrapped(L.T("1. O FATE termina e o FatePilot confere o prazo do jardim."));
        ImGui.TextWrapped(L.T("2. O módulo de viagens leva você até a porta da casa, do lado de fora (o teleporte é pago normalmente e não entra no limite de gastos do FatePilot)."));
        ImGui.TextWrapped(L.T("3. O GardenPilot cuida dos vasos e colhe o que estiver pronto. O FatePilot não move nem clica em nada enquanto isso."));
        ImGui.TextWrapped(L.T("4. Ao terminar, ou depois de 10 minutos, o FatePilot volta para a rota. O status sempre mostra o motivo."));
        EndCard();
    }

    private static string FormatDuration(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalHours >= 1 ? L.T("{0} h {1} min", (int)t.TotalHours, t.Minutes) : L.T("{0} min", Math.Max(1, t.Minutes));
    }
}
