using System.IO.Pipes;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class ShellAndKeypadHeadlessTests
{
    private sealed class DisposablePageVm : IDisposable { public bool IsDisposed { get; private set; } public void Dispose() => IsDisposed = true; }
    private sealed class DuplexStream(Stream r, Stream w) : Stream
    {
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => w.Flush(); public override Task FlushAsync(CancellationToken ct) => w.FlushAsync(ct);
        public override int Read(byte[] b, int o, int c) => r.Read(b, o, c); public override ValueTask<int> ReadAsync(Memory<byte> b, CancellationToken ct = default) => r.ReadAsync(b, ct);
        public override void Write(byte[] b, int o, int c) => w.Write(b, o, c); public override ValueTask WriteAsync(ReadOnlyMemory<byte> b, CancellationToken ct = default) => w.WriteAsync(b, ct);
        public override long Seek(long o, SeekOrigin so) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException();
    }

    private static WorkingPartState CreateDemoPart() => new("PART-01", "Demo Bracket", 1, 300, "MAT-S235-3MM", "PUNCH-STD-86", "DIE-V24-88",
        [new("B-1", 900, 50_000, 5_000), new("B-2", 900, 50_000, 8_000), new("B-3", 1_200, 50_000, 12_000, punchId: "PUNCH-ALT"), new("B-4", 900, 50_000, 15_000, isLocked: true)]);

    [Fact]
    public async Task IsMachineStopped_DefaultsFailClosedFalseWhenTelemetryAbsent_BlockingConfirmAndModeSwitch()
    {
        using var srvPipe = new AnonymousPipeServerStream(PipeDirection.Out); using var cliIn = new AnonymousPipeClientStream(PipeDirection.In, srvPipe.ClientSafePipeHandle);
        using var cliOutSrv = new AnonymousPipeServerStream(PipeDirection.In); using var cliOut = new AnonymousPipeClientStream(PipeDirection.Out, cliOutSrv.ClientSafePipeHandle);
        var srvTask = Task.Run(async () =>
        {
            var req = await MockIpcServer.ReadFrameAsync(cliOutSrv);
            var prof = new MachineProfileDto("PB-01", MachineProfileKind.DualY1Y2, 1, 12.0, 1250.0, ["Y1", "Y2", "X", "R", "Z1", "Z2"], 100.0, 0.0, -1, 100.0, 0.0, -1);
            var snap = new FullStateSnapshotDto("PB-01", 1, "boot-1", prof, new("a-1", UserRole.Setup, false, null, false), "VI", "AUTO", false, null, [], [], [], [], [], null, LatestTelemetry: null, null, null);
            var hs = new HandshakeResponse(true, null, ProtocolVersion.Current, "lease-1", "boot-1", 1, JsonSerializer.Serialize(snap, ContractJson.DefaultOptions), []);
            await MockIpcServer.WriteFrameAsync(srvPipe, new IpcFrameEnvelope(IpcFrameKind.HandshakeResponse, req!.Sequence, JsonSerializer.Serialize(hs, ContractJson.DefaultOptions)));
        });
        await using var client = new LocalIpcClient("hmi-notel", customConnector: _ => Task.FromResult<Stream>(new DuplexStream(cliIn, cliOut)));
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted); await srvTask;
        using var shell = new KioskShellViewModel(client); shell.LoadWorkingPart(CreateDemoPart(), "B-1");
        Assert.False(shell.IsMachineStopped); Assert.False(shell.TrySetOperatingMode("SEMI"));
        Assert.True(shell.Keypad.Open("PB01", "B-1", KeypadFieldSpecs.X)); shell.Keypad.SetRawBuffer("60.00");
        Assert.False(shell.Keypad.Confirm()); Assert.Equal(IpcProtocolV1.MachineNotStoppedCode, shell.Keypad.ValidationErrorCode);
    }

    [AvaloniaFact]
    public async Task KioskShellWindow_Renders1280x800_ModeGates_ReturnTicketRevisionAndSurvivor_AndLanguageSwitch()
    {
        Assert.Equal(134_217_728L, HmiAppBuilder.MaxGpuCacheBytes); Assert.Equal(134_217_728L, HmiAppBuilder.CreateSkiaOptions().MaxGpuResourceSizeBytes);
        long nowMs = 1_000; string pipeName = $"pb-shell-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-01", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
        await using var client = new LocalIpcClient("hmi-shell-01", pipeName: pipeName, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

        var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
        var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
        Assert.Equal(1280, window.Bounds.Width); Assert.Equal(800, window.Bounds.Height); Assert.False(window.CanResize);

        Assert.True(shell.NavigateTo("PB02")); shell.LoadWorkingPart(CreateDemoPart(), "B-2");
        Assert.False(shell.ReturnToCaller()); Assert.Equal("RETURN_CONTEXT_INVALIDATED", shell.NavigationRejectionCode);

        var page1 = new DisposablePageVm(); var page2 = new DisposablePageVm();
        Assert.True(shell.NavigateTo("PB04", page1));
        Assert.True(shell.NavigateTo("PB08", page2, focusElementId: "row-2", scrollIndex: 7, rawBuffer: "draft")); Assert.True(page1.IsDisposed);
        Assert.True(shell.Keypad.Open("PB08", "B-2", KeypadFieldSpecs.X)); shell.Keypad.SetRawBuffer("88.00"); Assert.True(shell.Keypad.Confirm());
        shell.WorkingPart!.Bends.RemoveAll(b => b.BendId is "B-2" or "B-3"); shell.WorkingPart.InputRevision++; shell.SyncWorkflowPartCommit();
        Assert.True(shell.ReturnToCaller()); Assert.True(page2.IsDisposed);
        Assert.Equal("B-1", shell.ActiveBendId); Assert.Equal(7, shell.LastRestoredTicket?.ScrollIndex); Assert.Equal("draft", shell.LastRestoredTicket?.RawBuffer);

        shell.WorkingPart.InputRevision = 99;
        Assert.False(shell.ReturnToCaller()); Assert.Equal("RETURN_CONTEXT_INVALIDATED", shell.NavigationRejectionCode);

        shell.SetRoleForSession(UserRole.Operator); Assert.False(shell.TrySetOperatingMode("SEMI"));
        shell.SetRoleForSession(UserRole.Setup); shell.SetMachineStoppedForSession(false); Assert.False(shell.TrySetOperatingMode("SEMI"));
        shell.SetMachineStoppedForSession(true); Assert.True(shell.TrySetOperatingMode("SEMI"));

        shell.LoadWorkingPart(CreateDemoPart(), "B-1");
        Assert.True(shell.Keypad.Open("PB04", "B-1", KeypadFieldSpecs.X));
        shell.Keypad.SetRawBuffer("62,50"); Assert.True(shell.Keypad.OpenCopyPreview()); shell.Keypad.SelectCopyTargets(["B-2"]);
        long revBeforeLang = shell.WorkingPart!.InputRevision;
        localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs();
        var overlay = window.FindControl<TouchKeypadOverlayView>("TouchKeypadOverlay")!;
        Assert.Equal("Backgauge X (mm)", overlay.FindControl<TextBlock>("KeypadFieldLabel")!.Text);
        Assert.Equal("62,50", shell.Keypad.RawBuffer); Assert.Contains("B-2", shell.Keypad.SelectedTargetBendIds); Assert.Equal(revBeforeLang, shell.WorkingPart.InputRevision);

        client.MarkDisconnected(); Dispatcher.UIThread.RunJobs();
        Assert.Equal("SEMI", shell.OperatingMode); Assert.True(window.FindControl<Border>("CoreDisconnectedBanner")!.IsVisible);
        Assert.False(shell.Keypad.ConfirmCopy()); Assert.Equal(IpcProtocolV1.CoreDisconnectedCode, shell.Keypad.ValidationErrorCode);
        window.Close();
    }

    [Fact]
    public void TickNumberParser_EnforcesNi02ExactIntegerTicksAndFormatBounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TickNumberParser.FormatTicks(10, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => TickNumberParser.FormatTicks(10, 10));
        Assert.True(TickNumberParser.TryParseTicks("  90,5 ", KeypadFieldSpecs.Angle, out long angTicks, out _)); Assert.Equal(905L, angTicks);
        Assert.True(TickNumberParser.TryParseTicks("45.25", KeypadFieldSpecs.X, out long xTicks, out _)); Assert.Equal(4_525L, xTicks);
        Assert.True(TickNumberParser.TryParseTicks("-0,35", KeypadFieldSpecs.CX, out long cxTicks, out _)); Assert.Equal(-35L, cxTicks);
        Assert.StartsWith("-", TickNumberParser.FormatTicks(long.MinValue, 2));
        foreach (var bad in new[] { "", "   ", "+", "-", "1 2", "1e2", "1E-2", "0x10", "1,000", "1.2,3", "1.2.3", ".5", "5.", "NaN", "Inf", "-10", "+10", "1.234", "999999999999999999999", "10000.00" })
            Assert.False(TickNumberParser.TryParseTicks(bad, KeypadFieldSpecs.X, out _, out _));
        Assert.False(TickNumberParser.TryParseTicks("0", KeypadFieldSpecs.Angle, out _, out _)); Assert.False(TickNumberParser.TryParseTicks("180.1", KeypadFieldSpecs.Angle, out _, out _));
    }

    [AvaloniaFact]
    public async Task KeypadCopyTextAndCleaning_EnforcesNi01ToNi10AndOpenTextContracts()
    {
        long nowMs = 5_000; string pipeName = $"pb-keypad-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-01", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
        await using var client = new LocalIpcClient("hmi-kp-01", pipeName: pipeName, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
        using var shell = new KioskShellViewModel(client, new HmiLocalizer(), () => nowMs);
        shell.LoadWorkingPart(CreateDemoPart(), "B-1");
        var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

        Assert.False(shell.Keypad.Open("PB01", "B-1", KeypadFieldSpecs.DerivedY)); Assert.Equal("DERIVED_FIELD_READONLY", shell.Keypad.LastRejectedOpenCode);
        Assert.True(shell.Keypad.Open("PB01", null, KeypadFieldSpecs.Thickness));
        Assert.False(shell.Keypad.CanCopy); Assert.False(shell.Keypad.OpenCopyPreview());
        shell.Keypad.PressKey("5"); shell.Keypad.Backspace(); shell.Keypad.Clear(); Assert.Equal(string.Empty, shell.Keypad.RawBuffer);
        shell.Keypad.Reset(); Assert.Equal("3.00", shell.Keypad.RawBuffer); Assert.True(shell.Keypad.Confirm()); Assert.Equal(1L, shell.WorkingPart!.InputRevision);

        Assert.True(shell.Keypad.Open("PB01", "B-1", KeypadFieldSpecs.X)); shell.WorkingPart.Bends[0].IsLocked = true;
        Assert.False(shell.Keypad.OpenCopyPreview()); Assert.False(shell.Keypad.IsCopyMode);
        shell.WorkingPart.Bends[0].IsLocked = false; shell.Keypad.Cancel();

        Assert.True(shell.Keypad.Open("PB01", "B-1", KeypadFieldSpecs.X));
        shell.Keypad.SetRawBuffer("75.50"); Assert.True(shell.Keypad.OpenCopyPreview());
        shell.Keypad.SetCopyFilters(false, false, false, false); Assert.Equal(2, shell.Keypad.CopyCandidateRows.Count);
        shell.Keypad.ResetFilters(); Assert.True(shell.Keypad.FilterAngle); Assert.Single(shell.Keypad.CopyCandidateRows);

        var pinnedTicket = shell.Keypad.ActiveCopyTicket!; shell.Keypad.SelectCopyTargets(["B-2"]);
        shell.WorkingPart.InputRevision = 9; shell.Keypad.SetCopyFilters(false, true, false, false);
        Assert.True(shell.Keypad.FilterAngle); Assert.False(shell.Keypad.FilterPunch); Assert.Equal("COPY_PREVIEW_STALE", shell.Keypad.ValidationErrorCode);
        Assert.False(shell.Keypad.ConfirmCopy()); Assert.False(pinnedTicket.Consumed);

        shell.WorkingPart.InputRevision = 1; shell.Keypad.CancelCopyPreview();
        Assert.Equal("75.50", shell.Keypad.RawBuffer); Assert.True(shell.Keypad.OpenCopyPreview());
        var liveTicket = shell.Keypad.ActiveCopyTicket!; shell.Keypad.SelectCopyTargets(["B-2"]);
        Assert.True(shell.Keypad.ConfirmCopy()); Assert.True(liveTicket.Consumed);
        Assert.Equal(2L, shell.WorkingPart!.InputRevision); Assert.Equal(7_550L, shell.WorkingPart.Bends[1].XTicks);

        string? committedText = null;
        Assert.True(shell.Keypad.OpenText("PartName", "field.name", "Cafe\u0301  01", 2, 16, portableFileNameOnly: true, v => v == "DUP" ? "DUPLICATE_NAME" : (committedText = v) is var _ ? null : null));
        Assert.True(shell.Keypad.IsTextMode);
        Assert.True(window.FindControl<TouchKeypadOverlayView>("TouchKeypadOverlay")!.FindControl<WrapPanel>("KeypadAlphaPanel")!.IsVisible);
        shell.Keypad.SetRawBuffer("bad/name"); Assert.False(shell.Keypad.Confirm()); Assert.Equal("INVALID_PORTABLE_NAME", shell.Keypad.ValidationErrorCode);
        shell.Keypad.SetRawBuffer("a..b"); Assert.False(shell.Keypad.Confirm()); Assert.Equal("INVALID_PORTABLE_NAME", shell.Keypad.ValidationErrorCode);
        shell.Keypad.SetRawBuffer("bad\nctrl"); Assert.False(shell.Keypad.Confirm()); Assert.Equal("INVALID_TEXT_INPUT", shell.Keypad.ValidationErrorCode);
        shell.Keypad.SetRawBuffer("X"); Assert.False(shell.Keypad.Confirm()); Assert.Equal("INVALID_TEXT_INPUT", shell.Keypad.ValidationErrorCode);
        shell.Keypad.SetRawBuffer("DUP"); Assert.False(shell.Keypad.Confirm()); Assert.Equal("DUPLICATE_NAME", shell.Keypad.ValidationErrorCode);
        shell.Keypad.Reset(); Assert.Equal("Cafe\u0301  01", shell.Keypad.RawBuffer);
        shell.Keypad.SetRawBuffer("  Café   01 "); Assert.True(shell.Keypad.Confirm()); Assert.Null(committedText);
        Assert.True(shell.Keypad.OpenText("PartName", "field.name", "Init", 2, 16, true, v => { committedText = v; return null; }));
        shell.Keypad.Clear(); shell.Keypad.PressKey("A"); shell.Keypad.PressKey(" "); shell.Keypad.PressKey(" "); shell.Keypad.PressKey("B");
        shell.Keypad.Cancel(); Assert.False(shell.Keypad.IsOpen); Assert.Null(committedText);
        Assert.True(shell.Keypad.OpenText("PartName", "field.name", "Init", 2, 16, true, v => { committedText = v; return null; }));
        shell.Keypad.Clear(); shell.Keypad.PressKey("A"); shell.Keypad.PressKey(" "); shell.Keypad.PressKey(" "); shell.Keypad.PressKey("B");
        Assert.True(shell.Keypad.Confirm()); Assert.Equal("A B", committedText);

        Assert.True(shell.ScreenCleaning.TryStart()); Dispatcher.UIThread.RunJobs();
        Assert.False(window.FindControl<Grid>("ShellBodyGrid")!.IsEnabled);
        nowMs += 10_000; await Task.Delay(250); Dispatcher.UIThread.RunJobs();
        Assert.False(shell.ScreenCleaning.IsActive); Assert.True(window.FindControl<Grid>("ShellBodyGrid")!.IsEnabled);
        Assert.False(window.FindControl<Border>("ScreenCleaningOverlay")!.IsVisible); window.Close();
    }
}