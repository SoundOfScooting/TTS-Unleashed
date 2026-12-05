using System.Runtime.CompilerServices;

namespace Unleashed.Context;

static class Invite
{
	[ModuleInitializer]
	internal static void ModuleInitializer()
		=> Events.OnStartConnected += OnStartConnected;
	static void OnStartConnected()
	{
		NetworkUI.Instance.GUIConnected
			.transform.Find("# Names/Name Grid/999 Invite")
			.GetOrAddComponent<UZInvite>();
	}
}

sealed class UZInvite : UZMonoBehaviour
{
	void OnAltClick()
	{
		_ = this;
		UIDialog.ShowInput(
			$"Enter Steam ID for user to invite",

			leftButtonText: "OK",
			leftButtonFunc: input =>
			{
				if (input is not [_, ..])
					return;
				SteamLobbyManager.Instance.InviteToLobby(SteamManager.StringToSteamID(input));
			},
			rightButtonText: "Cancel",
			rightButtonFunc: null
		);
	}
}