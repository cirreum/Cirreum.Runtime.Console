namespace Cirreum.Runtime.Commands;

using System.CommandLine;
using System.Reflection;

/// <summary>
/// A typed command-line option and the means to read its parsed value.
/// </summary>
internal sealed class OptionBinding {

	private readonly Func<ParseResult, object?> _read;

	private OptionBinding(Option option, Func<ParseResult, object?> read) {
		this.Option = option;
		this._read = read;
	}

	public Option Option { get; }

	public static OptionBinding Create(Type optionType, string name, string? description, bool required, bool multiple) {
		var create = typeof(OptionBinding)
			.GetMethod(nameof(CreateCore), BindingFlags.NonPublic | BindingFlags.Static)!
			.MakeGenericMethod(optionType);
		return (OptionBinding)create.Invoke(null, [name, description, required, multiple])!;
	}

	private static OptionBinding CreateCore<T>(string name, string? description, bool required, bool multiple) {
		var option = new Option<T>(name) {
			Description = description,
			Required = required,
			AllowMultipleArgumentsPerToken = multiple
		};
		return new OptionBinding(option, parseResult => parseResult.GetValue(option));
	}

	/// <summary>
	/// Reads the value given on the command line. Returns <see langword="false"/> when the
	/// option was not given.
	/// </summary>
	public bool TryRead(ParseResult parseResult, out object? value) {
		if (parseResult.GetResult(this.Option) is not { Implicit: false }) {
			value = null;
			return false;
		}
		value = this._read(parseResult);
		return true;
	}

}