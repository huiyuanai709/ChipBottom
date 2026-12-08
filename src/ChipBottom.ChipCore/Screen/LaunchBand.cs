namespace ChipBottom.ChipCore.Screen;

/// <summary>Port of launch_band in docs/reference/screen_bottom_chips.py.</summary>
public static class LaunchBand
{
    public static string Classify(double priceVsPeakPercent, double return5Percent, double todayPercent, int limitUpStreak, int limitUpCount10)
    {
        // NaN comparisons are false here, matching `nan or 0` inside a numeric comparison.
        if (double.IsNaN(priceVsPeakPercent))
            return "未知";

        if (priceVsPeakPercent > 35
            || (priceVsPeakPercent > 22 && return5Percent > 35)
            || limitUpStreak >= 3
            || limitUpCount10 >= 3)
        {
            return "已离开底部";
        }

        if (priceVsPeakPercent < -10)
            return "跌破主峰";

        if (priceVsPeakPercent >= 8 && priceVsPeakPercent <= 22 && return5Percent >= 8)
            return "刚启动";

        if (priceVsPeakPercent >= -5 && priceVsPeakPercent <= 12 && return5Percent < 18 && todayPercent < 8)
            return "启动前";

        if (priceVsPeakPercent >= -5 && priceVsPeakPercent <= 22)
        {
            if (return5Percent >= 8 || todayPercent >= 5)
                return "刚启动";
            return "启动前";
        }

        if (priceVsPeakPercent > 22 && priceVsPeakPercent <= 35)
            return "已离开底部一段";

        return "其他";
    }
}
