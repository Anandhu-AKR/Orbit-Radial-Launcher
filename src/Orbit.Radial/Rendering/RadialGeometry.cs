using System.Windows;
using System.Windows.Media;

namespace Orbit.Radial.Rendering;

public static class RadialGeometry
{
    public static PathGeometry CreateSectorGeometry(
        Point center,
        double innerRadius,
        double outerRadius,
        double startAngleDegrees,
        double endAngleDegrees,
        bool rounded = false)
    {
        var geometry = new PathGeometry();
        var figure = new PathFigure { IsClosed = true };

        double startRad = (startAngleDegrees - 90) * Math.PI / 180.0;
        double endRad = (endAngleDegrees - 90) * Math.PI / 180.0;

        var outerP1 = new Point(center.X + outerRadius * Math.Cos(startRad), center.Y + outerRadius * Math.Sin(startRad));
        var outerP2 = new Point(center.X + outerRadius * Math.Cos(endRad), center.Y + outerRadius * Math.Sin(endRad));
        var innerP1 = new Point(center.X + innerRadius * Math.Cos(startRad), center.Y + innerRadius * Math.Sin(startRad));
        var innerP2 = new Point(center.X + innerRadius * Math.Cos(endRad), center.Y + innerRadius * Math.Sin(endRad));

        bool isLargeArc = Math.Abs(endAngleDegrees - startAngleDegrees) > 180.0;

        double inset = rounded ? Math.Clamp((outerRadius - innerRadius) / 6, 0, 5) : 0;
        double outerTrim = inset / outerRadius;
        double innerTrim = inset / innerRadius;
        Point At(double radius, double angle) => new(center.X + radius * Math.Cos(angle), center.Y + radius * Math.Sin(angle));
        figure.StartPoint = At(innerRadius + inset, startRad);
        figure.Segments.Add(new LineSegment(At(outerRadius - inset, startRad), true));
        if (inset > 0) figure.Segments.Add(new QuadraticBezierSegment(outerP1, At(outerRadius, startRad + outerTrim), true));
        figure.Segments.Add(new ArcSegment(At(outerRadius, endRad - outerTrim), new Size(outerRadius, outerRadius), 0, isLargeArc, SweepDirection.Clockwise, true));
        if (inset > 0) figure.Segments.Add(new QuadraticBezierSegment(outerP2, At(outerRadius - inset, endRad), true));
        figure.Segments.Add(new LineSegment(At(innerRadius + inset, endRad), true));
        if (inset > 0) figure.Segments.Add(new QuadraticBezierSegment(innerP2, At(innerRadius, endRad - innerTrim), true));
        figure.Segments.Add(new ArcSegment(At(innerRadius, startRad + innerTrim), new Size(innerRadius, innerRadius), 0, isLargeArc, SweepDirection.Counterclockwise, true));
        if (inset > 0) figure.Segments.Add(new QuadraticBezierSegment(innerP1, figure.StartPoint, true));

        geometry.Figures.Add(figure);
        return geometry;
    }

    public static Point GetSectorCenter(
        Point center,
        double innerRadius,
        double outerRadius,
        double startAngleDegrees,
        double endAngleDegrees)
    {
        double midAngle = (startAngleDegrees + endAngleDegrees) / 2.0;
        double midRadius = (innerRadius + outerRadius) / 2.0;
        double rad = (midAngle - 90) * Math.PI / 180.0;
        return new Point(center.X + midRadius * Math.Cos(rad), center.Y + midRadius * Math.Sin(rad));
    }

    public static int GetSectorIndexAtPoint(Point point, Point center, double innerRadius, double outerRadius, int sectorCount)
    {
        double dx = point.X - center.X;
        double dy = point.Y - center.Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);

        if (dist < innerRadius || dist > outerRadius) return -1;

        // Angle clockwise from top (12 o'clock)
        double angleRad = Math.Atan2(dy, dx) + Math.PI / 2.0;
        if (angleRad < 0) angleRad += 2.0 * Math.PI;

        double angleDeg = angleRad * 180.0 / Math.PI;
        double sectorAngle = 360.0 / sectorCount;

        int index = (int)(angleDeg / sectorAngle);
        return index >= 0 && index < sectorCount ? index : -1;
    }
}
