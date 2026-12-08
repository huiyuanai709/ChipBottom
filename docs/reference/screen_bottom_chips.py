#!/usr/bin/env python3
"""Market-wide bottom-chip-peak screen, as of 2026-12-03 close.

CYQ is a local port of Eastmoney's official calculator (akshare stock_cyq_em),
fed with Tencent qfq daily K-lines. Spot quotes from Tencent board rank list.
"""
from __future__ import annotations

import json
import math
import random
import sys
import time
import traceback
from concurrent.futures import ThreadPoolExecutor, as_completed
from datetime import datetime
from pathlib import Path

import numpy as np
import pandas as pd
import requests

sys.path.insert(0, "/workspace/chip-bottom-2026-12-03")
from cyq_core import cyq_last, drop_private

OUT = Path("/workspace/chip-bottom-2026-12-03")
KDIR = OUT / "klines"
KDIR.mkdir(parents=True, exist_ok=True)
UA = {"User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36"}
TODAY = "2026-12-03"

# Known large-cap PCB / hardware names to down-rank (user rule).
PCB_CODES = {
    "002463",  # 沪电
    "002916",  # 深南电路
    "002938",  # 鹏鼎控股
    "002384",  # 东山精密
    "600183",  # 生益科技
    "688519",  # 南亚新材
    "300476",  # 胜宏科技
    "603920",  # 世运电路
    "002815",  # 崇达技术
    "603228",  # 景旺电子
    "002915",  # 兴森科技
    "000823",  # 超声电子
    "002579",  # 中京电子
    "603328",  # 依顿电子
    "605196",  # 华通线缆? skip if unsure
    "301041",  # 金百泽? 
    "002436",  # 兴森? no 迅捷?
    "300476",
    "601138",  # 工业富联
    "002475",  # 立讯精密
    "002600",  # 领益智造
    "002241",  # 歌尔股份
    "000725",  # 京东方Ａ
    "00981",
}
PCB_NAME_KW = ("电路", "覆铜", "铜箔", "印制板", "PCB")


def log(msg: str) -> None:
    print(f"[{datetime.now().strftime('%H:%M:%S')}] {msg}", flush=True)


def code6(c: str) -> str:
    s = str(c).strip()
    if s.startswith(("sh", "sz", "bj", "SH", "SZ", "BJ")):
        s = s[2:]
    return s.zfill(6)


def sina_sym(code: str) -> str:
    c = code6(code)
    return ("sh" if c.startswith(("5", "6", "9")) else "sz") + c


def board_ok(code: str) -> bool:
    return code6(code).startswith(("00", "60", "30", "68"))


def is_st(name: str) -> bool:
    n = str(name).upper()
    return "ST" in n or "退" in str(name)


def limit_pct(code: str, name: str = "") -> float:
    c, n = code6(code), str(name)
    if "ST" in n.upper():
        return 5.0
    if c.startswith(("30", "68")):
        return 20.0
    return 10.0


def is_pcb(code: str, name: str) -> bool:
    c = code6(code)
    if c in PCB_CODES:
        return True
    return any(k in str(name) for k in PCB_NAME_KW)


def session() -> requests.Session:
    s = requests.Session()
    s.headers.update(UA)
    return s


def fetch_spot() -> pd.DataFrame:
    path = OUT / "spot_tx_20261203.csv"
    if path.exists() and path.stat().st_size > 10000:
        df = pd.read_csv(path)
        log(f"spot cache {len(df)}")
        return df
    url = "https://proxy.finance.qq.com/cgi/cgi-bin/rank/hs/getBoardRankList"
    page_size = 200
    params = {
        "_appver": "11.17.0",
        "board_code": "aStock",
        "sort_type": "price",
        "direct": "down",
        "offset": "0",
        "count": str(page_size),
    }
    s = session()
    r = s.get(url, params=params, timeout=25)
    r.raise_for_status()
    js = r.json()
    total = int(js["data"]["total"])
    pages = math.ceil(total / page_size)
    frames = [pd.DataFrame(js["data"]["rank_list"])]
    log(f"spot total {total} pages {pages}")
    for i in range(1, pages):
        params["offset"] = str(i * page_size)
        for attempt in range(3):
            try:
                r = s.get(url, params=params, timeout=25)
                r.raise_for_status()
                frames.append(pd.DataFrame(r.json()["data"]["rank_list"]))
                break
            except Exception as e:
                log(f"spot page {i} {e}")
                time.sleep(0.8 * (attempt + 1))
        time.sleep(0.08)
    df = pd.concat(frames, ignore_index=True).drop_duplicates(subset=["code"])
    df.to_csv(path, index=False, encoding="utf-8-sig")
    log(f"spot saved {len(df)}")
    return df


def _parse_kline_payload(text: str, sym: str) -> pd.DataFrame:
    if "=" in text[:40]:
        text = text.split("=", 1)[1]
    js = json.loads(text.rstrip(";"))
    node = (js.get("data") or {}).get(sym) or {}
    rows = node.get("qfqday") or node.get("day") or []
    recs = []
    for x in rows:
        try:
            recs.append(
                {
                    "日期": pd.Timestamp(x[0]),
                    "开盘": float(x[1]),
                    "收盘": float(x[2]),
                    "最高": float(x[3]),
                    "最低": float(x[4]),
                    "成交量": float(x[5]),
                    "换手率": float(x[7]) if x[7] not in ("", None, {}) else np.nan,
                    "成交额": float(x[8]) if len(x) > 8 and x[8] not in ("", None, {}) else np.nan,
                }
            )
        except Exception:
            continue
    return pd.DataFrame(recs)


def fetch_kline(sym: str, n: int = 220, sess: requests.Session | None = None) -> pd.DataFrame:
    cache = KDIR / f"{sym}.csv"
    if cache.exists() and cache.stat().st_size > 200:
        try:
            df = pd.read_csv(cache, parse_dates=["日期"])
            if not df.empty and str(df["日期"].iloc[-1].date()) >= TODAY:
                return df
        except Exception:
            pass
    s = sess or session()
    url = "https://proxy.finance.qq.com/ifzqgtimg/appstock/app/newfqkline/get"
    last_err = None
    for attempt in range(4):
        try:
            param = f"{sym},day,,,{n},qfq"
            r = s.get(
                url,
                params={"_var": "kline_dayqfq", "param": param, "r": str(random.random())},
                timeout=25,
            )
            r.raise_for_status()
            df = _parse_kline_payload(r.text, sym)
            if df.empty:
                raise ValueError("empty kline")
            df.to_csv(cache, index=False)
            return df
        except Exception as e:
            last_err = e
            time.sleep(0.4 * (attempt + 1) + random.random() * 0.2)
    raise RuntimeError(f"kline {sym}: {last_err}")


def hist_extra(hist: pd.DataFrame, code: str, name: str) -> dict:
    h = hist.copy()
    if h.empty:
        return {}
    last = h.iloc[-1]
    out = {
        "k_open": float(last["开盘"]),
        "k_high": float(last["最高"]),
        "k_low": float(last["最低"]),
        "k_close": float(last["收盘"]),
        "k_turnover": float(last["换手率"]) if pd.notna(last["换手率"]) else np.nan,
        "k_amount": float(last["成交额"]) if pd.notna(last.get("成交额", np.nan)) else np.nan,
        "k_date": str(pd.Timestamp(last["日期"]).date()),
    }
    if len(h) >= 2:
        out["k_pre_close"] = float(h.iloc[-2]["收盘"])
    # 60-day low / high
    h60 = h.tail(60)
    i_lo = h60["最低"].idxmin()
    i_hi = h60["最高"].idxmax()
    pos = list(h60.index)
    out["low60"] = float(h60["最低"].min())
    out["high60"] = float(h60["最高"].max())
    out["low60_date"] = str(pd.Timestamp(h60.loc[i_lo, "日期"]).date())
    out["high60_date"] = str(pd.Timestamp(h60.loc[i_hi, "日期"]).date())
    out["days_since_low60"] = int(len(h60) - 1 - pos.index(i_lo))
    out["days_since_high60"] = int(len(h60) - 1 - pos.index(i_hi))
    px = float(last["收盘"])
    out["px_vs_low60_pct"] = (px / out["low60"] - 1.0) * 100.0
    out["px_vs_high60_pct"] = (px / out["high60"] - 1.0) * 100.0
    # limit-up count last 10
    lim = limit_pct(code, name)
    closes = h["收盘"].to_numpy(float)
    highs = h["最高"].to_numpy(float)
    if len(closes) >= 2:
        pcts = np.full(len(closes), np.nan)
        pcts[1:] = (closes[1:] / closes[:-1] - 1.0) * 100.0
        zt = (pcts >= (lim - 0.51)) | ((np.abs(highs - closes) < 1e-8) & (pcts >= (lim - 1.0)))
        out["zt_10"] = int(zt[-10:].sum())
        # consecutive zt ending at last bar (or last-1 if today almost)
        n = 0
        for v in zt[::-1]:
            if v:
                n += 1
            else:
                break
        out["zt_streak"] = int(n)
        out["today_zt"] = bool(zt[-1])
        out["today_pct_k"] = float(pcts[-1]) if np.isfinite(pcts[-1]) else np.nan
    else:
        out["zt_10"] = 0
        out["zt_streak"] = 0
        out["today_zt"] = False
        out["today_pct_k"] = np.nan
    return out


def launch_band(px_vs_peak: float, ret5: float, today_pct: float, zt_streak: int, zt_10: int) -> str:
    if pd.isna(px_vs_peak):
        return "未知"
    if px_vs_peak > 35 or (px_vs_peak > 22 and (ret5 or 0) > 35) or zt_streak >= 3 or zt_10 >= 3:
        return "已离开底部"
    if px_vs_peak < -10:
        return "跌破主峰"
    # 刚启动: modestly above peak, recent bounce
    if 8 <= px_vs_peak <= 22 and (ret5 or 0) >= 8:
        return "刚启动"
    if -5 <= px_vs_peak <= 12 and (ret5 or 0) < 18 and (today_pct or 0) < 8:
        return "启动前"
    if -5 <= px_vs_peak <= 22:
        if (ret5 or 0) >= 8 or (today_pct or 0) >= 5:
            return "刚启动"
        return "启动前"
    if 22 < px_vs_peak <= 35:
        return "已离开底部一段"
    return "其他"


def chip_score(r: dict) -> tuple[float, list[str]]:
    why = []
    s = 0.0
    peak_pos = r.get("peak_pos", np.nan)
    low_m = r.get("low_mass40", np.nan)
    high_m = r.get("high_mass40", np.nan)
    ov = r.get("overhead", np.nan)
    conc = r.get("peak_conc", np.nan)
    conc90 = r.get("conc90", np.nan)
    pxp = r.get("px_vs_peak_pct", np.nan)
    pxh = r.get("px_vs_high_pct", np.nan)
    band = r.get("band", "")
    hsl = r.get("换手率", np.nan)
    lb = r.get("量比", np.nan)
    pcb = r.get("pcb", False)
    mcap = r.get("流通市值亿", np.nan)

    if pd.notna(peak_pos):
        if peak_pos <= 0.30:
            s += 2.0
            why.append(f"主峰低位{peak_pos:.2f}")
        elif peak_pos <= 0.45:
            s += 1.2
            why.append(f"主峰偏下{peak_pos:.2f}")
        elif peak_pos > 0.55:
            s -= 1.5
            why.append(f"主峰偏高{peak_pos:.2f}")

    if pd.notna(low_m):
        if low_m >= 0.70:
            s += 2.0
            why.append(f"低位堆量{low_m:.0%}")
        elif low_m >= 0.55:
            s += 1.2
            why.append(f"低位堆量{low_m:.0%}")

    if pd.notna(ov) and pd.notna(high_m):
        if ov <= 0.03 and high_m <= 0.08:
            s += 1.5
            why.append(f"高位套牢仅{high_m:.1%}")
        elif high_m <= 0.20:
            s += 0.8
            why.append(f"高位套牢{high_m:.1%}")
        else:
            s -= 1.2
            why.append(f"高位套牢偏多{high_m:.1%}")

    if pd.notna(conc):
        if conc >= 0.30:
            s += 1.5
            why.append(f"主峰集中{conc:.0%}")
        elif conc >= 0.22:
            s += 1.0
            why.append(f"主峰集中{conc:.0%}")

    if pd.notna(conc90):
        if conc90 <= 0.18:
            s += 1.0
            why.append(f"90集中度{conc90:.3f}")
        elif conc90 <= 0.25:
            s += 0.6
            why.append(f"90集中度{conc90:.3f}")
        elif conc90 > 0.32:
            s -= 0.6
            why.append(f"筹码偏散{conc90:.3f}")

    if pd.notna(pxp):
        if 0 <= pxp <= 12:
            s += 2.0
            why.append(f"价距峰{pxp:+.1f}%在峰上")
        elif -5 <= pxp < 0:
            s += 1.2
            why.append(f"价距峰{pxp:+.1f}%贴峰")
        elif 12 < pxp <= 20:
            s += 1.0
            why.append(f"价距峰{pxp:+.1f}%刚离开峰")
        elif 20 < pxp <= 22:
            s += 0.6
            why.append(f"价距峰{pxp:+.1f}%略离开")
        elif 22 < pxp <= 35:
            s -= 0.8
            why.append(f"已离开主峰{pxp:+.1f}%")
        elif pxp > 35:
            s -= 2.0
            why.append(f"大幅脱离主峰{pxp:+.1f}%")
        elif pxp < -10:
            s -= 1.5
            why.append(f"跌破主峰{pxp:+.1f}%")

    if pd.notna(pxh) and pxh <= -25:
        s += 0.8
        why.append(f"距阶段高点{pxh:.0f}%")

    if band == "启动前":
        s += 2.0
        why.append("启动前")
    elif band == "刚启动":
        s += 0.4
        why.append("刚启动")
    elif band in ("已离开底部", "已离开底部一段"):
        s -= 1.0
        why.append(band)

    if pd.notna(hsl) and hsl >= 15:
        s -= 0.5
        why.append(f"今日换手偏高{hsl:.1f}%只看缩量")
    if pd.notna(lb) and lb > 10:
        s -= 0.5
        why.append(f"量比{lb:.1f}>10只看缩量")

    if pcb:
        if pd.notna(mcap) and mcap >= 200:
            s -= 1.5
            why.append("大市值硬件/PCB降权")
        else:
            s -= 0.4
            why.append("PCB相关降权")

    return s, why


def hard_pass(r: dict) -> tuple[bool, str]:
    """Core similarity filters. Failures are kept in the full file but flagged."""
    reasons = []
    ok = True
    mcap = r.get("流通市值亿", np.nan)
    if not (25 <= mcap <= 800):
        ok = False
        reasons.append("市值超界")
    if r.get("peak_pos", 1) > 0.45:
        ok = False
        reasons.append("主峰不在底部")
    if r.get("low_mass40", 0) < 0.55:
        ok = False
        reasons.append("低位堆量不足")
    if r.get("high_mass40", 1) > 0.20:
        ok = False
        reasons.append("高位套牢双峰")
    if r.get("overhead", 1) > 0.08:
        ok = False
        reasons.append("上方堆积偏多")
    if r.get("peak_conc", 0) < 0.22:
        ok = False
        reasons.append("主峰不够集中")
    if r.get("conc90", 1) > 0.30:
        ok = False
        reasons.append("90集中度偏散")
    pxp = r.get("px_vs_peak_pct", 99)
    if pxp > 35:
        ok = False
        reasons.append("已大幅脱离主峰")
    if pxp < -10:
        ok = False
        reasons.append("跌破主峰")
    if r.get("px_vs_high_pct", 0) > -15:
        ok = False
        reasons.append("已靠近阶段高点")
    # second peak must also be low if it is strong
    if r.get("peak2_ratio", 0) >= 0.55:
        # peak2_pos approx: need peak2 vs range
        peak2 = r.get("peak2", np.nan)
        lo, hi = r.get("range_lo", np.nan), r.get("range_hi", np.nan)
        if pd.notna(peak2) and pd.notna(lo) and pd.notna(hi) and hi > lo:
            p2pos = (peak2 - lo) / (hi - lo)
            if p2pos > 0.55:
                ok = False
                reasons.append("存在高位第二峰")
    if r.get("zt_10", 0) >= 3 or r.get("zt_streak", 0) >= 3:
        ok = False
        reasons.append("近10日高位连板")
    return ok, ";".join(reasons) if reasons else "通过"


def shortlist_ok(r: dict) -> bool:
    """Tighter: still near the peak, 启动前/刚启动, not already a 2-board chase."""
    if not r.get("pass_hard"):
        return False
    pxp = r.get("px_vs_peak_pct", 99)
    if not (-5 <= pxp <= 22):
        return False
    if r.get("band") not in ("启动前", "刚启动"):
        return False
    # 新亚 itself is +19.6% and almost 2 boards — keep similar but prefer calmer
    if r.get("zt_streak", 0) >= 2 and r.get("换手率", 0) >= 20:
        # still allowed but will rank lower; do not drop all of them
        pass
    return True


def main():
    log("start")
    spot = fetch_spot()
    spot = spot.copy()
    spot["代码"] = spot["code"].map(code6)
    spot["名称"] = spot["name"]
    for col, src in [
        ("最新价", "zxj"),
        ("涨跌幅", "zdf"),
        ("换手率", "hsl"),
        ("流通市值亿", "ltsz"),
        ("总市值亿", "zsz"),
        ("量比", "lb"),
        ("成交额", "turnover"),
        ("5日涨跌%", "zdf_d5"),
        ("10日涨跌%", "zdf_d10"),
        ("20日涨跌%", "zdf_d20"),
        ("60日涨跌%", "zdf_d60"),
        ("市盈率TTM", "pe_ttm"),
    ]:
        spot[col] = pd.to_numeric(spot[src], errors="coerce")

    uni = spot[spot["代码"].map(board_ok) & ~spot["名称"].map(is_st)].copy()
    cap = uni[(uni["流通市值亿"] >= 25) & (uni["流通市值亿"] <= 800)].copy()
    # drop likely halted: 最新价 na or 换手率==0 and 涨跌幅==0 and volume empty
    cap["volume"] = pd.to_numeric(cap.get("volume"), errors="coerce")
    active = cap[cap["最新价"].notna() & (cap["最新价"] > 0)].copy()
    log(f"universe board+notST {len(uni)}; cap25-800 {len(cap)}; with price {len(active)}")

    # download klines
    codes = active["代码"].tolist()
    names = dict(zip(active["代码"], active["名称"]))
    need = []
    for c in codes:
        p = KDIR / f"{sina_sym(c)}.csv"
        ok = False
        if p.exists() and p.stat().st_size > 200:
            try:
                # cheap date check
                tail = open(p).read()[-80:]
                if TODAY in tail:
                    ok = True
            except Exception:
                ok = False
        if not ok:
            need.append(c)
    log(f"klines need fetch {len(need)} / {len(codes)}")

    ok_n, fail_n = 0, 0
    fails = []
    if need:
        def job(code):
            sess = session()
            return code, fetch_kline(sina_sym(code), 220, sess)

        with ThreadPoolExecutor(max_workers=16) as ex:
            futs = [ex.submit(job, c) for c in need]
            for i, fut in enumerate(as_completed(futs), 1):
                try:
                    c, df = fut.result()
                    ok_n += 1
                except Exception as e:
                    fail_n += 1
                    fails.append(str(e)[:120])
                if i % 200 == 0 or i == len(futs):
                    log(f"kline progress {i}/{len(futs)} ok={ok_n} fail={fail_n}")

    # compute CYQ
    rows = []
    miss_k = 0
    miss_cyq = 0
    for i, r in active.iterrows():
        code = r["代码"]
        name = r["名称"]
        path = KDIR / f"{sina_sym(code)}.csv"
        rec = {
            "代码": code,
            "名称": name,
            "收盘价": float(r["最新价"]),
            "涨跌幅": float(r["涨跌幅"]) if pd.notna(r["涨跌幅"]) else np.nan,
            "换手率": float(r["换手率"]) if pd.notna(r["换手率"]) else np.nan,
            "量比": float(r["量比"]) if pd.notna(r["量比"]) else np.nan,
            "流通市值亿": float(r["流通市值亿"]) if pd.notna(r["流通市值亿"]) else np.nan,
            "总市值亿": float(r["总市值亿"]) if pd.notna(r["总市值亿"]) else np.nan,
            "市盈率TTM": float(r["市盈率TTM"]) if pd.notna(r["市盈率TTM"]) else np.nan,
            "5日涨跌%": float(r["5日涨跌%"]) if pd.notna(r["5日涨跌%"]) else np.nan,
            "10日涨跌%": float(r["10日涨跌%"]) if pd.notna(r["10日涨跌%"]) else np.nan,
            "20日涨跌%": float(r["20日涨跌%"]) if pd.notna(r["20日涨跌%"]) else np.nan,
            "60日涨跌%": float(r["60日涨跌%"]) if pd.notna(r["60日涨跌%"]) else np.nan,
            "pcb": is_pcb(code, name),
        }
        if not path.exists():
            miss_k += 1
            rec["error"] = "no_kline"
            rows.append(rec)
            continue
        try:
            hist = pd.read_csv(path, parse_dates=["日期"])
            extra = hist_extra(hist, code, name)
            feat = cyq_last(hist, 210)
            if not feat:
                miss_cyq += 1
                rec["error"] = "cyq_fail"
                rec.update(extra)
                rows.append(rec)
                continue
            rec.update(extra)
            rec.update(drop_private(feat))
            rec["band"] = launch_band(
                rec.get("px_vs_peak_pct", np.nan),
                rec.get("5日涨跌%", rec.get("ret_5", np.nan)),
                rec.get("涨跌幅", np.nan),
                rec.get("zt_streak", 0),
                rec.get("zt_10", 0),
            )
            passed, why_fail = hard_pass(rec)
            rec["pass_hard"] = passed
            rec["fail_reason"] = why_fail
            rec["shortlist_ok"] = shortlist_ok(rec)
            score, reasons = chip_score(rec)
            rec["chip_score"] = score
            rec["score_why"] = "；".join(reasons)
            rec["error"] = ""
        except Exception as e:
            rec["error"] = f"exc:{type(e).__name__}:{str(e)[:80]}"
        rows.append(rec)
        if len(rows) % 500 == 0:
            log(f"cyq scored {len(rows)}/{len(active)}")

    df = pd.DataFrame(rows)
    # column order
    front = [
        "代码", "名称", "收盘价", "涨跌幅", "换手率", "量比", "流通市值亿", "总市值亿",
        "chip_score", "band", "pass_hard", "shortlist_ok", "fail_reason", "score_why",
        "peak", "peak_lo", "peak_hi", "peak_conc", "px_vs_peak_pct", "peak_pos",
        "benefit", "avg_cost", "px_vs_avg_pct", "conc90", "p90_lo", "p90_hi",
        "conc70", "p70_lo", "p70_hi", "low_mass40", "high_mass40", "overhead",
        "peak2", "peak2_conc", "peak2_ratio", "thin_above",
        "range_lo", "range_hi", "px_vs_low_pct", "px_vs_high_pct",
        "low60", "low60_date", "days_since_low60", "px_vs_low60_pct",
        "high60", "high60_date", "px_vs_high60_pct",
        "zt_10", "zt_streak", "today_zt",
        "5日涨跌%", "10日涨跌%", "20日涨跌%", "60日涨跌%",
        "k_open", "k_high", "k_low", "k_close", "k_date", "pcb", "市盈率TTM", "error",
    ]
    cols = [c for c in front if c in df.columns] + [c for c in df.columns if c not in front]
    df = df[cols]
    out_all = OUT / "scan_all_cyq.csv"
    df.to_csv(out_all, index=False, encoding="utf-8-sig")
    log(f"saved {out_all} rows={len(df)} miss_k={miss_k} miss_cyq={miss_cyq} fails_download={fail_n}")

    passed = df[df["pass_hard"] == True].copy()
    sl_cand = df[df["shortlist_ok"] == True].copy()
    passed.to_csv(OUT / "scan_passed.csv", index=False, encoding="utf-8-sig")
    sl_cand = sl_cand.sort_values(["chip_score", "peak_conc", "low_mass40"], ascending=False)
    sl_cand.to_csv(OUT / "scan_shortlist_candidates.csv", index=False, encoding="utf-8-sig")
    log(f"pass_hard {len(passed)} shortlist_ok {len(sl_cand)}")
    if len(sl_cand):
        print(sl_cand.head(25).to_string(
            index=False,
            columns=[c for c in ["代码","名称","收盘价","涨跌幅","换手率","量比","流通市值亿","chip_score","band",
                                  "peak","px_vs_peak_pct","peak_conc","conc90","low_mass40","high_mass40",
                                  "days_since_low60","px_vs_low60_pct","zt_streak","score_why"]
                     if c in sl_cand.columns],
        ))
    # also print 002388 row
    x = df[df["代码"] == "002388"]
    print("\n===== 002388 row =====")
    if len(x):
        print(x.iloc[0].to_string())
    meta = {
        "asof": TODAY,
        "generated": datetime.now().isoformat(timespec="seconds"),
        "spot_rows": int(len(spot)),
        "universe_board": int(len(uni)),
        "cap_filter": int(len(cap)),
        "scored": int(len(df)),
        "pass_hard": int(len(passed)),
        "shortlist_ok": int(len(sl_cand)),
        "miss_k": int(miss_k),
        "miss_cyq": int(miss_cyq),
        "download_fail": int(fail_n),
        "sources": {
            "spot": "Tencent getBoardRankList (proxy.finance.qq.com)",
            "kline": "Tencent newfqkline qfq",
            "cyq": "local port of Eastmoney CYQCalculator (akshare stock_cyq_em), 210 bars, factor=150",
        },
    }
    (OUT / "scan_meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")
    log("done")
    if fails:
        (OUT / "kline_fail_samples.txt").write_text("\n".join(fails[:30]), encoding="utf-8")


if __name__ == "__main__":
    main()
