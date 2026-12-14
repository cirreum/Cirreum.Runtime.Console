namespace Cirreum.Runtime.Commands;

using System.CommandLine;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

/// <summary>
/// Binds an operation from a command line. Each constructor parameter and each settable
/// property becomes an option named for it.
/// </summary>
internal sealed class OperationBinder {

	private readonly ConstructorInfo _constructor;
	private readonly MemberBinding[] _parameters;
	private readonly MemberBinding[] _properties;

	private OperationBinder(ConstructorInfo constructor, MemberBinding[] parameters, MemberBinding[] properties) {
		this._constructor = constructor;
		this._parameters = parameters;
		this._properties = properties;
	}

	public IEnumerable<Option> Options =>
		this._parameters.Concat(this._properties).Select(b => b.Option.Option);

	public static OperationBinder Create(Type operationType) {

		var constructor = operationType
			.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
			.OrderByDescending(c => c.GetParameters().Length)
			.FirstOrDefault()
			?? throw new InvalidOperationException(
				$"'{operationType.Name}' cannot be mapped to a command: it has no public constructor.");

		var nullability = new NullabilityInfoContext();
		var properties = operationType.GetProperties(BindingFlags.Public | BindingFlags.Instance);

		var parameters = new List<MemberBinding>();
		foreach (var parameter in constructor.GetParameters()) {

			if (!OptionShape.TryCreate(parameter.ParameterType, out var shape)) {
				throw new InvalidOperationException(
					$"'{operationType.Name}' cannot be mapped to a command: the type of constructor parameter " +
					$"'{parameter.Name}' ({parameter.ParameterType.Name}) cannot be given on a command line.");
			}

			var matchingProperty = properties.FirstOrDefault(p =>
				string.Equals(p.Name, parameter.Name, StringComparison.OrdinalIgnoreCase));
			var description =
				parameter.GetCustomAttribute<DescriptionAttribute>()?.Description
				?? matchingProperty?.GetCustomAttribute<DescriptionAttribute>()?.Description;

			var fallback = ResolveFallback(parameter, shape, nullability);
			parameters.Add(new MemberBinding(
				OptionBinding.Create(
					shape.OptionType,
					OptionNames.For(matchingProperty?.Name ?? parameter.Name!),
					description,
					required: fallback is null,
					shape.Multiple),
				shape,
				property: null,
				fallback));

		}

		var setsRequiredMembers = constructor.IsDefined(typeof(SetsRequiredMembersAttribute));
		var settable = new List<MemberBinding>();
		foreach (var property in properties) {

			if (property.SetMethod is not { IsPublic: true }
				|| property.GetIndexParameters().Length > 0
				|| constructor.GetParameters().Any(p => string.Equals(p.Name, property.Name, StringComparison.OrdinalIgnoreCase))) {
				continue;
			}

			var required = !setsRequiredMembers && property.IsDefined(typeof(RequiredMemberAttribute));

			if (!OptionShape.TryCreate(property.PropertyType, out var shape)) {
				if (required) {
					throw new InvalidOperationException(
						$"'{operationType.Name}' cannot be mapped to a command: the type of required property " +
						$"'{property.Name}' ({property.PropertyType.Name}) cannot be given on a command line.");
				}
				continue;
			}

			settable.Add(new MemberBinding(
				OptionBinding.Create(
					shape.OptionType,
					OptionNames.For(property.Name),
					property.GetCustomAttribute<DescriptionAttribute>()?.Description,
					required,
					shape.Multiple),
				shape,
				property,
				fallback: null));

		}

		return new OperationBinder(constructor, [.. parameters], [.. settable]);

	}

	public object Bind(ParseResult parseResult) {

		var arguments = new object?[this._parameters.Length];
		for (var i = 0; i < arguments.Length; i++) {
			this._parameters[i].TryGetValue(parseResult, out arguments[i]);
		}

		var operation = this._constructor.Invoke(arguments);

		foreach (var binding in this._properties) {
			if (binding.TryGetValue(parseResult, out var value)) {
				binding.Property!.SetValue(operation, value);
			}
		}

		return operation;

	}

	// The value a constructor parameter takes when its option is not given, or null when the
	// option is required.
	private static Func<object?>? ResolveFallback(ParameterInfo parameter, OptionShape shape, NullabilityInfoContext nullability) {

		var type = parameter.ParameterType;

		if (parameter.HasDefaultValue) {
			var value = parameter.DefaultValue;
			var underlying = Nullable.GetUnderlyingType(type) ?? type;
			if (value is null && type.IsValueType && Nullable.GetUnderlyingType(type) is null) {
				value = Activator.CreateInstance(type);
			} else if (value is not null && underlying.IsEnum && value.GetType() != underlying) {
				value = Enum.ToObject(underlying, value);
			}
			return () => value;
		}

		if (shape.Multiple) {
			return shape.Empty;
		}

		if (type == typeof(bool)) {
			return static () => false;
		}

		if (Nullable.GetUnderlyingType(type) is not null
			|| (!type.IsValueType && nullability.Create(parameter).WriteState is NullabilityState.Nullable)) {
			return static () => null;
		}

		return null;

	}

}