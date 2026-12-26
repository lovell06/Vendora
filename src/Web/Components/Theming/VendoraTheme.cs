using MudBlazor;

namespace Vendora.Web.Components.Theming;

// The colours of wwwroot/app.css, repeated for MudBlazor's own components (inputs, tables, menus).
// Change a colour in both files.
public static class VendoraTheme
{
    public static MudTheme Create() => new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#2563EB",
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#FF6A3D",
            SecondaryContrastText = "#3B0A00",
            Tertiary = "#FFC65C",
            TertiaryContrastText = "#271900",
            Background = "#FFFFFF",
            Surface = "#FFFFFF",
            TextPrimary = "#1A1B21",
            TextSecondary = "#46464C",
            ActionDefault = "#46464C",
            Divider = "#DAD9E0",
            LinesDefault = "#DAD9E0",
            LinesInputs = "#76767D",
            TableLines = "#DAD9E0",
            Error = "#B3261E",
            Warning = "#7A5300",
            Success = "#1E6B3A",
            AppbarBackground = "#FFFFFF",
            AppbarText = "#1A1B21"
        },
        PaletteDark = new PaletteDark
        {
            Primary = "#B4C5FF",
            PrimaryContrastText = "#002A78",
            Secondary = "#FF6A3D",
            SecondaryContrastText = "#3B0A00",
            Tertiary = "#FFC65C",
            TertiaryContrastText = "#271900",
            Background = "#121318",
            Surface = "#1A1B21",
            TextPrimary = "#E3E2E9",
            TextSecondary = "#C6C6CD",
            ActionDefault = "#C6C6CD",
            Divider = "#46464C",
            LinesDefault = "#46464C",
            LinesInputs = "#909097",
            TableLines = "#46464C",
            Error = "#FFB4AB",
            ErrorContrastText = "#690005",
            Warning = "#F3C46B",
            Success = "#8DD9A4",
            AppbarBackground = "#121318",
            AppbarText = "#E3E2E9"
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "16px"
        },
        Typography = new Typography
        {
            Default = new DefaultTypography
            {
                FontFamily = ["Roboto Flex", "Roboto", "system-ui", "-apple-system", "sans-serif"],
                FontSize = "1rem"
            },
            Button = new ButtonTypography
            {
                TextTransform = "none",
                FontWeight = "600",
                LetterSpacing = "0"
            }
        }
    };
}
