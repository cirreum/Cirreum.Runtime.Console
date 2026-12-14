namespace Cirreum.Runtime.Commands;

using FluentValidation;
using System.Text.Json;

/// <summary>
/// Writes the outcome of a command and maps it to an exit code.
/// </summary>
internal static class ResultWriter {

	public static int Write(IResult result, Func<object, string>? report, TextWriter output, TextWriter error) {

		if (result.IsSuccess) {
			if (result.GetValue() is { } value and not Unit) {
				output.WriteLine(report is not null
					? report(value)
					: JsonSerializer.Serialize(value, value.GetType(), JsonSerializerOptions.Web));
			}
			return ConsoleExitCodes.Success;
		}

		if (result.Error is ValidationException validation) {
			error.WriteLine("error: validation failed");
			foreach (var failure in validation.Errors) {
				error.WriteLine(string.IsNullOrEmpty(failure.PropertyName)
					? $"  {failure.ErrorMessage}"
					: $"  {failure.PropertyName}: {failure.ErrorMessage}");
			}
			if (!validation.Errors.Any()) {
				error.WriteLine($"  {validation.Message}");
			}
			return ConsoleExitCodes.InvalidInput;
		}

		error.WriteLine($"error: {result.Error?.Message}");
		return ConsoleExitCodes.Failure;

	}

}