# 筹码底部观察

A 股日 K 观察桌面程序。用来看一只股票的历史 K 线，并在已加载的股票里找出筹码分布接近 **2026-12-03 新亚制程（002388）** 那种「洗出后的底部单峰」的名字。

名单只用于观察和对比。程序没有行情账号登录，也不会下单。

## 构建和运行

需要 [.NET 11 SDK](https://dotnet.microsoft.com/)（本仓库用 `global.json` 固定在 11.0 功能带）。

```bash
dotnet build ChipBottom.slnx
dotnet test ChipBottom.slnx
dotnet run --project src/ChipBottom.App
```

界面是简体中文。Linux 上第一次跑图形界面需要 X11 和一种中文字体，例如：

```bash
sudo apt-get install -y libx11-6 libice6 libsm6 libfontconfig1 fonts-noto-cjk
```

没有图形界面时，`dotnet test` 仍然可以验证筹码计算、筛选和 K 线绘制。

## 打开 002388 样本

启动后会自动加载内置样本 `samples/klines/002388.csv`（2025-07-24 至 2026-12-03 的前复权日 K，共 320 根）。

## 搜索股票

日 K 页顶部的输入框可以搜代码、中文名、拼音全拼和拼音首字母。内置样本里，`002388`、`新亚`、`xinya`、`xy` 都会落到新亚制程。选中一条建议后填入代码和名称，并按「加载本地」的同一路径打开（先数据目录，再缓存）。没有选中建议时，回车或「加载本地」会用当前文字：6 位代码直接加载，否则取最匹配的一条。`拉取日K` 仍然按解析出的代码向腾讯要前复权日 K。

搜索名单的合并顺序是：内置样本、缓存的 `symbols.csv`、K 线文件名，最后才是数据目录里的 `universe.csv`（同代码以你的文件为准）。启动时在后台按设置里的请求间隔分页拉腾讯 A 股榜单（约 5500 只，一页 200 条）；榜单太短或失败时再试东财列表。成功后写入本机缓存，下次离线仍能搜全市场。日 K 页的「更新名单」可以再拉一次。失败只提示，不打断已经打开的图。样本不依赖这次网络请求。筛选页点一行打开日 K 的行为不变。

全市场名单里，`002463`、`沪电`、`沪电股份`、`hudian` 会落到沪电股份。`股份` 这类尾巴不参与拼音，所以简称首字母是 `hd`。两个字母的 `hd` 也会命中海德、华帝、海大、海达等简称，沪电股份在这个列表里，用 `沪电` 或 `hudian` 可以单独定位。

图上是红涨绿跌的蜡烛。滚轮缩放，左键拖拽平移，右键拖拽缩放，点「复位」恢复全图。橙色横带是主峰上下 5%，横线是主峰价。右侧是这套筹码的主要数字。

筹码只使用**最近 210 根**里换手率有效的 K 线。更早的 K 线仍画在图上，但不进入分布。

## 筹码算法

计算在 `src/ChipBottom.ChipCore`，对应 `docs/reference/cyq_core.py`。那份脚本是东财 CYQCalculator（akshare `stock_cyq_em`）的本地复现，不是另外发明的模型：

- 取最近 210 根日 K
- 在这段的最低价到最高价之间切 150 个价格档
- 每一天先按换手率把已有筹码衰减，再把当天换手铺进当日价格区间（高低之间按三角形，收盘附近更厚）
- 换手率用百分数，例如 `25.21` 表示 25.21%

原始的 60 日成交量分布会把 002388 的峰放在下跌中途。210 日、按换手衰减之后，峰才落在洗出后的低位。所以筛选用的是这套 CYQ，不是裸的 VAP。

### 和快照比

`docs/reference/xinya_002388_cyq.json` 是 2026-12-03 收盘后的快照。`CyqGoldenTests` 要求下面这些量的绝对误差不超过 **1e-6**：

| 指标 | 快照 |
| --- | --- |
| 主峰 | 5.1677 |
| 主峰带（±5%） | 4.909 – 5.426 |
| 主峰锁定 | 0.3159 |
| 现价距主峰 | +19.59% |
| 主峰位置 | 0.255 |
| 低位 40% 筹码 | 0.843 |
| 高位 40% 筹码 | 0.0033 |
| 顶部 20% | 0.0010 |
| 90% 集中度 | 0.2023 |
| 平均成本 | 5.386 |
| 获利比例 | 0.862 |
| 距 210 日高点 | -38.26% |

界面上主峰显示成约 **5.17**，主峰带约 **4.91–5.43**。测试同时核对了第二峰、收益、换手均值和高低点所在的 K 线序号。

## 紧规则

默认「通过」来自 `docs/reference/rules_bottom_chip.json` 的 `tight_similar`，再加上同一份规则里的高位第二峰排除。设置页可以逐项关掉。参考脚本 `screen_bottom_chips.py` 里的 `hard_pass` 更松，本程序的通过/不通过不以那一档为准。

| 条件 | 默认 |
| --- | --- |
| 代码板块 | 00 / 60 / 30 / 68 |
| 名称 | 不含 ST，不含「退」 |
| 流通市值 | 25–800 亿 |
| 收盘价 | ≥ 2 元 |
| 主峰位置 | ≤ 0.35 |
| 低位 40% 筹码 | ≥ 70% |
| 高位 40% 筹码 | ≤ 8% |
| 顶部 20% 筹码 | ≤ 3% |
| 主峰 ±5% 锁定 | ≥ 25% |
| 90% 成本集中度 | ≤ 0.25 |
| 现价距主峰 | -5% 到 +22% |
| 距 210 日高点 | ≤ -25%（至少还低 25%） |
| 60 日振幅 | ≥ 0.60 |
| 离开 60 日低点 | ≤ 12 个交易日 |
| 相对 60 日低点的涨幅 | ≤ 42% |
| 状态 | 只有「启动前」或「刚启动」 |
| 近 10 日涨停 | 不超过 2 次，且末尾连板不到 3 |
| 高位第二峰 | 第二峰占比 ≥ 0.55 且落在区间上半部时排除 |

60 日振幅定义为 **(60 日最高 − 60 日最低) / 60 日最低**。002388 在快照上大约是 126%。如果改成除以 60 日最高，大约只有 55.8%，样本自己会被滤掉，所以不用那个定义。

状态沿用参考脚本的 `launch_band`：价在主峰上方不多、近 5 日还没有明显拉起来，标「启动前」；已经离开主峰一截并且近 5 日涨得较多，标「刚启动」。002388 在快照上是「刚启动」（距主峰约 +19.6%，5 日涨幅约 33%，近 10 日有 2 个涨停）。

得分沿用参考脚本的 `chip_score`，只用来排序。它不决定通过与否。股东人数没有并进来。

## 标注，而不是剔除

- 当日换手 ≥ 15%，或量比 > 10：标注「只看缩量」，得分各减 0.5。002388 当天换手 25.21%，会带上换手这条。
- 代码在参考脚本的 PCB/硬件名单里，或名称含「电路」「覆铜」「铜箔」「印制板」「PCB」：降权。流通市值 ≥ 200 亿时多减 1.5，否则减 0.4。

这两条都不把股票从通过名单里删掉。

## 内置的四只股票

`samples/universe.csv` 加上 `samples/klines/`：

| 代码 | 名称 | 预期 |
| --- | --- | --- |
| 002388 | 新亚制程 | 通过，刚启动，换手偏高只看缩量。行情是快照 CSV |
| 609001 | 洗出对照 | 通过，启动前，没有缩量标注。只改了 002388 在 60 日低点之后的几根 K 线 |
| 609003 | 合成覆铜对照 | 通过，但大市值 PCB 降权，并且量比 > 10。价格路径是 002388 的副本，不是任何真实覆铜板公司的行情 |
| 609002 | 上升趋势对照 | 不通过。峰在区间顶部 |

609001 和 609002 可以用 `python3 samples/build_fixtures.py` 重做。609003 就是 002388 文件的副本。002388 的流通市值、涨跌幅、换手、量比来自规则快照；总市值列只是占位，规则不用它。

筛选页点一行会打开对应日 K。

## 换成自己的数据

设置里填一个目录，结构是：

```text
你的目录/
  universe.csv
  klines/
    002388.csv
    600519.csv
```

`universe.csv` 至少要有：

```text
代码,名称,最新价,涨跌幅,换手率,量比,流通市值亿,总市值亿
```

`五日涨跌` 或 `5日涨跌%` 如果有，状态判断会优先用它，否则用 K 线自己算的 5 日涨幅。

每只股票的日 K：

```text
日期,开盘,收盘,最高,最低,成交量,换手率,成交额
2026-12-03,5.78,6.18,6.18,5.46,1276005,25.21,73271.88
```

换手率是百分数。没有换手率就无法做 CYQ。文件名用 6 位代码或 `sz002388.csv` 这种腾讯代码都可以。

没有 `universe.csv` 时，程序会把 `klines/` 里的文件都扫一遍，但没有流通市值的名字过不了市值这一关。

## 腾讯日 K 和全市场

日 K 页的「拉取日K」请求：

`https://proxy.finance.qq.com/ifzqgtimg/appstock/app/newfqkline/get`

参数形如 `sz002388,day,,,220,qfq`，读返回里的 `qfqday`。结果写到本机缓存，不覆盖样本文件。接口失败时页面给出原因，已经打开的图还在。

筛选页的「限速试拉榜单」请求：

`https://proxy.finance.qq.com/cgi/cgi-bin/rank/hs/getBoardRankList`

默认只取设置里的页数（最多 5 页）并为还没有 K 线的代码补最多 80 条，请求之间有间隔。这只是把接口接上，不是全市场扫描。

要做全市场：

1. 把榜单分页拉完，存成上面的 `universe.csv`。参考脚本用的字段是 `code`、`name`、`zxj`、`zdf`、`hsl`、`lb`、`ltsz`、`zsz`、`zdf_d5`。
2. 对每只股票把 `newfqkline` 的 `qfqday` 落成 `klines/代码.csv`。注意限速和失败重试，不要在界面里一次打几千个请求。
3. 在设置里指向这个目录，点「扫描本地」。

北交所代码（4 / 8 / 43 / 83 / 87 / 92 开头）这里用 `bj` 前缀。参考脚本把非沪市都写成了 `sz`，那只影响拉行情，不影响筹码公式。

实时行情会走出 2026-12-03 之后，主峰数字就会和快照不同。对样本的核对请用仓库里的 CSV，不要用刚拉下来的最新日 K。

## Native AOT 打包

可执行项目打开了 `PublishAot` 和 `IsAotCompatible`，类库同样标记 `IsAotCompatible`。绑定用编译绑定。设置文件用 `System.Text.Json` 源生成器，避免反射序列化。ScottPlot.Avalonia 和 TinyPinyin.Net 在 linux-x64 的 AOT 发布里没有产生需要根程序集或 RD.xml 的警告。`Avalonia.Controls.DataGrid` 会打出 IL2104 / IL3053（程序集自身的裁剪分析警告），发布仍成功，筛选表在 AOT 程序里能正常出数。

本机发布必须在目标系统上做（Native AOT 不能跨操作系统链接）。Linux 需要 `clang` 和 `zlib1g-dev`：

```bash
sudo apt-get install -y clang zlib1g-dev
dotnet publish src/ChipBottom.App/ChipBottom.App.csproj -c Release -r linux-x64
```

Windows（装有 C++ 生成工具）：

```bash
dotnet publish src/ChipBottom.App/ChipBottom.App.csproj -c Release -r win-x64
```

macOS：

```bash
dotnet publish src/ChipBottom.App/ChipBottom.App.csproj -c Release -r osx-arm64
dotnet publish src/ChipBottom.App/ChipBottom.App.csproj -c Release -r osx-x64
```

产物在 `src/ChipBottom.App/bin/Release/net11.0/<rid>/publish/`。Windows 运行 `ChipBottom.App.exe`，Linux 和 macOS 运行 `ChipBottom.App`。Release 不带调试符号。Linux 仍要本机的 X11 和中文字体（`libx11-6`、`libice6`、`libsm6`、`libfontconfig1`、`fonts-noto-cjk`），这些不是 .NET 运行时，AOT 包里没有。本机打出的 linux-x64 zip 约 19 MB（二进制约 31 MB，另加 Skia / HarfBuzz），上一版自包含包大约是 46 MB。

`.github/workflows/package.yml` 在推送到 `main`、打 `v*` 标签，或手动运行时：

1. 在 Ubuntu 上跑 `dotnet test`（Release）
2. 在对应系统的 Runner 上做 Native AOT：`ubuntu-latest` → `linux-x64`，`windows-latest` → `win-x64`，`macos-15` → `osx-arm64`，`macos-15-intel` → `osx-x64`
3. 把每个发布目录打成 zip，上传为 Actions 构件

到仓库的 Actions 页下载 `ChipBottom-<rid>`。`v*` 标签还会开一个 GitHub Release，把四个 zip 挂上去。压缩包里带 `samples/`。

## 项目布局

- `src/ChipBottom.App`：Avalonia 界面（日 K、筛选、设置）
- `src/ChipBottom.ChipCore`：CYQ 和紧规则
- `src/ChipBottom.Data`：CSV 与腾讯行情
- `tests/ChipBottom.ChipCore.Tests`：快照、筛选样本、代码/名称/拼音搜索、行情解析、蜡烛图 PNG
- `docs/reference/`：当时的 Python 和规则 JSON，方便对照 C# 移植
- `samples/`：002388 快照和三只本地对照

K 线用 ScottPlot.Avalonia。图内刻度是日期和价格，中文说明放在 Avalonia 界面上，避免图表库缺中文字形。
