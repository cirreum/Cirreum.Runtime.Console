namespace Cirreum.Runtime;

/// <summary>
/// The process exit codes a console application returns.
/// </summary>
public static class ConsoleExitCodes {

	/// <summary>
	/// The work completed.
	/// </summary>
	public const int Success = 0;

	/// <summary>
	/// The work failed: a failed result or an unhandled exception.
	/// </summary>
	public const int Failure = 1;

	/// <summary>
	/// The input was rejected: the command line could not be parsed, or the command failed
	/// validation.
	/// </summary>
	public const int InvalidInput = 2;

}