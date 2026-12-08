using ChipBottom.ChipCore.Screen;

namespace ChipBottom.App.ViewModels;

public sealed class ScreenRowViewModel
{
    public ScreenRowViewModel(ScreenEvaluation model) => Model = model;

    public ScreenEvaluation Model { get; }
    public string Code => Model.Code;
    public string Name => string.IsNullOrWhiteSpace(Model.Name) ? "—" : Model.Name;
    public string CloseText => Model.HasChip ? Model.Close.ToString("0.00") : "—";
    public string McapText => Model.CircMarketCapYi?.ToString("0.00") ?? "—";
    public string TurnoverText => Model.TurnoverPercent?.ToString("0.00") ?? "—";
    public string VolumeRatioText => Model.VolumeRatio?.ToString("0.00") ?? "—";
    public string PeakText => Model.Cyq is null ? "—" : Model.Cyq.Peak.ToString("0.00");
    public string VsPeakText => Model.Cyq is null ? "—" : Model.Cyq.PriceVsPeakPercent.ToString("+0.00;-0.00;0.00");
    public string PeakPosText => Model.Cyq is null ? "—" : Model.Cyq.PeakPosition.ToString("0.000");
    public string LowMassText => Model.Cyq is null ? "—" : $"{Model.Cyq.LowMass40 * 100:0.0}%";
    public string Conc90Text => Model.Cyq is null ? "—" : Model.Cyq.Conc90.ToString("0.000");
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
}
