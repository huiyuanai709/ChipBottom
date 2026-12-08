#!/usr/bin/env python3
"""Eastmoney-style CYQ (chip distribution) computed from daily K-lines.

Port of akshare.stock_cyq_em's CYQCalculator (range = all provided bars,
typically ~210 days; factor=150). Official EM metrics (获利比例 / 平均成本 /
70·90 成本区间与集中度) plus peak-band features used for screening.
"""
from __future__ import annotations

import numpy as np
import pandas as pd

FACTOR = 150
MAX_BARS = 210


def cyq_last(hist: pd.DataFrame, n_bars: int = MAX_BARS) -> dict:
    """Compute chip distribution as of the last bar in hist.

    hist columns: 日期, 开盘, 收盘, 最高, 最低, 换手率 (percent, e.g. 25.21).
    """
    if hist is None or hist.empty:
        return {}
    h = hist.tail(n_bars).copy()
    if len(h) < 20:
        return {}
    o = h["开盘"].to_numpy(dtype=float)
    c = h["收盘"].to_numpy(dtype=float)
    hi = h["最高"].to_numpy(dtype=float)
    lo = h["最低"].to_numpy(dtype=float)
    hsl = h["换手率"].to_numpy(dtype=float)
    if not np.isfinite([o, c, hi, lo, hsl]).all():
        mask = np.isfinite(o) & np.isfinite(c) & np.isfinite(hi) & np.isfinite(lo) & np.isfinite(hsl)
        if mask.sum() < 20:
            return {}
        o, c, hi, lo, hsl = o[mask], c[mask], hi[mask], lo[mask], hsl[mask]
        h = h.loc[mask].copy() if hasattr(h, "loc") else h

    maxprice = float(np.nanmax(hi))
    minprice = float(np.nanmin(lo))
    if not np.isfinite(maxprice) or not np.isfinite(minprice) or maxprice <= minprice:
        return {}

    accuracy = max(0.01, (maxprice - minprice) / (FACTOR - 1))
    yrange = minprice + accuracy * np.arange(FACTOR, dtype=float)
    xdata = np.zeros(FACTOR, dtype=float)

    for i in range(len(c)):
        open_, close, high, low = o[i], c[i], hi[i], lo[i]
        turnover = min(1.0, max(0.0, hsl[i] / 100.0))
        avg = (open_ + close + high + low) / 4.0
        xdata *= (1.0 - turnover)
        if high <= low or abs(high - low) < 1e-12:
            g_idx = int(np.floor((avg - minprice) / accuracy))
            g_idx = min(max(g_idx, 0), FACTOR - 1)
            xdata[g_idx] += (FACTOR - 1) * turnover / 2.0
            continue
        H = int(np.floor((high - minprice) / accuracy))
        L = int(np.ceil((low - minprice) / accuracy))
        H = min(max(H, 0), FACTOR - 1)
        L = min(max(L, 0), FACTOR - 1)
        if L > H:
            L, H = H, L
        g0 = 2.0 / (high - low)
        for j in range(L, H + 1):
            curprice = minprice + accuracy * j
            if curprice <= avg:
                denom = avg - low
                if abs(denom) < 1e-8:
                    xdata[j] += g0 * turnover
                else:
                    xdata[j] += (curprice - low) / denom * g0 * turnover
            else:
                denom = high - avg
                if abs(denom) < 1e-8:
                    xdata[j] += g0 * turnover
                else:
                    xdata[j] += (high - curprice) / denom * g0 * turnover

    total = float(xdata.sum())
    if total <= 0:
        return {}
    dist = xdata / total
    px = float(c[-1])

    # 获利比例: chips at prices <= close
    benefit = float(dist[yrange <= px].sum())
    # 平均成本: 50% chip cost
    cdf = np.cumsum(dist)

    def cost_at(q: float) -> float:
        idx = int(np.searchsorted(cdf, q, side="left"))
        idx = min(max(idx, 0), FACTOR - 1)
        return float(yrange[idx])

    avg_cost = cost_at(0.5)

    def percent_chips(pct: float) -> tuple[float, float, float]:
        lo_p = cost_at((1.0 - pct) / 2.0)
        hi_p = cost_at((1.0 + pct) / 2.0)
        conc = 0.0 if (lo_p + hi_p) == 0 else (hi_p - lo_p) / (lo_p + hi_p)
        return lo_p, hi_p, float(conc)

    p90_lo, p90_hi, conc90 = percent_chips(0.9)
    p70_lo, p70_hi, conc70 = percent_chips(0.7)

    peak_i = int(dist.argmax())
    peak = float(yrange[peak_i])
    peak_conc = float(dist[(yrange >= peak * 0.95) & (yrange <= peak * 1.05)].sum())
    # slightly wider "main pile" ±8%
    peak_conc8 = float(dist[(yrange >= peak * 0.92) & (yrange <= peak * 1.08)].sum())
    px_vs_peak = (px / peak - 1.0) * 100.0 if peak else np.nan
    px_vs_avg = (px / avg_cost - 1.0) * 100.0 if avg_cost else np.nan
    peak_pos = (peak - minprice) / (maxprice - minprice)
    overhead = float(dist[yrange >= minprice + 0.8 * (maxprice - minprice)].sum())
    low_mass40 = float(dist[yrange <= minprice + 0.4 * (maxprice - minprice)].sum())
    mid_mass = float(
        dist[
            (yrange > minprice + 0.4 * (maxprice - minprice))
            & (yrange < minprice + 0.6 * (maxprice - minprice))
        ].sum()
    )
    high_mass40 = float(dist[yrange >= minprice + 0.6 * (maxprice - minprice)].sum())
    thin_above = float(dist[(yrange > px * 1.01) & (yrange <= px * 1.12)].sum())

    # second peak: zero out ±8% around main peak, take max remaining bin,
    # then integrate ±5% around that price
    dist2 = dist.copy()
    dist2[(yrange >= peak * 0.92) & (yrange <= peak * 1.08)] = 0.0
    peak2_i = int(dist2.argmax())
    peak2 = float(yrange[peak2_i])
    peak2_conc = float(dist[(yrange >= peak2 * 0.95) & (yrange <= peak2 * 1.05)].sum())
    peak2_ratio = (peak2_conc / peak_conc) if peak_conc > 0 else np.nan
    # high trapped peak: a secondary (or primary) mass in the upper 40%
    trapped = high_mass40

    # how much of the 90% cost range sits in the lower half of the 210d range
    mid_range = (minprice + maxprice) / 2.0

    # recent price path
    close_s = c
    low_s = lo
    high_s = hi
    range_low = float(np.min(low_s))
    range_high = float(np.max(high_s))
    min_low_i = int(np.argmin(low_s))
    max_high_i = int(np.argmax(high_s))
    n = len(close_s)
    days_since_low = n - 1 - min_low_i
    days_since_high = n - 1 - max_high_i
    px_vs_low = (px / range_low - 1.0) * 100.0
    px_vs_high = (px / range_high - 1.0) * 100.0

    def ret(k):
        if n > k:
            return (px / float(close_s[-1 - k]) - 1.0) * 100.0
        return np.nan

    # count near-limit closes in last 10 days (10% boards use 9.5, 20% use 19)
    # filled later by caller if needed

    return {
        "cyq_bars": int(n),
        "cyq_start": str(pd.Timestamp(h["日期"].iloc[0]).date()) if "日期" in h.columns else "",
        "cyq_end": str(pd.Timestamp(h["日期"].iloc[-1]).date()) if "日期" in h.columns else "",
        "range_lo": range_low,
        "range_hi": range_high,
        "peak": peak,
        "peak_lo": peak * 0.95,
        "peak_hi": peak * 1.05,
        "peak_conc": peak_conc,
        "peak_conc8": peak_conc8,
        "px_vs_peak_pct": px_vs_peak,
        "peak_pos": peak_pos,
        "overhead": overhead,
        "low_mass40": low_mass40,
        "mid_mass": mid_mass,
        "high_mass40": high_mass40,
        "thin_above": thin_above,
        "peak2": peak2,
        "peak2_conc": peak2_conc,
        "peak2_ratio": peak2_ratio,
        "trapped": trapped,
        "benefit": benefit,
        "avg_cost": avg_cost,
        "px_vs_avg_pct": px_vs_avg,
        "conc90": conc90,
        "p90_lo": p90_lo,
        "p90_hi": p90_hi,
        "conc70": conc70,
        "p70_lo": p70_lo,
        "p70_hi": p70_hi,
        "min_low_i": min_low_i,
        "max_high_i": max_high_i,
        "days_since_low": days_since_low,
        "days_since_high": days_since_high,
        "px_vs_low_pct": px_vs_low,
        "px_vs_high_pct": px_vs_high,
        "ret_5": ret(5),
        "ret_10": ret(10),
        "ret_20": ret(20),
        "avg_turnover": float(np.nanmean(hsl)),
        "mid_range": mid_range,
        "_yrange": yrange,
        "_dist": dist,
        "_px": px,
        "_accuracy": accuracy,
        "_minprice": minprice,
        "_maxprice": maxprice,
    }


def drop_private(feat: dict) -> dict:
    return {k: v for k, v in feat.items() if not k.startswith("_")}
