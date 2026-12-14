namespace Cirreum.Runtime.Commands;

/// <summary>
/// One mapped command: its verb, how its operation is bound and dispatched, and how its result
/// is reported.
/// </summary>
internal sealed class CommandRegistration {

	public CommandRegistration(
		string name,
		string? description,
		OperationBinder binder,
		Func<IDispatcher, object, CancellationToken, Task<IResult>> dispatch,
		Func<object, string>? report) {
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		this.Name = name;
		this.Description = description;
		this.Binder = binder;
		this.Dispatch = dispatch;
		this.Report = report;
	}

	public string Name { get; }

	public string? Description { get; }

	public OperationBinder Binder { get; }

	public Func<IDispatcher, object, CancellationToken, Task<IResult>> Dispatch { get; }

	public Func<object, string>? Report { get; }

	public IReadOnlyList<string>? Roles { get; set; }

}