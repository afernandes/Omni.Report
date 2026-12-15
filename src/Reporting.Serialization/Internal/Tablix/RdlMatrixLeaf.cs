using System.Xml.Linq;

namespace Reporting.Serialization.Internal;

internal readonly record struct RdlMatrixLeaf(bool Detail, bool Total, XElement? Branch, string? Title);
