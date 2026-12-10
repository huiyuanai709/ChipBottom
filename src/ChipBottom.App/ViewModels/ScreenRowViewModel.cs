using ChipBottom.ChipCore.Screen;

namespace ChipBottom.App.ViewModels;

public sealed class ScreenRowViewModel
{
    public ScreenRowViewModel(ScreenEvaluation model) => Model = model;

    public ScreenEvaluation Model { get; }
    public string Code => Model.Code;
    public string Name => string.IsNullOrWhiteSpace(Model.Name) ? "—" : Model.Name;
    public string Board => string.IsNullOrWhiteSpace(Model.Board) ? "—" : Model.Board;
    public string CloseText => Model.HasChip ? Model.Close.ToString("0.00") : "—";
    public string McapText => Model.CircMarketCapYi?.ToString("0.00") ?? "—";
    public string TurnoverText => Model.TurnoverPercent?.ToString("0.00") ?? "—";
    public string VolumeRatioText => Model.VolumeRatio?.ToString("0.00") ?? "—";
    public string PeakText => Format(Model.Cyq?.Peak ?? Model.StoredPeak, "0.00");
    public string VsPeakText => FormatSigned(Model.Cyq?.PriceVsPeakPercent ?? Model.StoredVsPeak);
    public string PeakPosText => Format(Model.Cyq?.PeakPosition ?? Model.StoredPeakPos, "0.000");
    public string LowMassText => Model.Cyq is null && Model.StoredLowMass is null ? "—" : $"{(Model.Cyq?.LowMass40 ?? Model.StoredLowMass ?? 0) * 100:0.0}%";
    public string Conc90Text => Format(Model.Cyq?.Conc90 ?? Model.StoredConc90, "0.000");
    public string Band => string.IsNullOrWhiteSpace(Model.Band) ? "—" : Model.Band;
    public bool IsBeforeLaunch => Model.Band == "启动前";
    public bool IsJustLaunched => Model.Band == "刚启动";
    public string Annotation => Model.Annotations.Count == 0 ? "—" : string.Join("；", Model.Annotations);
    public bool HasAnnotation => Model.Annotations.Count > 0;
    public string Result => Model.PassTight ? "通过" : "未通过";
    public bool Passed => Model.PassTight;
    public bool NotPassed => !Passed;
    public string Detail => Model.PassTight ? "通过紧规则" : string.Join("；", Model.FailReasons);
    public string ScoreText => Model.HasChip ? Model.Score.ToString("0.00") : "—";

    private static string Format(double? value, string format) =>
        value is double number && double.IsFinite(number) ? number.ToString(format) : "—";

    private static string FormatSigned(double? value) =>
        value is double number && double.IsFinite(number) ? number.ToString("+0.00;-0.00;0.00") : "—";
}
