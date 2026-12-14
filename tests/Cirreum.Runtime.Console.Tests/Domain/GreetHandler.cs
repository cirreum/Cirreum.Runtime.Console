namespace Cirreum.Runtime.Console.Tests.Domain;

using Cirreum.Conductor;

public sealed class GreetHandler : IOperationHandler<Greet, string> {
	public Task<Result<string>> HandleAsync(Greet operation, CancellationToken cancellationToken = default) =>
		Task.FromResult(Result.From(string.Join(' ', Enumerable.Repeat($"hi {operation.Name}", operation.Times))));
}