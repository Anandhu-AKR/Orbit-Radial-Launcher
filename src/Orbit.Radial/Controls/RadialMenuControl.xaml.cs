using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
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
    private const double OuterSectorSweep = 45;
    private const int ScrollPauseMilliseconds = 450;
    private int? _lastWheelTimestamp;
    private bool _wheelStepTaken;
    private readonly DialRing _innerRing = new(InnerAngleProperty);
    private readonly DialRing _outerRing = new(OuterAngleProperty);

    private static readonly DependencyProperty InnerAngleProperty = DependencyProperty.Register(
        "InnerAngle", typeof(double), typeof(RadialMenuControl),
        new PropertyMetadata(0d, (owner, e) =>
        {
            var dial = (RadialMenuControl)owner;
            dial.UpdateRotation(dial._innerRing, (double)e.NewValue);
        }));

    private static readonly DependencyProperty OuterAngleProperty = DependencyProperty.Register(
        "OuterAngle", typeof(double), typeof(RadialMenuControl),
        new PropertyMetadata(0d, (owner, e) =>
        {
            var dial = (RadialMenuControl)owner;
            dial.UpdateRotation(dial._outerRing, (double)e.NewValue);
        }));

    private sealed class DialRing(DependencyProperty angleProperty)
    {
        public DependencyProperty AngleProperty { get; } = angleProperty;
        public RotateTransform Rotation { get; } = new(0, Center.X, Center.Y);
        public List<(Point Origin, TranslateTransform Translation)> Labels { get; } = [];
        public WheelNotches Wheel { get; } = new();
        public int Version { get; set; }
        public bool IsRotating { get; set; }
    }

    public event EventHandler<RadialSector>? SectorSelected;
    public event EventHandler? CenterHubClicked;
    public event EventHandler<RadialSector>? SectorEditRequested;
    public event EventHandler<RadialSector>? EmptySectorClicked;
    public Func<RadialSector, int, bool>? AdjustSector { get; set; }
    public Func<RadialSector, ImageSource?>? ResolveIcon { get; set; }
    public bool AllowEditing { get; set; } = true;
    public bool WheelRotationEnabled { get; set; }
    public bool AnimateRotation { get; set; } = true;
    internal bool IsRotating => _innerRing.IsRotating || _outerRing.IsRotating;

    public RadialMenuControl()
    {
        InitializeComponent();
        _typeface = (FontFamily)Resources["DialTypeface"];
        CenterHub.MouseLeftButtonUp += (_, e) => { e.Handled = true; CenterHubClicked?.Invoke(this, EventArgs.Empty); };
        AddHandler(Mouse.MouseMoveEvent, new MouseEventHandler(OnMouseMove), handledEventsToo: true);
        MouseEnter += OnMouseMove;
        MouseLeave += OnMouseLeave;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        PreviewMouseDown += FreezeRotationAtPointer;
        MouseRightButtonUp += (_, e) =>
        {
            if (!AllowEditing) return;
            var index = Hit(e.GetPosition(this));
            if (index < 0 || _menu == null || index >= _menu.SectorCount) return;
            e.Handled = true;
            SectorEditRequested?.Invoke(this, (RadialSector)_sectorPaths[index].Tag);
        };
        MouseWheel += OnMouseWheel;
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
        RenderMenu();
    }

    private static Brush Material(Color top, Color bottom, double topOpacity, double bottomOpacity)
    {
        top.A = (byte)Math.Round(255 * topOpacity);
        bottom.A = (byte)Math.Round(255 * bottomOpacity);
        return new LinearGradientBrush(top, bottom, 115);
    }

    public void SetContextInfo(string title, string badge = "", string? hubHint = null)
    {
        _defaultHubText = title;
        CenterHub.ToolTip = hubHint;
        CenterHub.Cursor = hubHint == null ? Cursors.Arrow : Cursors.Hand;
        HubText.Text = _defaultHubText;
        ContextBadge.Text = badge;
        ContextBadge.Visibility = string.IsNullOrEmpty(badge) ? Visibility.Collapsed : Visibility.Visible;
    }

    public void SetMenu(RadialMenu? menu, bool contextual = false, IReadOnlyList<RadialSector>? outerSectors = null)
    {
        _menu = menu;
        _outerSectors = outerSectors ?? [];
        _contextual = contextual;
        _innerRing.Wheel.Reset();
        _outerRing.Wheel.Reset();
        SetRotation(_innerRing, 0);
        SetRotation(_outerRing, 0);
        _hoveredIndex = -1;
        HubText.Text = _defaultHubText;
        RenderMenu();
    }

    private void RenderMenu()
    {
        SectorsCanvas.Children.Clear();
        _sectorPaths.Clear();
        _innerRing.Labels.Clear();
        _outerRing.Labels.Clear();
        DialShadow.Opacity = 0;
        DialSurface.Visibility = Visibility.Collapsed;

        if (_menu == null || _menu.Sectors.Count == 0) return;

        double innerR = _menu.InnerRadius;
        bool hasOuterRing = _outerSectors.Count != 0;
        var outerRadius = hasOuterRing ? 191 : _menu.OuterRadius;
        // A layered WPF window passes input through pixels with zero alpha.
        // Keep wheel events on the dial while a gap rotates beneath the pointer.
        DialSurface.Width = DialSurface.Height = 2 * outerRadius;
        DialSurface.Visibility = Visibility.Visible;
        var hub = Math.Max(1, Math.Min(innerR * 2 - 4, Math.Clamp(_glass.HubSize, 64, 96)));
        CenterHub.Width = CenterHub.Height = hub;
        CenterHub.CornerRadius = new CornerRadius(hub / 2);
        HubText.MaxWidth = Math.Max(0, hub - 14);
        HubLogo.Width = HubLogo.Height = Math.Min(44, hub * 0.47);
        for (int i = 0; i < _menu.SectorCount; i++)
        {
            var sector = _menu.Sectors.FirstOrDefault(s => s.Index == i) ?? new RadialSector { Index = i };
            var sweep = 360.0 / _menu.SectorCount;
            RenderSector(sector, innerR, hasOuterRing ? 121 : _menu.OuterRadius, i * sweep, (i + 1) * sweep);
        }

        foreach (var sector in _outerSectors)
        {
            double start = sector.Index * OuterSectorSweep - OuterSectorSweep / 2;
            RenderSector(sector, 129, 191, start, start + OuterSectorSweep, outer: true);
        }

        if (!SystemParameters.HighContrast)
        {
            DialShadow.Width = DialShadow.Height =
                Math.Min(400, 2 * outerRadius + 18);
            DialShadow.Opacity = Math.Clamp(_glass.Shadow, 0, 65) / 100d;
        }
    }

    private void RenderSector(RadialSector sector, double innerR, double outerR, double startAngle, double endAngle, bool outer = false)
    {
        var center = Center;
        var ring = outer ? _outerRing : _innerRing;
        var labelWidth = Math.Clamp((innerR + outerR) * Math.Sin((endAngle - startAngle) * Math.PI / 360) - 8, 36, 94);

        var geom = RadialGeometry.CreateSectorGeometry(center, innerR + 1, outerR - 1,
            startAngle + _gap / 2, endAngle - _gap / 2, rounded: true);
        geom.Freeze();

        var path = new Path
        {
            Data = geom,
            Fill = _glassFill,
            Stroke = _edge,
            StrokeThickness = 1,
            StrokeLineJoin = PenLineJoin.Round,
            RenderTransform = ring.Rotation,
            Tag = sector
        };
        if ((sector.IsEnabled && (sector.HasAssignment || _contextual || AllowEditing)) || (_contextual && AllowEditing && !sector.HasAssignment))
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
            labelWidth = Math.Min(labelWidth, Width - innerR - outerR - 6);
        var offset = ring.Rotation.Transform(sectorCenter) - sectorCenter;
        var translation = new TranslateTransform(offset.X, offset.Y);
        ring.Labels.Add((sectorCenter, translation));
        var labelPanel = new StackPanel
        {
            Width = labelWidth,
            RenderTransform = translation,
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
        if (!IsRotating) UpdatePointerHighlight(e.GetPosition(this));
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!WheelRotationEnabled) return;
        e.Handled = RotateWheel(e.GetPosition(this), e.Delta, e.Timestamp,
            Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Shift);
    }

    internal bool RotateWheel(Point point, int delta, int timestamp, bool adjustVolume = false)
    {
        if (_menu is not { SectorCount: > 0 } menu) return false;
        // WPF delivers both mouse and touchpad scrolling as wheel deltas. A touchpad's
        // momentum can keep sending those deltas after the user's fingers leave the pad.
        if (_lastWheelTimestamp is not int previous || unchecked((uint)(timestamp - previous)) >= ScrollPauseMilliseconds)
        {
            _wheelStepTaken = false;
            _innerRing.Wheel.Reset();
            _outerRing.Wheel.Reset();
        }
        _lastWheelTimestamp = timestamp;

        if (!adjustVolume && (_wheelStepTaken || IsRotating))
        {
            _wheelStepTaken = true;
            return true;
        }

        var index = Hit(point);
        if (index < 0) return false;
        if (adjustVolume && AdjustSector?.Invoke((RadialSector)_sectorPaths[index].Tag, delta) == true)
        {
            _innerRing.Wheel.Reset();
            _outerRing.Wheel.Reset();
            StopRotation();
            return true;
        }

        bool isOuter = index >= menu.SectorCount;
        var ring = isOuter ? _outerRing : _innerRing;
        var otherRing = isOuter ? _innerRing : _outerRing;
        otherRing.Wheel.Reset();

        if (_wheelStepTaken || IsRotating) return true;
        var steps = ring.Wheel.Add(delta);
        if (steps == 0) return true;

        _wheelStepTaken = true;
        var sweep = isOuter ? OuterSectorSweep : 360d / menu.SectorCount;
        var direction = Math.Sign(steps);
        if (!AnimateRotation || !SystemParameters.ClientAreaAnimation)
        {
            SetRotation(ring, ring.Rotation.Angle - direction * sweep);
            RefreshPointerHighlight();
            return true;
        }

        AnimateRotationStep(ring, direction, sweep);
        return true;
    }

    private void AnimateRotationStep(DialRing ring, int direction, double sweep)
    {
        UpdateHover(-1);
        _hoveredIndex = -1;
        ring.IsRotating = true;
        var version = ++ring.Version;
        var current = ring.Rotation.Angle;
        var finish = current - direction * sweep;
        var milliseconds = Math.Clamp(1000 + _glass.AnimationMs + sweep * 2.4, 1150, 1500);
        var animation = new DoubleAnimation(current, finish, TimeSpan.FromMilliseconds(milliseconds))
        {
            AccelerationRatio = 0.25,
            DecelerationRatio = 0.35
        };
        animation.Completed += (_, _) =>
        {
            if (version != ring.Version) return;
            SetRotation(ring, finish);
            RefreshPointerHighlight();
        };
        BeginAnimation(ring.AngleProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }

    private void FreezeRotationAtPointer(object sender, MouseButtonEventArgs e)
    {
        if (IsRotating && e.ChangedButton is MouseButton.Left or MouseButton.Right && Hit(e.GetPosition(this)) >= 0)
        {
            StopRotation();
            UpdatePointerHighlight(e.GetPosition(this));
        }
    }

    private void StopRotation()
    {
        StopRotation(_innerRing);
        StopRotation(_outerRing);
    }

    private void StopRotation(DialRing ring)
    {
        if (ring.IsRotating) SetRotation(ring, ring.Rotation.Angle);
    }

    private void SetRotation(DialRing ring, double angle)
    {
        ring.Version++;
        ring.IsRotating = false;
        SetValue(ring.AngleProperty, angle % 360);
        BeginAnimation(ring.AngleProperty, null);
    }

    private void UpdateRotation(DialRing ring, double angle)
    {
        ring.Rotation.Angle = angle;
        var transform = ring.Rotation.Value;
        foreach (var (origin, translation) in ring.Labels)
        {
            var offset = transform.Transform(origin) - origin;
            translation.X = offset.X;
            translation.Y = offset.Y;
        }
    }

    private void RefreshPointerHighlight()
    {
        if (IsVisible && _sectorPaths.Count > 0)
            UpdatePointerHighlight(Mouse.GetPosition(this));
    }

    private void UpdatePointerHighlight(Point point)
    {
        int idx = Hit(point);
        if (idx >= 0 && _sectorPaths[idx].Tag is not RadialSector { IsEnabled: true })
            idx = -1;

        if (idx != _hoveredIndex)
        {
            UpdateHover(idx);
            _hoveredIndex = idx;
        }
    }

    internal int Hit(Point point)
    {
        var innerCount = Math.Clamp(_menu?.SectorCount ?? 0, 0, _sectorPaths.Count);
        var innerHit = HitRing(point, _innerRing, 0, innerCount);
        return innerHit >= 0 ? innerHit : HitRing(point, _outerRing, innerCount, _sectorPaths.Count - innerCount);
    }

    private int HitRing(Point point, DialRing ring, int start, int count)
    {
        if (count == 0) return -1;
        var inverse = ring.Rotation.Value;
        inverse.Invert();
        var originalPoint = inverse.Transform(point);
        return _sectorPaths.FindIndex(start, count, path => path.Data.FillContains(originalPoint));
    }

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        _innerRing.Wheel.Reset();
        _outerRing.Wheel.Reset();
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
            }
            else
            {
                path.Fill = _glassFill;
                path.Stroke = _edge;
                path.StrokeThickness = 1;
            }
        }
        if (activeIndex == -1)
            HubText.Text = _defaultHubText;
    }

    public void SelectFirst()
    {
        StopRotation();
        _hoveredIndex = -1;
        MoveSelection(1);
    }

    public void MoveSelection(int direction)
    {
        if (_sectorPaths.Count == 0) return;
        StopRotation();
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
        var wasRotating = IsRotating;
        StopRotation();
        if (wasRotating) RefreshPointerHighlight();
        if (_hoveredIndex >= 0 && _hoveredIndex < _sectorPaths.Count &&
            _sectorPaths[_hoveredIndex].Tag is RadialSector { IsEnabled: true } sector)
            SectorSelected?.Invoke(this, sector);
    }

    public bool SelectAtPointer()
    {
        StopRotation();
        var index = Hit(Mouse.GetPosition(this));
        if (index < 0 || _sectorPaths[index].Tag is not RadialSector { IsEnabled: true } sector ||
            (!_contextual && !sector.HasAssignment)) return false;
        SectorSelected?.Invoke(this, sector);
        return true;
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var index = Hit(e.GetPosition(this));
        if (index >= 0 && _sectorPaths[index].Tag is RadialSector sector)
        {
            if (!sector.HasAssignment && EmptySectorClicked != null)
            {
                if (AllowEditing && (sector.IsEnabled || _contextual)) EmptySectorClicked.Invoke(this, sector);
            }
            else if (sector.IsEnabled) SectorSelected?.Invoke(this, sector);
        }
    }
}
