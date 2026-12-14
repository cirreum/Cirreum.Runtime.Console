namespace Cirreum.Runtime.Console.Tests.Domain;

using Cirreum.Conductor;
using Cirreum.Security;

public sealed class WhoAmIHandler(IUserStateAccessor users) : IOperationHandler<WhoAmI, string> {
	public async Task<Result<string>> HandleAsync(WhoAmI operation, CancellationToken cancellationToken = default) {
		var user = await users.GetUserState();
		return $"{user.SubjectKind}|{string.Join(',', ClaimsHelper.ResolveRoles(user.Principal))}";
	}
}