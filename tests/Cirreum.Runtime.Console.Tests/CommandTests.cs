namespace Cirreum.Runtime.Console.Tests;

using Cirreum.Runtime.Console.Tests.Domain;

[Collection(ConsoleApp.Collection)]
public class CommandTests {

	private static void MapAll(DomainApplication app) {
		app.MapCommand<Greet, string>("greet", "Greets someone", report: text => $"said: {text}");
		app.MapCommand<Greet, string>("greet-json");
		app.MapCommand<Touch>("touch", "Does nothing");
		app.MapCommand<WhoAmI, string>("whoami", report: text => text);
	}

	// Outcomes and exit codes
	// -------------------------------------------------------------

	[Fact]
	public async Task ASuccessfulCommand_ReportsItsValue_AndExitsZero() {
		var (exitCode, output, error) = await ConsoleApp.RunAsync(MapAll, ["greet", "--name", "Ada", "--times", "2"]);

		exitCode.Should().Be(ConsoleExitCodes.Success);
		output.Trim().Should().Be("said: hi Ada hi Ada");
		error.Should().BeEmpty();
	}

	[Fact]
	public async Task WithNoReport_TheValueIsWrittenAsJson() {
		var (exitCode, output, _) = await ConsoleApp.RunAsync(MapAll, ["greet-json", "--name", "Ada"]);

		exitCode.Should().Be(ConsoleExitCodes.Success);
		output.Trim().Should().Be("\"hi Ada\"");
	}

	[Fact]
	public async Task ACommandWithNoValue_WritesNothing_AndExitsZero() {
		var (exitCode, output, error) = await ConsoleApp.RunAsync(MapAll, ["touch"]);

		exitCode.Should().Be(ConsoleExitCodes.Success);
		output.Should().BeEmpty();
		error.Should().BeEmpty();
	}

	[Fact]
	public async Task AFailedResult_ExitsOne_WithTheErrorOnStandardError() {
		var (exitCode, output, error) = await ConsoleApp.RunAsync(MapAll, ["touch", "--fail"]);

		exitCode.Should().Be(ConsoleExitCodes.Failure);
		output.Should().BeEmpty();
		error.Should().Contain("error: boom");
	}

	[Fact]
	public async Task AHandlerThatThrows_ExitsOne() {
		var (exitCode, _, _) = await ConsoleApp.RunAsync(MapAll, ["touch", "--throw"]);

		exitCode.Should().Be(ConsoleExitCodes.Failure);
	}

	[Fact]
	public async Task AValidationFailure_ExitsTwo_AndNamesTheProperty() {
		var (exitCode, output, error) = await ConsoleApp.RunAsync(MapAll, ["greet", "--name", "Ada", "--times", "9"]);

		exitCode.Should().Be(ConsoleExitCodes.InvalidInput);
		output.Should().BeEmpty();
		error.Should().Contain("validation failed").And.Contain("Times");
	}

	// The command line
	// -------------------------------------------------------------

	[Fact]
	public async Task AMissingRequiredOption_ExitsTwo_WithoutRunningTheCommand() {
		var before = TouchHandler.Calls;

		var (exitCode, _, error) = await ConsoleApp.RunAsync(MapAll, ["greet"]);

		exitCode.Should().Be(ConsoleExitCodes.InvalidInput);
		error.Should().Contain("--name");
		TouchHandler.Calls.Should().Be(before);
	}

	[Fact]
	public async Task AnUnknownVerb_ExitsTwo() {
		var (exitCode, _, _) = await ConsoleApp.RunAsync(MapAll, ["nope"]);

		exitCode.Should().Be(ConsoleExitCodes.InvalidInput);
	}

	[Fact]
	public async Task NoVerb_ExitsTwo() {
		var (exitCode, _, _) = await ConsoleApp.RunAsync(MapAll, []);

		exitCode.Should().Be(ConsoleExitCodes.InvalidInput);
	}

	[Fact]
	public async Task Help_ListsTheVerbs_AndExitsZero() {
		var (exitCode, output, _) = await ConsoleApp.RunAsync(MapAll, ["--help"]);

		exitCode.Should().Be(ConsoleExitCodes.Success);
		output.Should().Contain("greet").And.Contain("Greets someone").And.Contain("touch");
	}

	[Fact]
	public async Task HelpForAVerb_ListsItsOptions() {
		var (exitCode, output, _) = await ConsoleApp.RunAsync(MapAll, ["greet", "--help"]);

		exitCode.Should().Be(ConsoleExitCodes.Success);
		output.Should().Contain("--name").And.Contain("--times");
	}

	// Who the command runs as
	// -------------------------------------------------------------

	[Fact]
	public async Task ACommand_RunsAsTheHost_WithNoRolesByDefault() {
		var (exitCode, output, _) = await ConsoleApp.RunAsync(MapAll, ["whoami"]);

		exitCode.Should().Be(ConsoleExitCodes.Success);
		output.Trim().Should().Be("Machine|");
	}

	[Fact]
	public async Task ACommand_RunsWithTheConfiguredDefaultRoles() {
		var (_, output, _) = await ConsoleApp.RunAsync(
			MapAll,
			["whoami"],
			builder => builder.Configuration["Cirreum:Invocation:Host:DefaultRoles:0"] = "System");

		output.Trim().Should().Be("Machine|System");
	}

	[Fact]
	public async Task RolesGivenForAVerb_ReplaceTheDefaults() {
		var (_, output, _) = await ConsoleApp.RunAsync(
			app => app.MapCommand<WhoAmI, string>("whoami", report: text => text).WithRoles("Importer"),
			["whoami"],
			builder => builder.Configuration["Cirreum:Invocation:Host:DefaultRoles:0"] = "System");

		output.Trim().Should().Be("Machine|Importer");
	}

	// Mapping
	// -------------------------------------------------------------

	[Fact]
	public async Task AVerbMappedTwice_IsRejected() {
		await using var app = ConsoleApp.Build();
		app.MapCommand<Touch>("touch");

		var act = () => app.MapCommand<Touch>("touch");

		act.Should().Throw<ArgumentException>().WithMessage("*touch*");
	}

	[Fact]
	public async Task RunningWithArguments_AndNoVerbMapped_IsRejected() {
		await using var app = ConsoleApp.Build();

		var act = () => app.RunAsync(["touch"]);

		await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*MapCommand*");
	}

}