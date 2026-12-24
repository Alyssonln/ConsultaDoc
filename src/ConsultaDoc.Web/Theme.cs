using MudBlazor;

namespace ConsultaDoc.Web;

/// <summary>Tema do ConsultaDoc: Inter, índigo como única cor de destaque, fundo claro, cantos arredondados, botões sem caixa-alta.</summary>
public static class Theme
{
    public static MudTheme Create() => new()
    {
        PaletteLight = new PaletteLight
        {
            Primary = "#4f46e5",
            Secondary = "#64748b", // cinza: o padrão do MudBlazor é rosa
            Background = "#f8fafc",
            Surface = "#ffffff",
            AppbarBackground = "#ffffffcc",
            AppbarText = "#0f172a",
            TextPrimary = "#0f172a",
            TextSecondary = "#64748b",
            LinesDefault = "#e2e8f0",
            DrawerBackground = "#ffffff",
            Success = "#16a34a",
            Warning = "#d97706",
            Error = "#dc2626",
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "12px" },
        Typography = new Typography
        {
            Default = new DefaultTypography { FontFamily = ["Inter", "system-ui", "Segoe UI", "sans-serif"] },
            Button = new ButtonTypography { TextTransform = "none" },
        },
    };
}
