using System.ComponentModel;
using Unleashed.Settings;

namespace Unleashed.Patches;

[HarmonyPatch]
static class BlockLuaVirus
{
	// #todo: clean everything when the setting gets turned on
	[Setting]
	static readonly Setting<Value> Mode = new()
	{
		MigrateFrom = [
			("General", "Intercept Lua Virus"), // 0.1.0
			("Misc",    "Intercept Lua Virus"), // 0.4.0
		],
		Section     = Section.Misc,
		Key         = "Block Lua Virus",
		Default     = Value.BlockAndClean,
		// #obsolete
		Acceptable  = new AcceptableEnumValueList<Value>(Value.BlockAndClean, Value.BlockOnly, Value.Disabled),
		Description =
			"""
			Host-only: Blocks the "tcejbo gninwapS" and similar Lua viruses before they spread.
			Set to Block and Clean to also disinfect objects.
			""",
			// Alternatively, consider subscribing to CleanerBlock on the Workshop:
			// CleanerBlock (basic): https://steamcommunity.com/sharedfiles/filedetails/?id=2967684892
			// DeepCleanerBlock EX: https://steamcommunity.com/sharedfiles/filedetails/?id=3588725959
	};
	enum Value
	{
		[Description("Block and Clean")]
		BlockAndClean,
		[Obsolete]
		@true = BlockAndClean,

		BlockOnly,

		Disabled,
		[Obsolete]
		@false = Disabled,
	}

	static readonly List<LuaVirusCleaner> Cleaners = [
		new()
		{
			InfectedTag = "tcejbo gninwapS",
			StartTag    = "--[[Object base code]]",
			EndTag      = "--[[Spawning object]]",
		},
		new()
		{
			InfectedTag = "tpircs fo dnE",
			StartTag    = "--[[Base code]]",
			EndTag      = "--[[End of script]]",
		},
	];
	sealed record LuaVirusCleaner
	{
		public required string InfectedTag { get; init; }
		public string StartTag { get; init; }
		public string EndTag   { get; init; }

		// Used by DeepCleanerBlock EX and Object Cleaner - Improved for "tcejbo gninwapS"
		public string ImmunityTag => $"-- {InfectedTag} <- DO NOT DELETE THIS. This single comment protects against a lua exploit/script of the same name.";

		public bool IsInfected(string script)
			=> !script.Contains(ImmunityTag) && script.Contains(InfectedTag);
		// #audit
		public string Disinfect(string script)
		{
			if (StartTag is null || EndTag is null)
				return null;
			var s = script.IndexOf(StartTag,  StringComparison.Ordinal);
			var e = script.IndexOf(EndTag, s, StringComparison.Ordinal) + EndTag.Length;
			if (s < 0 || e < 0)
				return null;
			return script[..s].TrimEnd() + script[e..].TrimEnd();
		}
	}

	[System.Diagnostics.CodeAnalysis.SuppressMessage("Method Declaration", "Harmony003:Harmony non-ref patch parameters modified", Justification = "<Pending>")]
	static (bool infected, string cleaned) TryDisinfect(string script, bool clean)
	{
		var infected = false;
		foreach (var cleaner in Cleaners)
		if      (cleaner.IsInfected(script))
		{
			infected = true;
			if (clean && cleaner.Disinfect(script) is {} cleaned)
				script = cleaned;
			else
				return (infected, null);
		}
		return (infected, script);
	}

	[HarmonyPrefix]
	[HarmonyPatch(typeof(LuaBase), nameof(LuaBase.DoString))]
	static bool DoStringPrefix(LuaBase __instance)
	{
		if (Mode.Value != Value.Disabled)
		if (TryDisinfect(__instance.script_code, Mode.Value == Value.BlockAndClean) is (true, var cleaned))
		{
			if (cleaned is null)
			{
				Chat.SendChat(
					$"{Main.PluginColour.RGBHex}{Main.PLUGIN_NAME}[-]: Blocked infected script {__instance.GetScriptName()}",
					Main.ErrorColour
				);
				return false;
			}
			else
			{
				__instance.script_code = cleaned;
				Chat.SendChat(
					$"{Main.PluginColour.RGBHex}{Main.PLUGIN_NAME}[-]: Cleaned infected script {__instance.GetScriptName()}",
					Main.WarningColour
				);
				return true;
			}
		}
		return true;
	}
	[HarmonyPrefix]
	[HarmonyPatch(typeof(LuaBase), nameof(LuaBase.ExecuteScript))]
	static bool ExecuteScriptPrefix(LuaBase __instance, string script)
	{
		if (TryDisinfect(script, false) is (true, _))
		{
			Chat.SendChat(
				$"{Main.PluginColour.RGBHex}{Main.PLUGIN_NAME}[-]: Blocked infected script {__instance.GetScriptName()}",
				Main.ErrorColour
			);
			return false;
		}
		return true;
	}
}

