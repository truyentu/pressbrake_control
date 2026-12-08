using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class Pb01AndPb02HeadlessTests
{
    private static PartProgramDto MakeSampleDto(string id = "PART-01", string name = "Bracket 01") => new(
        id, name, 1, "MAT-S235-3MM", 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null), new(2, 120.0, 500.0, 80.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, null)]);

    [AvaloniaFact]
    public async Task Pb01AndPartMenu_EnforcesMandatoryFlows_SaveAsOverwrite_RealMaterialCycle_StableBendIds_AndProfiles()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 1_000; string pipeName = $"pb01-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb01", pipeName: pipeName, monoClockMs: () => nowMs);
            Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

            var localizer = new HmiLocalizer();
            using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            shell.LoadWorkingPart(WorkingPartState.FromDto(MakeSampleDto()), "B-1");
            using var pb01 = new Pb01NumericalViewModel(shell);
            Assert.True(shell.NavigateTo("PB01", pb01, pushReturnTicket: false));
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
            var view = Assert.IsType<Pb01NumericalView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);

            Assert.Equal(profile == MachineProfileKind.DualY1Y2, view.FindControl<Control>("DerivedY2Row")!.IsVisible);
            Assert.Equal("NOT_APPLICABLE", pb01.CrowningStatusCode);
            Assert.False(pb01.TapDerivedDepthReadOnly()); Assert.False(shell.Keypad.IsOpen);
            Assert.False(pb01.CycleMaterialInPlace()); Assert.Equal("SINGLE_MATERIAL_CONFIGURED", pb01.LastGateNoticeCode);

            var mat2 = new MaterialDto("MAT-AL5052-3MM", "AL5052 3mm", 1, 210.0, 70.0, 0.42, true, "DEMO");
            Assert.Equal(OperationOutcome.Committed, (await client.SendCommandAsync("SaveMaterial", JsonSerializer.Serialize(mat2, ContractJson.DefaultOptions))).Receipt.Outcome);

            pb01.OpenPartMenu(); Dispatcher.UIThread.RunJobs();
            Assert.True(pb01.IsPartMenuOpen); Assert.Equal(8, pb01.PartMenuItems.Count);
            Assert.False(pb01.PartMenuItems[6].IsEnabled); Assert.False(pb01.PartMenuItems[7].IsEnabled);
            Assert.True(await pb01.SavePartAsync());
            Assert.Equal(ForceAdvisoryDto.RequiredBadge, pb01.ForceAdvisoryBadge);
            if (profile == MachineProfileKind.SingleY) Assert.Equal("—", pb01.DerivedY2TargetText); else Assert.NotEqual("—", pb01.DerivedY2TargetText);

            Assert.False(pb01.IsPreviousVisible); Assert.True(pb01.NextOrAddBend());
            shell.WorkingPart!.Bends[1].CxTicks = 45; shell.WorkingPart.Bends[1].AngleCorrectionDeg = -1.2; shell.WorkingPart.Bends[1].RepeatCount = 3; shell.WorkingPart.Bends[1].IsSkipped = true;
            Assert.True(pb01.NextOrAddBend()); Assert.Equal("B-101", shell.ActiveBendId);
            Assert.Equal(0L, shell.WorkingPart.Bends[2].CxTicks); Assert.Equal(1, shell.WorkingPart.Bends[2].RepeatCount);

            Assert.True(pb01.CycleMaterialInPlace()); Assert.Equal("MAT-AL5052-3MM", shell.WorkingPart.MaterialId);
            Assert.All(shell.WorkingPart.Bends, b => Assert.Equal(CalculationStatus.Stale, b.CalculationStatus));
            Assert.True(await pb01.SavePartAsync()); Assert.Equal("B-101", shell.ActiveBendId);

            view.FindControl<Button>("Bg_CX")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(shell.Keypad.IsOpen); Assert.Equal("CX", shell.Keypad.ActiveSpec?.FieldId);
            shell.Keypad.SetRawBuffer("-0,25"); Assert.True(shell.Keypad.Confirm()); Assert.Equal(-25L, shell.WorkingPart.Bends[2].CxTicks);

            Assert.True(pb01.EditThickness()); Assert.False(shell.Keypad.CanCopy);
            shell.Keypad.SetRawBuffer("4.00"); Assert.True(shell.Keypad.Confirm()); Assert.Equal(400L, shell.WorkingPart.ThicknessTicks);

            Assert.True(pb01.RequestNewPart()); Assert.False(pb01.SelectNewPartType("GRAPHICAL_2D"));
            Assert.False(pb01.SelectNewPartType("NUMERICAL")); Assert.True(pb01.IsDirtyGuardOpen);
            Assert.True(pb01.DirtyGuardDiscard()); Assert.True(shell.WorkingPart.IsUnnamed);

            Assert.False(pb01.SelectNewPartType("NUMERICAL")); Assert.True(pb01.IsDirtyGuardOpen);
            Assert.False(await pb01.DirtyGuardSaveAsync()); Assert.True(shell.Keypad.IsTextMode);
            shell.Keypad.SetRawBuffer("Bracket 01"); Assert.True(shell.Keypad.Confirm());
            Assert.True(pb01.IsOverwriteConfirmOpen); Assert.True(shell.WorkingPart.IsUnnamed);
            pb01.CancelSaveAsOverwrite(); Assert.True(shell.Keypad.IsTextMode); Assert.Equal("Bracket 01", shell.Keypad.RawBuffer);
            shell.Keypad.SetRawBuffer("UniqueSaved_01"); Assert.True(shell.Keypad.Confirm());
            Assert.True(await pb01.LastSaveAsTask!);
            Assert.True(shell.WorkingPart.IsUnnamed); Assert.Contains(shell.Catalog.GetEntries("NC", "PARTS_MAIN"), e => e.Name == "UniqueSaved_01");

            Assert.True(pb01.OpenSavePartAs()); shell.Keypad.SetRawBuffer("Bracket 01"); Assert.True(shell.Keypad.Confirm());
            Assert.True(pb01.IsOverwriteConfirmOpen); Assert.True(await pb01.ConfirmSaveAsOverwriteAsync());
            Assert.Equal("PART-01", shell.WorkingPart.PartId); Assert.False(shell.IsPartDirty);

            localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs();
            pb01.TriggerGatedControl("A36_F1"); Assert.Equal("GATE_OEM_FUNCTION_KEY_UNMAPPED", pb01.LastGateNoticeCode);
            pb01.TriggerGatedControl("A48_CAPTURE_HOLD"); Assert.Equal("USB_UNAVAILABLE", pb01.LastGateNoticeCode);
            Assert.True(pb01.SelectOperatingMode("SEMI")); Assert.Equal("SEMI", shell.OperatingMode);
            Assert.True(await pb01.RequestStopAsync());
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Pb02ProgramsAndFileManagement_EnforcesDirtyLoadOrder_ReturnNav_Favorites_OverwriteGuards_AndDxfDraft()
    {
        long nowMs = 2_000; string pipeName = $"pb02-{Guid.NewGuid():N}";
        await using var server = new MockIpcServer("PB-MOCK-01", MachineProfileKind.DualY1Y2, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
        await using var client = new LocalIpcClient("hmi-pb02", pipeName: pipeName, monoClockMs: () => nowMs);
        Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);

        var localizer = new HmiLocalizer();
        using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
        shell.LoadWorkingPart(WorkingPartState.FromDto(MakeSampleDto("PART-ACTIVE", "Active Bracket")), "B-2");
        using var pb01 = new Pb01NumericalViewModel(shell);
        Assert.True(await pb01.SavePartAsync());
        shell.LoadWorkingPart(WorkingPartState.FromDto(MakeSampleDto("PART-SECOND", "Second Bracket")), "B-1");
        Assert.True(await pb01.SavePartAsync());
        shell.LoadWorkingPart(WorkingPartState.FromDto(MakeSampleDto("PART-ACTIVE", "Active Bracket")), "B-2");
        Assert.True(pb01.EditThickness()); shell.Keypad.SetRawBuffer("3.50"); Assert.True(shell.Keypad.Confirm());
        Assert.True(shell.IsPartDirty);

        shell.Catalog.SeedExternalEntry(new("E-USB-1", "FOREIGN-01", "Alpha Box", "Y1Y2", "mm", 1, "USB", "USB_PARTS", 5, 2, MakeSampleDto("FOREIGN-01", "Alpha Box"), "USB_SEED"));
        shell.Catalog.SeedExternalEntry(new("E-USB-2", "FOREIGN-02", "Active Bracket", "Y1Y2", "mm", 1, "USB", "USB_PARTS", 3, 2, MakeSampleDto("FOREIGN-02", "Active Bracket"), "USB_SEED"));
        shell.Catalog.SeedExternalEntry(new("E-USB-BADPROF", "FOREIGN-Y", "SingleY Only", "Y", "mm", 1, "USB", "USB_PARTS", 1, 2, MakeSampleDto("FOREIGN-Y", "SingleY Only"), "USB_SEED"));

        Assert.True(pb01.RequestLoadPart()); Assert.Equal("PB02", shell.CurrentScreenId); Assert.True(shell.IsPartDirty);
        var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();
        var view = Assert.IsType<Pb02ProgramsView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
        view.FindControl<Button>("Pb02_CancelBack")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Equal("PB01", shell.CurrentScreenId); Assert.True(shell.IsPartDirty);

        var pb01Back = Assert.IsType<Pb01NumericalViewModel>(shell.CurrentPageViewModel);
        Assert.True(pb01Back.RequestLoadPart()); Dispatcher.UIThread.RunJobs();
        var pb02 = Assert.IsType<Pb02ProgramsViewModel>(shell.CurrentPageViewModel);
        view = Assert.IsType<Pb02ProgramsView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
        Assert.False(view.FindControl<Button>("OemTrashM30Button")!.IsEnabled);

        shell.Catalog.SeedExternalEntry(new("E-NC-BADPROF", "NC-Y", "WrongProf", "Y", "mm", 1, "NC", "PARTS_MAIN", 1, 2, MakeSampleDto("NC-Y", "WrongProf"), "NC_SEED"));
        pb02.SelectEntry("E-NC-BADPROF"); Assert.False(pb02.LoadSelectedPart());
        Assert.Equal("PROFILE_MISMATCH", pb02.LastErrorCode); Assert.False(pb02.IsDirtyGuardOpen);

        Assert.True(pb02.CreateFolder("SubJob")); Assert.True(pb02.AddFavorite("FavSub", "NC", "NC:SubJob"));
        Assert.True(pb02.OpenFileManagement("IMPORT", "USB", "USB_PARTS", "NC", "PARTS_MAIN"));
        pb02.SelectEntry("E-USB-2"); Assert.True(pb02.PreviewTransfer());
        Assert.True(pb02.SetConflictResolution("E-USB-2", "OVERWRITE"));
        long revBeforeBlock = shell.Catalog.CatalogRevision;
        Assert.False(pb02.CommitTransfer()); Assert.Equal("ACTIVE_PART_OVERWRITE_BLOCKED", pb02.LastErrorCode); Assert.Equal(revBeforeBlock, shell.Catalog.CatalogRevision);

        pb02.SelectEntry("E-USB-1", false); pb02.SelectEntry("E-USB-2", true);
        Assert.True(pb02.PreviewTransfer()); Assert.True(pb02.SetConflictResolution("E-USB-2", "RENAME", "Active Bracket Copy"));
        Assert.True(pb02.CommitTransfer()); Assert.Equal("COMMITTED_RAM", pb02.LastTransferStatus);

        Assert.True(pb02.SelectVolume("NC")); pb02.SelectFolder("PARTS_MAIN"); Dispatcher.UIThread.RunJobs();
        var secondEntry = pb02.VisibleEntries.First(e => e.PartId == "PART-SECOND");
        ((Button)view.FindControl<StackPanel>("CatalogEntriesPanel")!.Children.First(c => ((Button)c).Name == $"EntryBtn_{secondEntry.EntryId}")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.Contains(secondEntry.EntryId, pb02.SelectedEntryIds);
        Assert.False(pb02.LoadSelectedPart()); Assert.True(pb02.IsDirtyGuardOpen);
        Assert.True(pb02.DirtyGuardDiscardAndLoad());
        Assert.Equal("PB01", shell.CurrentScreenId); Assert.Equal("PART-SECOND", shell.WorkingPart!.PartId); Assert.False(shell.IsPartDirty);

        using var pb02Clean = new Pb02ProgramsViewModel(shell);
        Assert.True(shell.NavigateTo("PB02", pb02Clean));
        Assert.True(pb02Clean.ImportDxfDraft("Contour_01"));
        shell.Catalog.SeedExternalEntry(new("E-USB-DXFNAME", "FOREIGN-DXF", "Contour_01", "Y1Y2", "mm", 1, "USB", "USB_PARTS", 1, 2, MakeSampleDto("FOREIGN-DXF", "Contour_01"), "USB_SEED"));
        Assert.True(pb02Clean.OpenFileManagement("IMPORT", "USB", "USB_PARTS", "NC", "PARTS_MAIN"));
        pb02Clean.SelectEntry("E-USB-DXFNAME"); Assert.True(pb02Clean.PreviewTransfer());
        Assert.True(pb02Clean.SetConflictResolution("E-USB-DXFNAME", "OVERWRITE"));
        long revBeforeDxfBlock = shell.Catalog.CatalogRevision;
        Assert.False(pb02Clean.CommitTransfer()); Assert.Equal("DXF_OVERWRITE_FORBIDDEN", pb02Clean.LastErrorCode); Assert.Equal(revBeforeDxfBlock, shell.Catalog.CatalogRevision);
        window.Close();
    }
}