using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Rendering;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Builds station-level <see cref="FoilToolingRenderData"/> from the live SQLite/seed tool catalog
/// (<c>Contour2DMm</c>, <c>HOLDER</c>, <c>Die Riser</c>, stepped <c>Horn</c>) for OpenGL 3D rendering.
/// </summary>
internal sealed record ToolingVisualResolvers(
    Func<string?, ToolCatalogEntryDto?> FindTool,
    Func<string?, ToolHolderSpecDto?> FindHolder,
    Func<string?, DieRiserSpecDto?> FindRiser,
    Func<IReadOnlyList<PlannedStationDto>> GetPlannedStations,
    Func<string?> GetDefaultHolderId,
    Func<string?> GetDefaultRiserId,
    Func<int>? GetActiveSetupFilter = null);

internal static class DelemFoilToolingVisualBuilder
{
    public static double ResolveDieOpeningVMm(PlannedStationDto? st, DelemBendRow cur, ToolingVisualResolvers? res)
    {
        var die = res?.FindTool(st?.DieId) ?? res?.FindTool(cur.DieLabel);
        return die?.DieOpeningVMm is double v && v > 0.5 ? v : 16.0;
    }

    public static FoilToolingRenderData? Build(
        DelemBendRow activeBend, double activeStationZCenter, double activeStationLength, ToolingVisualResolvers? res)
    {
        if (res is null) return null;
        var plannedStations = res.GetPlannedStations();
        var findTool = res.FindTool;
        var findHolder = res.FindHolder;
        var findRiser = res.FindRiser;
        string? defaultHolderId = res.GetDefaultHolderId();
        string? defaultRiserId = res.GetDefaultRiserId();
        var specs = new List<FoilStationMeshSpec>();

        if (plannedStations.Count > 0)
        {
            int filter = res.GetActiveSetupFilter?.Invoke() ?? 0;
            int targetSetup = filter > 0
                ? filter
                : (plannedStations.FirstOrDefault(s => s.StationNumber == activeBend.Station)?.SetupNumber ?? plannedStations[0].SetupNumber);
            var visibleStations = plannedStations.Where(s => s.SetupNumber == targetSetup).ToArray();
            if (visibleStations.Length == 0) visibleStations = [.. plannedStations];

            foreach (var st in visibleStations)
            {
                var p = findTool(st.PunchId);
                var d = findTool(st.DieId);
                var h = findHolder?.Invoke(st.HolderId);
                var r = findRiser?.Invoke(st.RiserId);
                specs.Add(new FoilStationMeshSpec(
                    st.StationNumber,
                    st.StationNumber == activeBend.Station,
                    st.ZStartMm,
                    Math.Max(40.0, st.LengthMm),
                    st.FlippedOrientation,
                    st.HasLeftHorn,
                    st.HasRightHorn,
                    st.HornClearanceMm > 0 ? st.HornClearanceMm : 26.0,
                    p?.Extended?.HornEarHeightMm ?? 36.0,
                    p?.WorkingHeightMm ?? st.WorkingHeightMm,
                    d?.WorkingHeightMm ?? st.DieHeightMm,
                    h?.HeightMm ?? 0.0,
                    h?.FrontProtrusionXMm ?? 0.0,
                    h?.RearProtrusionXMm ?? 0.0,
                    r?.HeightMm ?? st.RiserHeightMm,
                    r?.HalfWidthMm ?? 30.0,
                    p?.ProfileContour2D ?? [],
                    d?.ProfileContour2D ?? []));
            }
            return new FoilToolingRenderData(specs);
        }

        // Single active station fallback when no multi-station CAM plan is active yet
        var fallbackP = findTool(activeBend.PunchLabel) ?? findTool("AMADA-AFH-GOOSE86-H120");
        var fallbackD = findTool(activeBend.DieLabel) ?? findTool("AMADA-DIE-V16-85-H60");
        var fh = findHolder?.Invoke(defaultHolderId);
        var fr = findRiser?.Invoke(defaultRiserId);
        double len = Math.Max(220.0, activeStationLength > 20.0 ? activeStationLength : activeBend.LenMm + 60.0);
        specs.Add(new FoilStationMeshSpec(
            activeBend.Station, true, activeStationZCenter - 0.5 * len, len, false,
            fallbackP?.HasHornEndSegments ?? false, fallbackP?.HasHornEndSegments ?? false,
            28.0, fallbackP?.Extended?.HornEarHeightMm ?? 36.0,
            fallbackP?.WorkingHeightMm ?? 120.0, fallbackD?.WorkingHeightMm ?? 60.0,
            fh?.HeightMm ?? 100.0, fh?.FrontProtrusionXMm ?? 26.0, fh?.RearProtrusionXMm ?? 20.0,
            fr?.HeightMm ?? 0.0, fr?.HalfWidthMm ?? 30.0,
            fallbackP?.ProfileContour2D ?? [], fallbackD?.ProfileContour2D ?? []));
        return new FoilToolingRenderData(specs);
    }
}
