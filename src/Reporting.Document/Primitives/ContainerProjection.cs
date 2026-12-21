using Reporting.Common;
using Reporting.Geometry;
using Reporting.Layout.Primitives.Paths;
using Reporting.Rendering;

namespace Reporting.Layout.Primitives;

/// <summary>Flattens a local drawing into the physical coordinate system used for playback.</summary>
public static class ContainerProjection
{
    /// <summary>Transforms geometry and clips while retaining source identity and navigation.</summary>
    public static LayoutPrimitive Project(this LayoutPrimitive source, ContainerTransform frame)
    {
        var bounds = frame.Project(source.Bounds);
        LayoutPrimitive result = source switch
        {
            DrawTextPrimitive text when text.TableCell is null => text with
            {
                Style = text.Style with { Angle = (text.Style.Angle + frame.Angle) % 360 }
            },
            DrawImagePrimitive image => image with { Angle = (image.Angle + frame.Angle) % 360 },
            DrawLinePrimitive line => line with { From = frame.Project(line.From), To = frame.Project(line.To) },
            DrawRectanglePrimitive rect => rect with { Fill = rect.Fill.Rotate(frame.Angle) },
            DrawEllipsePrimitive ellipse => ellipse with { Fill = ellipse.Fill.Rotate(frame.Angle) },
            DrawPolygonPrimitive polygon => polygon with
            {
                Points = new EquatableArray<Point>(polygon.Points.Select(frame.Project)),
                Fill = polygon.Fill.Rotate(frame.Angle)
            },
            DrawPathPrimitive path => path with
            {
                Commands = new EquatableArray<PathCommand>(path.Commands.Select(command => Project(command, frame))),
                Fill = path.Fill.Rotate(frame.Angle)
            },
            _ => throw new NotSupportedException($"Cannot project {source.GetType().Name} into a container.")
        };
        return result with
        {
            Bounds = bounds,
            ClipBounds = source.ClipBounds is { } clip ? frame.Project(clip) : null,
            AdditionalClips = source.AdditionalClips.Count == 0 ? default :
                new EquatableArray<CanvasClip>(source.AdditionalClips.Select(c => c with { Bounds = frame.Project(c.Bounds) }))
        };
    }

    private static PathCommand Project(PathCommand command, ContainerTransform frame) => command switch
    {
        MovePathCommand move => new MovePathCommand(frame.Project(move.End)),
        LinePathCommand line => new LinePathCommand(frame.Project(line.End)),
        QuadraticPathCommand curve => new QuadraticPathCommand(frame.Project(curve.Control), frame.Project(curve.End)),
        CubicPathCommand curve => new CubicPathCommand(frame.Project(curve.FirstControl),
            frame.Project(curve.SecondControl), frame.Project(curve.End)),
        ArcPathCommand arc => new ArcPathCommand(frame.Project(arc.Bounds),
            arc.StartAngleDegrees + frame.Angle, arc.SweepDegrees),
        ClosePathCommand => command,
        _ => throw new NotSupportedException($"Cannot project {command.GetType().Name}.")
    };
}
