using Avalonia.Controls;
using Pressbrake.Hmi.Avalonia.Features.DelemCad;
using Pressbrake.Hmi.Avalonia.Features.DelemProduction;
using Pressbrake.Hmi.Avalonia.Features.DelemSystem;
using Pressbrake.Hmi.Avalonia.Features.DelemToolAndSeq;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Modular mode descriptor for UI-V2 <c>DM01..DM10</c> screens (<c>inspire-implement</c> registry rule).
/// </summary>
public interface IDelemModeModule
{
    string ModeId { get; }
    bool UsesShared3DDock { get; }
    Control View { get; }
    void Refresh();
}

public sealed class DelemModeModuleEntry(
    string modeId, bool usesShared3DDock, Control view, Action refresh) : IDelemModeModule
{
    public string ModeId { get; } = modeId;
    public bool UsesShared3DDock { get; } = usesShared3DDock;
    public Control View { get; } = view;
    public void Refresh() => refresh();
}

public sealed class DelemModeRegistry
{
    private readonly Dictionary<string, IDelemModeModule> _byId = new(StringComparer.Ordinal);
    private readonly IDelemModeModule _fallback;

    public DelemModeRegistry(DelemShellViewModel vm, DelemRight3DAndToolDock sharedDock)
    {
        var dm01 = new Dm01ProductsModeView(vm);
        var dm02 = new Dm02DrawingModeView(vm);
        var dm03 = new Dm03ToolSetupModeView(vm);
        var dm04 = new Dm04BendSeqModeView(vm);
        var dm05 = new Dm05ProgramModeView(vm, sharedDock);
        var dm06 = new Dm06AutoModeView(vm, sharedDock);
        var dm07 = new Dm07ManualModeView(vm, sharedDock);
        var dm08 = new Dm08SettingsModeView(vm);
        var dm09 = new Dm09MachineModeView(vm);
        var dm10 = new Dm10HelpModeView(vm);

        IDelemModeModule[] all =
        [
            new DelemModeModuleEntry("DM01-PRODUCTS", false, dm01, dm01.Refresh),
            new DelemModeModuleEntry("DM02-DRAWING", false, dm02, dm02.Refresh),
            new DelemModeModuleEntry("DM03-TOOL-SETUP", false, dm03, dm03.Refresh),
            new DelemModeModuleEntry("DM04-BEND-SEQ", false, dm04, dm04.Refresh),
            new DelemModeModuleEntry("DM05-PROGRAM", true, dm05, dm05.Refresh),
            new DelemModeModuleEntry("DM06-AUTO", true, dm06, dm06.Refresh),
            new DelemModeModuleEntry("DM07-MANUAL", true, dm07, dm07.Refresh),
            new DelemModeModuleEntry("DM08-SETTINGS", false, dm08, dm08.Refresh),
            new DelemModeModuleEntry("DM09-MACHINE", false, dm09, dm09.Refresh),
            new DelemModeModuleEntry("DM10-HELP", false, dm10, dm10.Refresh),
        ];
        foreach (var mod in all) _byId[mod.ModeId] = mod;
        _fallback = _byId["DM06-AUTO"];
    }

    public IReadOnlyCollection<IDelemModeModule> All => _byId.Values;
    public IDelemModeModule Resolve(string modeId) =>
        _byId.TryGetValue(modeId, out var mod) ? mod : _fallback;
}
