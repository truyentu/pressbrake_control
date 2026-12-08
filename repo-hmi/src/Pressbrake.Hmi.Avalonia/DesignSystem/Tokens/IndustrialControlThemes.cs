using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;

/// <summary>
/// Chrome-free <see cref="ControlTheme"/> definitions for industrial HMI buttons.
/// Built lazily per <see cref="Application"/> instance to avoid static UI object
/// initialization and cross-test thread-affinity collisions.
/// </summary>
public static class IndustrialControlThemes
{
    private static readonly ConditionalWeakTable<Application, ThemeBundle> AppBundles = new();

    public static ControlTheme FlatButton => ResolveBundle().FlatButton;

    public static ControlTheme TileButton => ResolveBundle().TileButton;

    public static ControlTheme ContextualMenuRowButton => ResolveBundle().ContextualMenuRowButton;

    public static ControlTheme KeypadButton => ResolveBundle().KeypadButton;

    public static ControlTheme CreateFlatButtonTheme()
    {
        var theme = CreateBaseButtonTheme();
        theme.Setters.Add(new Setter(TemplatedControl.BackgroundProperty, Brushes.Transparent));
        theme.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent));
        theme.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)));
        theme.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)));
        theme.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(0)));
        theme.Add(CreateOpacityStateStyle(":pressed", 0.85));
        return theme;
    }

    public static ControlTheme CreateTileButtonTheme()
    {
        var theme = CreateBaseButtonTheme();
        theme.Setters.Add(new Setter(
            TemplatedControl.BackgroundProperty,
            IndustrialPalette.BottomTileTealBrush));
        theme.Setters.Add(new Setter(
            TemplatedControl.ForegroundProperty,
            IndustrialPalette.BottomTileInkBrush));
        theme.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent));
        theme.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)));
        theme.Setters.Add(new Setter(
            TemplatedControl.CornerRadiusProperty,
            new CornerRadius(IndustrialPalette.TileCornerRadius)));
        theme.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(0)));
        theme.Add(CreateOpacityStateStyle(":pressed", 0.88));
        return theme;
    }

    public static ControlTheme CreateContextualMenuRowButtonTheme()
    {
        var theme = CreateBaseButtonTheme(HorizontalAlignment.Left);
        theme.Setters.Add(new Setter(
            TemplatedControl.BackgroundProperty,
            IndustrialPalette.MenuRowTealBrush));
        theme.Setters.Add(new Setter(
            TemplatedControl.ForegroundProperty,
            IndustrialPalette.WhiteBrush));
        theme.Setters.Add(new Setter(
            TemplatedControl.BorderBrushProperty,
            IndustrialPalette.MenuDividerGrayBrush));
        theme.Setters.Add(new Setter(
            TemplatedControl.BorderThicknessProperty,
            new Thickness(0, 0, 0, 3)));
        theme.Setters.Add(new Setter(TemplatedControl.CornerRadiusProperty, new CornerRadius(0)));
        theme.Setters.Add(new Setter(
            Layoutable.HeightProperty,
            IndustrialPalette.MenuRowHeight));
        theme.Setters.Add(new Setter(
            Layoutable.HorizontalAlignmentProperty,
            HorizontalAlignment.Stretch));
        theme.Setters.Add(new Setter(
            TemplatedControl.PaddingProperty,
            new Thickness(30, 0, 15, 0)));
        theme.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 37d));
        theme.Add(CreateOpacityStateStyle(":pressed", 0.88));

        var disabled = new Style(x => x.Nesting().Class(":disabled"));
        disabled.Setters.Add(new Setter(
            TemplatedControl.BackgroundProperty,
            IndustrialPalette.MenuRowTealBrush));
        disabled.Setters.Add(new Setter(
            TemplatedControl.ForegroundProperty,
            IndustrialPalette.PartMenuDeferredInkBrush));
        theme.Add(disabled);
        return theme;
    }

    public static ControlTheme CreateKeypadButtonTheme()
    {
        var theme = CreateBaseButtonTheme();
        theme.Setters.Add(new Setter(
            TemplatedControl.BackgroundProperty,
            IndustrialPalette.RailTealBrush));
        theme.Setters.Add(new Setter(
            TemplatedControl.ForegroundProperty,
            IndustrialPalette.KeypadKeyInkBrush));
        theme.Setters.Add(new Setter(TemplatedControl.BorderBrushProperty, Brushes.Transparent));
        theme.Setters.Add(new Setter(TemplatedControl.BorderThicknessProperty, new Thickness(0)));
        theme.Setters.Add(new Setter(
            TemplatedControl.CornerRadiusProperty,
            new CornerRadius(IndustrialPalette.TileCornerRadius)));
        theme.Setters.Add(new Setter(TemplatedControl.PaddingProperty, new Thickness(0)));
        theme.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 30d));
        theme.Add(CreateOpacityStateStyle(":pressed", 0.85));

        var smallKey = new Style(x => x.Nesting().Class("smallkey"));
        smallKey.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 17d));
        smallKey.Setters.Add(new Setter(
            TemplatedControl.ForegroundProperty,
            IndustrialPalette.KeypadSmallKeyInkBrush));
        theme.Add(smallKey);

        var cancelKey = new Style(x => x.Nesting().Class("cancelkey"));
        cancelKey.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 39d));
        cancelKey.Setters.Add(new Setter(
            TemplatedControl.ForegroundProperty,
            IndustrialPalette.KeypadCancelRedBrush));
        theme.Add(cancelKey);

        var confirmKey = new Style(x => x.Nesting().Class("confirmkey"));
        confirmKey.Setters.Add(new Setter(TemplatedControl.FontSizeProperty, 39d));
        confirmKey.Setters.Add(new Setter(
            TemplatedControl.BackgroundProperty,
            IndustrialPalette.KeypadConfirmBackgroundBrush));
        confirmKey.Setters.Add(new Setter(
            TemplatedControl.ForegroundProperty,
            IndustrialPalette.WhiteBrush));
        theme.Add(confirmKey);

        var disabled = new Style(x => x.Nesting().Class(":disabled"));
        disabled.Setters.Add(new Setter(
            TemplatedControl.BackgroundProperty,
            IndustrialPalette.KeyDisabledBackgroundBrush));
        disabled.Setters.Add(new Setter(
            TemplatedControl.ForegroundProperty,
            IndustrialPalette.KeyDisabledInkBrush));
        theme.Add(disabled);
        return theme;
    }

    private static ThemeBundle ResolveBundle()
    {
        var app = Application.Current;
        if (app is not null && Dispatcher.UIThread.CheckAccess())
        {
            return AppBundles.GetValue(app, static _ => new ThemeBundle());
        }

        return new ThemeBundle();
    }

    private static ControlTheme CreateBaseButtonTheme(
        HorizontalAlignment horizontalContentAlignment = HorizontalAlignment.Center)
    {
        var theme = new ControlTheme(typeof(Button));
        theme.Setters.Add(new Setter(Layoutable.MinWidthProperty, 0d));
        theme.Setters.Add(new Setter(Layoutable.MinHeightProperty, 0d));
        theme.Setters.Add(new Setter(
            TemplatedControl.FontFamilyProperty,
            new FontFamily(IndustrialPalette.DefaultFontFamily)));
        theme.Setters.Add(new Setter(
            ContentControl.HorizontalContentAlignmentProperty,
            horizontalContentAlignment));
        theme.Setters.Add(new Setter(
            ContentControl.VerticalContentAlignmentProperty,
            VerticalAlignment.Center));
        theme.Setters.Add(new Setter(
            TemplatedControl.TemplateProperty,
            CreateChromeFreeTemplate()));
        return theme;
    }

    private static FuncControlTemplate<Button> CreateChromeFreeTemplate() =>
        new((button, ns) =>
        {
            var presenter = new ContentPresenter
            {
                Name = "PART_ContentPresenter",
                [~ContentPresenter.ContentProperty] =
                    new TemplateBinding(ContentControl.ContentProperty),
                [~ContentPresenter.ContentTemplateProperty] =
                    new TemplateBinding(ContentControl.ContentTemplateProperty),
                [~ContentPresenter.PaddingProperty] =
                    new TemplateBinding(TemplatedControl.PaddingProperty),
                [~ContentPresenter.HorizontalContentAlignmentProperty] =
                    new TemplateBinding(ContentControl.HorizontalContentAlignmentProperty),
                [~ContentPresenter.VerticalContentAlignmentProperty] =
                    new TemplateBinding(ContentControl.VerticalContentAlignmentProperty),
                [~TextBlock.ForegroundProperty] =
                    new TemplateBinding(TemplatedControl.ForegroundProperty),
            }.RegisterInNameScope(ns);

            return new Border
            {
                [~Border.BackgroundProperty] =
                    new TemplateBinding(TemplatedControl.BackgroundProperty),
                [~Border.BorderBrushProperty] =
                    new TemplateBinding(TemplatedControl.BorderBrushProperty),
                [~Border.BorderThicknessProperty] =
                    new TemplateBinding(TemplatedControl.BorderThicknessProperty),
                [~Border.CornerRadiusProperty] =
                    new TemplateBinding(TemplatedControl.CornerRadiusProperty),
                Child = presenter,
            };
        });

    private static Style CreateOpacityStateStyle(string pseudoClass, double opacity)
    {
        var style = new Style(x => x.Nesting().Class(pseudoClass));
        style.Setters.Add(new Setter(Visual.OpacityProperty, opacity));
        return style;
    }

    private sealed class ThemeBundle
    {
        public ControlTheme FlatButton { get; } = CreateFlatButtonTheme();
        public ControlTheme TileButton { get; } = CreateTileButtonTheme();
        public ControlTheme ContextualMenuRowButton { get; } = CreateContextualMenuRowButtonTheme();
        public ControlTheme KeypadButton { get; } = CreateKeypadButtonTheme();
    }
}

/// <summary>
/// Registers named controls in an Avalonia <see cref="INameScope"/> and binds
/// matching UI Automation IDs for headless and Windows desktop verification.
/// </summary>
public static class DesignNameScope
{
    public static T Register<T>(INameScope? scope, T control) where T : Control
    {
        ArgumentNullException.ThrowIfNull(control);
        if (!string.IsNullOrEmpty(control.Name))
        {
            AutomationProperties.SetAutomationId(control, control.Name);
            if (scope is not null && scope.Find(control.Name) is null)
            {
                scope.Register(control.Name, control);
            }
        }

        return control;
    }
}
