namespace Unleashed.Patches;

[HarmonyPatch]
sealed class UZInviteFriendsX : UZMonoBehaviour
{
	[HarmonyPostfix]
	[HarmonyPatch(typeof(UIInviteFriends), nameof(UIInviteFriends.Start))]
	static void StartPostfix(UIInviteFriends __instance)
		=> __instance.GetOrAddComponent<UZInviteFriendsX>();
	void OnAltClick()
	{
		_ = this;
		UIDialog.ShowInput(
			"Enter Steam ID for user to invite",

			leftButtonText: "OK",
			leftButtonFunc: input =>
			{
				if (input is not [_, ..])
					return;
				Main.Catch(() => SteamLobbyManager.Instance.InviteToLobby(SteamManager.StringToSteamID(input)));
			},
			rightButtonText: "Cancel",
			rightButtonFunc: null
		);
	}
}
