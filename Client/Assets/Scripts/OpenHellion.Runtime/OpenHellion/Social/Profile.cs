// Profile.cs
//
// Copyright (C) 2026, OpenHellion contributors
//
// SPDX-License-Identifier: GPL-3.0-or-later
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
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using OpenHellion.Data.Utility;
using OpenHellion.Social;
using UnityEngine;
using ZeroGravity;

namespace OpenHellion
{
	/// <summary>
	///		Lets players choose usernames and hash that username to create an id.
	/// 	Also store saved servers.
	/// </summary>
	/// <remarks>
	///		Temporary for as long as we don't have a social server.
	/// </remarks>
	public static class Profile
	{
		private const string FileName = "Profile.json";

		private struct SavedServer
		{
			public string IpAddress;

			public int GamePort;

			public int StatusPort;
		}

		private class ProfileFile
		{
			public string Username;

			public List<SavedServer> Servers;

			public List<SavedServer> FavouriteServers;
		}

		public static string Username;

		public static readonly List<ServerConnectionInfo> Servers = new();

		public static readonly List<ServerConnectionInfo> Favourites = new();

		public static Action OnRequireUsername;

		public static Action<Action> OnRequireSignIn;

		public static bool HasUsername => UsernameRules.IsValid(Username);

		public static bool HasIdentity => !PlayerId.IsNullOrEmpty();

		/// <summary>
		///		The id game servers know us by.
		/// </summary>
		public static string PlayerId;

		/// <summary>
		///		Turn a username into a stable id, so that the same name always resolves to the same player
		///		on every server.
		/// </summary>
		public static string DeriveId(string username)
		{
			using MD5 md5 = MD5.Create();
			return new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(username ?? string.Empty))).ToString();
		}

		public static void ToggleFavourite(ServerConnectionInfo server)
		{
			if (!Favourites.Remove(server))
			{
				Favourites.Add(server);
			}

			Save();
		}

		public static void Load()
		{
			Username = null;
			Servers.Clear();
			Favourites.Clear();

			if (!File.Exists(Path.Combine(Application.persistentDataPath, FileName)))
			{
				return;
			}

			try
			{
				ProfileFile file = JsonSerialiser.Load<ProfileFile>(Path.Combine(Application.persistentDataPath, FileName));
				if (file is null)
				{
					return;
				}

				Username = file.Username;
				if (file.Servers is not null)
				{
					Servers.AddRange(file.Servers.Select(static m => new ServerConnectionInfo
						{ IpAddress = m.IpAddress, GamePort = m.GamePort, StatusPort = m.StatusPort }));
				}

				if (file.FavouriteServers is not null)
				{
					Favourites.AddRange(file.FavouriteServers.Select(static m => new ServerConnectionInfo
						{ IpAddress = m.IpAddress, GamePort = m.GamePort, StatusPort = m.StatusPort }));
				}
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
			}
		}

		public static void Save()
		{
			try
			{
				JsonSerialiser.SerializeToFile(new ProfileFile
				{
					Username = Username,
					Servers = Servers.Select(static m => new SavedServer
						{ IpAddress = m.IpAddress, GamePort = m.GamePort, StatusPort = m.StatusPort }).ToList(),
					FavouriteServers = Favourites.Select(static m => new SavedServer
						{ IpAddress = m.IpAddress, GamePort = m.GamePort, StatusPort = m.StatusPort }).ToList()
				}, Path.Combine(Application.persistentDataPath, FileName));
			}
			catch (Exception ex)
			{
				Debug.LogException(ex);
			}
		}
	}
}
