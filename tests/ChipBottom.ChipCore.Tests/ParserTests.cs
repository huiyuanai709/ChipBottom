using ChipBottom.Data.Tencent;

namespace ChipBottom.ChipCore.Tests;

public class ParserTests
{
    [Fact]
    public void Kline_parser_accepts_prefixed_payload_and_empty_object_field()
    {
        const string payload = """
            kline_dayqfq={"code":0,"msg":"","data":{"sz002388":{"qfqday":[
              ["2026-12-02","5.17","5.62","5.62","5.12","584285.00",{},"11.54","31050.68",""],
              ["2026-12-03","5.78","6.18","6.18","5.46","1276005.00",{},"25.21","73271.88",""]
            ]}}}
            """;
        var bars = TencentParsers.ParseKline(payload);
        Assert.Equal(2, bars.Count);
        Assert.Equal(new DateOnly(2026, 12, 3), bars[1].Date);
        Assert.Equal(6.18, bars[1].Close);
        Assert.Equal(5.78, bars[1].Open);
        Assert.Equal(5.46, bars[1].Low);
        Assert.Equal(25.21, bars[1].TurnoverPercent);
        Assert.Equal(73271.88, bars[1].Amount);
    }

    [Fact]
    public void Board_parser_reads_rank_fields()
    {
        const string payload = """
            {"code":0,"msg":"ok","data":{"total":2,"rank_list":[
              {"code":"sh600519","name":"贵州茅台","zxj":"1502.00","zdf":"-2.01","hsl":"0.32","lb":"0.97","ltsz":"18776.23","zsz":"18776.23","zdf_d5":"1.41"}
            ]}}
            """;
        var (total, rows) = TencentParsers.ParseBoard(payload);
        Assert.Equal(2, total);
        var row = Assert.Single(rows);
        Assert.Equal("600519", row.Code);
        Assert.Equal("贵州茅台", row.Name);
        Assert.Equal(1502.00, row.Last);
        Assert.Equal(-2.01, row.ChangePercent);
        Assert.Equal(0.32, row.TurnoverPercent);
        Assert.Equal(18776.23, row.CircMarketCapYi);
        Assert.Equal(1.41, row.Change5Percent);
    }
}
