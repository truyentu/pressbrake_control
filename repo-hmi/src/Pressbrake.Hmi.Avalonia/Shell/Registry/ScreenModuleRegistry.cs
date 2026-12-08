using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Pressbrake.Hmi.Avalonia.Features.Navigation;
using Pressbrake.Hmi.Avalonia.Pages;

namespace Pressbrake.Hmi.Avalonia.Shell.Registry;

/// <summary>
/// Contract for a vertically sliced screen module participating in the Strangler migration.
/// </summary>
public interface IScreenModule
{
    string ScreenId { get; }

    IReadOnlyList<string> AdditionalScreenIds => [];

    Type ViewModelType { get; }

    bool UsesFullBleedIndustrialChrome { get; }

    Control CreateView(object viewModel);
}

/// <summary>
/// Central registry mapping migrated feature modules and legacy <c>Pages/*</c> fallbacks
/// to Avalonia <see cref="DataTemplates"/> without central switch tables in the shell window.
/// </summary>
public static class ScreenModuleRegistry
{
    private static readonly object Sync = new();
    private static readonly List<IScreenModule> Modules =
    [
        new NavMenuScreenModule(),
    ];

    public static IReadOnlyList<IScreenModule> RegisteredModules
    {
        get
        {
            lock (Sync)
            {
                return Modules.ToArray();
            }
        }
    }

    public static void Register(IScreenModule module)
    {
        ArgumentNullException.ThrowIfNull(module);
        lock (Sync)
        {
            Modules.RemoveAll(m =>
                string.Equals(m.ScreenId, module.ScreenId, StringComparison.OrdinalIgnoreCase)
                || m.ViewModelType == module.ViewModelType);
            Modules.Add(module);
        }
    }

    public static bool IsFullBleedScreen(string? screenId, object? pageVm)
    {
        lock (Sync)
        {
            if (pageVm is not null)
            {
                foreach (var module in Modules)
                {
                    if (module.ViewModelType.IsInstanceOfType(pageVm))
                    {
                        return module.UsesFullBleedIndustrialChrome;
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(screenId))
            {
                foreach (var module in Modules)
                {
                    if (MatchesScreenId(module, screenId))
                    {
                        return module.UsesFullBleedIndustrialChrome;
                    }
                }
            }

            return false;
        }
    }

    private static bool MatchesScreenId(IScreenModule module, string screenId) =>
        string.Equals(module.ScreenId, screenId, StringComparison.OrdinalIgnoreCase)
        || module.AdditionalScreenIds.Any(s => string.Equals(s, screenId, StringComparison.OrdinalIgnoreCase));

    public static void RegisterTemplates(DataTemplates templates)
    {
        ArgumentNullException.ThrowIfNull(templates);

        var claimedTypes = new HashSet<Type>();
        IScreenModule[] snapshot;
        lock (Sync)
        {
            snapshot = Modules.ToArray();
        }

        foreach (var module in snapshot)
        {
            var captured = module;
            claimedTypes.Add(captured.ViewModelType);
            templates.Add(new FuncDataTemplate(
                captured.ViewModelType,
                (vm, _) => vm is null ? null : captured.CreateView(vm)));
        }

        RegisterLegacyFallback<Pb01NumericalViewModel>(templates, claimedTypes, vm => new Pb01NumericalView(vm));
        RegisterLegacyFallback<Pb01Preview2D3DViewModel>(templates, claimedTypes, vm => new Pb01Preview2D3DView(vm));
        RegisterLegacyFallback<Pb02ProgramsViewModel>(templates, claimedTypes, vm => new Pb02ProgramsView(vm));
        RegisterLegacyFallback<Pb03BendListViewModel>(templates, claimedTypes, vm => new Pb03BendListView(vm));
        RegisterLegacyFallback<Pb04AttributesViewModel>(templates, claimedTypes, vm => new Pb04AttributesView(vm));
        RegisterLegacyFallback<Pb05PunchesViewModel>(templates, claimedTypes, vm => new Pb05PunchesView(vm));
        RegisterLegacyFallback<Pb06DiesViewModel>(templates, claimedTypes, vm => new Pb06DiesView(vm));
        RegisterLegacyFallback<Pb07MaterialsViewModel>(templates, claimedTypes, vm => new Pb07MaterialsView(vm));
        RegisterLegacyFallback<Pb07CustomViewModel>(templates, claimedTypes, vm => new Pb07CustomView(vm));
        RegisterLegacyFallback<Pb08CorrectionsViewModel>(templates, claimedTypes, vm => new Pb08CorrectionsView(vm));
        RegisterLegacyFallback<Pb09ManualViewModel>(templates, claimedTypes, vm => new Pb09ManualView(vm));
        RegisterLegacyFallback<Pb10StatusViewModel>(templates, claimedTypes, vm => new Pb10StatusView(vm));
        RegisterLegacyFallback<Pb11PreferencesViewModel>(templates, claimedTypes, vm => new Pb11PreferencesView(vm));
        RegisterLegacyFallback<Pb11CustomizationViewModel>(templates, claimedTypes, vm => new Pb11CustomizationView(vm));
        RegisterLegacyFallback<Pb12MessagesViewModel>(templates, claimedTypes, vm => new Pb12MessagesView(vm));
        RegisterLegacyFallback<NavMenuViewModel>(templates, claimedTypes, vm => new NavMenuView(vm));
        RegisterLegacyFallback<TransferViewModel>(templates, claimedTypes, vm => new TransferView(vm));
        RegisterLegacyFallback<BackupRestoreViewModel>(templates, claimedTypes, vm => new BackupRestoreView(vm));
        RegisterLegacyFallback<InformationViewModel>(templates, claimedTypes, vm => new InformationView(vm));
        RegisterLegacyFallback<StatisticsViewModel>(templates, claimedTypes, vm => new StatisticsView(vm));
        RegisterLegacyFallback<ServiceLogsViewModel>(templates, claimedTypes, vm => new ServiceLogsView(vm));
        RegisterLegacyFallback<ParametersQuitViewModel>(templates, claimedTypes, vm => new ParametersQuitView(vm));
    }

    private static void RegisterLegacyFallback<TViewModel>(
        DataTemplates templates,
        HashSet<Type> claimedTypes,
        Func<TViewModel, Control> factory)
        where TViewModel : class
    {
        if (claimedTypes.Contains(typeof(TViewModel)))
        {
            return;
        }

        templates.Add(new FuncDataTemplate<TViewModel>((vm, _) => vm is null ? null : factory(vm)));
    }
}
