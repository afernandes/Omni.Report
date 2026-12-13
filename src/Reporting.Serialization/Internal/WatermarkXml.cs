using System.Xml.Linq;
using Reporting.Paper;
using Reporting.Styling;

namespace Reporting.Serialization.Internal;

internal static class WatermarkXml
{
    public static XElement Write(PageWatermark mark)
    {
        var element = new XElement("Watermark", new XAttribute("Enabled", mark.Enabled), new XAttribute("Area", mark.Area));
        if (mark.Text is { } text)
        {
            element.Add(new XElement("Text", Appearance(text),
                new XAttribute("Rotation", text.Rotation), new XAttribute("Color", text.Color.ToDefinition()),
                new XAttribute("Family", text.Font.Family), new XAttribute("Size", text.Font.Size),
                new XAttribute("Style", text.Font.Style), text.Value));
        }
        if (mark.Image is { } image)
        {
            element.Add(new XElement("Image", Appearance(image),
                new XAttribute("Mode", image.Mode), new XAttribute("Scale", image.Scale),
                image.HorizontalAlignment is { } h ? new XAttribute("HorizontalAlignment", h) : null,
                image.VerticalAlignment is { } v ? new XAttribute("VerticalAlignment", v) : null,
                Convert.ToBase64String(image.Data.ToArray())));
        }
        return element;
    }

    private static XAttribute[] Appearance(WatermarkPart part) =>
        [new("Enabled", part.Enabled), new("Layer", part.Layer), new("Opacity", part.Opacity), new("Angle", part.Angle)];

    public static PageWatermark? Read(XElement? element)
    {
        if (element is null) return null;
        return new PageWatermark
        {
            Enabled = (bool?)element.Attribute("Enabled") ?? true,
            Area = ReadEnum(element, "Area", WatermarkArea.Page),
            Text = element.Element("Text") is { } t ? new WatermarkText(t.Value)
            {
                Enabled = (bool?)t.Attribute("Enabled") ?? true,
                Layer = ReadEnum(t, "Layer", WatermarkLayer.Background),
                Opacity = (double?)t.Attribute("Opacity") ?? 0.25,
                Angle = (double?)t.Attribute("Angle") ?? 0,
                Rotation = ReadEnum(t, "Rotation", WatermarkRotation.ForwardDiagonal),
                Color = Color.FromHex((string?)t.Attribute("Color") ?? Color.Gray.ToHex()),
                Font = new Font((string?)t.Attribute("Family") ?? "Arial", (double?)t.Attribute("Size") ?? 48,
                    ReadEnum(t, "Style", FontStyle.Bold))
            } : null,
            Image = element.Element("Image") is { } i ? new WatermarkImage(Convert.FromBase64String(i.Value))
            {
                Enabled = (bool?)i.Attribute("Enabled") ?? true,
                Layer = ReadEnum(i, "Layer", WatermarkLayer.Background),
                Opacity = (double?)i.Attribute("Opacity") ?? 0.25,
                Angle = (double?)i.Attribute("Angle") ?? 0,
                Mode = ReadEnum(i, "Mode", WatermarkImageMode.Zoom),
                Scale = (double?)i.Attribute("Scale") ?? 1,
                HorizontalAlignment = (string?)i.Attribute("HorizontalAlignment") is { } h ? Enum.Parse<HorizontalAlignment>(h) : null,
                VerticalAlignment = (string?)i.Attribute("VerticalAlignment") is { } v ? Enum.Parse<VerticalAlignment>(v) : null
            } : null
        };
    }

    private static T ReadEnum<T>(XElement element, string name, T fallback) where T : struct, Enum
        => (string?)element.Attribute(name) is { } value ? Enum.Parse<T>(value) : fallback;
}
