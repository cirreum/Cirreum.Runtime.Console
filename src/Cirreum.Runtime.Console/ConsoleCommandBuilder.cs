namespace Cirreum.Runtime;

using Cirreum.Runtime.Commands;

/// <summary>
/// Configures a mapped command.
/// </summary>
public sealed class ConsoleCommandBuilder {

	private readonly CommandRegistration _registration;

	internal ConsoleCommandBuilder(CommandRegistration registration) {
		this._registration = registration;
	}

	/// <summary>
	/// Sets the roles the command runs with, in place of the configured default roles.
	/// </summary>
	/// <param name="roles">The roles. An empty set runs the command with no roles.</param>
	/// <returns>This builder.</returns>
	public ConsoleCommandBuilder WithRoles(params IEnumerable<string> roles) {
		ArgumentNullException.ThrowIfNull(roles);
		this._registration.Roles = [.. roles];
		return this;
	}

}