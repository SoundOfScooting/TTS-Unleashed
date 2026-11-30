using BepInEx.Configuration;

namespace Unleashed.Settings;

sealed class AcceptableEnumValueList<T> : AcceptableValueBase where T : struct, Enum
{
	public /* virtual */ T[] AcceptableValues { get; }

	public AcceptableEnumValueList(params T[] acceptableValues)
		: base(typeof(T))
	{
		ArgumentNullException.ThrowIfNull(acceptableValues);
		if (acceptableValues.Length == 0)
			throw new ArgumentException("At least one acceptable value is needed", nameof(acceptableValues));
		AcceptableValues = acceptableValues;
	}

	public override object Clamp(object value)
		=> IsValid(value) ? value : AcceptableValues[0];

	public override bool IsValid(object value)
		=> value is T v && AcceptableValues.Any(x => x.Equals(v));

	public override string ToDescriptionString()
		=> $"# Acceptable values: {string.Join(", ", [.. AcceptableValues.Select(x => x.ToString())])}";
}

