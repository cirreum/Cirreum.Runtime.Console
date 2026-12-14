namespace Cirreum.Runtime.Console.Tests.Domain;

using Cirreum.Conductor;

public sealed class TouchHandler : IOperationHandler<Touch> {

	public static int Calls;

	public Task<Result> HandleAsync(Touch operation, CancellationToken cancellationToken = default) {
		Interlocked.Increment(ref Calls);
		if (operation.Throw) {
			throw new InvalidOperationException("thrown");
		}
		return Task.FromResult(operation.Fail
			? Result.Fail(new InvalidOperationException("boom"))
			: Result.Success);
	}

}