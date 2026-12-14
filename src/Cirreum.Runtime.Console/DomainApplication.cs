namespace Cirreum.Runtime;

using Cirreum.Invocation;
using Cirreum.Runtime.Commands;
using System.CommandLine;

/// <summary>
/// A Cirreum console application: a headless program that runs until it is stopped, runs one
/// piece of work, or runs the command named on its command line.
/// </summary>
public sealed class DomainApplication : IAsyncDisposable {

	/// <summary>
	/// Creates a <see cref="DomainApplicationBuilder"/> with the console defaults.
	/// </summary>
	/// <param name="args">The command-line arguments.</param>
	/// <param name="shutdownTimeoutMinutes">
	/// The time hosted services are given to stop, in minutes. Zero keeps the host default.
	/// </param>
	/// <returns>The <see cref="DomainApplicationBuilder"/>.</returns>
	public static DomainApplicationBuilder CreateBuilder(
		string[] args,
		int shutdownTimeoutMinutes = 2) {
		return DomainApplicationBuilder.CreateAndConfigureBuilder(args, shutdownTimeoutMinutes);
	}

	private readonly IHost _host;
	private readonly List<CommandRegistration> _commands = [];

	internal DomainApplication(IHost host) {
		this._host = host;
	}

	internal TextWriter Output { get; set; } = System.Console.Out;

	internal TextWriter Error { get; set; } = System.Console.Error;

	/// <summary>
	/// Gets the services of the application.
	/// </summary>
	public IServiceProvider Services => this._host.Services;

	/// <summary>
	/// Gets the configuration of the application.
	/// </summary>
	public IConfiguration Configuration => this.Services.GetRequiredService<IConfiguration>();

	/// <summary>
	/// Gets the environment the application runs in.
	/// </summary>
	public IHostEnvironment Environment => this.Services.GetRequiredService<IHostEnvironment>();

	/// <summary>
	/// Maps a command-line verb to an operation that returns no value. The options of the verb
	/// are taken from the constructor parameters and settable properties of
	/// <typeparamref name="TOperation"/>.
	/// </summary>
	/// <typeparam name="TOperation">The operation the verb dispatches.</typeparam>
	/// <param name="name">The verb.</param>
	/// <param name="description">The description shown in help.</param>
	/// <returns>A builder for further configuration of the verb.</returns>
	/// <exception cref="ArgumentException">
	/// <paramref name="name"/> is blank or already mapped.
	/// </exception>
	/// <exception cref="InvalidOperationException">
	/// <typeparamref name="TOperation"/> cannot be bound from a command line.
	/// </exception>
	public ConsoleCommandBuilder MapCommand<TOperation>(string name, string? description = null)
		where TOperation : IOperation {
		return this.Map(new CommandRegistration(
			name,
			description,
			OperationBinder.Create(typeof(TOperation)),
			async (dispatcher, operation, cancellationToken) =>
				await dispatcher.DispatchAsync((TOperation)operation, cancellationToken),
			report: null));
	}

	/// <summary>
	/// Maps a command-line verb to an operation that returns a value. The options of the verb
	/// are taken from the constructor parameters and settable properties of
	/// <typeparamref name="TOperation"/>.
	/// </summary>
	/// <typeparam name="TOperation">The operation the verb dispatches.</typeparam>
	/// <typeparam name="TResult">The value the operation returns.</typeparam>
	/// <param name="name">The verb.</param>
	/// <param name="description">The description shown in help.</param>
	/// <param name="report">
	/// Produces the line written to standard output for a successful result. When
	/// <see langword="null"/>, the value is written as JSON.
	/// </param>
	/// <returns>A builder for further configuration of the verb.</returns>
	/// <exception cref="ArgumentException">
	/// <paramref name="name"/> is blank or already mapped.
	/// </exception>
	/// <exception cref="InvalidOperationException">
	/// <typeparamref name="TOperation"/> cannot be bound from a command line.
	/// </exception>
	public ConsoleCommandBuilder MapCommand<TOperation, TResult>(
		string name,
		string? description = null,
		Func<TResult, string>? report = null)
		where TOperation : IOperation<TResult> {
		return this.Map(new CommandRegistration(
			name,
			description,
			OperationBinder.Create(typeof(TOperation)),
			async (dispatcher, operation, cancellationToken) =>
				await dispatcher.DispatchAsync((IOperation<TResult>)operation, cancellationToken),
			report is null ? null : value => report((TResult)value)));
	}

	/// <summary>
	/// Runs the application until it is stopped.
	/// </summary>
	/// <param name="cancellationToken">A token that stops the application.</param>
	/// <returns>A task that completes when the application has stopped.</returns>
	public async Task RunAsync(CancellationToken cancellationToken = default) {
		await this.Services.InitializeApplicationAsync();
		await this._host.RunAsync(cancellationToken);
	}

	/// <summary>
	/// Starts the application, runs <paramref name="work"/> inside a host invocation, and stops
	/// the application.
	/// </summary>
	/// <param name="work">
	/// The work to run. It receives the invocation and a token that is cancelled when the
	/// application is stopping, and returns the process exit code.
	/// </param>
	/// <returns>
	/// The exit code <paramref name="work"/> returned, or <see cref="ConsoleExitCodes.Failure"/>
	/// when the application failed to start or <paramref name="work"/> threw.
	/// </returns>
	public Task<int> RunAsync(Func<IInvocationContext, CancellationToken, Task<int>> work) {
		ArgumentNullException.ThrowIfNull(work);
		return this.RunOnceAsync(work, roles: null);
	}

	/// <summary>
	/// Runs the mapped command named by <paramref name="args"/> inside a host invocation and
	/// stops the application.
	/// </summary>
	/// <param name="args">The command-line arguments.</param>
	/// <returns>
	/// <see cref="ConsoleExitCodes.Success"/> when the command succeeded,
	/// <see cref="ConsoleExitCodes.InvalidInput"/> when the arguments could not be parsed or the
	/// command failed validation, and <see cref="ConsoleExitCodes.Failure"/> otherwise.
	/// </returns>
	/// <exception cref="InvalidOperationException">No command is mapped.</exception>
	public async Task<int> RunAsync(string[] args) {

		ArgumentNullException.ThrowIfNull(args);

		if (this._commands.Count == 0) {
			throw new InvalidOperationException(
				$"No command is mapped. Call {nameof(MapCommand)} before running with arguments.");
		}

		var root = new RootCommand();
		foreach (var registration in this._commands) {
			var command = new Command(registration.Name, registration.Description);
			foreach (var option in registration.Binder.Options) {
				command.Options.Add(option);
			}
			command.SetAction((parse, _) => this.RunOnceAsync(
				(invocation, cancellationToken) => this.ExecuteAsync(registration, parse, invocation, cancellationToken),
				registration.Roles));
			root.Subcommands.Add(command);
		}

		var parseResult = root.Parse(args);

		// The host owns Ctrl+C and termination; failures are reported by RunOnceAsync.
		var exitCode = await parseResult.InvokeAsync(new InvocationConfiguration {
			Output = this.Output,
			Error = this.Error,
			EnableDefaultExceptionHandler = false,
			ProcessTerminationTimeout = null
		});

		return parseResult.Errors.Count > 0
			? ConsoleExitCodes.InvalidInput
			: exitCode;

	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync() {
		if (this._host is IAsyncDisposable asyncDisposable) {
			await asyncDisposable.DisposeAsync();
			return;
		}
		this._host.Dispose();
	}

	private ConsoleCommandBuilder Map(CommandRegistration registration) {
		if (this._commands.Any(c => string.Equals(c.Name, registration.Name, StringComparison.Ordinal))) {
			throw new ArgumentException($"The command '{registration.Name}' is already mapped.", "name");
		}
		this._commands.Add(registration);
		return new ConsoleCommandBuilder(registration);
	}

	private async Task<int> ExecuteAsync(
		CommandRegistration registration,
		ParseResult parseResult,
		IInvocationContext invocation,
		CancellationToken cancellationToken) {
		var operation = registration.Binder.Bind(parseResult);
		var dispatcher = invocation.Services.GetRequiredService<IDispatcher>();
		var result = await registration.Dispatch(dispatcher, operation, cancellationToken);
		return ResultWriter.Write(result, registration.Report, this.Output, this.Error);
	}

	private async Task<int> RunOnceAsync(
		Func<IInvocationContext, CancellationToken, Task<int>> work,
		IReadOnlyList<string>? roles) {

		var logger = this.Services.GetRequiredService<ILogger<DomainApplication>>();
		var lifetime = this.Services.GetRequiredService<IHostApplicationLifetime>();

		// The exit code is the contract with the caller: a failure is logged and reported as
		// one, never left to crash the process.
		try {

			await this.Services.InitializeApplicationAsync();
			await this._host.StartAsync();

			try {
				var factory = this.Services.GetRequiredService<IHostInvocationFactory>();
				await using var invocation = factory.Begin(new HostInvocationOptions { Roles = roles });
				return await work(invocation.Context, invocation.Context.Aborted);
			} finally {
				await this._host.StopAsync();
			}

		} catch (OperationCanceledException) when (lifetime.ApplicationStopping.IsCancellationRequested) {
			logger.LogWarning("The application was stopped before its work completed.");
			return ConsoleExitCodes.Failure;
		} catch (Exception e) {
			logger.LogError(e, "The application failed.");
			return ConsoleExitCodes.Failure;
		}

	}

}