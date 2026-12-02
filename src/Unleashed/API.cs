using Unleashed.Settings;

namespace Unleashed;

static class API
{
	public const bool TRUE_ULTIMATE_POWER =
#if TRUE_ULTIMATE_POWER
#warning TRUE_ULTIMATE_POWER=1
		true;
#else
		false;
#endif

	[PowerSetting]
	static readonly DebugSetting<Level> APILevel = new()
	{
		Key     = "API Level",
		Default = Level.Default,
	};
	enum Level
	{
		Default, Server, Admin, Client,
	}
	[PowerSetting]
	static readonly DebugSetting<ModdedState> APIHostModded = new()
	{
		Key     = "API Host Modded",
		Default = ModdedState.Default,
	};
	enum ModdedState
	{
		Default, Modded, Vanilla,
	}

	public static bool IsServer => APILevel.Value switch
	{
		Level.Default => Network.IsServer,
		Level.Server  => true,
		_ => false,
	};
	public static bool IsAdmin => APILevel.Value switch
	{
		Level.Default => Network.IsAdmin,
		Level.Server  => true,
		Level.Admin   => true,
		_ => false,
	};
	public static bool IsClient => !IsServer;

	public static bool HostModded => APIHostModded.Value switch
	{
		ModdedState.Default => PlayerManager.Instance.HostPlayerState().IsModded,
		ModdedState.Modded  => true,
		_ => false,
	};
}

