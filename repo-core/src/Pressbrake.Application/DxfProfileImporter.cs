using System.Globalization;
using Pressbrake.Contracts.Dto;
using Pressbrake.Domain;
using Pressbrake.Simulation.Geometry;

namespace Pressbrake.Application;

public sealed record DxfImportedProfile(double WidthMm, double HeightMm, double AreaMm2, double UnitScaleToMm, IReadOnlyList<Point2DDto> ContourMm, IReadOnlyList<string> Warnings);
public sealed record DxfImportResult(bool Succeeded, string? ErrorCode, DxfImportedProfile? Profile)
{
    public static DxfImportResult Ok(DxfImportedProfile profile) => new(true, null, profile);
    public static DxfImportResult Fail(string errorCode) => new(false, errorCode, null);
}

public static class DxfProfileImporter
{
    public const string UnverifiedProvenance = "DXF_IMPORT_UNVERIFIED";
    public const double MaxCoordAbsMm = 10_000.0, ClosureToleranceMm = 0.05;
    public const int MaxEntities = 2048, MaxContourVertices = 4096;

    public static DxfImportResult Parse(string? dxfAsciiText)
    {
        if (string.IsNullOrWhiteSpace(dxfAsciiText)) return DxfImportResult.Fail("DXF_MALFORMED_SYNTAX");
        var rawLines = dxfAsciiText.TrimStart('\uFEFF').Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        int lineCount = rawLines.Length;
        while (lineCount > 0 && string.IsNullOrWhiteSpace(rawLines[lineCount - 1])) lineCount--;
        var pairList = new List<(int Code, string Val)>(lineCount / 2);
        for (int li = 0; li < lineCount; li += 2)
        {
            if (li + 1 >= lineCount || !int.TryParse(rawLines[li].AsSpan().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int c)) return DxfImportResult.Fail("DXF_MALFORMED_SYNTAX");
            string v = rawLines[li + 1].Trim(); pairList.Add((c, v));
            if (c == 0 && string.Equals(v, "EOF", StringComparison.OrdinalIgnoreCase)) break;
        }
        if (pairList.Count == 0) return DxfImportResult.Fail("DXF_MALFORMED_SYNTAX");
        var pairs = pairList.ToArray();
        double scale = 1.0; bool explicitUnits = false; string? section = null; int entityCount = 0, totalPts = 0;
        var chains = new List<List<Point2DDto>>();
        for (int i = 0; i < pairs.Length; i++)
        {
            var (code, val) = pairs[i];
            if (code == 0 && string.Equals(val, "EOF", StringComparison.OrdinalIgnoreCase)) break;
            if (code == 0 && string.Equals(val, "SECTION", StringComparison.OrdinalIgnoreCase)) { if (section is not null || i + 1 >= pairs.Length || pairs[i + 1].Code != 2) return DxfImportResult.Fail("DXF_MALFORMED_SYNTAX"); section = pairs[++i].Val.ToUpperInvariant(); continue; }
            if (code == 0 && string.Equals(val, "ENDSEC", StringComparison.OrdinalIgnoreCase)) { if (section is null) return DxfImportResult.Fail("DXF_MALFORMED_SYNTAX"); section = null; continue; }
            if (section == "HEADER" && code == 9 && string.Equals(val, "$INSUNITS", StringComparison.OrdinalIgnoreCase))
            {
                if (entityCount > 0) return DxfImportResult.Fail("DXF_MALFORMED_SYNTAX");
                if (i + 1 >= pairs.Length || pairs[i + 1].Code != 70 || !int.TryParse(pairs[++i].Val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int u)) return DxfImportResult.Fail("DXF_UNSUPPORTED_UNITS");
                (scale, explicitUnits, bool ok) = u switch { 0 => (1.0, false, true), 1 => (25.4, true, true), 4 => (1.0, true, true), 5 => (10.0, true, true), 6 => (1000.0, true, true), _ => (0.0, false, false) };
                if (!ok) return DxfImportResult.Fail("DXF_UNSUPPORTED_UNITS");
            }
            else if (section == "ENTITIES" && code == 0)
            {
                if (++entityCount > MaxEntities) return DxfImportResult.Fail("DXF_ENTITY_LIMIT_EXCEEDED");
                int start = i + 1, end = start; while (end < pairs.Length && pairs[end].Code != 0) end++; i = end - 1;
                string? err = val.ToUpperInvariant() switch { "LINE" => ParseLine(pairs.AsSpan(start, end - start), scale, chains), "ARC" => ParseArc(pairs.AsSpan(start, end - start), scale, chains), "LWPOLYLINE" => ParseLwPoly(pairs.AsSpan(start, end - start), scale, chains), _ => "DXF_UNSUPPORTED_ENTITY" };
                if (err is not null) return DxfImportResult.Fail(err);
                if ((totalPts += chains[^1].Count) > MaxContourVertices * 2) return DxfImportResult.Fail("DXF_ENTITY_LIMIT_EXCEEDED");
            }
        }
        if (section is not null) return DxfImportResult.Fail("DXF_MALFORMED_SYNTAX");
        if (chains.Count == 0) return DxfImportResult.Fail("DXF_EMPTY_CONTOUR");
        var contour = new List<Point2DDto>(chains[0]); var used = new bool[chains.Count]; used[0] = true;
        for (int step = 1; step < chains.Count; step++)
        {
            int bestIdx = -1; bool rev = false; double bestDist = double.PositiveInfinity; var tail = contour[^1];
            for (int c = 1; c < chains.Count; c++) { if (used[c]) continue; double dS = Dist(tail, chains[c][0]), dE = Dist(tail, chains[c][^1]); if (dS < bestDist) { bestDist = dS; bestIdx = c; rev = false; } if (dE < bestDist) { bestDist = dE; bestIdx = c; rev = true; } }
            if (bestIdx < 0 || bestDist > ClosureToleranceMm) return DxfImportResult.Fail("DXF_OPEN_CONTOUR");
            used[bestIdx] = true; var next = chains[bestIdx];
            if (rev) for (int k = next.Count - 2; k >= 0; k--) contour.Add(next[k]); else for (int k = 1; k < next.Count; k++) contour.Add(next[k]);
        }
        if (Dist(contour[0], contour[^1]) > ClosureToleranceMm) return DxfImportResult.Fail("DXF_OPEN_CONTOUR");
        var ring = new List<Point2DDto>(contour.Count);
        foreach (var pt in contour) if (ring.Count == 0 || Dist(ring[^1], pt) > 1e-5) ring.Add(pt);
        if (ring.Count > 1 && Dist(ring[0], ring[^1]) <= ClosureToleranceMm) ring.RemoveAt(ring.Count - 1);
        if (ring.Count > MaxContourVertices) return DxfImportResult.Fail("DXF_ENTITY_LIMIT_EXCEEDED");
        if (ring.Count < 3) return DxfImportResult.Fail("DXF_DEGENERATE_CONTOUR");

        double minX = ring[0].XMm, maxX = minX, minY = ring[0].YMm, maxY = minY, signedArea2 = 0.0; int n = ring.Count;
        for (int k = 0; k < n; k++) { var a = ring[k]; var b = ring[(k + 1) % n]; if (a.XMm < minX) minX = a.XMm; else if (a.XMm > maxX) maxX = a.XMm; if (a.YMm < minY) minY = a.YMm; else if (a.YMm > maxY) maxY = a.YMm; signedArea2 += a.XMm * b.YMm - b.XMm * a.YMm; }
        double widthMm = maxX - minX, heightMm = maxY - minY, areaMm2 = 0.5 * Math.Abs(signedArea2);
        if (!double.IsFinite(areaMm2) || widthMm <= 1e-6 || heightMm <= 1e-6) return DxfImportResult.Fail("DXF_DEGENERATE_CONTOUR");
        for (int k = 0; k < n; k++)
        {
            var prev = ring[(k + n - 1) % n]; var cur = ring[k]; var nxt = ring[(k + 1) % n];
            double ux1 = cur.XMm - prev.XMm, uy1 = cur.YMm - prev.YMm, l1 = Math.Sqrt(ux1 * ux1 + uy1 * uy1), ux2 = nxt.XMm - cur.XMm, uy2 = nxt.YMm - cur.YMm, l2 = Math.Sqrt(ux2 * ux2 + uy2 * uy2);
            if (l1 <= 1e-7 || l2 <= 1e-7) return DxfImportResult.Fail("DXF_DEGENERATE_CONTOUR");
            if ((ux1 * ux2 + uy1 * uy2) / (l1 * l2) < -1.0 + 1e-8) return DxfImportResult.Fail("DXF_SELF_INTERSECTING_CONTOUR");
            double ax0 = Math.Min(cur.XMm, nxt.XMm) - 1e-7, ax1 = Math.Max(cur.XMm, nxt.XMm) + 1e-7, ay0 = Math.Min(cur.YMm, nxt.YMm) - 1e-7, ay1 = Math.Max(cur.YMm, nxt.YMm) + 1e-7;
            for (int j = k + 2; j < n; j++)
            {
                if (k == 0 && j == n - 1) continue;
                var b1 = ring[j]; var b2 = ring[(j + 1) % n];
                if (ax1 < Math.Min(b1.XMm, b2.XMm) || ax0 > Math.Max(b1.XMm, b2.XMm) || ay1 < Math.Min(b1.YMm, b2.YMm) || ay0 > Math.Max(b1.YMm, b2.YMm)) continue;
                if (PolygonCollision2D.TrySegmentIntersection(cur, nxt, b1, b2, 1e-7, out _)) return DxfImportResult.Fail("DXF_SELF_INTERSECTING_CONTOUR");
            }
        }
        return areaMm2 < 1e-3 ? DxfImportResult.Fail("DXF_DEGENERATE_CONTOUR") : DxfImportResult.Ok(new(widthMm, heightMm, areaMm2, scale, Array.AsReadOnly(ring.ToArray()), Array.AsReadOnly(explicitUnits ? Array.Empty<string>() : ["DXF_UNITS_ASSUMED_MM"])));
    }

    public static PunchDto CreateDraftPunch(string punchId, string name, DxfImportedProfile profile, double radiusMm = 0.0, double angleDeg = 90.0)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!ValidToolId(punchId, out string normId) || !FileTransferService.ValidatePortableName(name, 64, out string normName) || !double.IsFinite(radiusMm) || radiusMm < 0.0 || !double.IsFinite(angleDeg) || angleDeg is <= 0.0 or >= 180.0) throw new DomainException("INVALID_DRAFT_TOOL", "Invalid draft punch metadata.");
        return new(normId, normName, 1, profile.HeightMm, radiusMm, angleDeg, null, GeometryUsable: false, UnverifiedProvenance);
    }
    public static DieDto CreateDraftDie(string dieId, string name, DxfImportedProfile profile, double? vOpeningMm = null, double radiusMm = 0.0, double angleDeg = 90.0)
    {
        ArgumentNullException.ThrowIfNull(profile);
        double vMm = vOpeningMm ?? Math.Max(1.0, Math.Round(profile.WidthMm * 0.5, 3));
        if (!ValidToolId(dieId, out string normId) || !FileTransferService.ValidatePortableName(name, 64, out string normName) || !double.IsFinite(vMm) || vMm <= 0.0 || !double.IsFinite(radiusMm) || radiusMm < 0.0 || !double.IsFinite(angleDeg) || angleDeg is <= 0.0 or >= 180.0) throw new DomainException("INVALID_DRAFT_TOOL", "Invalid draft die metadata.");
        return new(normId, normName, 1, vMm, profile.HeightMm, radiusMm, angleDeg, null, GeometryUsable: false, UnverifiedProvenance);
    }
    private static bool ValidToolId(string? id, out string norm) { norm = (id ?? string.Empty).Trim(); if (norm.Length is < 1 or > 64) return false; foreach (char c in norm) if (!char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-')) return false; return true; }
    private static string? ParseLine(ReadOnlySpan<(int Code, string Val)> props, double scale, List<List<Point2DDto>> chains)
    {
        double? x1 = null, y1 = null, x2 = null, y2 = null;
        foreach (var (c, v) in props)
        {
            if (CheckPlanar(c, v, scale) is { } pErr) return pErr;
            if (c is not (10 or 20 or 11 or 21)) continue;
            if (TryCoordMm(v, scale, out double mm) is { } err) return err;
            if (c == 10) x1 = mm; else if (c == 20) y1 = mm; else if (c == 11) x2 = mm; else y2 = mm;
        }
        if (!x1.HasValue || !y1.HasValue || !x2.HasValue || !y2.HasValue) return "DXF_MALFORMED_SYNTAX";
        var p1 = new Point2DDto(x1.Value, y1.Value); var p2 = new Point2DDto(x2.Value, y2.Value);
        if (Dist(p1, p2) <= 1e-7) return "DXF_DEGENERATE_CONTOUR";
        chains.Add([p1, p2]); return null;
    }
    private static string? ParseArc(ReadOnlySpan<(int Code, string Val)> props, double scale, List<List<Point2DDto>> chains)
    {
        double? cx = null, cy = null, r = null, sDeg = null, eDeg = null;
        foreach (var (c, v) in props)
            if (CheckPlanar(c, v, scale) is { } pErr) return pErr;
            else if (c is 10 or 20 or 40) { if (TryCoordMm(v, scale, out double mm) is { } err) return err; if (c == 10) cx = mm; else if (c == 20) cy = mm; else r = mm; }
            else if (c is 50 or 51) { if (!TryFinite(v, out double deg)) return "DXF_NON_FINITE_VALUE"; if (Math.Abs(deg) > 36_000.0) return "DXF_COORDINATE_OUT_OF_DOMAIN"; if (c == 50) sDeg = deg; else eDeg = deg; }
        if (!cx.HasValue || !cy.HasValue || !r.HasValue || !sDeg.HasValue || !eDeg.HasValue) return "DXF_MALFORMED_SYNTAX";
        double sNorm = ((sDeg.Value % 360.0) + 360.0) % 360.0, sweepDeg = (((eDeg.Value - sDeg.Value) % 360.0) + 360.0) % 360.0;
        if (r.Value <= 0.0 || Math.Abs(eDeg.Value - sDeg.Value) <= 1e-6 || sweepDeg <= 1e-6 || sweepDeg >= 360.0 - 1e-6) return "DXF_INVALID_ARC_RADIUS";
        int steps = Math.Clamp((int)Math.Ceiling(sweepDeg / 7.5), 4, 128); var pts = new List<Point2DDto>(steps + 1);
        for (int s = 0; s <= steps; s++) { double ang = sNorm + sweepDeg * s / steps, px = cx.Value + r.Value * double.CosPi(ang / 180.0), py = cy.Value + r.Value * double.SinPi(ang / 180.0); if (!InDomain(px) || !InDomain(py)) return "DXF_COORDINATE_OUT_OF_DOMAIN"; pts.Add(new(px, py)); }
        chains.Add(pts); return null;
    }
    private static string? ParseLwPoly(ReadOnlySpan<(int Code, string Val)> props, double scale, List<List<Point2DDto>> chains)
    {
        int flags = 0; int? expectedCount = null; var verts = new List<(double X, double Y, double B)>(); double? curX = null, curY = null; double curB = 0.0;
        foreach (var (c, v) in props)
            if (CheckPlanar(c, v, scale) is { } pErr) return pErr;
            else if (c == 70) { if (!int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out flags)) return "DXF_MALFORMED_SYNTAX"; }
            else if (c == 90) { if (!int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cnt) || cnt < 0) return "DXF_MALFORMED_SYNTAX"; if (cnt > MaxContourVertices) return "DXF_ENTITY_LIMIT_EXCEEDED"; expectedCount = cnt; }
            else if (c == 10) { if (curX.HasValue) { if (!curY.HasValue) return "DXF_MALFORMED_SYNTAX"; if (verts.Count >= MaxContourVertices) return "DXF_ENTITY_LIMIT_EXCEEDED"; verts.Add((curX.Value, curY.Value, curB)); curY = null; curB = 0.0; } if (TryCoordMm(v, scale, out double xMm) is { } err) return err; curX = xMm; }
            else if (c == 20) { if (!curX.HasValue || curY.HasValue) return "DXF_MALFORMED_SYNTAX"; if (TryCoordMm(v, scale, out double yMm) is { } err) return err; curY = yMm; }
            else if (c == 42 && (!curX.HasValue || !TryFinite(v, out curB))) return curX.HasValue ? "DXF_NON_FINITE_VALUE" : "DXF_MALFORMED_SYNTAX";
        if (curX.HasValue) { if (!curY.HasValue) return "DXF_MALFORMED_SYNTAX"; if (verts.Count >= MaxContourVertices) return "DXF_ENTITY_LIMIT_EXCEEDED"; verts.Add((curX.Value, curY.Value, curB)); }
        if ((expectedCount.HasValue && expectedCount.Value != verts.Count) || verts.Count < 2) return "DXF_MALFORMED_SYNTAX";
        int segCount = (flags & 1) != 0 ? verts.Count : verts.Count - 1; var pts = new List<Point2DDto>(verts.Count * 2) { new(verts[0].X, verts[0].Y) };
        for (int i = 0; i < segCount; i++) { if (AppendBulge(pts, new(verts[i].X, verts[i].Y), new(verts[(i + 1) % verts.Count].X, verts[(i + 1) % verts.Count].Y), verts[i].B) is { } err) return err; if (pts.Count > MaxContourVertices * 2) return "DXF_ENTITY_LIMIT_EXCEEDED"; }
        chains.Add(pts); return null;
    }
    private static string? AppendBulge(List<Point2DDto> pts, Point2DDto p1, Point2DDto p2, double bulge)
    {
        double dx = p2.XMm - p1.XMm, dy = p2.YMm - p1.YMm, chord = Math.Sqrt(dx * dx + dy * dy);
        if (chord <= 1e-7) return null;
        if (Math.Abs(bulge) <= 1e-9) { pts.Add(p2); return null; }
        double b2 = bulge * bulge; if (!double.IsFinite(b2)) return "DXF_NON_FINITE_VALUE";
        double r = chord * (1.0 + b2) / (4.0 * Math.Abs(bulge)), h = chord * (1.0 - b2) / (4.0 * bulge), cx = 0.5 * (p1.XMm + p2.XMm) + h * (-dy / chord), cy = 0.5 * (p1.YMm + p2.YMm) + h * (dx / chord);
        double theta = 4.0 * Math.Atan(bulge), a0 = Math.Atan2(p1.YMm - cy, p1.XMm - cx);
        int steps = Math.Clamp((int)Math.Ceiling(Math.Abs(theta) * (180.0 / Math.PI) / 7.5), 4, 128);
        for (int s = 1; s < steps; s++) { double ang = a0 + theta * s / steps, px = cx + r * Math.Cos(ang), py = cy + r * Math.Sin(ang); if (!InDomain(px) || !InDomain(py)) return "DXF_COORDINATE_OUT_OF_DOMAIN"; pts.Add(new(px, py)); }
        pts.Add(p2); return null;
    }

    private static string? CheckPlanar(int c, string v, double scale)
        => c is 30 or 31 or 38 ? (!TryFinite(v, out double z) ? "DXF_NON_FINITE_VALUE" : Math.Abs(z * scale) > 1e-6 ? "DXF_UNSUPPORTED_3D_OR_EXTRUSION" : null)
        : c is 210 or 220 or 230 ? (!TryFinite(v, out double e) ? "DXF_NON_FINITE_VALUE" : ((c is 210 or 220 && Math.Abs(e) > 1e-6) || (c == 230 && Math.Abs(e - 1.0) > 1e-6)) ? "DXF_UNSUPPORTED_3D_OR_EXTRUSION" : null) : null;
    private static string? TryCoordMm(string s, double scale, out double mm) { mm = 0.0; if (!TryFinite(s, out double raw)) return "DXF_NON_FINITE_VALUE"; mm = raw * scale; return InDomain(mm) ? null : "DXF_COORDINATE_OUT_OF_DOMAIN"; }
    private static bool TryFinite(string s, out double v) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && double.IsFinite(v);
    private static bool InDomain(double mm) => double.IsFinite(mm) && Math.Abs(mm) <= MaxCoordAbsMm;
    private static double Dist(Point2DDto a, Point2DDto b) { double dx = a.XMm - b.XMm, dy = a.YMm - b.YMm; return Math.Sqrt(dx * dx + dy * dy); }
}
