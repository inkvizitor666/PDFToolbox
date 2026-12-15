using System.Windows;
using System.Windows.Media;

namespace PdfToolbox
{
    public static class ThemeManager
    {
        public static void Apply(string themeName)
        {
            var res = Application.Current.Resources;

            switch (themeName)
            {
                case "Dark":
                    Set(res, "BackgroundBrush", "#1A1A2E");
                    Set(res, "SurfaceBrush", "#16213E");
                    Set(res, "TextBrush", "#EAEAEA");
                    Set(res, "TextMutedBrush", "#9CA3AF");
                    Set(res, "AccentBrush", "#00B4D8");
                    Set(res, "AccentHoverBrush", "#0096B4");
                    Set(res, "AccentTextBrush", "#FFFFFF");
                    Set(res, "BorderBrush", "#2D3748");
                    Set(res, "HoverBrush", "#1F2940");
                    Set(res, "DangerBrush", "#E63946");
                    Set(res, "DangerHoverBrush", "#C1121F");
                    Set(res, "HintBrush", "#48CAE4");
                    Set(res, "SuccessBrush", "#06D6A0");
                    break;

                case "Cold":
                    Set(res, "BackgroundBrush", "#E8EEF2");
                    Set(res, "SurfaceBrush", "#F4F7FA");
                    Set(res, "TextBrush", "#1D3557");
                    Set(res, "TextMutedBrush", "#457B9D");
                    Set(res, "AccentBrush", "#457B9D");
                    Set(res, "AccentHoverBrush", "#35617F");
                    Set(res, "AccentTextBrush", "#FFFFFF");
                    Set(res, "BorderBrush", "#B8C6D4");
                    Set(res, "HoverBrush", "#D6E4F0");
                    Set(res, "DangerBrush", "#E63946");
                    Set(res, "DangerHoverBrush", "#C1121F");
                    Set(res, "HintBrush", "#A8DADC");
                    Set(res, "SuccessBrush", "#2A9D8F");
                    break;

                case "Forest":
                    Set(res, "BackgroundBrush", "#1B4332");
                    Set(res, "SurfaceBrush", "#2D6A4F");
                    Set(res, "TextBrush", "#D8F3DC");
                    Set(res, "TextMutedBrush", "#95D5B2");
                    Set(res, "AccentBrush", "#52B788");
                    Set(res, "AccentHoverBrush", "#40916C");
                    Set(res, "AccentTextBrush", "#FFFFFF");
                    Set(res, "BorderBrush", "#40916C");
                    Set(res, "HoverBrush", "#1B4332");
                    Set(res, "DangerBrush", "#E63946");
                    Set(res, "DangerHoverBrush", "#C1121F");
                    Set(res, "HintBrush", "#74C69D");
                    Set(res, "SuccessBrush", "#95D5B2");
                    break;

                case "Sunset":
                    Set(res, "BackgroundBrush", "#2B1810");
                    Set(res, "SurfaceBrush", "#3D2817");
                    Set(res, "TextBrush", "#FDE8D0");
                    Set(res, "TextMutedBrush", "#E8A87C");
                    Set(res, "AccentBrush", "#FF6B35");
                    Set(res, "AccentHoverBrush", "#E85D2A");
                    Set(res, "AccentTextBrush", "#FFFFFF");
                    Set(res, "BorderBrush", "#8B4513");
                    Set(res, "HoverBrush", "#4A2F1F");
                    Set(res, "DangerBrush", "#E63946");
                    Set(res, "DangerHoverBrush", "#C1121F");
                    Set(res, "HintBrush", "#F4A261");
                    Set(res, "SuccessBrush", "#E9C46A");
                    break;

                case "Lavender":
                    Set(res, "BackgroundBrush", "#2D1B4E");
                    Set(res, "SurfaceBrush", "#3D2B5E");
                    Set(res, "TextBrush", "#E8D5F5");
                    Set(res, "TextMutedBrush", "#B8A0D8");
                    Set(res, "AccentBrush", "#9B59B6");
                    Set(res, "AccentHoverBrush", "#8E44AD");
                    Set(res, "AccentTextBrush", "#FFFFFF");
                    Set(res, "BorderBrush", "#6C3483");
                    Set(res, "HoverBrush", "#4A2F5E");
                    Set(res, "DangerBrush", "#E63946");
                    Set(res, "DangerHoverBrush", "#C1121F");
                    Set(res, "HintBrush", "#BB8FCE");
                    Set(res, "SuccessBrush", "#A569BD");
                    break;

                case "Mono":
                    Set(res, "BackgroundBrush", "#1A1A1A");
                    Set(res, "SurfaceBrush", "#2A2A2A");
                    Set(res, "TextBrush", "#E0E0E0");
                    Set(res, "TextMutedBrush", "#909090");
                    Set(res, "AccentBrush", "#FFFFFF");
                    Set(res, "AccentHoverBrush", "#D0D0D0");
                    Set(res, "AccentTextBrush", "#000000");
                    Set(res, "BorderBrush", "#505050");
                    Set(res, "HoverBrush", "#3A3A3A");
                    Set(res, "DangerBrush", "#FF4444");
                    Set(res, "DangerHoverBrush", "#CC0000");
                    Set(res, "HintBrush", "#B0B0B0");
                    Set(res, "SuccessBrush", "#808080");
                    break;

                default:
                    Set(res, "BackgroundBrush", "#F8F9FA");
                    Set(res, "SurfaceBrush", "#FFFFFF");
                    Set(res, "TextBrush", "#212529");
                    Set(res, "TextMutedBrush", "#6C757D");
                    Set(res, "AccentBrush", "#4361EE");
                    Set(res, "AccentHoverBrush", "#3A56D4");
                    Set(res, "AccentTextBrush", "#FFFFFF");
                    Set(res, "BorderBrush", "#DEE2E6");
                    Set(res, "HoverBrush", "#E9ECEF");
                    Set(res, "DangerBrush", "#EF476F");
                    Set(res, "DangerHoverBrush", "#D63860");
                    Set(res, "HintBrush", "#2196F3");
                    Set(res, "SuccessBrush", "#06D6A0");
                    break;
            }
        }

        private static void Set(ResourceDictionary res, string key, string hex)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            res[key] = new SolidColorBrush(color);
        }
    }
}
