using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record NavMenuEntry(string Id, string LabelKey, string Target);

public sealed class NavMenuViewModel : IDisposable
{
    private static readonly IReadOnlyList<NavMenuEntry> RootItems = [new("NM01", "nav.manual", "PB09"), new("NM02", "nav.more", "MORE"), new("NM03", "nav.quit", "PARAMETERS-QUIT")];
    private static readonly IReadOnlyList<NavMenuEntry> MoreItems = [new("NM04", "nav.prefs", "PB11-P1"), new("NM05", "nav.service", "SERVICE"), new("NM06", "nav.transfer", "TRANSFER")];
    private static readonly IReadOnlyList<NavMenuEntry> ServiceItems = [new("NM07", "nav.params", "PARAMETERS-QUIT"), new("NM08", "nav.info", "INFORMATION"), new("NM09", "nav.stats", "STATISTICS"), new("NM10", "nav.logs", "SERVICE-LOGS"), new("NM11", "nav.backup", "BACKUP-RESTORE")];

    public NavMenuViewModel(KioskShellViewModel shell, string? initialTier = null)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        RestoreTier(initialTier);
    }

    public KioskShellViewModel Shell { get; }
    public string CurrentTier { get; private set; } = "ROOT";
    public IReadOnlyList<NavMenuEntry> VisibleItems => CurrentTier switch { "MORE" => MoreItems, "SERVICE" => ServiceItems, _ => RootItems };
    public string TierTitleKey => CurrentTier switch { "MORE" => "nav.more_tier", "SERVICE" => "nav.service_tier", _ => "nav.root" };
    public string? LastGateCode { get; private set; }
    public string? LastTargetScreenId { get; private set; }

    internal void RestoreTier(string? tier) { if (tier is "ROOT" or "MORE" or "SERVICE") CurrentTier = tier; }

    public string GetItemGateStatus(string itemId) => itemId switch
    {
        "NM03" => "OPEN_QUIT_SEMANTICS",
        "NM07" => "OPEN_PARAMETER_SCHEMA_AND_ACCESS",
        "NM10" => "OPEN_LOGS_DESTINATION",
        "NM18" or "NM19" => "OPEN_OPTIONAL_CUSTOMIZATION_SCOPE",
        "NM20" => "APPROVED_NAVIGATION_POLICY",
        "NM00" or "NM01" or "NM02" or "NM04" or "NM05" or "NM06" or "NM08" or "NM09" or "NM11" or "NM12" or "NM13" or "NM14" or "NM15" or "NM16" or "NM17" => "APPROVED_NAVIGATION",
        _ => "UNKNOWN_MENU_ITEM"
    };

    public bool SelectItem(string itemId)
    {
        if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return false;
        var entry = itemId switch { "NM18" => new NavMenuEntry("NM18", "pb11.p5", "PB11-P5"), "NM19" => new NavMenuEntry("NM19", "pb11.p6", "PB11-P6"), _ => VisibleItems.FirstOrDefault(x => x.Id == itemId) };
        if (entry is null) return false;
        if (itemId is "NM02" or "NM05") { CurrentTier = entry.Target; LastGateCode = null; LastTargetScreenId = null; Shell.RaiseShellChanged(); return true; }
        string gate = GetItemGateStatus(itemId); LastTargetScreenId = entry.Target;
        object? vm = itemId switch { "NM03" => new ParametersQuitViewModel(Shell, "QUIT"), "NM07" => new ParametersQuitViewModel(Shell, "PARAMETERS"), _ => Shell.CreatePageViewModel(entry.Target) };
        if (vm is not null) { LastGateCode = gate; return Shell.NavigateTo(entry.Target, vm, focusElementId: CurrentTier, rawBuffer: itemId == "NM03" ? "QUIT" : itemId == "NM07" ? "PARAMETERS" : null); }
        LastGateCode = gate == "APPROVED_NAVIGATION" ? "DESTINATION_PENDING_UNIT" : gate;
        Shell.RaiseShellChanged(); return false;
    }

    public bool BackOrClose()
    {
        if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return false;
        if (CurrentTier == "SERVICE") { CurrentTier = "MORE"; LastGateCode = null; Shell.RaiseShellChanged(); return true; }
        if (CurrentTier == "MORE") { CurrentTier = "ROOT"; LastGateCode = null; Shell.RaiseShellChanged(); return true; }
        return Shell.ReturnStack.Count > 0 ? Shell.ReturnToCaller(Shell.CreatePageViewModel) : Shell.NavigateTo("PB01", pushReturnTicket: false);
    }

    public void Dispose() { }
}
