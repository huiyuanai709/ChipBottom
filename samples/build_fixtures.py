#!/usr/bin/env python3
"""Rebuild the synthetic local fixtures next to the 002388 snapshot.

609003 is a byte copy of 002388's bars (PCB / high-volume-ratio control).
609001 rewrites only the sessions after the 60-day low so the same washed-out
pile sits under a quieter close. 609002 is a smooth uptrend that must fail.
"""
from __future__ import annotations

import importlib.util
import math
import shutil
from pathlib import Path

import numpy as np
import pandas as pd

ROOT = Path(__file__).resolve().parent
KDIR = ROOT / "klines"
REF = ROOT.parent / "docs" / "reference" / "cyq_core.py"


def load_cyq():
    spec = importlib.util.spec_from_file_location("cyq_core", REF)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def hist_bits(h: pd.DataFrame) -> dict:
    h60 = h.tail(60)
    low60 = float(h60["最低"].min())
    high60 = float(h60["最高"].max())
    i_lo = h60["最低"].idxmin()
    pos = list(h60.index)
    px = float(h.iloc[-1]["收盘"])
    closes = h["收盘"].to_numpy(float)
    highs = h["最高"].to_numpy(float)
    pcts = np.full(len(closes), np.nan)
    pcts[1:] = (closes[1:] / closes[:-1] - 1.0) * 100.0
    lim = 10.0
    zt = (pcts >= (lim - 0.51)) | ((np.abs(highs - closes) < 1e-8) & (pcts >= (lim - 1.0)))
    streak = 0
    for v in zt[::-1]:
        if v:
            streak += 1
        else:
            break
    return {
        "low60": low60,
        "high60": high60,
        "days_since_low60": int(len(h60) - 1 - pos.index(i_lo)),
        "px_vs_low60": (px / low60 - 1.0) * 100.0,
        "range60": (high60 - low60) / low60,
        "zt_10": int(np.nansum(zt[-10:])),
        "zt_streak": int(streak),
        "today_pct": float(pcts[-1]),
    }


def launch_band(pxp, ret5, today, streak, zt10) -> str:
    if pxp > 35 or (pxp > 22 and (0 if ret5 is None or (isinstance(ret5, float) and math.isnan(ret5)) else ret5) > 35) or streak >= 3 or zt10 >= 3:
        return "已离开底部"
    if pxp < -10:
        return "跌破主峰"
    r5 = 0.0 if ret5 is None or (isinstance(ret5, float) and math.isnan(ret5)) else float(ret5)
    td = 0.0 if today is None or (isinstance(today, float) and math.isnan(today)) else float(today)
    # Match Python `nan or 0`: NaN is truthy, so comparisons use NaN and fail.
    # The values here are finite, so the numeric value itself is correct.
    if 8 <= pxp <= 22 and r5 >= 8:
        return "刚启动"
    if -5 <= pxp <= 12 and r5 < 18 and td < 8:
        return "启动前"
    if -5 <= pxp <= 22:
        if r5 >= 8 or td >= 5:
            return "刚启动"
        return "启动前"
    if 22 < pxp <= 35:
        return "已离开底部一段"
    return "其他"


def summarize(mod, h: pd.DataFrame) -> dict:
    feat = mod.drop_private(mod.cyq_last(h, 210))
    ex = hist_bits(h)
    band = launch_band(feat["px_vs_peak_pct"], feat["ret_5"], ex["today_pct"], ex["zt_streak"], ex["zt_10"])
    lo, hi = feat["range_lo"], feat["range_hi"]
    p2pos = (feat["peak2"] - lo) / (hi - lo) if hi > lo else 9
    fails = []
    if not feat["peak_pos"] <= 0.35:
        fails.append("peak_pos")
    if not feat["low_mass40"] >= 0.70:
        fails.append("low")
    if not feat["high_mass40"] <= 0.08:
        fails.append("high")
    if not feat["overhead"] <= 0.03:
        fails.append("overhead")
    if not feat["peak_conc"] >= 0.25:
        fails.append("peak_conc")
    if not feat["conc90"] <= 0.25:
        fails.append("conc90")
    if not -5 <= feat["px_vs_peak_pct"] <= 22:
        fails.append("pxp")
    if not feat["px_vs_high_pct"] <= -25:
        fails.append("pxh")
    if not ex["range60"] >= 0.6:
        fails.append("range60")
    if not ex["days_since_low60"] <= 12:
        fails.append("days")
    if not ex["px_vs_low60"] <= 42:
        fails.append("bounce")
    if band not in ("启动前", "刚启动"):
        fails.append("band")
    if not (ex["zt_10"] <= 2 and ex["zt_streak"] < 3):
        fails.append("zt")
    if feat["peak2_ratio"] >= 0.55 and p2pos > 0.55:
        fails.append("peak2")
    if float(h.iloc[-1]["收盘"]) < 2:
        fails.append("price")
    return {"band": band, "fails": fails, "close": float(h.iloc[-1]["收盘"]), "today": ex["today_pct"], **{k: feat[k] for k in ("peak", "px_vs_peak_pct", "ret_5")}}


def paint_bar(frame: pd.DataFrame, idx, px: float, turnover: float) -> None:
    px = round(px, 2)
    low = max(4.50, round(px - 0.06, 2))
    high = round(max(px + 0.05, low + 0.08), 2)
    open_ = round(min(max(px - 0.03, low), high), 2)
    frame.loc[idx, "开盘"] = open_
    frame.loc[idx, "收盘"] = px
    frame.loc[idx, "最高"] = high
    frame.loc[idx, "最低"] = low
    frame.loc[idx, "换手率"] = turnover
    frame.loc[idx, "成交量"] = 90000
    frame.loc[idx, "成交额"] = round(px * 900, 2)


def make_calm(base: pd.DataFrame, mod) -> pd.DataFrame:
    h60 = base.tail(60)
    low_i = h60["最低"].idxmin()
    after = list(base.index[base.index > low_i])
    # End just above the washed-out pile, with a small last-day change, so the
    # launch band is 启动前 rather than 刚启动.
    end = 4.96
    start = 4.72
    chosen = None
    for end in (4.96, 5.00, 5.04, 4.90, 5.10, 5.20):
        trial = base.copy()
        for k, idx in enumerate(after):
            px = start + (end - start) * k / max(1, len(after) - 1)
            paint_bar(trial, idx, px, 2.8)
        info = summarize(mod, trial)
        if not info["fails"] and info["band"] == "启动前":
            chosen = trial
            print("calm", info)
            break
        print("reject", end, info["band"], info["fails"])
    if chosen is None:
        raise SystemExit("could not build a 启动前 fixture")
    return chosen


def make_uptrend() -> pd.DataFrame:
    n = 230
    dates = pd.bdate_range("2025-01-06", periods=n)
    rows = []
    for i, date in enumerate(dates):
        close = round(6.0 + 11.5 * i / (n - 1) + 0.12 * math.sin(i / 4.0), 2)
        open_ = round(close - 0.04, 2)
        high = round(max(open_, close) + 0.07, 2)
        low = round(min(open_, close) - 0.07, 2)
        turn = 8.0 if i >= n - 40 else 1.3
        if i == n - 1:
            turn = 3.2
        rows.append((date.date().isoformat(), open_, close, high, low, 100000, turn, round(close * 400, 2)))
    return pd.DataFrame(rows, columns=["日期", "开盘", "收盘", "最高", "最低", "成交量", "换手率", "成交额"])


def main() -> None:
    mod = load_cyq()
    src = KDIR / "002388.csv"
    base = pd.read_csv(src, parse_dates=["日期"])
    shutil.copyfile(src, KDIR / "609003.csv")
    calm = make_calm(base, mod)
    calm.to_csv(KDIR / "609001.csv", index=False)
    up = make_uptrend()
    print("uptrend", summarize(mod, up))
    up.to_csv(KDIR / "609002.csv", index=False)

    def last(path: Path) -> tuple[float, float]:
        df = pd.read_csv(path)
        prev = float(df.iloc[-2]["收盘"])
        close = float(df.iloc[-1]["收盘"])
        pct = (close / prev - 1.0) * 100.0
        turn = float(df.iloc[-1]["换手率"])
        return close, pct, turn

    rows = []
    spec = [
        ("002388", "新亚制程", 9.96, 25.21, 1.97, 31.28, 40),
        ("609001", "洗出对照", None, None, 0.90, 48.0, 55),
        ("609003", "合成覆铜对照", 9.96, 25.21, 12.50, 450.0, 520),
        ("609002", "上升趋势对照", None, None, 1.10, 80.0, 90),
    ]
    for code, name, pct, turn, lb, mcap, total in spec:
        close, k_pct, k_turn = last(KDIR / f"{code}.csv")
        rows.append(
            {
                "代码": code,
                "名称": name,
                "最新价": f"{close:.2f}",
                "涨跌幅": f"{(pct if pct is not None else k_pct):.2f}",
                "换手率": f"{(turn if turn is not None else k_turn):.2f}",
                "量比": f"{lb:.2f}",
                "流通市值亿": f"{mcap:.2f}",
                "总市值亿": f"{total:.2f}",
            }
        )
    pd.DataFrame(rows).to_csv(ROOT / "universe.csv", index=False, encoding="utf-8-sig")
    print("wrote", ROOT / "universe.csv")


if __name__ == "__main__":
    main()
