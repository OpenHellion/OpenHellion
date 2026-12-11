// DiscordProvider.cs
//
// Copyright (C) 2026, OpenHellion contributors
//
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with this program. If not, see <https://www.gnu.org/licenses/>.

using Discord;
using UnityEngine;
using static OpenHellion.Social.RichPresence.RichPresenceManager;

namespace OpenHellion.Social.RichPresence
{
	/// <seealso cref="SteamProvider"/>
	internal class DiscordProvider
	{
		private const long ClientId = 349114016968474626L;

		private Discord.Discord _discord;
		private ActivityManager _activityManager;
		private UserManager _userManager;

		internal bool Initialise()
		{
			// Init Discord API.
			try
			{
				_discord = new(ClientId, (ulong)CreateFlags.NoRequireDiscord);
			}
			catch (ResultException)
			{
				return false;
			}

			_discord.SetLogHook(LogLevel.Debug, (level, message) => { Debug.LogFormat("Log[{0}] {1}", level, message); });

			_activityManager = _discord.GetActivityManager();
			_userManager = _discord.GetUserManager();

			return TryUpdate();
		}

		internal bool TryUpdate()
		{
			try
			{
				_discord.RunCallbacks();
				return true;
			}
			catch (ResultException exception)
			{
				Debug.LogWarning($"Discord rich presence stopped because Discord returned {exception.Message}.");
				_discord.Dispose();
				return false;
			}
		}

		internal void Shutdown()
		{
			_discord?.Dispose();
		}

		internal void UpdateStatus(ActivityStatus status)
		{
			_activityManager?.UpdateActivity(new Activity
			{
				State = status.State,
				Details = status.Details,
				Assets = new()
				{
					LargeImage = status.LargeImageId,
					LargeText = status.LargeText,
					SmallImage = status.SmallImageId,
					SmallText = status.SmallText,
				},
				Party = new()
				{
					Id = string.Empty,
					Privacy = ActivityPartyPrivacy.Public,
					Size = new()
					{
						CurrentSize = status.PlayerCount,
						MaxSize = status.MaxPlayers,
					}
				}
			}, result => { });
		}

		internal string GetUsername()
		{
			User user;
			try
			{
				user = _userManager.GetCurrentUser();
			}
			catch (ResultException ex)
			{
				Debug.LogWarning("Error when getting discord user." + ex.Message);
				return null;
			}

			return user.Username;
		}
	}
}
