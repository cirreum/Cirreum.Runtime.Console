namespace Cirreum.Runtime.Console.Tests;

using Cirreum.Conductor;
using Cirreum.Invocation;
using Cirreum.Runtime.Console.Tests.Domain;
using Cirreum.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

[Collection(ConsoleApp.Collection)]
public class RunModeTests {

	private sealed class Beacon : IHostedService {
		public bool Started { get; private set; }
		public bool Stopped { get; private set; }
		public Task StartAsync(CancellationToken cancellationToken) {
			this.Started = true;
			return Task.CompletedTask;
		}
		public Task StopAsync(CancellationToken cancellationToken) {
			this.Stopped = true;
			return Task.CompletedTask;
		}
	}

	[Fact]
	public async Task TheRuntimeType_IsConsole() {
		await using var app = ConsoleApp.Build();

		app.Services.GetRequiredService<IDomainEnvironment>().RuntimeType.Should().Be(DomainRuntimeType.Console);
	}

	// Run once
	// -------------------------------------------------------------

	[Fact]
	public async Task RunOnce_RunsTheWorkInsideAHostInvocation_AndReturnsItsExitCode() {
		await using var app = ConsoleApp.Build();
		IUserState? user = null;
		string? greeting = null;

		var exitCode = await app.RunAsync(async (invocation, cancellationToken) => {
			invocation.AuthenticatedScheme.Should().Be(HostInvocationDefaults.Scheme);
			user = await invocation.Services.GetRequiredService<IUserStateAccessor>().GetUserState();
			var result = await invocation.Services.GetRequiredService<IDispatcher>()
				.DispatchAsync(new Greet("Ada"), cancellationToken);
			greeting = result.GetValue() as string;
			return 7;
		});

		exitCode.Should().Be(7);
		user!.SubjectKind.Should().Be(SubjectKind.Machine);
		greeting.Should().Be("hi Ada");
	}

	[Fact]
	public async Task RunOnce_StartsAndStopsHostedServices() {
		var beacon = new Beacon();
		await using var app = ConsoleApp.Build(builder => builder.Services.AddHostedService(_ => beacon));
		var startedDuringWork = false;

		await app.RunAsync((_, _) => {
			startedDuringWork = beacon.Started;
			return Task.FromResult(0);
		});

		startedDuringWork.Should().BeTrue();
		beacon.Stopped.Should().BeTrue();
	}

	[Fact]
	public async Task RunOnce_WorkThatThrows_ExitsOne_AndStopsTheHost() {
		var beacon = new Beacon();
		await using var app = ConsoleApp.Build(builder => builder.Services.AddHostedService(_ => beacon));

		var exitCode = await app.RunAsync((_, _) => throw new InvalidOperationException("boom"));

		exitCode.Should().Be(ConsoleExitCodes.Failure);
		beacon.Stopped.Should().BeTrue();
	}

	[Fact]
	public async Task RunOnce_LeavesNoInvocationCurrent() {
		await using var app = ConsoleApp.Build();

		await app.RunAsync((_, _) => Task.FromResult(0));

		app.Services.GetRequiredService<IInvocationContextAccessor>().Current.Should().BeNull();
	}

	// Run until stopped
	// -------------------------------------------------------------

	[Fact]
	public async Task RunUntilStopped_RunsHostedServices_UntilTheTokenIsCancelled() {
		var beacon = new Beacon();
		await using var app = ConsoleApp.Build(builder => builder.Services.AddHostedService(_ => beacon));
		using var stop = new CancellationTokenSource();
		var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
		var started = new TaskCompletionSource();
		lifetime.ApplicationStarted.Register(() => started.TrySetResult());

		var run = app.RunAsync(stop.Token);
		await started.Task.WaitAsync(TimeSpan.FromSeconds(30));
		beacon.Started.Should().BeTrue();
		run.IsCompleted.Should().BeFalse();

		await stop.CancelAsync();
		await run.WaitAsync(TimeSpan.FromSeconds(30));
		beacon.Stopped.Should().BeTrue();
	}

}