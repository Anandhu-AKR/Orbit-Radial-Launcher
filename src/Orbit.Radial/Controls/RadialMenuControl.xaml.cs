using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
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
    private readonly List<(ScaleTransform PathScale, TransformGroup PathTransform, Transform RingRotation, ScaleTransform LabelScale, StackPanel LabelPanel, double BaseStroke)> _sectorVisuals = new();
    private static readonly System.Windows.Media.Effects.DropShadowEffect HoverPopShadow = CreateHoverShadow();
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
    private const double InnerRingBoundary = 121;
    private const double OuterRingStart = 129;
    private const double OuterRingEnd = 191;
    private const double OuterSectorSweep = 45;
    private const int PrecisionScrollPauseMs = 450;
    private int? _lastWheelTimestamp;
    private bool _precisionScroll;
    private bool _precisionStepTaken;
    private bool _keyboardSelection;
    private readonly DialRing _innerRing = new();
    private readonly DialRing _outerRing = new();
    private readonly ScaleTransform _morphScale = new(1, 1, Center.X, Center.Y);
    private double? _arcProgress;
    private bool _renderingHooked;
    private long _lastFrameTicks;
    private TimeSpan _lastRenderingTime = TimeSpan.MinValue;

    private sealed class DialRing
    {
        public RotateTransform Rotation { get; } = new(0, Center.X, Center.Y);
        public Transform CounterRotation { get; }
        public WheelNotches Wheel { get; } = new();
        public double CurrentAngle { get; set; }
        public double TargetAngle { get; set; }
        public double Velocity { get; set; }
        public bool IsRotating { get; set; }
        public bool KeyboardInitiated { get; set; }

        public DialRing()
        {
            var mirror = new ScaleTransform(-1, 1, Center.X, Center.Y);
            mirror.Freeze();
            CounterRotation = new TransformGroup { Children = new TransformCollection { mirror, Rotation, mirror } };
        }
    }

    public event EventHandler<RadialSector>? SectorSelected;
    public event EventHandler? CenterHubClicked;
    public event EventHandler? CenterDragStarted;
    public event EventHandler? CenterDragCancelled;
    public event EventHandler<RadialSector?>? SectorHovered;
    public Orbit.Core.Models.RadialPresentationMode PresentationMode { get; private set; } = Orbit.Core.Models.RadialPresentationMode.StandardActionRing;

    public void SetPresentationMode(Orbit.Core.Models.RadialPresentationMode mode) => PresentationMode = mode;

    public void SetArcProgress(double? normalized0To1)
    {
        _arcProgress = normalized0To1 is { } v ? Math.Clamp(v, 0, 1) : null;
        if (PresentationMode == RadialPresentationMode.ArcController && _menu != null)
            RenderMenu();
    }

    private void PlayMorphTransition(FrameworkElement target)
    {
        if (!IsLoaded || !IsVisible || !SystemParameters.ClientAreaAnimation) return;
        target.RenderTransform = _morphScale;
        var dur = TimeSpan.FromMilliseconds(140);
        var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        var scaleAnim = new System.Windows.Media.Animation.DoubleAnimation(0.94, 1.0, dur) { EasingFunction = ease };
        var fadeAnim = new System.Windows.Media.Animation.DoubleAnimation(0.45, 1.0, dur) { EasingFunction = ease };
        _morphScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnim);
        _morphScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnim);
        target.BeginAnimation(OpacityProperty, fadeAnim);
    }
    public event EventHandler<RadialSector>? SectorEditRequested;
    public event EventHandler<RadialSector>? EmptySectorClicked;
    public Func<RadialSector, int, bool>? AdjustSector { get; set; }
    public Func<RadialSector, ImageSource?>? ResolveIcon { get; set; }
    public bool AllowEditing { get; set; } = true;
    public bool WheelRotationEnabled { get; set; }
    public bool AnimateRotation { get; set; } = true;
    public bool CenterDragMenuEnabled { get; set; }
    public bool IsLevelDialActive => LevelLayer.Visibility == Visibility.Visible;
    internal bool IsRotating => _innerRing.IsRotating || _outerRing.IsRotating;

    private bool _centerPressActive;
    private bool _centerDragging;
    private Point _centerDragStart;
    private double _levelPercent;
    private double _levelStep = 5;
    private Action<double>? _onLevelChanged;
    private Action? _onLevelExit;
    private Action? _onLevelMute;
    private readonly WheelNotches _levelWheel = new();
    private readonly List<(Path Block, Brush ActiveBrush)> _levelBlocks = new();
    private static readonly Brush LevelDimBrush = CreateFrozenBrush(Color.FromArgb(145, 38, 51, 68));
    private static readonly Brush LevelMutedBrush = CreateFrozenBrush(Color.FromRgb(100, 116, 139));
    private const int LevelBlockCount = 20;

    public RadialMenuControl()
    {
        InitializeComponent();
        _typeface = (FontFamily)Resources["DialTypeface"];
        CenterHub.MouseLeftButtonDown += OnCenterHubDown;
        CenterHub.MouseMove += OnCenterHubMove;
        CenterHub.MouseLeftButtonUp += OnCenterHubUp;
        LevelLayer.MouseLeftButtonDown += OnLevelLayerDown;
        LevelLayer.MouseMove += OnLevelLayerMove;
        LevelLayer.MouseLeftButtonUp += OnLevelLayerUp;
        LevelLayer.MouseWheel += OnLevelLayerWheel;
        LevelLayer.MouseRightButtonUp += (_, e) => { if (IsLevelDialActive) { e.Handled = true; _onLevelMute?.Invoke(); } };
        BuildLevelBlocks();
        AddHandler(Mouse.MouseMoveEvent, new MouseEventHandler(OnMouseMove), handledEventsToo: true);
        MouseEnter += OnMouseMove;
        MouseLeave += OnMouseLeave;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        PreviewMouseDown += FreezeRotationAtPointer;
        MouseRightButtonUp += (_, e) =>
        {
            if (!AllowEditing || IsLevelDialActive) return;
            var index = Hit(e.GetPosition(this));
            if (index < 0 || _menu == null || index >= _menu.SectorCount) return;
            e.Handled = true;
            SectorEditRequested?.Invoke(this, (RadialSector)_sectorPaths[index].Tag);
        };
        MouseWheel += OnMouseWheel;
        Unloaded += (_, _) => DetachRendering();
        ApplyGlass(_glass, "");
    }

    private static Brush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static System.Windows.Media.Effects.DropShadowEffect CreateHoverShadow()
    {
        var shadow = new System.Windows.Media.Effects.DropShadowEffect
        {
            BlurRadius = 16,
            ShadowDepth = 3,
            Opacity = 0.5,
            Color = Colors.Black
        };
        shadow.Freeze();
        return shadow;
    }

    private void BuildLevelBlocks()
    {
        LevelBlocksCanvas.Children.Clear();
        _levelBlocks.Clear();
        const double startAngle = 225.0;
        const double totalSweep = 270.0;
        double slotSweep = totalSweep / LevelBlockCount;
        const double gap = 2.6;

        for (int i = 0; i < LevelBlockCount; i++)
        {
            double s = startAngle + i * slotSweep + gap / 2;
            double e = startAngle + (i + 1) * slotSweep - gap / 2;
            var geom = RadialGeometry.CreateSectorGeometry(Center, 84, 118, s, e, rounded: true);
            geom.Freeze();
            var t = i / (double)(LevelBlockCount - 1);
            var activeBrush = CreateFrozenBrush(InterpolateLevelColor(t));
            var path = new Path
            {
                Data = geom,
                Fill = LevelDimBrush
            };
            LevelBlocksCanvas.Children.Add(path);
            _levelBlocks.Add((path, activeBrush));
        }
    }

    private static Color InterpolateLevelColor(double t)
    {
        // Smooth Green -> Yellow/Amber -> Orange -> Red progression
        Color c0, c1;
        double local;
        if (t < 0.45)
        {
            c0 = Color.FromRgb(34, 197, 94);   // #22C55E Green
            c1 = Color.FromRgb(234, 179, 8);   // #EAB308 Yellow
            local = t / 0.45;
        }
        else if (t < 0.75)
        {
            c0 = Color.FromRgb(234, 179, 8);   // #EAB308 Yellow
            c1 = Color.FromRgb(249, 115, 22);  // #F97316 Orange
            local = (t - 0.45) / 0.30;
        }
        else
        {
            c0 = Color.FromRgb(249, 115, 22);  // #F97316 Orange
            c1 = Color.FromRgb(239, 68, 68);   // #EF4444 Red
            local = (t - 0.75) / 0.25;
        }
        byte Lerp(byte a, byte b) => (byte)Math.Round(a + (b - a) * Math.Clamp(local, 0, 1));
        return Color.FromRgb(Lerp(c0.R, c1.R), Lerp(c0.G, c1.G), Lerp(c0.B, c1.B));
    }

    public void ShowLevelDial(string title, string badge, double percent, bool isBrightness, double step,
        Action<double> onChanged, Action? onExit, Action? onMute = null, string? centerText = null)
    {
        StopRotation();
        _hoveredIndex = -1;
        _onLevelChanged = onChanged;
        _onLevelExit = onExit;
        _onLevelMute = onMute;
        _levelStep = Math.Clamp(step, 1, 25);
        _levelWheel.Reset();

        SectorsCanvas.Visibility = Visibility.Collapsed;
        LevelLayer.Visibility = Visibility.Visible;
        DialSurface.Width = DialSurface.Height = 272;
        DialSurface.Visibility = Visibility.Visible;
        if (!SystemParameters.HighContrast)
        {
            DialShadow.Width = DialShadow.Height = 290;
            DialShadow.Opacity = Math.Clamp(_glass.Shadow, 0, 65) / 100d;
        }

        HubLogo.Visibility = Visibility.Collapsed;
        HubLevelText.Visibility = Visibility.Visible;
        SetContextInfo(title, badge, "Drag or scroll ring · Click center or Esc to go back");
        UpdateLevelDialReading(percent, muted: false, centerText: centerText);
        PlayMorphTransition(LevelLayer);
    }

    public void UpdateLevelDialReading(double percent, bool muted = false, string? centerText = null)
    {
        _levelPercent = Math.Clamp(percent, 0, 100);
        HubLevelText.Text = centerText ?? (muted ? "Muted" : $"{Math.Round(_levelPercent)}%");
        HubLevelText.FontSize = centerText != null ? 16 : (muted ? 17 : 25);

        if (PresentationMode == RadialPresentationMode.CarouselDial)
        {
            int marker = Math.Clamp((int)Math.Round((_levelPercent / 100.0) * (LevelBlockCount - 1)), 0, LevelBlockCount - 1);
            for (int i = 0; i < _levelBlocks.Count; i++)
            {
                var (block, _) = _levelBlocks[i];
                block.Fill = Math.Abs(i - marker) <= 1 ? _accent : LevelDimBrush;
            }
            return;
        }

        bool useAccentInstrument = PresentationMode == RadialPresentationMode.PrecisionDial && centerText != null;
        int litCount = _levelPercent <= 0 ? 0 : (int)Math.Ceiling(_levelPercent / (100.0 / LevelBlockCount));
        for (int i = 0; i < _levelBlocks.Count; i++)
        {
            var (block, activeBrush) = _levelBlocks[i];
            var litBrush = muted ? LevelMutedBrush : (useAccentInstrument ? _accent : activeBrush);
            block.Fill = i < litCount ? litBrush : LevelDimBrush;
        }
    }

    public void HideLevelDial(bool invokeExit = false)
    {
        if (!IsLevelDialActive) return;
        LevelLayer.Visibility = Visibility.Collapsed;
        SectorsCanvas.Visibility = Visibility.Visible;
        HubLevelText.Visibility = Visibility.Collapsed;
        HubLogo.Visibility = Visibility.Visible;
        if (LevelLayer.IsMouseCaptured) LevelLayer.ReleaseMouseCapture();
        if (invokeExit) _onLevelExit?.Invoke();
    }

    private void OnCenterHubDown(object sender, MouseButtonEventArgs e)
    {
        if (IsLevelDialActive)
        {
            e.Handled = true;
            return;
        }
        if (!CenterDragMenuEnabled) return;
        _centerPressActive = true;
        _centerDragging = false;
        _centerDragStart = e.GetPosition(this);
        CenterHub.CaptureMouse();
    }

    private void OnCenterHubMove(object sender, MouseEventArgs e)
    {
        if (!_centerPressActive || !CenterHub.IsMouseCaptured) return;
        var pos = e.GetPosition(this);
        if (!_centerDragging && (pos - _centerDragStart).Length >= 10)
        {
            _centerDragging = true;
            CenterDragStarted?.Invoke(this, EventArgs.Empty);
        }
        if (_centerDragging)
            UpdatePointerHighlight(pos);
    }

    private void OnCenterHubUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (IsLevelDialActive)
        {
            HideLevelDial(invokeExit: true);
            return;
        }

        bool wasDragging = _centerDragging;
        _centerPressActive = false;
        _centerDragging = false;
        if (CenterHub.IsMouseCaptured) CenterHub.ReleaseMouseCapture();

        if (wasDragging)
        {
            var index = Hit(e.GetPosition(this));
            if (index >= 0 && _sectorPaths[index].Tag is RadialSector { IsEnabled: true } sector)
                SectorSelected?.Invoke(this, sector);
            else
                CenterDragCancelled?.Invoke(this, EventArgs.Empty);
            return;
        }

        CenterHubClicked?.Invoke(this, EventArgs.Empty);
    }

    private void OnLevelLayerDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        LevelLayer.CaptureMouse();
        ApplyLevelAngle(e.GetPosition(LevelLayer));
    }

    private void OnLevelLayerMove(object sender, MouseEventArgs e)
    {
        if (LevelLayer.IsMouseCaptured && e.LeftButton == MouseButtonState.Pressed)
            ApplyLevelAngle(e.GetPosition(LevelLayer));
    }

    private void OnLevelLayerUp(object sender, MouseButtonEventArgs e)
    {
        if (LevelLayer.IsMouseCaptured) LevelLayer.ReleaseMouseCapture();
    }

    private void OnLevelLayerWheel(object sender, MouseWheelEventArgs e)
    {
        e.Handled = true;
        var steps = _levelWheel.Add(e.Delta);
        if (steps == 0) return;
        var next = Math.Clamp(Math.Round(_levelPercent + steps * _levelStep), 0, 100);
        UpdateLevelDialReading(next);
        _onLevelChanged?.Invoke(next);
    }

    private void ApplyLevelAngle(Point point)
    {
        var angle = (Math.Atan2(point.Y - Center.Y, point.X - Center.X) * 180 / Math.PI + 585) % 360;
        var next = Math.Round(angle <= 270 ? angle / 2.7 : angle < 315 ? 100 : 0);
        UpdateLevelDialReading(next);
        _onLevelChanged?.Invoke(next);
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
        var hubBg = Material(top, bottom, Math.Min(1, opacity + .04), Math.Min(1, opacity + .12));
        if (SystemParameters.HighContrast)
        {
            _glassFill = _labelBacking = SystemColors.WindowBrush;
            _glassHover = SystemColors.HighlightBrush;
            _ink = _accent = _edge = SystemColors.WindowTextBrush;
            hubBg = SystemColors.WindowBrush;
        }
        FreezeBrush(_glassFill);
        FreezeBrush(_glassHover);
        FreezeBrush(_edge);
        FreezeBrush(_labelBacking);
        FreezeBrush(_ink);
        FreezeBrush(_accent);
        FreezeBrush(hubBg);
        CenterHub.Background = hubBg;
        CenterHub.BorderBrush = _edge;
        HubText.Foreground = ContextBadge.Foreground = _ink;
        RenderMenu();
    }

    private static void FreezeBrush(Brush brush)
    {
        if (brush.CanFreeze && !brush.IsFrozen) brush.Freeze();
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
        HideLevelDial(invokeExit: false);
        _menu = menu;
        _outerSectors = outerSectors ?? [];
        _contextual = contextual;
        _innerRing.Wheel.Reset();
        _outerRing.Wheel.Reset();
        SetRotation(_innerRing, 0);
        SetRotation(_outerRing, 0);
        _hoveredIndex = -1;
        _keyboardSelection = false;
        HubText.Text = _defaultHubText;
        RenderMenu();
        PlayMorphTransition(SectorsCanvas);
    }

    private void RenderMenu()
    {
        SectorsCanvas.Children.Clear();
        _sectorPaths.Clear();
        _sectorVisuals.Clear();
        DialShadow.Opacity = 0;
        DialSurface.Visibility = Visibility.Collapsed;

        if (_menu == null || _menu.Sectors.Count == 0) return;

        double innerR = _menu.InnerRadius;
        bool hasOuterRing = _outerSectors.Count != 0;
        bool isNavPad = PresentationMode == RadialPresentationMode.NavigationPad;
        bool isDualLayer = PresentationMode == RadialPresentationMode.DualLayerRing && hasOuterRing;
        bool isArc = PresentationMode == RadialPresentationMode.ArcController;

        double innerBound = isDualLayer ? 115 : (hasOuterRing ? InnerRingBoundary : _menu.OuterRadius);
        double outerStart = isDualLayer ? 127 : OuterRingStart;
        double outerEnd = isDualLayer ? 192 : OuterRingEnd;
        if (isNavPad && !hasOuterRing) innerBound = Math.Min(178, _menu.OuterRadius + 14);
        if (isArc && !hasOuterRing) innerBound = Math.Min(156, _menu.OuterRadius);

        var outerRadius = hasOuterRing ? outerEnd : (isArc ? 186 : innerBound);
        // A layered WPF window passes input through pixels with zero alpha.
        // Keep wheel events on the dial while a gap rotates beneath the pointer.
        DialSurface.Width = DialSurface.Height = 2 * outerRadius;
        DialSurface.Visibility = Visibility.Visible;
        var hub = Math.Max(1, Math.Min(innerR * 2 - 4, Math.Clamp(_glass.HubSize, 64, 96)));
        CenterHub.Width = CenterHub.Height = hub;
        CenterHub.CornerRadius = new CornerRadius(hub / 2);
        bool hasBadge = ContextBadge.Visibility == Visibility.Visible;
        HubText.MaxWidth = Math.Max(0, hub - (hasBadge ? 24 : 14));
        HubText.FontSize = hasBadge ? 11.5 : 13;
        HubLogo.Width = HubLogo.Height = hasBadge ? Math.Min(34, hub * 0.36) : Math.Min(44, hub * 0.47);

        double sweep = 360.0 / _menu.SectorCount;
        double startOffset = isNavPad ? -sweep / 2.0 : 0.0;
        for (int i = 0; i < _menu.SectorCount; i++)
        {
            var sector = _menu.Sectors.FirstOrDefault(s => s.Index == i) ?? new RadialSector { Index = i };
            double sAngle = startOffset + i * sweep;
            RenderSector(sector, innerR, innerBound, sAngle, sAngle + sweep);
        }

        foreach (var sector in _outerSectors)
        {
            double start = sector.Index * OuterSectorSweep - OuterSectorSweep / 2;
            RenderSector(sector, outerStart, outerEnd, start, start + OuterSectorSweep, outer: true);
        }

        if (isArc)
            RenderArcTrack(hasOuterRing ? outerEnd + 4 : 174);

        if (!SystemParameters.HighContrast)
        {
            DialShadow.Width = DialShadow.Height =
                Math.Min(400, 2 * outerRadius + 18);
            DialShadow.Opacity = Math.Clamp(_glass.Shadow, 0, 65) / 100d;
        }
    }

    private void RenderArcTrack(double radius)
    {
        if (_arcProgress is { } pct)
        {
            var trackGeom = RadialGeometry.CreateSectorGeometry(Center, radius - 5, radius, -135, 135, rounded: true);
            trackGeom.Freeze();
            SectorsCanvas.Children.Add(new Path
            {
                Data = trackGeom,
                Fill = new SolidColorBrush(Color.FromArgb(70, 148, 163, 184)),
                IsHitTestVisible = false
            });

            if (pct > 0.005)
            {
                var activeGeom = RadialGeometry.CreateSectorGeometry(Center, radius - 5, radius, -135, -135 + 270 * pct, rounded: true);
                activeGeom.Freeze();
                SectorsCanvas.Children.Add(new Path
                {
                    Data = activeGeom,
                    Fill = _accent,
                    IsHitTestVisible = false
                });
            }
        }
        else
        {
            // Relative playback mode: intentional West/East directional seek arcs (no fake scrubber)
            var leftSeek = RadialGeometry.CreateSectorGeometry(Center, radius - 4, radius, -115, -65, rounded: true);
            var rightSeek = RadialGeometry.CreateSectorGeometry(Center, radius - 4, radius, 65, 115, rounded: true);
            leftSeek.Freeze();
            rightSeek.Freeze();
            var seekBrush = CreateFrozenBrush(Color.FromArgb(135, 148, 163, 184));
            SectorsCanvas.Children.Add(new Path { Data = leftSeek, Fill = seekBrush, IsHitTestVisible = false });
            SectorsCanvas.Children.Add(new Path { Data = rightSeek, Fill = seekBrush, IsHitTestVisible = false });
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

        var sectorCenter = RadialGeometry.GetSectorCenter(center, innerR, outerR, startAngle, endAngle);
        var pathScale = new ScaleTransform(1, 1, sectorCenter.X, sectorCenter.Y);
        var pathTransform = new TransformGroup();
        pathTransform.Children.Add(pathScale);
        pathTransform.Children.Add(ring.Rotation);

        bool isDualInner = PresentationMode == RadialPresentationMode.DualLayerRing && !outer && _outerSectors.Count > 0;
        double baseStroke = isDualInner ? 0.85 : 1;
        var path = new Path
        {
            Data = geom,
            Fill = _glassFill,
            Stroke = _edge,
            StrokeThickness = baseStroke,
            Opacity = isDualInner ? 0.90 : 1.0,
            StrokeLineJoin = PenLineJoin.Round,
            RenderTransform = ring.Rotation,
            CacheMode = new BitmapCache(),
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

        var tickAngle = startAngle * Math.PI / 180;
        var tickInner = innerR + 2;
        var tickOuter = innerR + 7;
        SectorsCanvas.Children.Add(new Line
        {
            X1 = center.X + tickInner * Math.Sin(tickAngle),
            Y1 = center.Y - tickInner * Math.Cos(tickAngle),
            X2 = center.X + tickOuter * Math.Sin(tickAngle),
            Y2 = center.Y - tickOuter * Math.Cos(tickAngle),
            Stroke = _edge,
            StrokeThickness = 1.25,
            Opacity = 0.7,
            IsHitTestVisible = false,
            RenderTransform = ring.Rotation
        });
        var rimInner = outerR - 7;
        var rimOuter = outerR - 2;
        SectorsCanvas.Children.Add(new Line
        {
            X1 = center.X + rimInner * Math.Sin(tickAngle),
            Y1 = center.Y - rimInner * Math.Cos(tickAngle),
            X2 = center.X + rimOuter * Math.Sin(tickAngle),
            Y2 = center.Y - rimOuter * Math.Cos(tickAngle),
            Stroke = _edge,
            StrokeThickness = 1.25,
            Opacity = 0.65,
            IsHitTestVisible = false,
            RenderTransform = ring.Rotation
        });

        // Icon and label
        bool compactInner = !outer && _outerSectors.Count > 0 && (endAngle - startAngle) <= 75;
        if (compactInner)
            labelWidth = Math.Min(labelWidth, 64);
        if (outer)
            labelWidth = Math.Min(labelWidth, Width - innerR - outerR - 6);
        var labelPanel = new StackPanel
        {
            Width = labelWidth,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsHitTestVisible = false,
            CacheMode = new BitmapCache()
        };

        bool assigned = _contextual || sector.HasAssignment;
        labelPanel.Opacity = assigned && sector.IsEnabled || SystemParameters.HighContrast ? 1 : 0.76;
        var iconSize = Math.Clamp(_glass.IconSize, 14, 27);
        if (compactInner)
            iconSize = Math.Min(iconSize, 18);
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
            FontSize = compactInner ? 10.5 : labelWidth >= 68 ? 12 : 11,
            FontWeight = FontWeights.SemiBold,
            FontFamily = _typeface,
            Foreground = _ink,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center,
            MaxWidth = labelWidth - 9
        };
        TextOptions.SetTextFormattingMode(textBlock, TextFormattingMode.Ideal);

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

        var layoutOrigin = new Point(sectorCenter.X - labelWidth / 2,
            sectorCenter.Y - (_glass.ShowLabels ? iconSize / 2d + 9 : iconSize / 2d));
        var anchorInLabel = sectorCenter - layoutOrigin;
        var labelScale = new ScaleTransform(1, 1, anchorInLabel.X, anchorInLabel.Y);
        Canvas.SetLeft(labelPanel, layoutOrigin.X);
        Canvas.SetTop(labelPanel, layoutOrigin.Y);
        labelPanel.RenderTransform = new TransformGroup
        {
            // The two rotations share one angle. They cancel out on the text and
            // icons while moving the label's anchor along the dial.
            Children = new TransformCollection
            {
                labelScale,
                FrozenTranslation((Vector)Center - anchorInLabel),
                ring.CounterRotation,
                FrozenTranslation(sectorCenter - Center),
                ring.Rotation,
                FrozenTranslation(new Vector(-layoutOrigin.X, -layoutOrigin.Y))
            }
        };
        Panel.SetZIndex(labelPanel, 1);
        SectorsCanvas.Children.Add(labelPanel);
        _sectorVisuals.Add((pathScale, pathTransform, ring.Rotation, labelScale, labelPanel, baseStroke));
    }

    private static TranslateTransform FrozenTranslation(Vector offset)
    {
        var translation = new TranslateTransform(offset.X, offset.Y);
        translation.Freeze();
        return translation;
    }

    private static Brush GetSectorBrush(string? color)
    {
        if (color is not { Length: 7 or 9 } || color[0] != '#' || !color.Skip(1).All(Uri.IsHexDigit))
            return Brushes.SlateGray;
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (IsLevelDialActive || IsRotating) return;
        _keyboardSelection = false;
        UpdatePointerHighlight(e.GetPosition(this));
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (IsLevelDialActive || !WheelRotationEnabled) return;
        e.Handled = RotateWheel(e.GetPosition(this), e.Delta, e.Timestamp,
            Keyboard.Modifiers == System.Windows.Input.ModifierKeys.Shift);
    }

    internal bool RotateWheel(Point point, int delta, int timestamp, bool adjustVolume = false)
    {
        if (_menu is not { SectorCount: > 0 } menu) return false;
        if (_lastWheelTimestamp is not int previous || unchecked((uint)(timestamp - previous)) >= PrecisionScrollPauseMs)
        {
            _precisionScroll = _precisionStepTaken = false;
            _innerRing.Wheel.Reset();
            _outerRing.Wheel.Reset();
        }
        _lastWheelTimestamp = timestamp;
        // WPF exposes no wheel device identity. Fractional deltas identify an active
        // precision scroll; trailing full-notch events in the same burst are momentum.
        bool isFractional = delta % WheelNotches.DeltaPerNotch != 0;
        _precisionScroll |= isFractional;
        var adjustmentIndex = adjustVolume ? Hit(point) : -1;
        if (adjustmentIndex >= 0 && AdjustSector?.Invoke((RadialSector)_sectorPaths[adjustmentIndex].Tag, delta) == true)
        {
            _innerRing.Wheel.Reset();
            _outerRing.Wheel.Reset();
            StopRotation();
            return true;
        }

        var radius = (point - Center).Length;
        var hasOuterRing = _outerSectors.Count > 0;
        DialRing? ring = radius >= OuterRingStart && radius <= OuterRingEnd && hasOuterRing
            ? _outerRing
            : radius >= menu.InnerRadius && radius <= (hasOuterRing ? InnerRingBoundary : menu.OuterRadius)
                ? _innerRing : null;
        if (ring == null) return false;
        OtherRing(ring).Wheel.Reset();
        if (_precisionScroll && _precisionStepTaken && !isFractional) return true;
        var steps = ring.Wheel.Add(delta);
        if (steps == 0) return true;

        _precisionStepTaken = true;
        RequestTurn(ring, -Math.Sign(steps), keyboard: false, precision: isFractional);
        return true;
    }

    public void RotateWithKeyboard(int direction, bool outer)
    {
        if (_menu is not { SectorCount: > 0 } || _sectorPaths.Count == 0 ||
            outer && _outerSectors.Count == 0) return;
        RequestTurn(outer ? _outerRing : _innerRing, direction, keyboard: true);
    }

    private DialRing OtherRing(DialRing ring) => ring == _outerRing ? _innerRing : _outerRing;

    private void RequestTurn(DialRing ring, int direction, bool keyboard, bool precision = false)
    {
        var sweep = ring == _outerRing ? OuterSectorSweep : 360d / _menu!.SectorCount;
        StopRotation(OtherRing(ring));

        _keyboardSelection = keyboard;
        ring.KeyboardInitiated = keyboard;
        if (keyboard)
        {
            HighlightOnRing(ring, direction);
        }
        else
        {
            UpdateHover(-1);
            _hoveredIndex = -1;
        }

        if (!ring.IsRotating)
        {
            ring.CurrentAngle = ring.Rotation.Angle;
            ring.TargetAngle = ring.CurrentAngle;
            ring.Velocity = 0;
        }

        var nextTarget = ring.TargetAngle + direction * sweep;
        var maxLead = (precision ? 1.5 : 3.0) * sweep;
        ring.TargetAngle = Math.Clamp(nextTarget, ring.CurrentAngle - maxLead, ring.CurrentAngle + maxLead);
        // Snap target to a valid sector multiple from CurrentAngle's start if clamped on precision
        if (precision && Math.Abs(nextTarget - ring.CurrentAngle) > maxLead)
            ring.TargetAngle = Math.Round(ring.TargetAngle / sweep) * sweep;
        if (!AnimateRotation || !SystemParameters.ClientAreaAnimation)
        {
            SetRotation(ring, ring.TargetAngle);
            if (!keyboard) RefreshPointerHighlight();
            return;
        }

        ring.IsRotating = true;
        EnsureRenderingHooked();
    }

    private void HighlightOnRing(DialRing ring, int direction)
    {
        var innerCount = _menu!.SectorCount;
        var start = ring == _outerRing ? innerCount : 0;
        var count = ring == _outerRing ? _sectorPaths.Count - innerCount : innerCount;
        MoveHighlight(direction, start, count);
    }

    private void EnsureRenderingHooked()
    {
        if (_renderingHooked) return;
        _renderingHooked = true;
        _lastFrameTicks = Stopwatch.GetTimestamp();
        _lastRenderingTime = TimeSpan.MinValue;
        CompositionTarget.Rendering += OnCompositionTargetRendering;
    }

    private void DetachRendering()
    {
        if (!_renderingHooked) return;
        _renderingHooked = false;
        CompositionTarget.Rendering -= OnCompositionTargetRendering;
    }

    private void OnCompositionTargetRendering(object? sender, EventArgs e)
    {
        double rawDt;
        if (e is RenderingEventArgs args)
        {
            if (args.RenderingTime == _lastRenderingTime) return;
            rawDt = _lastRenderingTime == TimeSpan.MinValue
                ? 1.0 / 60.0
                : (args.RenderingTime - _lastRenderingTime).TotalSeconds;
            _lastRenderingTime = args.RenderingTime;
        }
        else
        {
            var now = Stopwatch.GetTimestamp();
            rawDt = (double)(now - _lastFrameTicks) / Stopwatch.Frequency;
            _lastFrameTicks = now;
        }

        var dt = Math.Clamp(rawDt, 0.001, 0.05);

        // Critically damped spring: C2-continuous position/velocity with zero overshoot.
        var omega = Math.Clamp(7.2 * (135.0 / Math.Clamp(_glass.AnimationMs, 80, 260)), 5.5, 11.0);
        StepRing(_innerRing, dt, omega);
        StepRing(_outerRing, dt, omega);

        if (!IsRotating) DetachRendering();
    }

    private void StepRing(DialRing ring, double dt, double omega)
    {
        if (!ring.IsRotating) return;

        const double maxAngularVelocity = 165.0;
        var displacement = ring.CurrentAngle - ring.TargetAngle;
        var clampedVelocity = Math.Clamp(ring.Velocity, -maxAngularVelocity, maxAngularVelocity);
        var c = clampedVelocity + omega * displacement;
        var decay = Math.Exp(-omega * dt);
        var nextDisplacement = (displacement + c * dt) * decay;
        var nextVelocity = Math.Clamp((clampedVelocity - c * omega * dt) * decay, -maxAngularVelocity, maxAngularVelocity);

        if (Math.Abs(nextDisplacement) < 0.15 && Math.Abs(nextVelocity) < 1.0)
        {
            var settled = ring.TargetAngle;
            var keyboard = ring.KeyboardInitiated;
            ring.Wheel.Reset();
            SetRotation(ring, settled);
            if (!keyboard) RefreshPointerHighlight();
            return;
        }

        ring.CurrentAngle = ring.TargetAngle + nextDisplacement;
        ring.Velocity = nextVelocity;
        ring.Rotation.Angle = ring.CurrentAngle;
    }

    private void FreezeRotationAtPointer(object sender, MouseButtonEventArgs e)
    {
        if (IsRotating && e.ChangedButton is MouseButton.Left or MouseButton.Right && Hit(e.GetPosition(this)) >= 0)
        {
            StopRotation();
            _keyboardSelection = false;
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
        ring.IsRotating = false;
        ring.Velocity = 0;
        var normalized = angle % 360;
        ring.CurrentAngle = normalized;
        ring.TargetAngle = normalized;
        ring.Rotation.Angle = normalized;
        if (!IsRotating) DetachRendering();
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
            SectorHovered?.Invoke(this, idx >= 0 && idx < _sectorPaths.Count ? _sectorPaths[idx].Tag as RadialSector : null);
        }
    }

    internal int Hit(Point point)
    {
        if (IsLevelDialActive) return -1;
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
        if (_keyboardSelection) return;
        UpdateHover(-1);
        _hoveredIndex = -1;
        SectorHovered?.Invoke(this, null);
    }

    private void UpdateHover(int activeIndex)
    {
        bool animate = IsLoaded && IsVisible && SystemParameters.ClientAreaAnimation;
        for (int i = 0; i < _sectorPaths.Count; i++)
        {
            var path = _sectorPaths[i];
            var sector = (RadialSector)path.Tag;
            bool hasVisual = i < _sectorVisuals.Count;
            if (i == activeIndex && sector.IsEnabled)
            {
                path.Fill = _glassHover;
                path.Stroke = _accent;
                path.StrokeThickness = 2.2;
                if (!SystemParameters.HighContrast) path.Effect = HoverPopShadow;
                Panel.SetZIndex(path, 10);
                if (hasVisual)
                {
                    var (pScale, pTransform, _, lScale, lbl, _) = _sectorVisuals[i];
                    path.RenderTransform = pTransform;
                    Panel.SetZIndex(lbl, 11);
                    SetHoverScale(pScale, lScale, 1.055, animate, 110);
                }
                HubText.Text = _contextual || sector.HasAssignment ? sector.Label : AllowEditing ? "Add action" : "Unassigned";
            }
            else
            {
                path.Fill = _glassFill;
                path.Stroke = _edge;
                path.StrokeThickness = hasVisual ? _sectorVisuals[i].BaseStroke : 1;
                path.Effect = null;
                Panel.SetZIndex(path, 0);
                if (hasVisual)
                {
                    var (pScale, _, ringRot, lScale, lbl, _) = _sectorVisuals[i];
                    path.RenderTransform = ringRot;
                    Panel.SetZIndex(lbl, 1);
                    SetHoverScale(pScale, lScale, 1.0, animate, 90);
                }
            }
        }
        if (activeIndex == -1)
            HubText.Text = _defaultHubText;
    }

    private static void SetHoverScale(ScaleTransform pathScale, ScaleTransform labelScale, double target, bool animate, int ms)
    {
        if (!animate)
        {
            pathScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            pathScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            labelScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            labelScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            pathScale.ScaleX = pathScale.ScaleY = target;
            labelScale.ScaleX = labelScale.ScaleY = target;
            return;
        }
        var dur = TimeSpan.FromMilliseconds(ms);
        var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        var anim = new System.Windows.Media.Animation.DoubleAnimation(target, dur) { EasingFunction = ease };
        pathScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        pathScale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
        labelScale.BeginAnimation(ScaleTransform.ScaleXProperty, anim);
        labelScale.BeginAnimation(ScaleTransform.ScaleYProperty, anim);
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
        _keyboardSelection = true;
        MoveHighlight(direction, 0, _sectorPaths.Count);
    }

    private void MoveHighlight(int direction, int start, int count)
    {
        int index = _hoveredIndex - start;
        if (index < 0 || index >= count) index = direction < 0 ? 0 : -1;
        for (int attempt = 0; attempt < count; attempt++)
        {
            index = (index + direction + count) % count;
            if (_sectorPaths[start + index].Tag is not RadialSector { IsEnabled: true }) continue;
            UpdateHover(start + index);
            _hoveredIndex = start + index;
            return;
        }
        UpdateHover(-1);
        _hoveredIndex = -1;
    }

    public void SelectHighlighted()
    {
        var wasRotating = IsRotating;
        StopRotation();
        if (wasRotating && !_keyboardSelection) RefreshPointerHighlight();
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
        if (IsLevelDialActive) return;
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
