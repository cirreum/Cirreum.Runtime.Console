namespace Cirreum.Runtime.Commands;

using System.Text.RegularExpressions;

/// <summary>
/// Derives option names from member names: <c>BatchSize</c> becomes <c>--batch-size</c>.
/// </summary>
internal static partial class OptionNames {

	[GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
	private static partial Regex WordBoundary();

	public static string For(string memberName) =>
		"--" + WordBoundary().Replace(memberName, "-").ToLowerInvariant();

}