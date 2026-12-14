namespace Cirreum.Runtime.Console.Tests.Domain;

using Cirreum.Conductor;

public sealed record Touch(bool Fail = false, bool Throw = false) : IOperation;