using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

internal sealed record MachineSettingsPreviewPin(
    string Section,
    long ExpectedRev,
    MachineDriveConfigDto PinnedDrive,
    MachineCalibrationLimitsDto PinnedCalib,
    string MachineId,
    string ProfileCode,
    string SessionEpoch,
    string BootId,
    string AuthSessionId,
    UserRole Role)
{
    private static readonly JsonSerializerOptions WireJson =
        new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };

    public static MachineSettingsPreviewPin Capture(MachineSettingsViewModel vm, FullStateSnapshotDto s) =>
        new(
            vm.ActiveSection,
            vm.IsDriveSection ? vm.StoredDrive.Revision : vm.StoredCalib.Revision,
            vm.DraftDrive,
            vm.DraftCalib,
            s.MachineId,
            vm.Shell.CurrentProfileCode,
            vm.Shell.SessionEpoch,
            s.CurrentBootId,
            s.Auth.SessionId,
            vm.Shell.CurrentRole);

    public (string Cmd, string Payload) BuildPayload(bool preview) => Section == "DRIVE"
        ? (preview ? "MachineSettingsPreviewDrive" : "MachineSettingsApplyDrive",
           JsonSerializer.Serialize(new { ExpectedRevision = ExpectedRev, Drive = PinnedDrive }, ContractJson.DefaultOptions))
        : (preview ? "MachineSettingsPreviewCalib" : "MachineSettingsApplyCalib",
           JsonSerializer.Serialize(new { ExpectedRevision = ExpectedRev, Calib = PinnedCalib }, ContractJson.DefaultOptions));

    public static T? ParseData<T>(CommandResult r) where T : class
    {
        if (r.ValidationErrors.FirstOrDefault(e => e.StartsWith("DATA:", StringComparison.Ordinal)) is not { } d) return null;
        try { return JsonSerializer.Deserialize<T>(d[5..], WireJson); } catch { return null; }
    }

    public static string FirstErr(CommandResult r, string fb) =>
        r.ValidationErrors.FirstOrDefault(e => !e.StartsWith("DATA:", StringComparison.Ordinal)) ?? fb;
}
