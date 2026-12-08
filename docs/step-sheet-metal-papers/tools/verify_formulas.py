#!/usr/bin/env python3
"""
Independent Dimensional & Numerical Verification Suite for the Pressbrake CAD/CAM/CNC Knowledge Base.
Covers canonical benchmark S235 (t=2.0 mm, V=16.0 mm, beta=90 deg, b=1000 mm) plus edge cases
and cross-checks published datasets from P04, P10, P11, P13, P16, P17, P23, P25, P26, P31, P32, P34, P35
as well as repo-core C# formulas.
"""

from __future__ import annotations

import json
import math
from pathlib import Path
import sys
from typing import List, Optional, Tuple


def assert_close(actual: float, expected: float, tol: float, label: str) -> None:
    err = abs(actual - expected)
    if err > tol:
        raise AssertionError(
            f"[FAIL] {label}: actual={actual:.6f}, expected={expected:.6f}, err={err:.6f} > tol={tol}"
        )


def section(title: str) -> None:
    print(f"\n{'=' * 78}\n{title}\n{'=' * 78}")


# ---------------------------------------------------------------------------
# 1. Topic 01 — B-Rep / AAG / Thickness / Deformation Forces
# ---------------------------------------------------------------------------
def verify_topic_01() -> None:
    section("TOPIC 01 — B-Rep / AAG / Slanted Cut / Deformation Process Forces")
    # P16_Slyadnev2026 p.5: x = t / cos(alpha - pi/2)
    t = 2.0
    for alpha_deg, expected_x in [(90.0, 2.0), (120.0, 2.0 / math.cos(math.radians(30.0))), (60.0, 2.0 / math.cos(math.radians(-30.0)))]:
        x = t / math.cos(math.radians(alpha_deg) - math.pi / 2.0)
        assert_close(x, expected_x, 1e-9, f"Slanted cut alpha={alpha_deg}")
        print(f"  Slanted cut (t=2mm, alpha={alpha_deg:5.1f} deg): thickness face width x = {x:.4f} mm")

    # P04_Gupta2014 p.7 Step 5 & p.8 Table 1 (ALL 4 REAL PUBLISHED ROWS!):
    # Low-carbon steel: tau=100 MPa, Ys=210 MPa, t=2 mm, h=10 mm, Kd=1/3
    # Branch rule (p.7 Step 5): if n_iie > 0 -> H1=t/3, H2=h-H1; else -> H1=0, H2=h!
    tau, ys, t_g, h_g, kd = 100.0, 210.0, 2.0, 10.0, 1.0 / 3.0
    p04_rows = [
        # (name, n_iie, tl_iie, tl_cie, tl_cee, exp_fs, exp_fd, exp_fh, exp_h1, exp_h2, fd_tol)
        ("Row 1 (#IIE=3)", 3, 130.0, 30.0, 0.0, 26000.0, 4200.0, 5200.0, 2.0 / 3.0, 10.0 - 2.0 / 3.0, 0.1),
        ("Row 2 (#IIE=0)", 0, 0.0, 62.83, 0.0, 0.0, 8800.0, 1760.0, 0.0, 10.0, 5.0),  # paper rounded 20*pi*140=8796.5->8800
        ("Row 3 (#IIE=1)", 1, 50.0, 71.0, 0.0, 10000.0, 9940.0, 2000.0, 2.0 / 3.0, 10.0 - 2.0 / 3.0, 0.1),
        ("Row 4 (#IIE=2)", 2, 100.0, 60.0, 0.0, 20000.0, 8400.0, 4000.0, 2.0 / 3.0, 10.0 - 2.0 / 3.0, 0.1),
    ]
    for name, n_iie, tl_iie, tl_cie, tl_cee, exp_fs, exp_fd, exp_fh, exp_h1, exp_h2, fd_tol in p04_rows:
        h1 = (t_g / 3.0) if n_iie > 0 else 0.0
        h2 = h_g - h1
        fs = tau * t_g * tl_iie
        fd = kd * ys * t_g * (tl_cie + tl_cee)
        fh = 0.2 * max(fs, fd)
        assert_close(h1, exp_h1, 1e-6, f"P04 {name} H1")
        assert_close(h2, exp_h2, 1e-6, f"P04 {name} H2")
        assert_close(fs, exp_fs, 0.1, f"P04 {name} Fs")
        assert_close(fd, exp_fd, fd_tol, f"P04 {name} Fd")
        assert_close(fh, exp_fh, fd_tol * 0.25 + 0.1, f"P04 {name} Fh")
        print(f"  P04_Gupta2014 Table 1 {name}: H1={h1:.4f}, H2={h2:.4f} mm, Fs={fs:.1f}, Fd={fd:.1f}, Fh={fh:.1f} N")


# ---------------------------------------------------------------------------
# 2. Topic 02 — Unfolding / Flat Pattern / BA / BD / K-Factor / DIN 6935
# ---------------------------------------------------------------------------
def iso_ba_bd(r_i: float, t: float, k_iso: float, beta_deg: float) -> Tuple[float, float, float, float]:
    """
    Canonical convention:
      beta_deg: included interior angle in (0, 180)
      theta = pi - beta: bend / deflection angle in (0, pi)
    Returns (theta_deg, BA, OSSB, BD).
    """
    if not (0.0 < beta_deg < 180.0):
        raise ValueError(f"beta_deg must be in (0, 180), got {beta_deg}")
    theta_deg = 180.0 - beta_deg
    theta_rad = math.radians(theta_deg)
    ba = theta_rad * (r_i + k_iso * t)
    ossb = (r_i + t) * math.tan(theta_rad / 2.0)
    bd = 2.0 * ossb - ba
    return theta_deg, ba, ossb, bd


def k_from_bd(r_i: float, t: float, bd: float, beta_deg: float) -> float:
    theta_rad = math.radians(180.0 - beta_deg)
    ossb = (r_i + t) * math.tan(theta_rad / 2.0)
    ba = 2.0 * ossb - bd
    return (ba / theta_rad - r_i) / t


def din6935_k_iso(r_i: float, t: float) -> float:
    """DIN 6935 neutral layer factor k_DIN = clamp(0.65 + 0.5*log10(Ri/t), 0.50, 1.00); K_ISO = k_DIN/2 in [0.25, 0.50]."""
    if t <= 0.0:
        raise ValueError("t must be > 0")
    ratio = r_i / t
    if ratio <= 0.0:
        return 0.25  # smooth limit matching lower bound k_DIN = 0.50 for Ri/t <= 0.5
    k_din = max(0.50, min(1.0, 0.65 + 0.5 * math.log10(ratio)))
    return 0.5 * k_din


def hem_ba_bd(t: float, g_hem: float = 0.0, k_hem: float = 0.38) -> Tuple[float, float]:
    """
    Continuous 180-deg hem flat-pattern compensation (bypasses tan(90 deg) singularity):
      R_i = g_hem / 2,  R_o = t + g_hem / 2 (outside setback per flange)
      BA_hem = pi * (g_hem / 2 + k_hem * t) > 0
      BD_hem = 2 * R_o - BA_hem  (deducted from outside lengths L1_out + L2_out)
    Note: At g_hem=0, k_hem=0.50 -> BA_hem = (pi/2)*t = 1.5708*t and BD_hem = (2 - pi/2)*t = 0.4292*t (~0.43*t!).
    """
    r_i = 0.5 * g_hem
    r_o = t + r_i
    ba_hem = math.pi * (r_i + k_hem * t)
    bd_hem = 2.0 * r_o - ba_hem
    return ba_hem, bd_hem


def verify_topic_02() -> None:
    section("TOPIC 02 — Unfolding / BA / BD / K-Factor / DIN 6935 / Spanning Tree")
    # Check DIN 6935 against P13_Schmid2026 p.6 Section 5 (EN AW-6082 T6, t=1.0 mm, Ri=3.0 mm -> k=0.4445)
    k_p13 = din6935_k_iso(3.0, 1.0)
    assert_close(k_p13, 0.4443, 0.0005, "P13 DIN 6935 K_ISO for Ri=3, t=1")
    # Regression guard: DIN 6935 lower bound clamp prevents negative K_ISO for small Ri/t & discontinuity at Ri=0
    for ri_small in (0.0, 0.001, 0.01, 0.05, 0.2, 0.5):
        k_small = din6935_k_iso(ri_small, 2.0)
        assert 0.25 <= k_small <= 0.50, f"DIN 6935 K_ISO out of [0.25, 0.50] for Ri={ri_small}: {k_small}"
    assert_close(din6935_k_iso(0.0, 2.0), din6935_k_iso(0.001, 2.0), 1e-12, "DIN 6935 continuity at Ri=0")
    print(f"  P13_Schmid2026 p.6 check (t=1mm, Ri=3mm): DIN6935 K_ISO = {k_p13:.4f} (paper reports 0.4445); small-Ri clamp=[0.25, 0.50] OK")

    # Canonical Benchmark: S235, t=2.0 mm, V=16.0 mm, beta=90 deg
    t = 2.0
    v_die = 16.0
    r_i_nat = 0.16 * v_die  # natural air-bend inner radius ~0.16*V = 2.56 mm
    k_din_nat = din6935_k_iso(r_i_nat, t)
    for label, r_i, k_iso, beta_deg in [
        ("Benchmark S235 natural Ri=2.56 (0.16*V), K_DIN", r_i_nat, k_din_nat, 90.0),
        ("Benchmark S235 Ri=2.0 (=1*t), K=0.33 (Kannan k=0.17)", 2.0, 0.33, 90.0),
        ("Benchmark S235 Ri=2.0 (=1*t), K=0.44 (shop standard)", 2.0, 0.44, 90.0),
        ("Edge acute beta=45 deg (theta=135 deg), Ri=2.56", r_i_nat, k_din_nat, 45.0),
        ("Edge obtuse beta=135 deg (theta=45 deg), Ri=2.56", r_i_nat, k_din_nat, 135.0),
        ("Edge zero-radius Ri=0.0, K=0.33, beta=90 deg", 0.0, 0.33, 90.0),
    ]:
        theta_deg, ba, ossb, bd = iso_ba_bd(r_i, t, k_iso, beta_deg)
        k_rt = k_from_bd(r_i, t, bd, beta_deg)
        assert_close(k_rt, k_iso, 1e-12, f"K roundtrip {label}")
        v_din = -bd
        # Check Kannan P11 equivalence: La = (r_mid - k_kannan*t)*theta where r_mid = r_i + t/2, k_kannan = 0.5 - k_iso
        k_kannan = 0.5 - k_iso
        la_kannan = ((r_i + t / 2.0) - k_kannan * t) * math.radians(theta_deg)
        assert_close(la_kannan, ba, 1e-12, f"Kannan P11 equivalence {label}")
        print(
            f"  {label}:\n"
            f"    beta={beta_deg:5.1f} deg, theta={theta_deg:5.1f} deg, Ri={r_i:.2f}, K={k_iso:.4f} -> "
            f"BA={ba:.4f} mm, OSSB={ossb:.4f} mm, BD={bd:.4f} mm, v_DIN={v_din:.4f} mm"
        )

    # Continuous Closed/Open Hem check (beta -> 0, theta = 180 deg, tan(90) singularity guarded):
    ba_hem_05, bd_hem_05 = hem_ba_bd(t, g_hem=0.0, k_hem=0.50)
    ba_hem_38, bd_hem_38 = hem_ba_bd(t, g_hem=0.0, k_hem=0.38)
    ba_hem_eps, _ = hem_ba_bd(t, g_hem=1e-4, k_hem=0.38)
    assert_close(bd_hem_05, (2.0 - math.pi / 2.0) * t, 1e-12, "Closed hem BD(K=0.5) == 0.4292*t")
    assert abs(ba_hem_eps - ba_hem_38) < 1e-3, "Hem BA must be continuous as g_hem -> 0+"
    print(
        f"  Closed hem (t=2mm, g=0, theta=180 deg): K=0.50 -> BA={ba_hem_05:.4f} mm, BD={bd_hem_05:.4f} mm (0.4292*t!) | "
        f"K=0.38 -> BA={ba_hem_38:.4f} mm, BD={bd_hem_38:.4f} mm (continuous as g->0+)"
    )

    # P10_LiuTai2007 Eqs. 1-2: cube box F=6, Ec=12 -> Ef=5, Es=7
    f_cube, ec_cube = 6, 12
    ef_cube = f_cube - 1
    es_cube = ec_cube - f_cube + 1
    assert ef_cube == 5 and es_cube == 7
    print(f"  P10_LiuTai2007 Cube topology (F=6, Ec=12): fold edges Ef={ef_cube}, seam edges Es={es_cube}")


# ---------------------------------------------------------------------------
# 3. Topic 03 — Foil Kinematics (Border Trihedron T = T_BA * R * T_R) & FTU
# ---------------------------------------------------------------------------
def verify_topic_03() -> None:
    section("TOPIC 03 — Foil Kinematics (T = T_BA * R * T_R) & De Vin FTU-Rule")
    # 2D cross-section verification of P16_Slyadnev2026 T = T_BA * R * T_R
    # Flange 1 horizontal from x=0 to x=L1 - (Ri+t), along y=0 (outer bottom) to y=t (inner top)
    # 90 deg upward bend at corner (x_c = L1 - (Ri+t), y_c = Ri+t)
    l1, l2, r_i, t, k_iso = 50.0, 40.0, 2.0, 2.0, 0.44
    beta_deg = 90.0
    theta = math.radians(180.0 - beta_deg)
    ba = theta * (r_i + k_iso * t)
    bd = 2.0 * (r_i + t) * math.tan(theta / 2.0) - ba
    expected_flat = l1 + l2 - bd

    # In neutral-fiber 2D coordinates:
    # Tangent point 1 (end of flat flange 1): p1 = (L1 - (Ri+t), 0)
    # Tangent point 2 (start of flat flange 2): p2 = (L1 - (Ri+t) + Rn*sin(theta), Rn*(1 - cos(theta))) -> wait, in 3D:
    # Flange 2 starts at tangent point on outer/inner face: x_t2 = L1 - (Ri+t) + (Ri+t)*sin(theta) = L1, y_t2 = (Ri+t)*(1-cos(theta)) = Ri+t
    # Flange 2 tip is at (L1, L2) in outer-surface coordinates!
    # Unfolding flange 2 relative to tangent point T2 = (L1, Ri+t) -> T1 = (L1-(Ri+t), 0):
    # Step 1 (T_R): translate T2 to origin: (x - L1, y - (Ri+t))
    # Step 2 (R): rotate clockwise by -theta (-90 deg) so vertical flange becomes horizontal +x:
    #             x' = x*cos(-theta) - y*sin(-theta) = y_rel; y' = x*sin(-theta) + y*cos(-theta) = -x_rel
    # Step 3 (T_BA): translate to T1 + (BA, 0) = (L1 - (Ri+t) + BA, 0)
    tip_x, tip_y = l1, l2
    # Apply T_R:
    rx0, ry0 = tip_x - l1, tip_y - (r_i + t)  # (0, L2 - (Ri+t))
    # Apply R(-theta):
    c, s = math.cos(-theta), math.sin(-theta)
    rx1 = rx0 * c - ry0 * s
    ry1 = rx0 * s + ry0 * c
    # Apply T_BA:
    ux = rx1 + (l1 - (r_i + t)) + ba
    uy = ry1 + 0.0
    assert_close(ux, expected_flat, 1e-12, "P16 T_BA * R * T_R unfolded tip X")
    assert_close(uy, 0.0, 1e-12, "P16 T_BA * R * T_R unfolded tip Y")
    print(
        f"  P16_Slyadnev2026 T = T_BA*R*T_R (L1=50, L2=40, Ri=2, t=2, K=0.44, 90deg):\n"
        f"    Unfolded tip = ({ux:.4f}, {uy:.4f}) mm == L1+L2-BD = {expected_flat:.4f} mm (seam err=0.0000 mm)"
    )

    # P17_DeVin1994 p.7-8 FTU-rule: 0.5*W > D_b*sin(alpha/2) + L_s*sin(beta)*cos(alpha/2)
    # Note: in P17, alpha is included punch/bend angle (e.g. 90 deg), beta is adjacent bend angle (90 deg)
    d_b, l_s, alpha_p17, beta_p17 = 15.0, 25.0, math.radians(90.0), math.radians(90.0)
    rhs = d_b * math.sin(alpha_p17 / 2.0) + l_s * math.sin(beta_p17) * math.cos(alpha_p17 / 2.0)
    w_punch = 60.0  # straight punch half-width = 30 mm > 28.284 mm -> collision!
    w_gooseneck_wr = -15.0  # gooseneck recessed relief W_R < 0 -> no collision!
    assert 0.5 * w_punch > rhs, "Straight punch should trigger FTU collision"
    assert not (w_gooseneck_wr > rhs), "Gooseneck punch should clear FTU collision"
    print(
        f"  P17_DeVin1994 FTU-rule (Db=15, Ls=25, 90deg): RHS={rhs:.4f} mm | "
        f"Straight W/2={0.5*w_punch:.1f} -> COLLIDE | Gooseneck W_R={w_gooseneck_wr:.1f} -> CLEAR"
    )


# ---------------------------------------------------------------------------
# 4. Topic 04 — Bend Sequence / Backgauge / Tolerance Conversion
# ---------------------------------------------------------------------------
def verify_topic_04() -> None:
    section("TOPIC 04 — Tolerance Conversion (De Vin 1994) & Backgauge Stability")
    # P17_DeVin1994 p.6 Worst-Case Tolerance Conversion
    delta_l = 0.20  # bend allowance error [mm]
    delta_p = 0.10  # backgauge positioning error [mm]
    delta_alpha_deg = 0.50  # bend angle error [deg]
    delta_alpha_rad = math.radians(delta_alpha_deg)
    l3 = 50.0  # gauged flange length [mm]

    tol3_min = 0.5 * delta_l + delta_p
    tol1_loss = 0.5 * delta_l + delta_p + 0.5 * delta_alpha_rad * l3
    assert_close(tol3_min, 0.20, 1e-12, "De Vin tol3_min")
    assert_close(tol1_loss, 0.4181661565, 1e-6, "De Vin tol1_loss")

    # Case A: feasible (tol3=0.30, tol1=0.50)
    tol3_a, tol1_a = 0.30, 0.50
    ok_a = (tol3_a >= tol3_min) and ((tol1_a - tol1_loss) > 0.0)
    # Case B: infeasible due to tol1 exhaustion (tol3=0.30, tol1=0.40)
    tol3_b, tol1_b = 0.30, 0.40
    ok_b = (tol3_b >= tol3_min) and ((tol1_b - tol1_loss) > 0.0)
    # Case C: infeasible due to tol3 failure (tol3=0.15, tol1=1.00)
    tol3_c, tol1_c = 0.15, 1.00
    ok_c = (tol3_c >= tol3_min) and ((tol1_c - tol1_loss) > 0.0)
    assert ok_a and (not ok_b) and (not ok_c)
    print(
        f"  De Vin 1994 Tolerance Conversion (dL=0.20mm, dP=0.10mm, da=0.50deg, L3=50mm):\n"
        f"    tol3_min = {tol3_min:.4f} mm | tol1_loss = {tol1_loss:.4f} mm\n"
        f"    Case A (tol3=0.30, tol1=0.50) -> tol1_prev={tol1_a - tol1_loss:+.4f} mm -> PASS\n"
        f"    Case B (tol3=0.30, tol1=0.40) -> tol1_prev={tol1_b - tol1_loss:+.4f} mm -> PRUNE\n"
        f"    Case C (tol3=0.15, tol1=1.00) -> tol3<tol3_min -> PRUNE"
    )

    # 2-point backgauge spread check: |Z2 - Z1| >= max(0.45 * L_bend, 60 mm)
    l_bend = 1000.0
    c_f = 12.0  # finger half-width [mm]
    min_spread = max(0.45 * l_bend, 60.0)
    z1_opt, z2_opt = c_f + 100.0, l_bend - c_f - 100.0  # 112 and 888 -> spread 776 >= 450
    assert (z2_opt - z1_opt) >= min_spread
    print(f"  Backgauge 2-point spread (L_bend=1000mm): min_spread={min_spread:.1f} mm, Z1={z1_opt:.1f}, Z2={z2_opt:.1f} -> PASS")


# ---------------------------------------------------------------------------
# 5. Topic 05 — Multi-Station Layout (Verlinden 2007) & Tool Segmentation DP
# ---------------------------------------------------------------------------
def place_stations(order: List[int], widths: dict, left_clr: dict, right_clr: dict) -> dict:
    z = {}
    for idx, st in enumerate(order):
        if idx == 0:
            z[st] = left_clr[st] + widths[st] / 2.0
        else:
            prev = order[idx - 1]
            z[st] = z[prev] + widths[prev] / 2.0 + max(right_clr[prev], left_clr[st]) + widths[st] / 2.0
    return z


def walk_distance(seq: List[int], z: dict) -> float:
    return sum(abs(z[seq[i + 1]] - z[seq[i]]) for i in range(len(seq) - 1))


def segment_dp(l_min: int, l_max: int, stock: List[Tuple[int, int]]) -> Optional[Tuple[int, List[int]]]:
    """
    Minimum-segment-count bounded knapsack DP for tool segmentation (integer mm).
    Returns (count, chosen_segments_descending) for minimum pieces within [l_min, l_max],
    tie-breaking by maximum total length <= l_max.
    """
    inf = 10**9
    dp: List[Tuple[int, Optional[List[int]]]] = [(inf, None)] * (l_max + 1)
    dp[0] = (0, [])
    for seg_len, qty in stock:
        for _ in range(qty):
            for s in range(l_max, seg_len - 1, -1):
                prev_cnt, prev_list = dp[s - seg_len]
                if prev_cnt + 1 < dp[s][0]:
                    dp[s] = (prev_cnt + 1, prev_list + [seg_len])
    best_s = None
    best_key = (inf, 1)
    for s in range(l_min, l_max + 1):
        cnt, lst = dp[s]
        if lst is not None:
            key = (cnt, -s)  # fewest segments, then longest coverage <= l_max
            if key < best_key:
                best_key = key
                best_s = s
    if best_s is None:
        return None
    cnt, lst = dp[best_s]
    return cnt, sorted(lst, reverse=True)


def verify_topic_05() -> None:
    section("TOPIC 05 — Multi-Station Z-Layout (Verlinden 2007) & Tool Segmentation DP")
    # P25_Verlinden2007 p.10 worked example:
    widths = {1: 100.0, 2: 80.0}
    left_c = {1: 90.0, 2: 80.0}
    right_c = {1: 70.0, 2: 50.0}
    seq = [1, 2, 1]

    z_21 = place_stations([2, 1], widths, left_c, right_c)
    d_21 = walk_distance(seq, z_21)
    assert_close(z_21[2], 120.0, 1e-9, "Verlinden [2,1] z2")
    assert_close(z_21[1], 300.0, 1e-9, "Verlinden [2,1] z1")
    assert_close(d_21, 360.0, 1e-9, "Verlinden [2,1] D_walk")

    z_12 = place_stations([1, 2], widths, left_c, right_c)
    d_12 = walk_distance(seq, z_12)
    assert_close(z_12[1], 140.0, 1e-9, "Verlinden [1,2] z1")
    assert_close(z_12[2], 310.0, 1e-9, "Verlinden [1,2] z2")
    assert_close(d_12, 340.0, 1e-9, "Verlinden [1,2] D_walk")
    print(f"  P25_Verlinden2007 [2,1]: z2={z_21[2]:.1f}, z1={z_21[1]:.1f}, D_walk={d_21:.1f} mm")
    print(f"  P25_Verlinden2007 [1,2]: z1={z_12[1]:.1f}, z2={z_12[2]:.1f}, D_walk={d_12:.1f} mm (optimal)")

    # Tool Segmentation DP on repo-core standard segments [500, 200, 100, 50, 25, 15, 10]
    stock_core = [(500, 2), (200, 2), (100, 2), (50, 2), (25, 2), (15, 2), (10, 2)]
    # Box inner width W_box=350 mm, side clearance 3 mm/side -> L_max=344 mm, L_min=340 mm
    res = segment_dp(340, 344, stock_core)
    assert res is not None
    cnt, segs = res
    assert 340 <= sum(segs) <= 344 and cnt == 4  # 200 + 100 + 25 + 15 = 340 (4 segments)
    print(f"  Tool Segmentation DP (W_box=350mm, target=[340,344]): {cnt} segments -> {segs} (sum={sum(segs)} mm)")

    # European Horn set [415, 200, 100, 50, 40, 20, 15, 10] with 2 horns of 100mm each -> remaining [140, 144]
    stock_eu = [(200, 2), (100, 2), (50, 2), (40, 2), (20, 2), (15, 2), (10, 2)]
    res_horn = segment_dp(140, 144, stock_eu)
    assert res_horn is not None
    cnt_h, segs_h = res_horn
    assert sum(segs_h) == 140 and cnt_h == 2  # [100, 40] + LeftHorn(100) + RightHorn(100) = 340 mm
    print(f"  European Horn Box Layout (W_box=350mm): LeftHorn(100) + {segs_h} + RightHorn(100) = {200+sum(segs_h)} mm")


# ---------------------------------------------------------------------------
# 6. Topic 06 — Air Bending Mechanics, Depth, Force, Springback, Crowning
# ---------------------------------------------------------------------------
def vorkov_circular_model(
    w0: float,
    r_d: float,
    alpha_d_deg: float,
    r_p: float,
    t: float,
    b_mm: float,
    beta_load_deg: float,
    e_mpa: float,
    e_sec_mpa: float,
    nu: float,
    k_s: float,
    n_s: float,
    e0_s: float,
    mu: float = 0.20,
) -> dict:
    """Exact implementation of Vorkov et al. (2018) ASME JMSE [P31] Eqs. 1-30."""
    theta_h = math.radians((180.0 - beta_load_deg) / 2.0)  # half bend angle [rad]
    w = w0 + 2.0 * r_d * math.tan(math.radians(45.0 - alpha_d_deg / 4.0))  # Eq. 3
    r_a = r_p + t / 2.0
    l_a = theta_h * r_a  # Eq. 1
    l_d = w / (2.0 * math.cos(theta_h)) - (r_d + t / 2.0 + r_a) * math.tan(theta_h)  # Eq. 2
    if l_d <= 0.0:
        raise ValueError(f"Non-positive straight leg l_d={l_d:.4f} mm (tooling/geometry interference)")

    eps_b = t / (2.0 * r_a)  # Eq. 6
    # Exact Swift unit moment Eq. 15:
    c_ps = (2.0 / math.sqrt(3.0)) ** (n_s + 1.0)
    term_a = ((eps_b + e0_s) ** (n_s + 2.0) - e0_s ** (n_s + 2.0)) / (n_s + 2.0)
    term_b = e0_s * ((eps_b + e0_s) ** (n_s + 1.0) - e0_s ** (n_s + 1.0)) / (n_s + 1.0)
    sigma_a_exact = c_ps * (k_s / (2.0 * eps_b * eps_b)) * (term_a - term_b)  # [MPa = N/mm^2]

    # Simplified Aerens/Swift unit moment Eq. 16-17:
    e_d = e0_s * ((1.0 + n_s / 2.0) ** (1.0 / n_s)) if e0_s > 0.0 else 0.0
    sigma_a_simp = c_ps * (k_s / (2.0 * (n_s + 2.0))) * ((eps_b + e_d) ** n_s)

    # Bending moment & force Eqs. 20-25:
    m_a = sigma_a_exact * b_mm * (t ** 2)  # [N*mm]
    f_n = m_a / (l_d + mu * (t / 2.0))  # [N]
    f_b_n = 2.0 * f_n * math.cos(theta_h) * (1.0 + mu * math.tan(theta_h))  # [N]
    f_b_kn = f_b_n / 1000.0

    # Springback Eq. 28 [rad -> deg]:
    e_prime = e_mpa / (1.0 - nu ** 2)
    e_sec_prime = e_sec_mpa / (1.0 - nu ** 2)
    delta_beta_rad = (12.0 * sigma_a_exact / t) * ((2.0 * l_a) / e_sec_prime + l_d / e_prime)
    delta_beta_deg = math.degrees(delta_beta_rad)

    # Exact rigid-plastic punch penetration depth d_Y (from top of flat sheet at rest on die shoulders):
    # Equivalent forms verified identically:
    d_y = (w / 2.0) * math.tan(theta_h) - (r_p + t + r_d) * (1.0 / math.cos(theta_h) - 1.0)
    d_y_alt = (w / 2.0 - (r_d + t + r_p) * math.sin(theta_h)) * math.tan(theta_h) + (r_d + t + r_p) * (1.0 - math.cos(theta_h))
    assert_close(d_y, d_y_alt, 1e-12, "d_Y two equivalent forms")

    # Sensitivity |d(beta)/d(d_Y)| in deg/mm:
    # dd_Y/d(theta_h) = (w/2)/cos^2(theta_h) - (r_p+t+r_d)*sin(theta_h)/cos^2(theta_h)
    dd_y_dtheta_h = (w / 2.0 - (r_p + t + r_d) * math.sin(theta_h)) / (math.cos(theta_h) ** 2)
    if dd_y_dtheta_h <= 0.0:
        raise ValueError(f"Non-positive dd_Y/dtheta_h={dd_y_dtheta_h:.4f} mm/rad (geometric interference)")
    # Since theta_h = (pi - beta)/2 -> d(beta)/d(theta_h) = -2
    dbeta_ddy_deg_per_mm = math.degrees(2.0 / dd_y_dtheta_h)

    # Die-angle bottoming safety flag: air bending requires beta_load > alpha_d!
    die_bottoming_risk = beta_load_deg <= alpha_d_deg

    # Unloaded product angle & Vorkov Eq. 29-30 (Note: Vorkov "BA" is DIN 6935 v = -BD < 0!):
    beta_unloaded_deg = beta_load_deg + delta_beta_deg
    if beta_unloaded_deg >= 180.0:
        # Sheet springs completely back to flat (elastic-only bend) -> guard against division by zero / negative R_BA!
        r_ba = None
        v_vorkov = None
        ba_iso_vorkov = None
        bd_iso_vorkov = None
        elastic_only_unload = True
    else:
        theta_h_prime = math.radians((180.0 - beta_unloaded_deg) / 2.0)
        r_ba = r_a * (theta_h / theta_h_prime)
        v_vorkov = 2.0 * theta_h_prime * r_ba - 2.0 * (r_ba + t / 2.0) * math.tan(theta_h_prime)  # < 0
        ba_iso_vorkov = 2.0 * theta_h_prime * r_ba  # > 0
        bd_iso_vorkov = -v_vorkov  # > 0
        elastic_only_unload = False

    return {
        "w": w,
        "r_a": r_a,
        "l_a": l_a,
        "l_d": l_d,
        "eps_b": eps_b,
        "sigma_a_exact": sigma_a_exact,
        "sigma_a_simp": sigma_a_simp,
        "f_b_kn": f_b_kn,
        "delta_beta_deg": delta_beta_deg,
        "d_y": d_y,
        "dbeta_ddy": dbeta_ddy_deg_per_mm,
        "die_bottoming_risk": die_bottoming_risk,
        "elastic_only_unload": elastic_only_unload,
        "r_ba": r_ba,
        "v_vorkov": v_vorkov,
        "ba_iso_vorkov": ba_iso_vorkov,
        "bd_iso_vorkov": bd_iso_vorkov,
    }


def vorkov_peak_stroke_force_kn(beta_load_deg: float, **kwargs) -> float:
    """Scan stroke from beta=170 deg down to beta_load_deg to find true peak bending force (critical for acute bends!)."""
    peak = 0.0
    start_half = int(math.ceil(beta_load_deg * 2.0))
    end_half = max(start_half, 340)  # up to 170.0 deg in 0.5 deg steps
    for b2 in range(start_half, end_half + 1):
        b = max(beta_load_deg, b2 / 2.0)
        f = vorkov_circular_model(beta_load_deg=b, **kwargs)["f_b_kn"]
        if f > peak:
            peak = f
    f_bdc = vorkov_circular_model(beta_load_deg=beta_load_deg, **kwargs)["f_b_kn"]
    return max(peak, f_bdc)


def solve_compensated_loaded_angle(target_beta_deg: float, **kwargs) -> Tuple[float, dict]:
    """Fixed-point iteration to find beta_load such that beta_load + Delta_beta(beta_load) = target_beta_deg."""
    beta_load = target_beta_deg
    res = {}
    for _ in range(20):
        res = vorkov_circular_model(beta_load_deg=beta_load, **kwargs)
        next_beta = target_beta_deg - res["delta_beta_deg"]
        if abs(next_beta - beta_load) < 1e-7:
            beta_load = next_beta
            res = vorkov_circular_model(beta_load_deg=beta_load, **kwargs)
            break
        beta_load = next_beta
    return beta_load, res


def verify_topic_06() -> None:
    section("TOPIC 06 — Air Bending Mechanics, Depth d_Y, Force, Springback & Crowning")
    # Canonical Benchmark: S235 (St-37 from P31 Table 1), t=2.0 mm, V=w0=16.0 mm, Rd=2.0 mm, alpha_d=85 deg (true air-bend!), Rp=2.0 mm, b=1000 mm, beta_target=90 deg
    params_s235 = dict(
        w0=16.0,
        r_d=2.0,
        alpha_d_deg=85.0,
        r_p=2.0,
        t=2.0,
        b_mm=1000.0,
        e_mpa=220_000.0,
        e_sec_mpa=162_000.0,
        nu=0.30,
        k_s=659.0,
        n_s=0.220,
        e0_s=0.021,
        mu=0.20,
    )
    res_90 = vorkov_circular_model(beta_load_deg=90.0, **params_s235)
    beta_load, res_comp = solve_compensated_loaded_angle(90.0, **params_s235)
    f_peak_kn = vorkov_peak_stroke_force_kn(beta_load, **params_s235)
    assert not res_comp["die_bottoming_risk"], "alpha_d=85 deg should permit true air bending at 90 deg target"

    # Regression Safety Proof: alpha_d=88 deg MUST trigger DIE_BOTTOMING_INTERLOCK because beta_load=87.35 < 88!
    params_s235_88 = dict(params_s235, alpha_d_deg=88.0)
    bl_88, res_88 = solve_compensated_loaded_angle(90.0, **params_s235_88)
    assert res_88["die_bottoming_risk"] and bl_88 < 88.0, "88-deg die must flag bottoming risk for 90-deg S235!"

    # Compare with repo-core AirBendingForceEstimator.cs: F = 1.33 * UTS * b * t^2 / V
    uts_s235 = 400.0  # S235JR typical UTS = 400 MPa (EN 10025: 360-510 MPa)
    f_shop_kn = (1.33 * uts_s235 * 1000.0 * (2.0 ** 2) / 16.0) / 1000.0
    # Verify physical sanity bounds
    assert 100.0 <= res_comp["f_b_kn"] <= 200.0, f"Unexpected F_b={res_comp['f_b_kn']}"
    assert f_peak_kn >= res_comp["f_b_kn"], "Peak stroke force must be >= BDC force"
    assert 0.5 <= res_comp["delta_beta_deg"] <= 3.5, f"Unexpected springback={res_comp['delta_beta_deg']}"
    assert 5.5 <= res_comp["d_y"] <= 7.0, f"Unexpected d_Y={res_comp['d_y']}"
    assert_close(res_90["sigma_a_exact"], res_90["sigma_a_simp"], 3.0, "Vorkov Eq.15 vs Eq.16 Swift unit moment")

    print("  Canonical Benchmark: S235 (St-37), t=2.0mm, V=16.0mm, Rd=2.0mm, ad=85deg, Rp=2.0mm, b=1000mm, target=90deg")
    print(f"    w (shoulder c-c)    = {res_comp['w']:.4f} mm")
    print(f"    R_A (neutral)       = {res_comp['r_a']:.4f} mm | l_a = {res_comp['l_a']:.4f} mm | l_d = {res_comp['l_d']:.4f} mm")
    print(f"    eps_b               = {res_comp['eps_b']:.4f} | sigma_A*(Eq15)={res_comp['sigma_a_exact']:.2f} MPa, (Eq16)={res_comp['sigma_a_simp']:.2f} MPa")
    print(f"    F_b (BDC, mu=0.2)   = {res_comp['f_b_kn']:.2f} kN ({res_comp['f_b_kn']/9.80665:.2f} tonf/m) | F_peak(stroke) = {f_peak_kn:.2f} kN ({f_peak_kn/9.80665:.2f} tonf/m)")
    print(f"    F_shop (repo-core)  = {f_shop_kn:.2f} kN ({f_shop_kn/9.80665:.2f} tonf/m, UTS=400 MPa, K=1.33)")
    print(f"    Springback Delta_b  = {res_comp['delta_beta_deg']:.3f} deg -> beta_load = {beta_load:.3f} deg (> ad=85 deg AIR_BEND_OK)")
    print(f"    [SAFETY PROOF] ad=88 deg -> beta_load={bl_88:.3f} deg < 88 deg -> DIE_BOTTOMING_INTERLOCK triggered!")
    print(f"    d_Y (90 deg RP)     = {res_90['d_y']:.4f} mm | d_Y (compensated {beta_load:.2f} deg) = {res_comp['d_y']:.4f} mm")
    print(f"    Sensitivity |db/dY| = {res_comp['dbeta_ddy']:.3f} deg/mm (0.10 mm error -> {0.1*res_comp['dbeta_ddy']:.2f} deg error!)")
    print(f"    Vorkov Eq.30 v      = {res_comp['v_vorkov']:.4f} mm (<0, = -BD) | BA_iso={res_comp['ba_iso_vorkov']:.4f} mm, BD={res_comp['bd_iso_vorkov']:.4f} mm")

    # Verify DatumAndBendCalculator.cs mapping: Y_machine = Y0 + Sign * (depthMm - D0)
    y0_mm, d0_mm, sign = 120.0, 0.0, -1.0  # downward -Y convention
    y_machine = y0_mm + sign * (res_comp["d_y"] - d0_mm)
    assert_close(y_machine, 120.0 - res_comp["d_y"], 1e-9, "Datum Y mapping")
    print(f"    Datum mapping (Y0=120, D0=0, Sign=-1): Y_machine = {y_machine:.4f} mm")

    # Verify MachineKinematicsCalculator.cs Crowning & No-Scale Deflection + Analytical UDL Beam Deflection
    ton_per_m = (res_comp["f_b_kn"] / 9.80665) / (1000.0 / 1000.0)
    gain_mm_per_ton_m = 0.015  # calibrated machine crowning gain [mm / (ton/m)]
    crowning_target_mm = round(ton_per_m * gain_mm_per_ton_m, 4)
    # Analytical center deflection of simply-supported press-brake bed/ram (L_c = 2600 mm, b = 1000 mm, EI_eq = 2.5e14 N*mm^2):
    l_c = 2600.0
    b_load = 1000.0
    f_n = res_comp["f_b_kn"] * 1000.0
    ei_eq = 2.5e14  # [N*mm^2] typical 100T / 3m press brake combined bed+ram flexural rigidity
    delta_max_mm = (f_n / (48.0 * ei_eq)) * (l_c**3 - 0.5 * l_c * b_load**2 + (b_load**3) / 8.0)
    canoe_angle_err_deg = delta_max_mm * res_comp["dbeta_ddy"]
    print(
        f"    Crowning target (repo-core gain=0.015 mm/(t/m)): {crowning_target_mm:.4f} mm "
        f"| Analytical beam deflection delta_max={delta_max_mm:.4f} mm -> uncompensated canoe error ~{canoe_angle_err_deg:.2f} deg"
    )

    # Edge-case stress tests: acute 35 deg peak vs BDC force, thin 0.5 mm, thick 10 mm, Al5052, Strenx 1300 (e0=0), obtuse 175 deg guard
    params_acute = dict(params_s235, alpha_d_deg=30.0, r_p=1.0)
    f_bdc_35 = vorkov_circular_model(beta_load_deg=35.0, **params_acute)["f_b_kn"]
    f_peak_35 = vorkov_peak_stroke_force_kn(35.0, **params_acute)
    assert f_peak_35 > 3.5 * f_bdc_35, "Acute 35-deg peak stroke force must greatly exceed BDC force"
    print(f"  [SAFETY PROOF] Acute 35-deg bend (S235, ad=30, Rp=1): F_BDC={f_bdc_35:.2f} kN vs F_peak(stroke)={f_peak_35:.2f} kN ({f_peak_35/f_bdc_35:.2f}x!)")

    r_obt = vorkov_circular_model(
        w0=60.0, r_d=5.0, alpha_d_deg=86.0, r_p=30.0, t=4.0, b_mm=1000.0, beta_load_deg=175.0,
        e_mpa=205_000.0, e_sec_mpa=188_000.0, nu=0.30, k_s=1088.0, n_s=0.073, e0_s=0.007, mu=0.20,
    )
    assert r_obt["elastic_only_unload"] and r_obt["r_ba"] is None, "Obtuse beta_unloaded>=180 must guard against negative R_BA"
    print(f"  [SAFETY PROOF] Obtuse Strenx 700 beta_load=175 deg (sb={r_obt['delta_beta_deg']:.2f} deg -> flat): elastic_only_unload guarded (R_BA=None)")

    for label_e, kw_e, tgt_e in [
        ("Thin t=0.5 V=4 S235", dict(w0=4.0, r_d=0.6, alpha_d_deg=85.0, r_p=0.6, t=0.5, b_mm=1000.0, e_mpa=220000.0, e_sec_mpa=162000.0, nu=0.30, k_s=659.0, n_s=0.22, e0_s=0.021, mu=0.20), 90.0),
        ("Thick t=10 V=80 S235", dict(w0=80.0, r_d=8.0, alpha_d_deg=85.0, r_p=8.0, t=10.0, b_mm=1000.0, e_mpa=220000.0, e_sec_mpa=162000.0, nu=0.30, k_s=659.0, n_s=0.22, e0_s=0.021, mu=0.20), 90.0),
        ("Al5052 t=2 V=16", dict(w0=16.0, r_d=2.0, alpha_d_deg=80.0, r_p=2.0, t=2.0, b_mm=1000.0, e_mpa=70000.0, e_sec_mpa=60000.0, nu=0.33, k_s=390.0, n_s=0.19, e0_s=0.005, mu=0.20), 90.0),
        ("Strenx1300 t=4 w0=60 Rp=20 (e0=0)", dict(w0=60.0, r_d=5.0, alpha_d_deg=60.0, r_p=20.0, t=4.0, b_mm=1000.0, e_mpa=197500.0, e_sec_mpa=182000.0, nu=0.30, k_s=2540.0, n_s=0.133, e0_s=0.0, mu=0.30), 90.0),
    ]:
        bl_e, re_e = solve_compensated_loaded_angle(tgt_e, **kw_e)
        assert not re_e["die_bottoming_risk"] and re_e["f_b_kn"] > 0.0 and re_e["d_y"] > 0.0
        print(f"  Edge {label_e}: beta_load={bl_e:.2f} deg, sb={re_e['delta_beta_deg']:.2f} deg, dY={re_e['d_y']:.3f} mm, F_BDC={re_e['f_b_kn']:.1f} kN")

    # Verify P31 Large-Radius HSS case (Strenx 700 MC, t=4mm, w0=60mm, Rp=30mm, Rd=5mm, ad=86deg, beta=90deg, Fig. 22)
    res_hss = vorkov_circular_model(
        w0=60.0, r_d=5.0, alpha_d_deg=86.0, r_p=30.0, t=4.0, b_mm=1000.0, beta_load_deg=90.0,
        e_mpa=205_000.0, e_sec_mpa=188_000.0, nu=0.30, k_s=1088.0, n_s=0.073, e0_s=0.007, mu=0.20
    )
    print(
        f"  P31 Strenx 700 MC HSS check (t=4, w0=60, Rp=30, 90deg): "
        f"F_b={res_hss['f_b_kn']:.1f} kN/m, Delta_beta={res_hss['delta_beta_deg']:.2f} deg (Fig. 22 ~14 deg)"
    )

    # Verify P26_DeVin1996 16%-drop E'I model Eqs. 14-19 (s=2mm, Rm=4mm, E'0=230769 MPa, eps_ep=0.0015)
    s_dv, r_m_dv, e0_p, eps_ep = 2.0, 4.0, 210_000.0 / (1.0 - 0.3**2), 0.0015
    y_ep = eps_ep * r_m_dv
    y_star = min(s_dv / 2.0, (0.07 + eps_ep) * r_m_dv)
    ei_1 = (2.0 / 3.0) * (y_ep ** 3) * e0_p
    ei_2 = (
        (2.0 / 3.0) * (1.0 + (0.16 / 0.07) * eps_ep) * (y_star**3 - y_ep**3)
        - (0.32 / (0.28 * r_m_dv)) * (y_star**4 - y_ep**4)
    ) * e0_p
    ei_3 = (1.68 / 3.0) * ((s_dv**3) / 8.0 - y_star**3) * e0_p
    ei_total = ei_1 + ei_2 + ei_3
    ei_const = e0_p * (s_dv**3) / 12.0
    ei_ratio = ei_total / ei_const
    assert 0.84 <= ei_ratio <= 1.0, f"EI ratio out of [0.84, 1.0]: {ei_ratio}"
    print(f"  P26_DeVin1996 16%-drop E'I ratio (s=2, Rm=4): E'I_eff / E'I_const = {ei_ratio:.4f} (in [0.84, 1.00])")

    # Safety Flag Proof: P34_Cruz2021 Eq. 2 has a '+' sign typo! (Note: P34 Table 5 defines V = shoulder span w)
    d_y_true = (16.0 / 2.0) / math.tan(math.radians(45.0)) - (2.0 + 2.0 + 2.0) * (1.0 - math.sin(math.radians(45.0))) / math.sin(math.radians(45.0))
    y_jbp_typo = (16.0 / 2.0) / math.tan(math.radians(45.0)) + (2.0 + 2.0 + 2.0) * (1.0 - math.sin(math.radians(45.0))) / math.sin(math.radians(45.0))
    assert (y_jbp_typo - d_y_true) > 4.9, "P34 Eq.2 typo discrepancy verification"
    print(
        f"  [SAFETY PROOF] P34_Cruz2021 Eq.2 sign typo check (w=16, t=2, Rp=Rd=2, 90deg): "
        f"Exact d_Y={d_y_true:.3f} mm vs P34 printed '+'={y_jbp_typo:.3f} mm (DANGER: +{y_jbp_typo - d_y_true:.3f} mm crash!)"
    )


# ---------------------------------------------------------------------------
# 7. Topic 07 — Bump Bending, 2-Stage Hemming, 1-Trial Stroke Correction
# ---------------------------------------------------------------------------
def verify_topic_07() -> None:
    section("TOPIC 07 — Bump/Step Bending, 2-Stage Hemming & 1-Trial Stroke Correction")
    # 7.1 Bump Bending: R_in=100 mm, theta_total=90 deg, t=2.0 mm, V=16.0 mm, K=0.44, eps_max=0.20 mm
    r_in, theta_tot_deg, t, v_die, k_iso, eps_max = 100.0, 90.0, 2.0, 16.0, 0.44, 0.20
    theta_tot_rad = math.radians(theta_tot_deg)
    r_n = r_in + k_iso * t
    arc_len = r_n * theta_tot_rad
    p_max_chord = 2.0 * math.sqrt(2.0 * r_in * eps_max - eps_max**2)
    p_min_die = 0.5 * v_die
    p_upper = min(p_max_chord, 0.65 * v_die)
    n_hits = max(math.ceil(arc_len / p_upper), 3)
    d_theta_deg = theta_tot_deg / n_hits
    d_theta_rad = math.radians(d_theta_deg)
    d_x_mm = arc_len / n_hits
    chord_pitch_mm = 2.0 * r_n * math.sin(d_theta_rad / 2.0)  # matches StepBendExpander.cs L104
    # Verify actual chordal error (sagitta) <= eps_max and pitch >= p_min_die
    sagitta = r_in * (1.0 - math.cos(d_theta_rad / 2.0))
    assert sagitta <= eps_max + 1e-9, f"Sagitta {sagitta} > eps_max {eps_max}"
    assert d_x_mm >= p_min_die and chord_pitch_mm >= p_min_die, f"Pitch {d_x_mm}/{chord_pitch_mm} < p_min_die {p_min_die}"
    print(
        f"  Bump Bending (R_in=100mm, 90deg, t=2mm, V=16mm, eps_max=0.20mm):\n"
        f"    R_n={r_n:.2f} mm, Arc={arc_len:.3f} mm, p_max_chord={p_max_chord:.3f} mm, p_upper={p_upper:.3f} mm\n"
        f"    N={n_hits} hits, d_theta={d_theta_deg:.3f} deg/hit, ArcInc={d_x_mm:.4f} mm, ChordPitch={chord_pitch_mm:.4f} mm (>= {p_min_die:.1f}), sagitta={sagitta:.4f} mm (<= {eps_max:.2f})"
    )

    # 7.2 2-Stage Hemming (S235, t=2.0 mm, b=1000 mm, continuous BA_hem & BD_hem)
    f_air_90_kn = (1.33 * 400.0 * 1000.0 * (2.0**2) / 16.0) / 1000.0  # 133.0 kN
    f_hem_est_kn = 4.0 * f_air_90_kn
    h_close_closed = 2.0 * t
    h_close_open = 2.0 * t + 1.0  # g_hem = 1.0 mm
    ba_hem_05, bd_hem_05 = hem_ba_bd(t, g_hem=0.0, k_hem=0.50)
    ba_hem_38, bd_hem_38 = hem_ba_bd(t, g_hem=0.0, k_hem=0.38)
    print(
        f"  2-Stage Hemming (S235, t=2mm, b=1000mm): Step 1 pre-bend beta=30 deg | "
        f"Step 2 close height={h_close_closed:.1f}mm (closed) / {h_close_open:.1f}mm (open g=1) | "
        f"F_hem~{f_hem_est_kn:.1f} kN (4x air), Closed K=0.50: BA={ba_hem_05:.4f}/BD={bd_hem_05:.4f} mm; K=0.38: BA={ba_hem_38:.4f}/BD={bd_hem_38:.4f} mm"
    )

    # 7.3 1-Trial Analytical Jacobian Stroke Correction verified against P35_YuGuan2021 Table 10 (p.14)
    # Matching repo-core AngleCorrectionCalculator.cs L127 sign convention: angle_err_core = target - meas (<0 when underbent -> dY > 0)
    w_p35 = 12.0 + 2.0 * 1.5 * math.tan(math.radians(45.0 - 88.0 / 4.0))
    for mat, t_m, beta_meas, beta_tgt, d_step_p35 in [
        ("HC220YD #1", 0.66, 97.745, 96.0, 4.578 - 4.460),
        ("HC220YD #2", 0.66, 101.520, 100.0, 4.364 - 4.252),
        ("5182 Al #8", 1.20, 106.470, 104.0, 3.990 - 3.835),
    ]:
        angle_err_core = beta_tgt - beta_meas  # < 0 when underbent (matches repo-core AngleCorrectionCalculator.cs L127!)
        th = math.radians((180.0 - beta_meas) / 2.0)
        dd_dth = (w_p35 / 2.0 - (1.0 + t_m + 1.5) * math.sin(th)) / (math.cos(th) ** 2)
        assert dd_dth > 0.0
        d_step_analytical = -0.5 * dd_dth * math.radians(angle_err_core)  # > 0 when angle_err_core < 0
        assert d_step_analytical > 0.0, "Underbent part must produce positive delta_d_Y"
        print(
            f"  1-Trial Stroke Correction ({mat}, AngleErrorCore={angle_err_core:+.3f} deg): "
            f"Analytical Jacobian dY={d_step_analytical:+.4f} mm vs P35 Table 10 dY={d_step_p35:+.4f} mm "
            f"(diff={abs(d_step_analytical - d_step_p35):.4f} mm)"
        )
        assert abs(d_step_analytical - d_step_p35) < 0.06, "1-trial Jacobian mismatch vs P35 experimental table"

    # Safety Flag Proof: P35 Eq. 15 blows up as Delta_alpha -> 0 and is complex for Delta_alpha < 0!
    val_small = 0.41426 * 2.0 * (16.0 / 2.0) ** 0.01508 * (659.0 / 220000.0) ** 0.0285 * (235.0 / 220000.0) ** 0.0302 * (0.22**0.00994) * (0.01 ** (-0.1584))
    assert val_small > 1.0, "P35 Eq. 15 unnormalized blowup check"
    print(f"  [SAFETY PROOF] P35_YuGuan2021 Eq.15 unnormalized blowup at d_alpha=+0.01 deg: gives {val_small:.3f} mm (unphysical!)")


# ---------------------------------------------------------------------------
# 8. Topic 08 — Amada/Wila Tool Catalog, Holders, Die Risers, Special Dies & 2D->3D STL
# ---------------------------------------------------------------------------
def _poly_signed_area(pts: List[Tuple[float, float]]) -> float:
    n = len(pts)
    area2 = 0.0
    for i in range(n):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        area2 += x1 * y2 - x2 * y1
    return 0.5 * area2


def _orient2d(a: Tuple[float, float], b: Tuple[float, float], c: Tuple[float, float]) -> float:
    return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])


def _on_segment(a: Tuple[float, float], b: Tuple[float, float], p: Tuple[float, float], eps: float = 1e-9) -> bool:
    return (
        min(a[0], b[0]) - eps <= p[0] <= max(a[0], b[0]) + eps
        and min(a[1], b[1]) - eps <= p[1] <= max(a[1], b[1]) + eps
    )


def _segments_intersect(
    a1: Tuple[float, float], a2: Tuple[float, float], b1: Tuple[float, float], b2: Tuple[float, float], eps: float = 1e-9
) -> bool:
    o1 = _orient2d(a1, a2, b1)
    o2 = _orient2d(a1, a2, b2)
    o3 = _orient2d(b1, b2, a1)
    o4 = _orient2d(b1, b2, a2)
    if (o1 > eps and o2 < -eps or o1 < -eps and o2 > eps) and (o3 > eps and o4 < -eps or o3 < -eps and o4 > eps):
        return True
    if abs(o1) <= eps and _on_segment(a1, a2, b1, eps):
        return True
    if abs(o2) <= eps and _on_segment(a1, a2, b2, eps):
        return True
    if abs(o3) <= eps and _on_segment(b1, b2, a1, eps):
        return True
    if abs(o4) <= eps and _on_segment(b1, b2, a2, eps):
        return True
    return False


def _point_in_triangle_ccw(
    p: Tuple[float, float], a: Tuple[float, float], b: Tuple[float, float], c: Tuple[float, float], eps: float = 1e-9
) -> bool:
    return _orient2d(a, b, p) >= -eps and _orient2d(b, c, p) >= -eps and _orient2d(c, a, p) >= -eps


def _ear_clip_ccw(pts: List[Tuple[float, float]]) -> List[Tuple[int, int, int]]:
    """Ear-clipping triangulation for a simple CCW 2D polygon; returns n-2 index triples."""
    idx = list(range(len(pts)))
    tris: List[Tuple[int, int, int]] = []
    guard = 0
    while len(idx) > 3 and guard < len(pts) * len(pts) * 4:
        guard += 1
        clipped = False
        m = len(idx)
        for k in range(m):
            i_prev = idx[(k - 1) % m]
            i_curr = idx[k]
            i_next = idx[(k + 1) % m]
            a, b, c = pts[i_prev], pts[i_curr], pts[i_next]
            if _orient2d(a, b, c) <= 1e-9:
                continue
            has_inside = False
            for j in idx:
                if j in (i_prev, i_curr, i_next):
                    continue
                if _point_in_triangle_ccw(pts[j], a, b, c):
                    has_inside = True
                    break
            if not has_inside:
                tris.append((i_prev, i_curr, i_next))
                idx.pop(k)
                clipped = True
                break
        if not clipped:
            raise AssertionError("Ear clipping failed to find an ear (non-simple or degenerate polygon)")
    if len(idx) == 3:
        tris.append((idx[0], idx[1], idx[2]))
    return tris


def _extrude_manifold_stats(pts: List[Tuple[float, float]], length_z: float) -> Tuple[int, float]:
    """Build closed watertight extruded 3D prism mesh and return (triangle_count, signed_volume_mm3)."""
    n = len(pts)
    cap_tris = _ear_clip_ccw(pts)
    assert len(cap_tris) == n - 2, f"Expected {n - 2} cap tris, got {len(cap_tris)}"
    mesh_tris: List[Tuple[Tuple[float, float, float], Tuple[float, float, float], Tuple[float, float, float]]] = []
    # Back cap at z=0 (reversed winding for -Z outward normal)
    for i0, i1, i2 in cap_tris:
        mesh_tris.append(((pts[i0][0], pts[i0][1], 0.0), (pts[i2][0], pts[i2][1], 0.0), (pts[i1][0], pts[i1][1], 0.0)))
    # Front cap at z=length_z (CCW winding for +Z outward normal)
    for i0, i1, i2 in cap_tris:
        mesh_tris.append(
            ((pts[i0][0], pts[i0][1], length_z), (pts[i1][0], pts[i1][1], length_z), (pts[i2][0], pts[i2][1], length_z))
        )
    # Side walls (2 triangles per contour edge, outward normals)
    for i in range(n):
        j = (i + 1) % n
        a0 = (pts[i][0], pts[i][1], 0.0)
        b0 = (pts[j][0], pts[j][1], 0.0)
        b1 = (pts[j][0], pts[j][1], length_z)
        a1 = (pts[i][0], pts[i][1], length_z)
        mesh_tris.append((a0, b0, b1))
        mesh_tris.append((a0, b1, a1))

    # Signed tetrahedron volume sum = (1/6) * sum(v0 . (v1 x v2))
    vol6 = 0.0
    for v0, v1, v2 in mesh_tris:
        cx = v1[1] * v2[2] - v1[2] * v2[1]
        cy = v1[2] * v2[0] - v1[0] * v2[2]
        cz = v1[0] * v2[1] - v1[1] * v2[0]
        vol6 += v0[0] * cx + v0[1] * cy + v0[2] * cz
    return len(mesh_tris), vol6 / 6.0


def verify_topic_08() -> None:
    section("TOPIC 08 — Amada/Wila Catalog (28 Tools), Holders, Risers, Special Dies & 2D->3D STL")

    # T08-1: Amada-Promecam TipOffsetX flip compensation
    tip_offset_x = 7.0
    x_flange = 50.0
    x_tip_normal = +tip_offset_x
    x_tip_reversed = -tip_offset_x
    delta_x_flip = x_tip_reversed - x_tip_normal  # -14.0 mm
    x_cmd_reversed = x_flange + delta_x_flip
    assert_close(delta_x_flip, -14.0, 1e-9, "T08-1 TipOffsetX flip delta")
    assert_close(x_cmd_reversed, 36.0, 1e-9, "T08-1 Reversed X_cmd")
    print(f"  [T08-1] Amada TipOffsetX=+7.0mm flip: x_tip={x_tip_normal:+.1f}->{x_tip_reversed:+.1f} mm, dX={delta_x_flip:+.1f} mm, X_cmd={x_cmd_reversed:.2f} mm")

    # T08-2: Common Shut-Height with Die Riser (+50 mm) + Reground MeasuredHeightMm wear offset
    h_shut_s1 = 120.0 + 60.0 + 50.0  # Amada H120 + Die H60 + RISER-H50
    h_shut_s2 = 170.0 + 60.0 + 0.0   # Wila H170 + Die H60 + no riser
    shut_diff = abs(h_shut_s1 - h_shut_s2)
    assert shut_diff <= 0.5, f"T08-2 Common shut-height mismatch: {shut_diff}"
    h_nom, h_meas = 120.0, 119.55
    dh_wear = h_nom - h_meas
    assert_close(dh_wear, 0.45, 1e-9, "T08-2 Reground tool wear offset")
    assert 0.0 <= dh_wear <= 3.0, "T08-2 Reground wear within safe 3.0 mm bound"
    print(f"  [T08-2] Common Shut-Height: S1={h_shut_s1:.1f} vs S2={h_shut_s2:.1f} mm (diff={shut_diff:.2f}<=0.5 -> VALID) | Reground dH_wear={dh_wear:+.2f} mm")

    # T08-3: Intermediate Clamp Holder front protrusion collision + Multi-V vs Narrow T-Die body envelope
    punch_h = 120.0
    holder_h, holder_front_x, holder_rear_x = 100.0, 26.0, 20.0
    flange_pt = (-22.0, 135.0)  # clears punch height (135 > 120), hits holder front clamp!
    hits_punch = flange_pt[1] <= punch_h
    hits_holder = (punch_h <= flange_pt[1] <= punch_h + holder_h) and (-holder_front_x <= flange_pt[0] <= holder_rear_x)
    assert (not hits_punch) and hits_holder, "T08-3 Flange must clear punch but trigger COLLISION_HOLDER"
    # Multi-V 60x60 (+-30 mm) vs Narrow T-Die (+-14 mm) for downward flange at x=-20, y=-25
    down_pt = (-20.0, -25.0)
    hits_narrow = abs(down_pt[0]) <= 14.0 and (-60.0 <= down_pt[1] <= 0.0)
    hits_4v = abs(down_pt[0]) <= 30.0 and (-60.0 <= down_pt[1] <= 0.0)
    assert (not hits_narrow) and hits_4v, "T08-3 Narrow T-Die clears while 4-Way 60x60 collides"
    print(f"  [T08-3] HOLDER collision at (-22,135): punch=CLEAR, holder=COLLISION_HOLDER | Multi-V 60x60=COLLIDE vs Narrow T-Die=CLEAR")

    # T08-4: Offset Z-Bend 4.5x tonnage lock & Rolla-V M2 min outside flange
    f_air_90 = (1.33 * 400.0 * 1000.0 * (2.0**2) / 16.0) / 1000.0  # 133.0 kN/m
    f_offset_z = 4.5 * f_air_90  # 598.5 kN/m
    assert_close(f_offset_z, 598.5, 0.1, "T08-4 Offset Z-Bend force")
    assert f_offset_z > 450.0, "T08-4 Gooseneck 450 kN/m MUST block Offset Z-Bend"
    assert f_offset_z <= 800.0, "T08-4 Offset Z-Bend tool 800 kN/m allows 598.5 kN/m"
    flange_short = 9.0
    v16_min_flange = 0.7 * 16.0  # 11.2 mm
    rollav_m2_min_flange = 8.5   # mm (t <= 3.4 mm)
    assert flange_short < v16_min_flange and flange_short >= rollav_m2_min_flange
    print(f"  [T08-4] Offset Z-Bend F_Z={f_offset_z:.1f} kN/m (Gooseneck 450=BLOCK, OffsetTool 800=OK) | Flange 9.0mm (V16=BLOCK, Rolla-V M2 8.5mm=PASS)")

    # T08-5: Strict geometric & watertight 3D/STL extrusion verification of ALL 28 tools in amada_euro_catalog_seed.json
    seed_path = Path(__file__).resolve().parent.parent / "kb" / "amada_euro_catalog_seed.json"
    seed = json.loads(seed_path.read_text(encoding="utf-8"))
    holders = seed["holders"]
    risers = seed["dieRisers"]
    tools = seed["tools"]
    assert len(holders) == 3, f"Expected 3 holders, got {len(holders)}"
    assert len(risers) == 4, f"Expected 4 dieRisers, got {len(risers)}"
    assert len(tools) == 28, f"Expected 28 tools, got {len(tools)}"
    punches = [t for t in tools if t["kind"] == "PUNCH"]
    dies = [t for t in tools if t["kind"] == "DIE"]
    assert len(punches) == 15 and len(dies) == 13, f"Expected 15 punches + 13 dies, got {len(punches)} + {len(dies)}"
    assert len({t["toolId"] for t in tools}) == 28, "Duplicate toolId detected in catalog seed!"

    total_tris = 0
    for tool in tools:
        tid = tool["toolId"]
        pts = [(float(p[0]), float(p[1])) for p in tool["contour2DMm"]]
        n = len(pts)
        assert n >= 3, f"{tid}: contour has < 3 vertices"
        # Check no duplicate consecutive vertices & no self-intersections
        for i in range(n):
            p1, p2 = pts[i], pts[(i + 1) % n]
            assert math.hypot(p2[0] - p1[0], p2[1] - p1[1]) > 1e-6, f"{tid}: zero-length edge at vertex {i}"
        for i in range(n):
            a1, a2 = pts[i], pts[(i + 1) % n]
            for j in range(i + 2, n):
                if i == 0 and j == n - 1:
                    continue
                b1, b2 = pts[j], pts[(j + 1) % n]
                assert not _segments_intersect(a1, a2, b1, b2), f"{tid}: self-intersecting edges {i} and {j}"
        area = _poly_signed_area(pts)
        assert area > 1.0, f"{tid}: polygon must be strictly CCW with area > 1 mm^2, got {area:.4f}"

        ys = [p[1] for p in pts]
        h_work = float(tool["workingHeightMm"])
        if tool["kind"] == "PUNCH":
            assert min(ys) >= -1e-6, f"{tid}: PUNCH y must be >= 0, got min_y={min(ys)}"
            assert_close(max(ys), h_work, 1e-3, f"{tid} PUNCH max(y)==workingHeightMm")
            assert any(abs(p[0]) <= 1e-6 and abs(p[1]) <= 1e-6 for p in pts), f"{tid}: PUNCH missing tip origin (0,0)"
        else:
            assert max(ys) <= 1e-6, f"{tid}: DIE y must be <= 0, got max_y={max(ys)}"
            assert_close(min(ys), -h_work, 1e-3, f"{tid} DIE min(y)==-workingHeightMm")

        # Extrude L=100.0 mm watertight manifold mesh and check exact 4n-4 triangles & A*L volume
        tri_cnt, vol_mm3 = _extrude_manifold_stats(pts, 100.0)
        assert tri_cnt == 4 * n - 4, f"{tid}: expected {4 * n - 4} manifold tris, got {tri_cnt}"
        assert_close(vol_mm3, area * 100.0, 1e-4, f"{tid} extruded volume == A * 100")
        total_tris += tri_cnt
    print(
        f"  [T08-5] Catalog seed audit PASS: 28/28 tools (15P+13D) + 3 holders + 4 risers | "
        f"100% simple CCW, 0 self-intersections, exact (0,0) origin & 4n-4 manifold extrusion ({total_tris} total tris)"
    )

    # T08-6: Multi-Setup partitioning when station span exceeds L_bed = 2500 mm
    l_bed = 2500.0
    stations = [("S1", 1100.0), ("S2", 950.0), ("S3", 900.0)]
    gap = 60.0
    setups: List[List[Tuple[str, float]]] = []
    cur_setup: List[Tuple[str, float]] = []
    cur_span = 0.0
    for st in stations:
        add_w = st[1] if not cur_setup else (gap + st[1])
        if cur_setup and cur_span + add_w > l_bed:
            setups.append(cur_setup)
            cur_setup = [st]
            cur_span = st[1]
        else:
            cur_setup.append(st)
            cur_span += add_w
    if cur_setup:
        setups.append(cur_setup)
    assert len(setups) == 2, f"T08-6 expected 2 setups, got {len(setups)}"
    spans = [sum(w for _, w in grp) + gap * (len(grp) - 1) for grp in setups]
    assert all(sp <= l_bed for sp in spans), f"T08-6 setup overflow: {spans}"
    print(f"  [T08-6] Multi-Setup split (L_bed=2500mm, 3 stations sum=2950mm): {len(setups)} setups, spans={spans} mm (0 overflow)")


def main() -> int:
    try:
        verify_topic_01()
        verify_topic_02()
        verify_topic_03()
        verify_topic_04()
        verify_topic_05()
        verify_topic_06()
        verify_topic_07()
        verify_topic_08()
    except Exception as exc:
        print(f"\nVERIFICATION FAILED: {exc}", file=sys.stderr)
        return 1
    print(f"\n{'=' * 78}\nALL DIMENSIONAL & NUMERICAL FORMULA VERIFICATIONS PASSED (8/8 TOPICS)\n{'=' * 78}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
