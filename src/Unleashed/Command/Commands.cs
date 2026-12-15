namespace Unleashed.Command;

[HarmonyPatch]
static class PatchChat
{
	[HarmonyPrefix]
	[HarmonyPatch(typeof(Chat), nameof(Chat.ChatCMD))]
	static bool ChatCMDPrefix(string message, ChatMessageType type)
		=> Main.Catch(() =>
		{
			// #idea: turn off timestamps during command output?
			return !Command.Root.Invoke(type, message);
		}, type);
}
public static class Commands
{
	public static void Load()
		=> CommandAttribute.RegisterAll(typeof(Commands), Command.Root.Instance);

	[Command]
	sealed class CommandHelp : Command
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/help") ];
		protected override List<Usage> Usages => field ??=
		[
			new(Syntax: $"{Primary} (-a|cmd)", Desc: "Shows command usages, -a to list extra commands"),
		];
		protected override void OnInvoke()
		{
			var flagAll = Match("-a");
			if (Rest is null)
			{
				Log("Game Console Help, do not type <>[]()|, ex. /kick Batman", Colour.Purple);
				foreach (var usage in Root.HelpList)
				if      (usage.IsVisible(flagAll))
					Log($"{usage}");
				return;
			}
			if (Rest is [] || (flagAll && Rest is [_, ..]))
			{
				LogUsageError();
				return;
			}

			if (Rest is not ['/', ..])
				Rest = '/' + Rest;
			if (!Root.Resolve(Rest, out var cmd))
			{
				Log($"Unknown command '{Rest}'!", Main.ErrorColour);
				return;
			}
			cmd.LogUsageHelp();
		}
	}

	[Command]
	sealed class CommandList : Command
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/list") ];
		protected override List<Usage> Usages => field ??=
		[
			new(Syntax: Primary, Desc: "Lists information about each player")
		];
		protected override void OnInvoke()
		{
			foreach (var player in PlayerManager.Instance.PlayersList)
				Log(
					$"{player.ID}: {Colour.HexFromLabel(player.ColorLabel)}{player.Name}" +
						(Colour.IsColourLabel(player.ColorLabel) ? "" : $" ({player.ColorLabel})") + "[-]" +
						(!player.IsModded        ? "" : $" {Main.PluginColour.RGBHex}+{Main.PLUGIN_ABBR}[-]") +
						(player.ID != Network.ID ? "" : " (you)")
				);
		}
	}

	static void KickPlayerWithMessage(PlayerState player, string message, bool block = false)
	{
		if (player.ID == Network.ID)
		{
			Chat.Log($"Why are you trying to {(block ? "ban" : "kick")} yourself, silly?", Colour.Red);
			return;
		}
		Chat.SendChat($"{player.Name} is {(block ? "banned" : "kicked")}: {message}", Color.yellow);
		if (block)
			BlockList.Instance.AddBlock(player.Name, player.SteamID);
		NetworkUI.Instance.KickPlayer(player.NetworkPlayer, message);
		return;
	}
	[Command]
	sealed class CommandKick : Command
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/kick") ];
		protected override List<Usage> Usages => field ??=
		[
			new(Perm: Perm.Admin, Syntax: $"{Primary} <player> (message, host-only)", Desc: "Ejects player from the game")
		];
		protected override void OnInvoke()
		{
			if (!ExpectPlayer(out PlayerState player, $"<{nameof(player)}>"))
				return;
			if (Rest is [_, ..] message)
			{
				if (ExpectPermission(API.IsServer, $"for argument <{nameof(message)}>"))
					KickPlayerWithMessage(player, message);
				return;
			}
			if (ExpectPermission(API.IsAdmin))
				PlayerManager.Instance.KickThisPlayer(player.Name);
		}
	}
	[Command]
	sealed class CommandBan : Command
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/ban") ];
		protected override List<Usage> Usages => field ??=
		[
			new(Perm: Perm.Server, Syntax: $"{Primary} <player> (message)", Desc: "Kicks player and adds them to block list"),
		];
		protected override void OnInvoke()
		{
			if (!ExpectPlayer(out PlayerState player, $"<{nameof(player)}>"))
				return;
			if (Rest is [_, ..] message)
			{
				if (ExpectPermission(API.IsServer))
					KickPlayerWithMessage(player, message, true);
				return;
			}
			if (ExpectPermission(API.IsServer))
				PlayerManager.Instance.BanThisPlayer(player.Name);
		}
	}
	[Command]
	sealed class CommandPromote : Command
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/promote"), new(this, "/p") ];
		protected override List<Usage> Usages => field ??=
		[
			new(Perm: Perm.Admin, Syntax: $"{Primary} <player>", Desc: "Promotes or demotes player as admin"),
		];
		protected override void OnInvoke()
		{
			if (ExpectPlayer(out PlayerState player, $"<{nameof(player)}>"))
			if (ExpectPermission(API.IsAdmin))
				PlayerManager.Instance.PromoteThisPlayer(player.Name);
		}
	}
	[Command]
	sealed class CommandMute : Command
	{
		protected override List<Alias> Aliases => field ??=
		[
			new(this, "/mute"),
			new(this, "/mutes", Prefix: "-s"),
		];
		protected override List<Usage> Usages => field ??=
		[
			new(Perm: Perm.None, Syntax: $"{Primary} (-s) <player> (status)", Desc: "Mutes or unmutes player's voice chat (-s: server-side)"),
		];
		protected override void OnInvoke()
		{
			var flagServer = Match("-s");
			if (!ExpectPlayer(out PlayerState player, $"<{nameof(player)}>"))
				return;
			if (!flagServer)
			{
				EventManager.TriggerPlayerMute(player.Muted ^= true, player.ID);
				return;
			}

			var status = player.Muted;
			if (ExpectToggle(ref status, !status, $"<{nameof(status)}>"))
			if (ExpectPermission(API.IsAdmin))
				PlayerManager.Instance.RPC(RPCTarget.All, PlayerManager.Instance.RPCMute, player.ID, status);
		}
	}
	[Command]
	sealed class CommandExecute : Command
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/execute"), new(this, "/lua") ];
		protected override List<Usage> Usages => field ??=
		[
			new(Perm: Perm.Admin, Syntax: $"{Primary} <lua statement>", Desc: "Executes Lua statement/expression"),
		];
		protected override void OnInvoke()
		{
			if (ExpectRest())
			if (ExpectPermission(API.IsAdmin))
				LuaGlobal.Instance.RPCExecuteScript(Rest);
		}
	}

	[Command]
	sealed class CommandColor : Command
	{
		protected override List<Alias> Aliases => field ??=
		[
			new(this, "/color"), new(this, "/c"),
			new(this, "/cf", Prefix: "-f"),
			new(this, "/cs", Prefix: "-s"),
		];
		protected override List<Usage> Usages => field ??=
		[
			new(Perm: Perm.None,  Syntax: $"{Primary} (-f) (player) <color>", Desc: "Changes a player's color, -f to force"),
			new(Perm: Perm.Admin, Syntax: $"{Primary} -s (player) <seated>",  Desc: "Swaps the colors of two players"),
		];
		protected override void OnInvoke()
		{
			var player = Sender;

			var flagSwap  = Match("-s");
			var flagForce = flagSwap || Match("-f");

			var arg1 = Bite();
			if (arg1.Text is null or [])
			{
				LogUsageError();
				return;
			}

			var arg2 = Bite();
			if (arg2.Text is [_, ..])
			{
				if (!ExpectPlayer(out player, $"<{nameof(player)}>", arg1))
					return;
				arg1 = arg2;
			}

			PlayerState seated = null;
			string      color  = null;
			var nameof_arg2 = flagSwap ? nameof(seated) : nameof(color);

			if (flagSwap)
			{
				if (!ExpectPlayer(out seated, $"<{nameof_arg2}>", arg1))
					return;
				color = seated.ColorLabel;
			}
			else
			{
				color = ParseLabel(arg1.Text);
				if (color is null)
				{
					Log($"Invalid <{nameof_arg2}>!", Main.ErrorColour);
					return;
				}
				if (color != Colour.GreyLabel)
					seated = PlayerManager.Instance.PlayersList.Find(seated => seated.ColorLabel == color);
			}

			PlayerState temp = null;
			if (color is ['!', ..])
				temp = PlayerManager.Instance.PlayersList.Find(seated => seated.ColorLabel == Colour.WhiteLabel);

			if (seated is not null)
			{
				if (player == seated)
				{
					Log($"<{nameof(player)}> is already <{nameof_arg2}>!", Main.ErrorColour);
					return;
				}
				if (!flagForce)
				{
					Log($"<{nameof_arg2}> is already occupied!", Main.ErrorColour);
					return;
				}
				if (ExpectPermission(API.IsAdmin))
					Lua.Execute(
						$"""
						local temp = { temp }
						if temp then
							temp.changeColor({ Colour.GreyLabel })
						end
						{ Lua.ChangePlayerColorSeated }({ player }, { seated }, { flagSwap })
						if temp then
							temp.changeColor({ Colour.WhiteLabel })
						end
						"""
					);
				return;
			}

			if (temp is not null)
			{
				if (!flagForce)
				{
					Log($"<{nameof_arg2}> is blocked by {Colour.WhiteLabel}!", Main.ErrorColour);
					return;
				}
				if (ExpectPermission(API.IsAdmin))
					Lua.Execute(
						$"""
						local temp = { temp }
						if temp then
							temp.changeColor({ Colour.GreyLabel })
						end
						{ player }.changeColor({ color })
						if temp then
							temp.changeColor({ Colour.WhiteLabel })
						end
						"""
					);
				return;
			}
			if (player.ColorLabel == color)
			{
				Log($"<{nameof(player)}> is already <{nameof_arg2}>!", Main.ErrorColour);
				return;
			}
			if (player.ID == Network.ID && (PermissionsOptions.Options.ChangeColor || color == "Grey"))
				NetworkUI.Instance.ClientRequestColor(color);
			else if (ExpectPermission(API.IsAdmin))
				NetworkUI.Instance.CheckColor(color, player.ID);
		}
	}

	[Command]
	sealed class CommandRandom : Command.Dispatch
	{
		protected override List<Alias> Aliases => field ??= [
			new(this, "/random"), new(this, "/r"), new(this, "/roll"),
			new(this, "/rc", "color"),
			new(this, "/rp", "player"),
			new(this, "/ri", "int"),
		];
		protected override List<Usage> Usages => field ??=
		[
			new(Syntax: $"{Primary} [coin|color|player|int] ..."),
			new(Syntax: $"{Primary} (count=1)D<faces> (list)", Desc: "Rolls dice and sums them"),
		];

		public static T RandomOf<T>(T[] values)
			=> values[UnityEngine.Random.Range(0, values.Length)];
		public static T RandomOf<T>(IList<T> values)
			=> values[UnityEngine.Random.Range(0, values.Count)];
		public static void PrintToAll(string line, Colour? color = null)
		{
			var _color = color ?? Colour.White;
			if (API.IsServer)
			{
				Chat.SendChat(line, _color);
				return;
			}
			if (API.IsAdmin)
			{
				Lua.Execute(
					$"""
					printToAll({ line }, Color[{ _color.Label }])
					"""
				);
				return;
			}
			Chat.SendChatMessage($"{ _color.Hex }{line}[-]");
			return;
		}

		protected override void OnInvoke()
		{
			if (Bite().Text is not {} dice)
			{
				LogUsageError();
				return;
			}
			var diceArgs = dice.Split('D', 'd');
			if (diceArgs.Length is < 1 or > 2)
			{
				LogUsageError();
				return;
			}
			var count = 1;
			if (diceArgs[0] is [_, ..])
			if (!int.TryParse(diceArgs[0], out count))
			{
				Log($"Invalid <{nameof(count)}>!", Main.ErrorColour);
				return;
			}

			if (!int.TryParse(diceArgs[1], out var faces))
			{
				Log($"Invalid <{nameof(faces)}>!", Main.ErrorColour);
				return;
			}

			var list = count <= 100;
			if (Bite().Text is {} argList)
			if (!bool.TryParse(argList, out list))
			{
				Log($"Invalid <{nameof(list)}>!", Main.ErrorColour);
				return;
			}

			List<int> rolls = [];
			var total = 0;
			for (var i = 0; i < count; i++)
			{
				var die = UnityEngine.Random.Range(1, faces);
				total += die;
				if (list)
					rolls.Add(die);
			}
			PrintToAll(
				$"{Sender.Name} has rolled {count}D{faces}.",
				Sender.Color
			);
			if (list)
				PrintToAll($"Rolls: {rolls.Join(delimiter: " + ")}");
			PrintToAll($"Total: {total}");
		}

		[Command]
		sealed class SubcommandCoin : Command
		{
			protected override List<Alias> Aliases => field ??= [
				new(this, "coin"), new(this, "flip"),
			];
			protected override List<Usage> Usages  => field ??= [
				new(Syntax: Primary, Desc: "Flips a coin"),
			];
			protected override void OnInvoke()
			{
				var choice = UnityEngine.Random.Range(0, 2) == 0 ? "Heads" : "Tails";
				PrintToAll(
					$"{Sender.Name} has flipped a coin.",
					Sender.Color
				);
				PrintToAll(
					$"Result: {choice}"
				);
			}
		}

		[Command]
		sealed class SubcommandColor : Command
		{
			protected override List<Alias> Aliases => field ??= [ new(this, "color") ];
			protected override List<Usage> Usages  => field ??= [
				new(Syntax: Primary, Desc: "Picks a random color"),
			];
			protected override void OnInvoke()
			{
				var color = RandomOf(Colour.AllPlayerColours);
				PrintToAll(
					$"{Sender.Name} has chosen a random color.",
					Sender.Color
				);
				PrintToAll(
					$"Chosen: {color.Label}",
					color
				);
			}
		}
		[Command]
		sealed class SubcommandPlayer : Command
		{
			protected override List<Alias> Aliases => field ??= [ new(this, "player") ];
			protected override List<Usage> Usages  => field ??= [
				new(Syntax: Primary, Desc: "Picks a random player"),
			];
			protected override void OnInvoke()
			{
				var player = RandomOf(PlayerManager.Instance.PlayersList);
				PrintToAll(
					$"{Sender.Name} has chosen a random player.",
					Sender.Color
				);
				PrintToAll(
					$"Chosen: {player.Name}",
					player.Color
				);
			}
		}

		[Command]
		sealed class SubcommandChoice : Command
		{
			protected override List<Alias> Aliases => field ??= [ new(this, "choice") ];
			protected override List<Usage> Usages  => field ??= [
				new(Syntax: $"{Primary} <choices...>", Desc: "Picks a random choice from a list"),
			];
			protected override void OnInvoke()
			{
				List<string> choices = [];
				while (Bite().Text is {} arg)
					choices.Add(arg);
				if (choices is [])
				{
					Log("Invalid arguments!", Main.ErrorColour);
					return;
				}

				var choice = RandomOf(choices);
				var list = "";
				foreach (var (i,v) in choices.Index())
				{
					var sep = "";
					if (i > 0)
					{
						if (choices.Count > 2)
							sep = ",";
						if (i == choices.Count)
							sep += " or";
						sep += " ";
					}
					var quot = "";
					if (v.Contains(' '))
						quot = "'";
					list += sep + quot + v + quot;
				}
				PrintToAll(
					$"{Sender.Name} has made a random choice.",
					Sender.Color
				);
				PrintToAll($"Options: {list}");
				PrintToAll($"Chosen: {choice}");
			}
		}

		[Command]
		sealed class SubcommandInteger : Command
		{
			protected override List<Alias> Aliases => field ??= [ new(this, "int") ];
			protected override List<Usage> Usages  => field ??= [
				new(Syntax: $"{Primary} <min>-<max>"),
				new(Syntax: $"{Primary} (min=1) <max>", Desc: "Picks a random integer, min and max inclusive"),
			];
			protected override void OnInvoke()
			{
				int max;
				string arg1, arg2 = null;
				arg1 = Bite().Text;
				if (arg1 is null or [])
				{
					LogUsageError();
					return;
				}
				if (arg1.Split('-') is [[_, ..] a1, [_, ..] a2])
					(arg1, arg2) = (a1, a2);
				if (!int.TryParse(arg1, out var min))
				{
					Log($"Invalid <{nameof(min)}>!", Main.ErrorColour);
					return;
				}

				arg2 ??= Bite().Text;
				if (arg2 is null or [])
					(min, max) = (1, min);
				else if (!int.TryParse(arg2, out max))
				{
					Log($"Invalid <{nameof(max)}>!", Main.ErrorColour);
					return;
				}
				if (max < min)
				{
					Log($"Invalid range!", Main.ErrorColour);
					return;
				}

				var choice = UnityEngine.Random.Range(min, max+1);
				PrintToAll(
					$"{Sender.Name} has chosen a random integer.",
					Sender.Color
				);
				PrintToAll($"Range: {min}-{max}");
				PrintToAll($"Chosen: {choice}");
			}
		}
	}

	[Command]
	sealed class StubCommandColor : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [
			new(this, "/<color>"),
			.. Colour.HandPlayerLabels.Select(label => new Alias(this, $"/{label}"))
		];
		protected override List<Usage> Usages => field ??= [ new(Syntax: $"{Primary} <message>", Desc: "Whispers the player on this color") ];
		protected override bool Echo => false;
	}
	[Command]
	sealed class CommandWhisper : Command
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/whisper"), new(this, "/w"), new(this, "/msg") ];
		protected override List<Usage> Usages => field ??=
		[
			new(Syntax: $"{Primary} <recipient> <message>", Desc: "Whispers a message to any player"),
		];
		protected override bool Echo => false;
		protected override void OnInvoke()
		{
			if (ExpectPlayer(out PlayerState recipient, $"<{nameof(recipient)}>"))
			if (ExpectRest())
			foreach (var receiver in Enumerable.Distinct([ Network.Player, recipient.NetworkPlayer ]))
				Chat.Instance.RPC(receiver, Chat.Instance.RPC_ChatWhisperMessage, Rest, recipient.ColorLabel);
		}
	}
	[Command]
	sealed class StubCommandTeam : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/team") ];
		protected override List<Usage> Usages => field ??= [ new(Syntax: $"{Primary} <message>", Desc: "Message everyone on your team") ];
	}
	[Command]
	sealed class StubCommandClear : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/clear") ];
		protected override List<Usage> Usages => field ??= [ new(Syntax: Primary, Desc: "Deletes all text from this tab") ];
		protected override bool Echo => false;
	}
	[Command]
	sealed class StubCommandFilter : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/filter"), new(this, "/nofilter") ];
		protected override List<Usage> Usages => field ??= [ new(Syntax: "/filter /nofilter", Desc: "Enable or disable chat filter") ];
	}

	[Command]
	sealed class StubCommandResetAllSaved : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/resetallsaved") ];
		protected override List<Usage> Usages => field ??= [ new(Syntax: Primary, Desc: "Resets all saved data (General, Controls, UI, etc)") ];
	}
	[Command]
	sealed class StubCommandRecompileSave : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/recompilesave") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: Primary, Desc: "Recompiles Lua and XML UI, saving") ];
	}
	[Command]
	sealed class StubCommandRecompile : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/recompile") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: Primary, Desc: "Recompiles Lua and XML UI without saving") ];
	}
	[Command]
	sealed class StubCommandVRResScale : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/vrresscale") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: $"{Primary} <float>", Desc: "Set value") ];
	}
	[Command]
	sealed class StubCommandThreading : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/threading") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: Primary, Desc: "Toggle value") ];
	}
	[Command]
	sealed class StubCommandDebug : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/debug") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: $"{Primary} (bool)", Desc: "Get or set value") ];
	}
	[Command]
	sealed class StubCommandLog : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/log") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: $"{Primary} (bool)", Desc: "Get or set value") ];
	}
	[Command]
	sealed class StubCommandMics : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/mics"), new(this, "/setmic") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: "/mics /setmic <int>", Desc: "List or switch microphone devices") ];
	}
	[Command]
	sealed class StubCommandNetworkTickRate : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/networktickrate") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: $"{Primary} (float)", Desc: "Get or set value") ];
	}
	[Command]
	sealed class StubCommandNetworkPackets : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/networkpackets") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: $"{Primary} (int)", Desc: "Get or set value") ];
	}
	[Command]
	sealed class StubCommandNetworkInterpolate : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/networkinterpolate") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: $"{Primary} (float)", Desc: "Get or set value") ];
	}
	[Command]
	sealed class StubCommandNetworkQuality : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/networkquality") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: $"{Primary} (int)", Desc: "Get or set value") ];
	}
	[Command]
	sealed class StubCommandNetworkBuffering : Command.Stub
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/networkbuffering") ];
		protected override List<Usage> Usages => field ??= [ new(Hide: Hide.Extra, Syntax: Primary, Desc: "Toggle value") ];
	}

	[Command]
	sealed class CommandDev : Command
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/dev") ];
		protected override List<Usage> Usages => field ??=
		[
			new(Hide: Hide.Extra, Syntax: Primary, Desc: "Enables the developer console tab"),
		];
		// bugfix: doesn't report invalid command
		protected override void OnInvoke()
			=> Chat.Instance.ShowDeveloperConsole(); // useless :)
	}

	[Command]
	sealed class CommandLoading : Command
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/loading"), new(this, "/%") ];
		protected override List<Usage> Usages => field ??=
		[
			new(Syntax: $"{Primary} (0-255)(%)", Desc: "Changes your loading percentage, 100%+ is invisible"),
		];
		protected override void OnInvoke()
		{
			byte percent = 100;
			if (Bite().Text is [_, ..] arg)
			{
				if (arg is [ ..var tmp, '%' ])
					arg = tmp;
				if (!byte.TryParse(arg, out percent))
				{
					Log("Percent must be >= 0 and <= 255!", Main.ErrorColour);
					return;
				}
			}
			PlayerManager.Instance.SetLoadingPercent(percent);
		}
	}
	[Command]
	sealed class CommandSys : Command
	{
		protected override List<Alias> Aliases => field ??= [ new(this, "/sys") ];
		protected override List<Usage> Usages => field ??=
		[
			new(Syntax: $"{Primary} <command>", Desc: "Executes a system console command inside this chat tab"),
		];
		protected override void OnInvoke()
		{
			if (ExpectRest())
				SystemConsole.Instance.ProcessCommand(Rest, false);
		}
	}

	[Command]
	sealed class CommandPX : Command.Dispatch
	{
		const string px = Main.PLUGIN_ABBR_LOWER;

		protected override List<Alias> Aliases => field ??= [ new(this, $"/{px}") ];

		protected override List<Usage> Usages => field ??=
		[
			new(Syntax: $"{Primary} [lua|settings] ...")
		];

		[Command]
		sealed class SubcommandLua : Command
		{
			protected override List<Alias> Aliases => field ??= [ new(this, "lua") ];
			protected override List<Usage> Usages => field ??=
			[
				new(Syntax: Primary, Desc: "Copies the last script executed by the mod to the clipboard"),
			];
			protected override void OnInvoke()
			{
				NGUITools.clipboard = Lua.Latest.Text;
				Log("Copied.", Main.PluginColour);
			}
		}

		[Command]
		sealed class SubcommandSettings : Command
		{
			protected override List<Alias> Aliases => field ??= [ new(this, "settings") ];
			protected override List<Usage> Usages => field ??=
			[
				new(Syntax: Primary, Desc: "Reloads the mod's settings file from disk"),
			];
			protected override void OnInvoke()
			{
				Settings.SettingAttribute.Load();
				Log("Reloaded settings file.", Main.PluginColour);
			}
		}

		[PowerCommand]
		sealed class SubcommandTest : Command
		{
			protected override List<Alias> Aliases => field ??= [ new(this, "test") ];
			protected override List<Usage> Usages => field ??= [];
			protected override void OnInvoke()
			{
				/* nop */
			}
		}
	}
}

