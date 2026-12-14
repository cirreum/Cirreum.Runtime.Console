namespace Cirreum.Runtime.Commands;

/// <summary>
/// How a member type is carried by a command-line option: the option's own type, whether it
/// takes several values, and the collection the member expects.
/// </summary>
internal readonly record struct OptionShape(Type OptionType, bool Multiple, Type? ListElementType) {

	private static readonly HashSet<Type> ScalarTypes = [
		typeof(string), typeof(bool),
		typeof(byte), typeof(sbyte), typeof(short), typeof(ushort),
		typeof(int), typeof(uint), typeof(long), typeof(ulong),
		typeof(float), typeof(double), typeof(decimal),
		typeof(Guid), typeof(Uri),
		typeof(DateTime), typeof(DateTimeOffset), typeof(DateOnly), typeof(TimeOnly), typeof(TimeSpan)
	];

	private static readonly HashSet<Type> ArrayBackedCollections = [
		typeof(IEnumerable<>), typeof(IReadOnlyList<>), typeof(IReadOnlyCollection<>)
	];

	private static readonly HashSet<Type> ListBackedCollections = [
		typeof(List<>), typeof(IList<>), typeof(ICollection<>)
	];

	/// <summary>
	/// Resolves the shape for <paramref name="memberType"/>. Returns <see langword="false"/>
	/// when the type cannot be given on a command line.
	/// </summary>
	public static bool TryCreate(Type memberType, out OptionShape shape) {

		if (IsScalar(memberType)) {
			shape = new(memberType, Multiple: false, ListElementType: null);
			return true;
		}

		if (memberType.IsArray && memberType.GetArrayRank() == 1 && IsScalar(memberType.GetElementType()!)) {
			shape = new(memberType, Multiple: true, ListElementType: null);
			return true;
		}

		if (memberType.IsConstructedGenericType && memberType.GetGenericArguments() is [var element] && IsScalar(element)) {
			var definition = memberType.GetGenericTypeDefinition();
			if (ArrayBackedCollections.Contains(definition)) {
				shape = new(element.MakeArrayType(), Multiple: true, ListElementType: null);
				return true;
			}
			if (ListBackedCollections.Contains(definition)) {
				shape = new(element.MakeArrayType(), Multiple: true, ListElementType: element);
				return true;
			}
		}

		shape = default;
		return false;

	}

	/// <summary>
	/// Converts a parsed option value to the value the member expects.
	/// </summary>
	public object? ToMemberValue(object? optionValue) {
		if (this.ListElementType is null || optionValue is null) {
			return optionValue;
		}
		return Activator.CreateInstance(typeof(List<>).MakeGenericType(this.ListElementType), optionValue);
	}

	/// <summary>
	/// The value of a collection member when its option is not given.
	/// </summary>
	public object? Empty() =>
		this.ToMemberValue(Array.CreateInstance(this.OptionType.GetElementType()!, 0));

	private static bool IsScalar(Type type) {
		var underlying = Nullable.GetUnderlyingType(type) ?? type;
		return underlying.IsEnum || ScalarTypes.Contains(underlying);
	}

}