namespace Cirreum.Runtime.Console.Tests.Domain;

using Cirreum.Conductor;
using FluentValidation;

public sealed record Greet(string Name, int Times = 1) : IOperation<string>;

public sealed class GreetValidator : AbstractValidator<Greet> {
	public GreetValidator() {
		this.RuleFor(g => g.Times).InclusiveBetween(1, 3);
	}
}