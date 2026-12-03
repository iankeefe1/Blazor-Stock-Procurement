using MudBlazor;

namespace StockApp.Web
{
    /// <summary>Minimal, shadcn-like theme (zinc neutrals, flat, thin borders).</summary>
    public static class AppTheme
    {
        public static readonly MudTheme Theme = new()
        {
            PaletteLight = new PaletteLight
            {
                Primary = "#18181b",
                PrimaryContrastText = "#fafafa",
                Secondary = "#71717a",
                SecondaryContrastText = "#ffffff",
                Tertiary = "#52525b",
                Info = "#2563eb",
                Success = "#16a34a",
                Warning = "#d97706",
                Error = "#dc2626",
                Dark = "#18181b",

                Background = "#ffffff",
                BackgroundGray = "#fafafa",
                Surface = "#ffffff",

                AppbarBackground = "#ffffff",
                AppbarText = "#09090b",
                DrawerBackground = "#fafafa",
                DrawerText = "#3f3f46",
                DrawerIcon = "#71717a",

                TextPrimary = "#09090b",
                TextSecondary = "#71717a",
                TextDisabled = "#a1a1aa",
                ActionDefault = "#52525b",
                ActionDisabled = "#a1a1aa",
                ActionDisabledBackground = "#f4f4f5",

                Divider = "#e4e4e7",
                DividerLight = "#f4f4f5",
                LinesDefault = "#e4e4e7",
                LinesInputs = "#d4d4d8",
                TableLines = "#e4e4e7",
                TableStriped = "#fafafa",
                TableHover = "#f4f4f5",
                HoverOpacity = 0.06,
            },

            PaletteDark = new PaletteDark
            {
                Primary = "#fafafa",
                PrimaryContrastText = "#18181b",
                Secondary = "#a1a1aa",
                SecondaryContrastText = "#09090b",
                Tertiary = "#d4d4d8",
                Info = "#60a5fa",
                Success = "#4ade80",
                Warning = "#fbbf24",
                Error = "#f87171",

                Background = "#09090b",
                BackgroundGray = "#18181b",
                Surface = "#09090b",

                AppbarBackground = "#09090b",
                AppbarText = "#fafafa",
                DrawerBackground = "#09090b",
                DrawerText = "#d4d4d8",
                DrawerIcon = "#a1a1aa",

                TextPrimary = "#fafafa",
                TextSecondary = "#a1a1aa",
                TextDisabled = "#52525b",
                ActionDefault = "#a1a1aa",
                ActionDisabled = "#52525b",
                ActionDisabledBackground = "#27272a",

                Divider = "#27272a",
                DividerLight = "#18181b",
                LinesDefault = "#27272a",
                LinesInputs = "#3f3f46",
                TableLines = "#27272a",
                TableStriped = "#0f0f12",
                TableHover = "#18181b",
                HoverOpacity = 0.08,
            },

            LayoutProperties = new LayoutProperties
            {
                DefaultBorderRadius = "6px",
                DrawerWidthLeft = "240px",
                AppbarHeight = "56px",
            },

            Typography = new Typography
            {
                Default = new DefaultTypography
                {
                    FontFamily = ["Inter", "ui-sans-serif", "system-ui", "-apple-system", "Segoe UI", "Roboto", "sans-serif"],
                    FontSize = "0.875rem",
                    FontWeight = "400",
                    LineHeight = "1.5",
                    LetterSpacing = "normal",
                },
            },

            // No shadows anywhere: surfaces are separated by thin borders (see app-theme.css).
            Shadows = new Shadow { Elevation = Enumerable.Repeat("none", 26).ToArray() },
        };
    }
}