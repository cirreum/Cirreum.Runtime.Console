namespace Cirreum.Runtime.Console.Tests.Probes;

using System.ComponentModel;

public sealed record ParameterProbe(
	[property: Description("The file to read")] string FilePath,
	int BatchSize = 100,
	bool DryRun = false,
	ProbeMode Mode = ProbeMode.Thorough,
	string? Note = null,
	Guid Id = default,
	DateOnly? Since = null,
	IReadOnlyList<string>? Tags = null);