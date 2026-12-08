using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;
using Pressbrake.IpcMockServer;
using Xunit;

namespace Pressbrake.Hmi.Tests;

public sealed class Pb07AndCustomHeadlessTests
{
    private static PartProgramDto MakePartDto(string id, string matId) => new(id, "Mat Test Part", 1, matId, 3.0, "PUNCH-STD-86", "DIE-V24-88", "VI", false,
        [new(1, 90.0, 500.0, 50.0, 10.0, 150.0, 350.0, 25.0, 10.0, 200, 0.0, 0.0, null, null, 1, null, new(CalculationStatus.CalculatedSim, 90.0, 4.5, 95.5, null, null, null, []))]);

    [AvaloniaFact]
    public async Task Pb07Materials_EnforcesSystemDefaultProtection_Clone_NfcAccentDup_PrecisionNoOp_RowClick_CycleAndSnapshotIsolation_RoleDrop_RefDelete_AndEmptyState_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 2_000; string pipeName = $"pb07-{profile}-{Guid.NewGuid():N}";
            await using (var emptySrv = new MockIpcServer("PB-EMPTY", profile, pipeName: pipeName + "-e", monoClockMs: () => nowMs, seedDemoCatalog: false))
            {
                emptySrv.Start();
                await using var emptyClient = new LocalIpcClient("hmi-pb07-empty", pipeName: pipeName + "-e", monoClockMs: () => nowMs); Assert.True((await emptyClient.ConnectAndHandshakeAsync()).Accepted);
                using var emptyShell = new KioskShellViewModel(emptyClient, new HmiLocalizer(), () => nowMs); using var pb07Empty = new Pb07MaterialsViewModel(emptyShell);
                Assert.True(pb07Empty.IsEmptyState); Assert.True(pb07Empty.OpenAddDialog("  Thép   Tạm  ")); Assert.True(await pb07Empty.TryConfirmOnEnterAsync());
                Assert.Single(pb07Empty.Rows); Assert.Equal("Thép Tạm", pb07Empty.SelectedMaterial!.Name); string firstDeletedId = pb07Empty.SelectedMaterialId!;
                Assert.True(pb07Empty.PreviewDeleteSelected()); Assert.True(pb07Empty.ConfirmDeleteSelected());
                Assert.True(pb07Empty.IsEmptyState); Assert.Empty(pb07Empty.Rows); Assert.Null(pb07Empty.SelectedMaterialId);
                Assert.True(pb07Empty.AddMaterial("Thép Mới")); Assert.NotEqual(firstDeletedId, pb07Empty.SelectedMaterialId);
            }

            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb07", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            var wp = WorkingPartState.FromDto(MakePartDto("P-MAT", "MAT-S235-3MM")); shell.LoadWorkingPart(wp, "B-1");
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

            using var pb07 = new Pb07MaterialsViewModel(shell); Assert.True(shell.NavigateTo("PB07", pb07)); Dispatcher.UIThread.RunJobs();
            var view = Assert.IsType<Pb07MaterialsView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Assert.Null(view.FindControl<Control>("ApplyToPartButton")); Assert.True(pb07.SelectedMaterial!.IsSystemDefault);
            Assert.False(pb07.BeginCellEdit("MAT-S235-3MM", "NominalUtsMpa")); Assert.Equal("SYSTEM_MATERIAL_PROTECTED", pb07.LastErrorCode);
            Assert.False(pb07.PreviewDeleteSelected()); Assert.Equal("SYSTEM_MATERIAL_PROTECTED", pb07.LastErrorCode);

            Assert.True(await pb07.CloneToCustomAsync("  Inox   Ép  304 ")); string inoxEpId = pb07.SelectedMaterialId!;
            Assert.Equal("Inox Ép 304", pb07.SelectedMaterial!.Name); Assert.True(pb07.SelectedMaterial.IsCustom); Assert.False(pb07.SelectedMaterial.IsSystemDefault);
            Assert.True(pb07.AddMaterial("Inox Ep 304")); string inoxNoAccentId = pb07.SelectedMaterialId!;
            Assert.False(pb07.AddMaterial("inox  ép  304")); Assert.False(pb07.AddMaterial("\u0007Bad"));

            Dispatcher.UIThread.RunJobs();
            var rowsPanel = view.FindControl<StackPanel>("Pb07_RowsPanel")!;
            rowsPanel.Children.OfType<Button>().Single(b => b.Name == $"Row_{inoxEpId}").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal(inoxEpId, pb07.SelectedMaterialId); Assert.Equal("MAT-S235-3MM", shell.WorkingPart!.MaterialId);

            Assert.True(pb07.BeginCellEdit(inoxEpId, "KFactor")); Assert.True(await pb07.CommitCellEditAsync("0.44375"));
            long kRev = pb07.SelectedMaterial!.Revision;
            view.FindControl<Button>("Pb07_EditKFactorBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            Assert.Equal("0.44375", pb07.CellBufferText); Assert.True(await pb07.CommitCellEditAsync());
            Assert.Equal(kRev, pb07.SelectedMaterial.Revision); Assert.Equal(0.44375, pb07.SelectedMaterial.KFactor);

            Assert.True(pb07.BeginCellEdit(inoxEpId, "MinThicknessMm")); Assert.True(await pb07.CommitCellEditAsync("1,5"));
            Assert.True(pb07.BeginCellEdit(inoxEpId, "MaxThicknessMm")); Assert.True(await pb07.CommitCellEditAsync("6.0"));
            Assert.True(pb07.BeginCellEdit(inoxEpId, "DefaultThicknessMm"));
            Assert.False(await pb07.CommitCellEditAsync("8.0")); Assert.Equal("THICKNESS_RANGE_INVALID", pb07.LastErrorCode); Assert.Equal("8.0", pb07.CellBufferText);
            Assert.False(await pb07.CommitCellEditAsync("1e2")); Assert.False(await pb07.CommitCellEditAsync("0"));
            pb07.SetCellBuffer("3.0", imeComposing: true); Assert.False(await pb07.TryConfirmOnEnterAsync());
            pb07.SetCellBuffer("3.0", imeComposing: false); Assert.True(await pb07.TryConfirmOnEnterAsync());
            Assert.False(await pb07.CommitCellEditAsync("3.0")); Assert.Equal("CELL_TICKET_CONSUMED", pb07.LastErrorCode);

            Assert.True(pb07.BeginCellEdit(inoxEpId, "NominalUtsMpa")); Assert.True(pb07.SelectMaterial(inoxNoAccentId));
            Assert.False(await pb07.CommitCellEditAsync("520")); Assert.Equal("MATERIAL_TICKET_STALE", pb07.LastErrorCode); pb07.CancelCellEdit();

            Assert.True(pb07.SelectMaterial(inoxEpId)); Assert.True(pb07.BeginCellEdit(inoxEpId, "NominalUtsMpa")); pb07.SetCellBuffer("540");
            localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs();
            Assert.Equal("Materials", view.FindControl<TextBlock>("Pb07_PageTitleText")!.Text); Assert.Equal("540", pb07.CellBufferText); Assert.Equal("Inox Ép 304", pb07.SelectedMaterial!.Name);
            shell.SetRoleForSession(UserRole.Operator);
            Assert.False(await pb07.CommitCellEditAsync()); Assert.Equal("ROLE_FORBIDDEN", pb07.LastErrorCode); Assert.Equal("540", pb07.CellBufferText);
            view.FindControl<Button>("SubModalCancelBtn")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); Assert.Null(pb07.ActiveCellTicket);

            shell.SetRoleForSession(UserRole.Setup);
            Assert.True(pb07.BeginCellEdit(inoxEpId, "NominalUtsMpa")); Assert.True(await pb07.CommitCellEditAsync("540"));
            var editHist = shell.Materials.History.Last(); Assert.True(editHist.BeforeRevision < editHist.AfterRevision);

            using (var pb01 = new Pb01NumericalViewModel(shell))
            {
                Assert.True(pb01.CycleMaterialInPlace()); Assert.Equal(inoxNoAccentId, shell.WorkingPart.MaterialId);
                using var pb04 = new Pb04AttributesViewModel(shell); Assert.True(pb04.CycleMaterial()); Assert.Equal(inoxEpId, shell.WorkingPart.MaterialId);
                Assert.True(await pb01.SavePartAsync());
                double? savedForceBefore = shell.LatestSnapshot!.Parts.Single(p => p.PartId == "P-MAT").Bends[0].Calculation!.ForceAdvisory!.ForceN;
                Assert.True(pb01.CycleMaterialInPlace()); Assert.Equal("MAT-S235-3MM", shell.WorkingPart.MaterialId);
                Assert.True(pb07.SelectMaterial(inoxEpId)); Assert.False(pb07.PreviewDeleteSelected()); Assert.Equal("MATERIAL_IN_USE_DELETE_BLOCKED", pb07.LastErrorCode);
                Assert.True(pb07.BeginCellEdit(inoxEpId, "NominalUtsMpa")); Assert.True(await pb07.CommitCellEditAsync("650"));
                Assert.Equal(savedForceBefore, shell.LatestSnapshot!.Parts.Single(p => p.PartId == "P-MAT").Bends[0].Calculation!.ForceAdvisory!.ForceN);
            }

            Assert.True(pb07.SelectMaterial(inoxNoAccentId));
            shell.Materials.SetReferenceIndexComplete(false); Assert.False(pb07.PreviewDeleteSelected()); Assert.Equal("REFERENCE_INDEX_INCOMPLETE", pb07.LastErrorCode);
            shell.Materials.SetReferenceIndexComplete(true); Assert.True(pb07.PreviewDeleteSelected());
            Assert.False(pb07.SelectMaterial(inoxEpId)); Assert.Equal("MODAL_OPEN", pb07.LastErrorCode);
            var idxPart = WorkingPartState.FromDto(MakePartDto("P-IDX", inoxNoAccentId)); shell.Tools.RegisterIndexedPart(idxPart);
            Assert.False(pb07.ConfirmDeleteSelected()); pb07.CancelDelete();
            shell.Tools.RemoveIndexedPart("P-IDX"); Assert.True(pb07.PreviewDeleteSelected()); Assert.True(pb07.ConfirmDeleteSelected());
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Pb07Custom_EnforcesPresetsBounds_PopupBufferAndTrashGating_ExactLookup_DefaultVsOwnCache_ParentDeleteNoOrphan_RoleDrop_AndDirtyGuard_AcrossProfilesAndLanguages()
    {
        foreach (var profile in new[] { MachineProfileKind.SingleY, MachineProfileKind.DualY1Y2 })
        {
            long nowMs = 5_000; string pipeName = $"pb07c-{profile}-{Guid.NewGuid():N}";
            await using var server = new MockIpcServer("PB-MOCK-01", profile, pipeName: pipeName, monoClockMs: () => nowMs); server.Start();
            await using var client = new LocalIpcClient("hmi-pb07c", pipeName: pipeName, monoClockMs: () => nowMs); Assert.True((await client.ConnectAndHandshakeAsync()).Accepted);
            var localizer = new HmiLocalizer(); using var shell = new KioskShellViewModel(client, localizer, () => nowMs);
            var wp = WorkingPartState.FromDto(MakePartDto("P-C1", "MAT-S235-3MM")); shell.LoadWorkingPart(wp, "B-1");
            var window = new KioskShellWindow(shell); window.Show(); Dispatcher.UIThread.RunJobs();

            using var pb07 = new Pb07MaterialsViewModel(shell); Assert.True(shell.NavigateTo("PB07", pb07, pushReturnTicket: false));
            Assert.True(await pb07.CloneToCustomAsync("Custom Steel A")); string matA = pb07.SelectedMaterialId!;
            Assert.True(pb07.BeginCellEdit(matA, "MinThicknessMm")); Assert.True(await pb07.CommitCellEditAsync("1.5"));
            Assert.True(pb07.BeginCellEdit(matA, "MaxThicknessMm")); Assert.True(await pb07.CommitCellEditAsync("6.0"));
            Assert.True(await pb07.CloneToCustomAsync("Custom Steel B")); string matB = pb07.SelectedMaterialId!;
            Assert.True(pb07.SelectMaterial(matA));

            shell.SetRoleForSession(UserRole.Operator);
            Assert.True(pb07.OpenCustomEditor()); Dispatcher.UIThread.RunJobs();
            var custom = Assert.IsType<Pb07CustomViewModel>(shell.CurrentPageViewModel);
            var cView = Assert.IsType<Pb07CustomView>(window.FindControl<ContentControl>("MainPageHost")!.Presenter!.Child);
            Assert.False(custom.SetPresetsEnabled(true));
            shell.SetRoleForSession(UserRole.Setup); Dispatcher.UIThread.RunJobs();
            Assert.False(cView.FindControl<Button>("Pb07c_DelSbBtn")!.IsEnabled);

            Assert.True(custom.SetPresetsEnabled(true));
            Assert.True(custom.AddPreset("4.0")); Assert.True(custom.AddPreset("2,0")); Assert.False(custom.AddPreset("2.00"));
            Assert.Equal([2.0, 4.0], custom.EffectivePresetsMm);
            Assert.True(custom.AddPreset("0.8")); Assert.False(custom.Save()); Assert.Equal("PRESET_OUT_OF_MATERIAL_BOUNDS", custom.LastErrorCode);
            Assert.True(custom.DeletePreset(0)); Assert.Equal([2.0, 4.0], custom.EffectivePresetsMm);

            Assert.True(custom.SetSpringbackEnabled(true));
            Assert.True(custom.OpenPointPopup(true));
            custom.SetPopupInput("0", "1.5"); Assert.False(custom.ConfirmPopup()); Assert.True(custom.IsPointPopupOpen); Assert.Equal("0", custom.PopupAngleOrPresetText);
            custom.SetPopupInput("60", "-0.75", imeComposing: true); Assert.False(custom.ConfirmPopup()); Assert.Equal("-0.75", custom.PopupValueText);
            custom.CancelPopup(); Assert.Empty(custom.EffectiveSpringbackPoints);
            Assert.True(custom.OpenPointPopup(true)); custom.SetPopupInput("90", "-1.25"); Assert.True(custom.ConfirmPopup());
            Assert.Equal(1L, shell.Materials.GetOrCreateCustomConfig(matA).ConfigRevision);
            Assert.True(custom.UpsertSpringbackPoint(null, "45", "0")); Assert.True(custom.UpsertSpringbackPoint(null, "135", ""));
            Assert.False(custom.UpsertSpringbackPoint(null, "90,0", "2.0"));
            string pt45Id = custom.EffectiveSpringbackPoints[0].Id; Assert.Equal(45.0, custom.EffectiveSpringbackPoints[0].AngleDeg); Assert.Equal(0.0, custom.EffectiveSpringbackPoints[0].CompDeg);
            Assert.Null(custom.EffectiveSpringbackPoints[2].CompDeg);
            Assert.True(custom.UpsertSpringbackPoint(pt45Id, "30", "0")); Assert.Equal(pt45Id, custom.EffectiveSpringbackPoints[0].Id);
            Dispatcher.UIThread.RunJobs(); Assert.True(cView.FindControl<Button>("Pb07c_DelSbBtn")!.IsEnabled);

            Assert.True(custom.SetThicknessFactorEnabled(true)); Assert.True(custom.UpsertThicknessFactorPoint(null, "90", "0.42"));
            Assert.Equal("UNCONFIRMED_UNIT", custom.UnitStatusCode); Assert.False(custom.ComputeReady);
            var qExact = custom.QueryAtAngle(90.0); Assert.Equal("EXACT_MATCH", qExact.Status); Assert.Equal(-1.25, qExact.SpringbackCompDeg); Assert.Equal(0.42, qExact.RawThicknessFactor); Assert.Null(qExact.CalculatedCorrection);
            var qZero = custom.QueryAtAngle(30.0); Assert.Equal("EXACT_MATCH", qZero.Status); Assert.Equal(0.0, qZero.SpringbackCompDeg); Assert.Null(qZero.CalculatedCorrection);
            var qMid = custom.QueryAtAngle(60.0); Assert.Equal("NO_EXACT_MATCH", qMid.Status); Assert.Null(qMid.CalculatedCorrection);

            Assert.True(custom.SetUseDefaultTemplate(true)); Assert.Empty(custom.EffectiveSpringbackPoints);
            shell.Materials.UpdateGlobalDefaultTemplate(new(true, [0.5, 3.0], false, [], false, []));
            Assert.False(custom.Save()); Assert.Equal("TEMPLATE_REVISION_STALE", custom.LastErrorCode);
            Assert.True(custom.SetUseDefaultTemplate(true)); Assert.False(custom.Save()); Assert.Equal("PRESET_OUT_OF_MATERIAL_BOUNDS", custom.LastErrorCode);
            Assert.True(custom.SetUseDefaultTemplate(false)); Assert.Equal(3, custom.EffectiveSpringbackPoints.Count);
            shell.SetRoleForSession(UserRole.Operator);
            Assert.False(custom.Save()); Assert.Equal("ROLE_FORBIDDEN", custom.LastErrorCode);
            Assert.False(custom.NavigateBack()); Assert.True(custom.IsDirtyGuardOpen); custom.DirtyGuardCancel(); Assert.False(custom.IsDirtyGuardOpen);
            shell.SetRoleForSession(UserRole.Setup);
            long parentMatRevBefore = shell.Materials.GetMaterial(matA)!.Revision;
            Assert.False(custom.SwitchMaterial(matB)); Assert.True(custom.IsDirtyGuardOpen); Assert.True(custom.DirtyGuardSave());
            Assert.Equal(matB, custom.MaterialId); Assert.Equal(parentMatRevBefore, shell.Materials.GetMaterial(matA)!.Revision);
            Assert.Equal(2L, shell.Materials.GetOrCreateCustomConfig(matA).ConfigRevision); Assert.Equal(CalculationStatus.CalculatedSim, shell.WorkingPart!.Bends[0].CalculationStatus);
            Assert.True(custom.SwitchMaterial(matA)); Assert.False(custom.IsDirty); Assert.True(custom.Save()); Assert.Equal(2L, shell.Materials.GetOrCreateCustomConfig(matA).ConfigRevision);
            Assert.True(custom.SwitchMaterial(matB)); Assert.True(custom.AddPreset("2.5"));
            using (var concurrentPb07 = new Pb07MaterialsViewModel(shell)) { Assert.True(concurrentPb07.SelectMaterial(matB)); Assert.True(concurrentPb07.PreviewDeleteSelected()); Assert.True(concurrentPb07.ConfirmDeleteSelected()); }
            Assert.False(custom.Save()); Assert.Equal("PARENT_MATERIAL_DELETED", custom.LastErrorCode);
            localizer.SetLanguage("EN"); Dispatcher.UIThread.RunJobs(); Assert.Equal("Material Custom", cView.FindControl<TextBlock>("Pb07c_PageTitleText")!.Text);
            Assert.False(custom.NavigateBack()); Assert.True(custom.IsDirtyGuardOpen); Assert.True(custom.DirtyGuardDiscard());
            Assert.Equal("PB07", shell.CurrentScreenId); Assert.Null(Assert.IsType<Pb07MaterialsViewModel>(shell.CurrentPageViewModel).SelectedMaterialId);
            Assert.False(shell.Materials.HasCustomConfigRecord(matB)); window.Close();
        }
    }
}
