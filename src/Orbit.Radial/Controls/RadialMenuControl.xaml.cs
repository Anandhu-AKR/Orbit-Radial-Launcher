using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Orbit.Core.Models;
using Orbit.Radial.Rendering;

namespace Orbit.Radial.Controls;

public partial class RadialMenuControl : UserControl
{
    private RadialMenu? _menu;
    private IReadOnlyList<RadialSector> _outerSectors = [];
    private int _hoveredIndex = -1;
    private readonly List<Path> _sectorPaths = new();
    private string _defaultHubText = "Orbit";
    private string _defaultHubIcon = "\uE7FC";
    private bool _contextual;
    private GlassPreferences _glass = new();
    private Brush _glassFill = Brushes.Transparent;
    private Brush _glassHover = Brushes.Transparent;
    private Brush _edge = Brushes.Transparent;
    private Brush _labelBacking = Brushes.Transparent;
    private Brush _ink = Brushes.White;
    private Brush _accent = Brushes.LightBlue;
    private double _gap;
    private static readonly Point Center = new(200, 200);
    private readonly FontFamily _typeface;

    public event EventHandler<RadialSector>? SectorSelected;
    public event EventHandler? CenterHubClicked;
    public event EventHandler<RadialSector>? SectorEditRequested;
    public event EventHandler<RadialSector>? EmptySectorClicked;
    public Func<RadialSector, int, bool>? AdjustSector { get; set; }
    public Func<RadialSector, ImageSource?>? ResolveIcon { get; set; }
    public bool AllowEditing { get; set; } = true;

    public RadialMenuControl()
    {
        InitializeComponent();
        _typeface = (FontFamily)Resources["DialTypeface"];
        CenterHub.MouseLeftButtonUp += (_, e) => { e.Handled = true; CenterHubClicked?.Invoke(this, EventArgs.Empty); };
        AddHandler(Mouse.MouseMoveEvent, new MouseEventHandler(OnMouseMove), handledEventsToo: true);
        MouseEnter += OnMouseMove;
        MouseLeave += OnMouseLeave;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        MouseRightButtonUp += (_, e) =>
        {
            if (!AllowEditing || _contextual) return;
            var index = Hit(e.GetPosition(this));
            if (index < 0 || _menu == null || index >= _menu.SectorCount) return;
            e.Handled = true;
            SectorEditRequested?.Invoke(this, (RadialSector)_sectorPaths[index].Tag);
        };
        MouseWheel += (_, e) =>
        {
            var index = Hit(e.GetPosition(this));
            if (index >= 0 && AdjustSector?.Invoke((RadialSector)_sectorPaths[index].Tag, Math.Sign(e.Delta)) == true)
                e.Handled = true;
        };
        ApplyGlass(_glass, "");
    }

    public void ApplyGlass(GlassPreferences preferences, string accent)
    {
        _glass = preferences;
        _gap = Math.Clamp(preferences.Spacing, 0, 10);
        bool light = preferences.Appearance == "Light Glass" || preferences.Appearance == "Follow Windows" &&
            Microsoft.Win32.Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 0) is 1;
        var (baseTone, topTone, ink) = (light ? "Light Glass" : preferences.Appearance) switch
        {
            "Light Glass" => ("#DAE9F1", "#F3F9FC", "#172937"),
            "Dark Glass" => ("#192530", "#354754", "#F1F6FA"),
            "Graphite" => ("#262B33", "#3B434B", "#F1F6FA"),
            "OLED" => ("#080B0E", "#1A222A", "#F1F6FA"),
            _ => ("#233241", "#587282", "#F8FBFF")
        };
        var opacity = Math.Clamp(preferences.Opacity, 70, 100) / 100d;
        var bottom = (Color)ColorConverter.ConvertFromString(baseTone);
        var top = (Color)ColorConverter.ConvertFromString(topTone);
        var clear = opacity < 1;
        _glassFill = Material(top, bottom, clear ? opacity - .20 : 1, clear ? opacity - .07 : 1);
        _glassHover = Material(Color.Add(top, Color.FromRgb(28, 28, 28)),
            Color.Add(bottom, Color.FromRgb(12, 16, 20)), Math.Min(1, opacity + .06), Math.Min(1, opacity + .12));
        _edge = new LinearGradientBrush(Color.FromArgb(165, 222, 242, 251),
            Color.FromArgb(83, 151, 193, 213), 115);
        _labelBacking = new SolidColorBrush(light ? Color.FromArgb(130, 249, 253, 255) : Color.FromArgb(132, 17, 27, 37));
        _ink = new SolidColorBrush((Color)ColorConverter.ConvertFromString(ink));
        _accent = light ? _ink :
            string.IsNullOrWhiteSpace(accent) || accent.Equals("#6366F1", StringComparison.OrdinalIgnoreCase)
                ? new SolidColorBrush(Color.FromRgb(221, 242, 252)) : GetSectorBrush(accent);
        CenterHub.Background = Material(top, bottom, Math.Min(1, opacity + .04), Math.Min(1, opacity + .12));
        if (SystemParameters.HighContrast)
        {
            _glassFill = _labelBacking = SystemColors.WindowBrush;
            _glassHover = SystemColors.HighlightBrush;
            _ink = _accent = _edge = SystemColors.WindowTextBrush;
            CenterHub.Background = SystemColors.WindowBrush;
        }
        CenterHub.BorderBrush = _edge;
        HubText.Foreground = ContextBadge.Foreground = _ink;
        HubIconBlock.Foreground = _accent;
        RenderMenu();
    }

    private static Brush Material(Color top, Color bottom, double topOpacity, double bottomOpacity)
    {
        top.A = (byte)Math.Round(255 * topOpacity);
        bottom.A = (byte)Math.Round(255 * bottomOpacity);
        return new LinearGradientBrush(top, bottom, 115);
    }

    public void SetContextInfo(string title, string iconGlyph = "\uE7FC", string badge = "", string? hubHint = null)
    {
        _defaultHubText = title;
        _defaultHubIcon = iconGlyph;
        CenterHub.ToolTip = hubHint;
        CenterHub.Cursor = hubHint == null ? Cursors.Arrow : Cursors.Hand;
        HubIconBlock.Text = _defaultHubIcon;
        HubText.Text = _defaultHubText;
        ContextBadge.Text = badge;
        ContextBadge.Visibility = string.IsNullOrEmpty(badge) ? Visibility.Collapsed : Visibility.Visible;
    }

    public void SetMenu(RadialMenu? menu, bool contextual = false, IReadOnlyList<RadialSector>? outerSectors = null)
    {
        _menu = menu;
        _outerSectors = outerSectors ?? [];
        _contextual = contextual;
        _hoveredIndex = -1;
        RenderMenu();
    }

    private void RenderMenu()
    {
        SectorsCanvas.Children.Clear();
        _sectorPaths.Clear();

        if (_menu == null || _menu.Sectors.Count == 0) return;

        double innerR = _menu.InnerRadius;
        bool hasOuterRing = _outerSectors.Count != 0;
        var hub = Math.Max(1, Math.Min(innerR * 2 - 4, Math.Clamp(_glass.HubSize, 64, 96)));
        CenterHub.Width = CenterHub.Height = hub;
        CenterHub.CornerRadius = new CornerRadius(hub / 2);
        HubText.MaxWidth = Math.Max(0, hub - 14);
        for (int i = 0; i < _menu.SectorCount; i++)
        {
            var sector = _menu.Sectors.FirstOrDefault(s => s.Index == i) ?? new RadialSector { Index = i };
            var sweep = 360.0 / _menu.SectorCount;
            RenderSector(sector, innerR, hasOuterRing ? 121 : _menu.OuterRadius, i * sweep, (i + 1) * sweep);
        }

        foreach (var sector in _outerSectors)
        {
            const double sweep = 45;
            double start = sector.Index * sweep - sweep / 2;
            RenderSector(sector, 129, 191, start, start + sweep, outer: true);
        }

        SectorsCanvas.Effect = SystemParameters.HighContrast ? null : new DropShadowEffect
        { Direction = 270, BlurRadius = 15, ShadowDepth = 4, Opacity = Math.Clamp(_glass.Shadow, 0, 65) / 100d };
    }

    private void RenderSector(RadialSector sector, double innerR, double outerR, double startAngle, double endAngle, bool outer = false)
    {
        var center = Center;
        var labelWidth = Math.Clamp((innerR + outerR) * Math.Sin((endAngle - startAngle) * Math.PI / 360) - 8, 36, 94);

        var geom = RadialGeometry.CreateSectorGeometry(center, innerR + 1, outerR - 1,
            startAngle + _gap / 2, endAngle - _gap / 2, rounded: true);

        var path = new Path
        {
            Data = geom,
            Fill = _glassFill,
            Stroke = _edge,
            StrokeThickness = 1,
            StrokeLineJoin = PenLineJoin.Round,
            Tag = sector
        };
        if (sector.IsEnabled && (sector.HasAssignment || _contextual || AllowEditing))
        {
            path.Cursor = Cursors.Hand;
            path.ToolTip = _contextual || sector.HasAssignment ? sector.Label : "Add action";
            ToolTipService.SetInitialShowDelay(path, 350);
        }

        SectorsCanvas.Children.Add(path);
        _sectorPaths.Add(path);

        // Icon and label
        var sectorCenter = RadialGeometry.GetSectorCenter(center, innerR, outerR, startAngle, endAngle);
        if (outer)
            labelWidth = Math.Min(labelWidth, 2 * (Math.Min(sectorCenter.X, Width - sectorCenter.X) - 3));
        var labelPanel = new StackPanel
        {
            Width = labelWidth,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsHitTestVisible = false
        };

        bool assigned = _contextual || sector.HasAssignment;
        labelPanel.Opacity = assigned && sector.IsEnabled || SystemParameters.HighContrast ? 1 : 0.76;
        var iconSize = Math.Clamp(_glass.IconSize, 14, 27);
        FrameworkElement iconBlock = ResolveIcon?.Invoke(sector) is { } icon
            ? new Image { Source = icon, Width = iconSize, Height = iconSize, HorizontalAlignment = HorizontalAlignment.Center }
            : new TextBlock
        {
            Text = assigned ? sector.IconGlyph : "\uE710",
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = iconSize,
            Foreground = _accent,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var textBlock = new TextBlock
        {
            Text = assigned ? sector.Label : AllowEditing ? "Add action" : "Unassigned",
            FontSize = labelWidth >= 68 ? 12 : 11,
            FontWeight = FontWeights.SemiBold,
            FontFamily = _typeface,
            Foreground = _ink,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center,
            MaxWidth = labelWidth - 9
        };

        if (outer)
            AutomationProperties.SetAutomationId(textBlock, $"Orbit.Radial.Pin.{sector.Index}");
        labelPanel.Children.Add(iconBlock);
        if (_glass.ShowLabels)
            labelPanel.Children.Add(new Border
            {
                Background = _labelBacking,
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(4, 1, 4, 1),
                Margin = new Thickness(0, 2, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = textBlock
            });

        Canvas.SetLeft(labelPanel, sectorCenter.X - labelWidth / 2);
        Canvas.SetTop(labelPanel, sectorCenter.Y - (_glass.ShowLabels ? iconSize / 2d + 9 : iconSize / 2d));
        SectorsCanvas.Children.Add(labelPanel);
    }

    private static Brush GetSectorBrush(string? color)
    {
        if (color is not { Length: 7 or 9 } || color[0] != '#' || !color.Skip(1).All(Uri.IsHexDigit))
            return Brushes.SlateGray;
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_menu == null) return;
        var pos = e.GetPosition(this);
        int idx = Hit(pos);
        if (idx >= 0 && _sectorPaths[idx].Tag is not RadialSector { IsEnabled: true })
            idx = -1;

        if (idx != _hoveredIndex)
        {
            UpdateHover(idx);
            _hoveredIndex = idx;
        }
    }

    private int Hit(Point point)
    {
        return _sectorPaths.FindIndex(path => path.Data.FillContains(point));
    }

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        UpdateHover(-1);
        _hoveredIndex = -1;
    }

    private void UpdateHover(int activeIndex)
    {
        for (int i = 0; i < _sectorPaths.Count; i++)
        {
            var path = _sectorPaths[i];
            var sector = (RadialSector)path.Tag;
            if (i == activeIndex && sector.IsEnabled)
            {
                path.Fill = _glassHover;
                path.Stroke = _accent;
                path.StrokeThickness = 2;
                HubText.Text = _contextual || sector.HasAssignment ? sector.Label : AllowEditing ? "Add action" : "Unassigned";
                HubIconBlock.Text = _contextual || sector.HasAssignment ? sector.IconGlyph : "\uE710";
            }
            else
            {
                path.Fill = _glassFill;
                path.Stroke = _edge;
                path.StrokeThickness = 1;
            }
        }
        if (activeIndex == -1)
        {
            HubText.Text = _defaultHubText;
            HubIconBlock.Text = _defaultHubIcon;
        }
    }

    public void SelectFirst()
    {
        _hoveredIndex = -1;
        MoveSelection(1);
    }

    public void MoveSelection(int direction)
    {
        if (_sectorPaths.Count == 0) return;
        int index = _hoveredIndex < 0 && direction < 0 ? 0 : _hoveredIndex;
        for (int attempt = 0; attempt < _sectorPaths.Count; attempt++)
        {
            index = (index + direction + _sectorPaths.Count) % _sectorPaths.Count;
            if (_sectorPaths[index].Tag is not RadialSector { IsEnabled: true }) continue;
            UpdateHover(index);
            _hoveredIndex = index;
            return;
        }
    }

    public void SelectHighlighted()
    {
        if (_hoveredIndex >= 0 && _hoveredIndex < _sectorPaths.Count &&
            _sectorPaths[_hoveredIndex].Tag is RadialSector { IsEnabled: true } sector)
            SectorSelected?.Invoke(this, sector);
    }

    public bool SelectAtPointer()
    {
        var index = Hit(Mouse.GetPosition(this));
        if (index < 0 || _sectorPaths[index].Tag is not RadialSector { IsEnabled: true } sector ||
            (!_contextual && !sector.HasAssignment)) return false;
        SectorSelected?.Invoke(this, sector);
        return true;
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var index = Hit(e.GetPosition(this));
        if (index >= 0 && _sectorPaths[index].Tag is RadialSector { IsEnabled: true } sector)
        {
            if (!_contextual && !sector.HasAssignment && EmptySectorClicked != null)
            {
                if (AllowEditing) EmptySectorClicked.Invoke(this, sector);
            }
            else SectorSelected?.Invoke(this, sector);
        }
    }
}
