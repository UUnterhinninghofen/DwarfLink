namespace DwarfLink.Model;

/// <summary>The result of following a type chain.</summary>
/// <param name="Type">The type behind typedefs and qualifiers.</param>
/// <param name="IsConst">Whether <c>const</c> was among the qualifiers.</param>
internal readonly record struct ResolvedType(ModelType Type, bool IsConst);
