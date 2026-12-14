namespace Cirreum.Runtime.Console.Tests;

using Cirreum.Runtime.Console.Tests.Domain;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

// Builds and runs a console application in-process, capturing what it writes.
internal static class ConsoleApp {

	public const string Collection = "ConsoleApp";

	public static DomainApplication Build(Action<DomainApplicationBuilder>? configure = null) {
		ResetStartup();
		var builder = DomainApplication.CreateBuilder([]);
		configure?.Invoke(builder);
		return builder.Build<Greet>();
	}

	public static async Task<(int ExitCode, string Output, string Error)> RunAsync(
		Action<DomainApplication> map,
		string[] args,
		Action<DomainApplicationBuilder>? configure = null) {
		await using var app = Build(configure);
		var output = new StringWriter();
		var error = new StringWriter();
		app.Output = output;
		app.Error = error;
		map(app);
		var exitCode = await app.RunAsync(args);
		return (exitCode, output.ToString(), error.ToString());
	}

	// The startup pipeline runs once per process; each test application needs its own run.
	private static void ResetStartup() {
		typeof(ServiceProviderExtensions)
			.GetField("_initializer", BindingFlags.NonPublic | BindingFlags.Static)!
			.SetValue(null, null);
	}

}