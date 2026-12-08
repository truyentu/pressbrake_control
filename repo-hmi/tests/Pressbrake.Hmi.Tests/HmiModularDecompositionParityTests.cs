using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Features.Operations;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Rendering;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class HmiModularDecompositionParityTests
{
    private static PartProgramDto MakeSamplePart(string partId = "PART-M4U2-01") => new(
        partId, "M4-U2 Parity Part", 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "EN", false,
        [new BendStepDto(1, 90.0, 500.0, 80.0, 15.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    [Fact]
    public void PublicApiSurface_AndGpuCap_ArePreservedAfterHmiDecomposition()
    {
        Assert.Equal(128L * 1024 * 1024, HmiAppBuilder.MaxGpuCacheBytes);
        Assert.Equal(128L * 1024 * 1024, HmiAppBuilder.CreateSkiaOptions().MaxGpuResourceSizeBytes);

        var hmiAsm = typeof(KioskShellViewModel).Assembly;
        string[] expectedTypes =
        [
            "Pressbrake.Hmi.Avalonia.Shell.WorkingBendState",
            "Pressbrake.Hmi.Avalonia.Shell.CorrectionHistoryEntry",
            "Pressbrake.Hmi.Avalonia.Shell.BendListUndoRecord",
            "Pressbrake.Hmi.Avalonia.Shell.WorkingPartState",
            "Pressbrake.Hmi.Avalonia.Shell.KioskShellViewModel",
            "Pressbrake.Hmi.Avalonia.Shell.MessageIngestRequest",
            "Pressbrake.Hmi.Avalonia.Shell.MessageEventRecord",
            "Pressbrake.Hmi.Avalonia.Shell.ResetTicket",
            "Pressbrake.Hmi.Avalonia.Shell.DeletePreviewTicket",
            "Pressbrake.Hmi.Avalonia.Shell.IndexationWizardState",
            "Pressbrake.Hmi.Avalonia.Shell.AdminAuditEntry",
            "Pressbrake.Hmi.Avalonia.Shell.MessageCenterStore",
            "Pressbrake.Hmi.Avalonia.Pages.Pb01Preview2D3DViewModel",
            "Pressbrake.Hmi.Avalonia.Features.Operations.Pb09ScreenModule",
            "Pressbrake.Hmi.Avalonia.Features.Operations.Pb09ManualSurfaceView"
        ];
        foreach (string fullName in expectedTypes)
            Assert.NotNull(hmiAsm.GetType(fullName));

        Assert.NotNull(typeof(KioskShellViewModel).GetMethod("NavigateTo"));
        Assert.NotNull(typeof(KioskShellViewModel).GetMethod("ReturnToCaller"));
        Assert.NotNull(typeof(KioskShellViewModel).GetMethod("TryIngestSimFrame"));
        Assert.NotNull(typeof(KioskShellViewModel).GetMethod("SwitchMachineProfileAsync"));
        Assert.NotNull(typeof(MessageCenterStore).GetMethod("TryIngestEvent"));
        Assert.NotNull(typeof(MessageCenterStore).GetMethod("AcknowledgeEventAsync"));
        Assert.NotNull(typeof(Pb01Preview2D3DViewModel).GetMethod("SelectMode"));
    }

    [AvaloniaFact]
    public async Task CrossSliceSmoke_ShellMessageCenterAndPreview2D3D_PreserveBehavior()
    {
        long nowMs = 10_000;
        string pipeName = $"pb-m4u2-smoke-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer(
            "PB-M4U2-01", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-m4u2", pipeName: pipeName, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        shell.SetMachineStoppedForSession(true);
        shell.SetRoleForSession(UserRole.Service);

        var wp = WorkingPartState.FromDto(MakeSamplePart());
        var roundTrip = wp.ToDto("EN");
        Assert.Equal("PART-M4U2-01", roundTrip.PartId);
        Assert.Single(roundTrip.Bends);
        shell.LoadWorkingPart(wp, "B-1");
        Assert.True(shell.NavigateTo("PB01-PREVIEW-2D3D"));

        using var preview = new Pb01Preview2D3DViewModel(shell);
        Assert.Equal("2D", preview.EffectiveMode);
        preview.SimulateGlUnavailable = true;
        Assert.True(preview.SelectMode("3D"));
        Assert.Equal("2D", preview.EffectiveMode);
        Assert.Equal("GL_CONTEXT_UNAVAILABLE", preview.FallbackReasonCode);
        preview.Orbit(15.0, 10.0);
        preview.ZoomBy(2.0);
        preview.Pan(5.0, -5.0);
        preview.ResetCamera();
        Assert.Equal(SceneCameraState.Default, preview.Camera);

        var okIngest = shell.Messages.TryIngestEvent(
            new MessageIngestRequest("rcp-m4u2-1", "SIM-INTERLOCK", SourceSequence: 1),
            out var rec, out var err);
        Assert.True(okIngest);
        Assert.Null(err);
        Assert.NotNull(rec);
        Assert.True(rec!.IsLatched);

        Assert.True(shell.Messages.TryClearSourceCondition("SIM_SOURCE", shell.SessionEpoch, 2, "SIM-INTERLOCK", "SIM_MACHINE", out _));
        shell.Messages.RecordVerifiedRecovery("SIM_SOURCE", shell.SessionEpoch, 3, nowMs);
        var (ackOk, ackErr) = await shell.Messages.AcknowledgeEventAsync(rec.EventId);
        Assert.True(ackOk);
        Assert.Null(ackErr);
        Assert.True(shell.ReturnToCaller());
    }

    [AvaloniaFact]
    public async Task Pb09ManualSurfaceView_PreservesNamedControlsAndNameScope_AndFilesStayUnderLimit()
    {
        long nowMs = 6_000;
        string pipeName = $"pb-m4u2-pb09-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer(
            "PB-M4U2-02", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: () => nowMs);
        server.Start();
        await using var client = new LocalIpcClient("hmi-m4u2-pb09", pipeName: pipeName, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        var vm = new Pb09ManualViewModel(shell);
        var scope = new NameScope();
        var view = new Pb09ManualSurfaceView(vm, scope);

        string[] requiredNames =
        [
            "Pb09_BrandBtn", "Pb09_StatusZoneBtn", "Pb09_MenuBtn",
            "Pb09_TitleText", "Pb09_BeamActualText", "Pb09_BeamY1Text", "Pb09_BeamY2Text",
            "Pb09_BeamUpHoldBtn", "Pb09_BeamScopeLinkedBtn", "Pb09_BeamScopeY1OnlyBtn", "Pb09_BeamScopeY2OnlyBtn",
            "Pb09_ManualForceBtn", "Pb09_UpperClampBtn", "Pb09_LowerClampBtn", "Pb09_CrowningBtn", "Pb09_RightTabBtn",
            "Pb09_Axis_X", "Pb09_Axis_R", "Pb09_Axis_Z1", "Pb09_Axis_Z2",
            "Pb09_SelectedAxisActualText", "Pb09_AxisMinusHoldBtn", "Pb09_AxisPlusHoldBtn",
            "Pb09_ManualMenuModal", "Pb09_MenuReturnBtn", "Pb09_MenuStatusBtn", "Pb09_MenuCloseBtn",
            "Pb09_StopBtn"
        ];
        foreach (string ctrlName in requiredNames)
            Assert.NotNull(scope.Find(ctrlName));

        Assert.Equal(1280, view.Width);
        Assert.Equal(800, view.Height);

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Pressbrake.Hmi.Avalonia")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        string srcRoot = Path.Combine(dir!.FullName, "src", "Pressbrake.Hmi.Avalonia");
        string[] m4u2Files =
        [
            "Shell/KioskShellViewModel.cs",
            "Shell/State/WorkingBendState.cs",
            "Shell/State/WorkingPartState.cs",
            "Shell/State/KioskShellViewModel.AuthAndSettings.cs",
            "Shell/State/KioskShellViewModel.Navigation.cs",
            "Shell/State/KioskShellViewModel.TelemetryAndSync.cs",
            "Shell/MessageCenterStore.cs",
            "Shell/Messages/MessageCenterContracts.cs",
            "Shell/Messages/MessageCenterStore.Catalogue.cs",
            "Shell/Messages/MessageCenterStore.Ingest.cs",
            "Shell/Messages/MessageCenterStore.AdminAndReset.cs",
            "Pages/Pb01Preview2D3DViewModel.cs",
            "Features/Operations/Pb09ManualSurfaceView.cs",
            "Features/Operations/Pb09ManualSurfaceView.Layout.cs"
        ];
        foreach (string rel in m4u2Files)
        {
            string full = Path.Combine(srcRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(full), $"Missing modular HMI file: {rel}");
            int lineCount = File.ReadAllLines(full).Length;
            Assert.True(lineCount <= 240, $"Modular HMI file {rel} has {lineCount} lines > 240");
        }
    }
}
