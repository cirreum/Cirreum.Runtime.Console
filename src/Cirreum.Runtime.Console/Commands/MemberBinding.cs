namespace Cirreum.Runtime.Commands;

using System.Reflection;

/// <summary>
/// The option bound to one constructor parameter or property of an operation.
/// </summary>
internal sealed class MemberBinding(
	OptionBinding option,
	OptionShape shape,
	PropertyInfo? property,
	Func<object?>? fallback
) {

	public OptionBinding Option { get; } = option;

	/// <summary>
	/// The property to set, or <see langword="null"/> for a constructor parameter.
	/// </summary>
	public PropertyInfo? Property { get; } = property;

	/// <summary>
	/// Reads the member value from the command line. Returns <see langword="false"/> when the
	/// option was not given and the member has no fallback.
	/// </summary>
	public bool TryGetValue(System.CommandLine.ParseResult parseResult, out object? value) {
		if (this.Option.TryRead(parseResult, out var optionValue)) {
			value = shape.ToMemberValue(optionValue);
			return true;
		}
		if (fallback is not null) {
			value = fallback();
			return true;
		}
		value = null;
		return false;
	}

}