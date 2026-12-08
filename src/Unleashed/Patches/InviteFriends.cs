namespace Unleashed.Patches;

[HarmonyPatch]
sealed class UIInviteFriendsX : UZMonoBehaviour
{
	[HarmonyPostfix]
	[HarmonyPatch(typeof(UIInviteFriends), nameof(UIInviteFriends.Start))]
	static void StartPostfix(UIInviteFriends __instance)
		=> __instance.GetOrAddComponent<UIInviteFriendsX>();
	void OnAltClick()
	{
		_ = this;
		UIDialog.ShowInput(
			"Enter Steam ID for user to invite",

			leftButtonText: "OK",
			leftButtonFunc: input =>
			{
				if (input is [_, ..])
				try
				{
					SteamLobbyManager.Instance.InviteToLobby(SteamManager.StringToSteamID(input));
				}
				catch (FormatException)
				{
					Chat.LogError($"Invalid Steam ID '{input}'");
				}
				catch (Exception e)
				{
					Main.Caught(e);
				}
			},
			rightButtonText: "Cancel",
			rightButtonFunc: null
		);
	}
}
