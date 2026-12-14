namespace Cirreum.Runtime.Console.Tests;

using Cirreum.Runtime.Commands;
using Cirreum.Runtime.Console.Tests.Probes;
using System.CommandLine;

public class OperationBinderTests {

	private static (ParseResult Parse, OperationBinder Binder) Parse<T>(params string[] args) {
		var binder = OperationBinder.Create(typeof(T));
		var command = new RootCommand();
		foreach (var option in binder.Options) {
			command.Options.Add(option);
		}
		return (command.Parse(args), binder);
	}

	private static T Bind<T>(params string[] args) {
		var (parse, binder) = Parse<T>(args);
		parse.Errors.Should().BeEmpty();
		return (T)binder.Bind(parse);
	}

	[Theory]
	[InlineData("BatchSize", "--batch-size")]
	[InlineData("Name", "--name")]
	[InlineData("URLPath", "--url-path")]
	[InlineData("Top10Only", "--top10-only")]
	[InlineData("dryRun", "--dry-run")]
	public void OptionNames_AreKebabCase(string member, string expected) {
		OptionNames.For(member).Should().Be(expected);
	}

	// Constructor parameters
	// -------------------------------------------------------------

	[Fact]
	public void ConstructorParameters_BecomeOptions_NamedForThem() {
		var binder = OperationBinder.Create(typeof(ParameterProbe));

		binder.Options.Select(o => o.Name).Should().Equal(
			"--file-path", "--batch-size", "--dry-run", "--mode", "--note", "--id", "--since", "--tags");
	}

	[Fact]
	public void AParameterWithNoDefault_IsRequired_AndTheRestAreNot() {
		var binder = OperationBinder.Create(typeof(ParameterProbe));

		binder.Options.Where(o => o.Required).Select(o => o.Name).Should().Equal("--file-path");
	}

	[Fact]
	public void ADescription_IsTakenFromTheAttribute() {
		var binder = OperationBinder.Create(typeof(ParameterProbe));

		binder.Options.Single(o => o.Name == "--file-path").Description.Should().Be("The file to read");
	}

	[Fact]
	public void OmittedParameters_TakeTheirDeclaredDefaults() {
		var probe = Bind<ParameterProbe>("--file-path", "a.csv");

		probe.Should().Be(new ParameterProbe("a.csv"));
		probe.Mode.Should().Be(ProbeMode.Thorough);
		probe.Id.Should().Be(Guid.Empty);
	}

	[Fact]
	public void GivenParameters_AreConvertedToTheirTypes() {
		var id = Guid.NewGuid();

		var probe = Bind<ParameterProbe>(
			"--file-path", "a.csv", "--batch-size", "25", "--dry-run", "--mode", "fast",
			"--note", "n", "--id", id.ToString(), "--since", "2026-12-01", "--tags", "x", "y");

		probe.FilePath.Should().Be("a.csv");
		probe.BatchSize.Should().Be(25);
		probe.DryRun.Should().BeTrue();
		probe.Mode.Should().Be(ProbeMode.Fast);
		probe.Note.Should().Be("n");
		probe.Id.Should().Be(id);
		probe.Since.Should().Be(new DateOnly(2026, 12, 1));
		probe.Tags.Should().Equal("x", "y");
	}

	[Fact]
	public void AMissingRequiredOption_IsAParseError() {
		var (parse, _) = Parse<ParameterProbe>("--batch-size", "5");

		parse.Errors.Should().ContainSingle().Which.Message.Should().Contain("--file-path");
	}

	[Fact]
	public void AValueOfTheWrongType_IsAParseError() {
		var (parse, _) = Parse<ParameterProbe>("--file-path", "a.csv", "--batch-size", "many");

		parse.Errors.Should().NotBeEmpty();
	}

	[Fact]
	public void CollectionsBooleansAndNullables_AreNeverRequired() {
		var binder = OperationBinder.Create(typeof(ShapeProbe));

		binder.Options.Should().OnlyContain(o => !o.Required);
		var probe = Bind<ShapeProbe>();
		probe.Names.Should().BeEmpty();
		probe.Numbers.Should().BeEmpty();
		probe.Verbose.Should().BeFalse();
		probe.Optional.Should().BeNull();
	}

	[Fact]
	public void Collections_TakeRepeatedOrSpaceSeparatedValues() {
		var probe = Bind<ShapeProbe>("--names", "a", "b", "--numbers", "1", "--numbers", "2");

		probe.Names.Should().Equal("a", "b");
		probe.Numbers.Should().Equal(1, 2);
	}

	// Properties
	// -------------------------------------------------------------

	[Fact]
	public void SettableProperties_BecomeOptions_AndOthersAreSkipped() {
		var binder = OperationBinder.Create(typeof(PropertyProbe));

		binder.Options.Select(o => o.Name).Should().Equal("--name", "--retries", "--ids", "--limit", "--timeout");
		binder.Options.Where(o => o.Required).Select(o => o.Name).Should().Equal("--name");
	}

	[Fact]
	public void OmittedProperties_KeepTheirInitializers() {
		var probe = Bind<PropertyProbe>("--name", "ada");

		probe.Name.Should().Be("ada");
		probe.Retries.Should().Be(3);
		probe.Ids.Should().Equal(7);
		probe.Limit.Should().BeNull();
	}

	[Fact]
	public void GivenProperties_AreSet() {
		var probe = Bind<PropertyProbe>(
			"--name", "ada", "--retries", "9", "--ids", "1", "2", "--limit", "1.5", "--timeout", "00:00:30");

		probe.Retries.Should().Be(9);
		probe.Ids.Should().Equal(1, 2);
		probe.Limit.Should().Be(1.5m);
		probe.Timeout.Should().Be(TimeSpan.FromSeconds(30));
	}

	// Types that cannot be given on a command line
	// -------------------------------------------------------------

	[Fact]
	public void AConstructorParameterOfAnUnsupportedType_IsRejected() {
		var act = () => OperationBinder.Create(typeof(NestedProbe));

		act.Should().Throw<InvalidOperationException>().WithMessage("*NestedProbe*Inner*");
	}

	[Fact]
	public void ARequiredPropertyOfAnUnsupportedType_IsRejected() {
		var act = () => OperationBinder.Create(typeof(RequiredNestedProbe));

		act.Should().Throw<InvalidOperationException>().WithMessage("*RequiredNestedProbe*Inner*");
	}

}