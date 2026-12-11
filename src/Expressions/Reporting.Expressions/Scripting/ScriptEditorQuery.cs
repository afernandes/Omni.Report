namespace Reporting.Expressions.Scripting;

/// <summary>Read-only editor requests supported by a script provider.</summary>
public enum ScriptEditorQuery {
    /// <summary>Information about the symbol under the cursor.</summary>
    Hover,
    /// <summary>Suggested insertions at the cursor.</summary>
    Completion,
    /// <summary>Locations declaring the symbol.</summary>
    Definition,
    /// <summary>Symbols declared in the document.</summary>
    Symbols,
    /// <summary>Latest published diagnostics.</summary>
    Diagnostics,
}
