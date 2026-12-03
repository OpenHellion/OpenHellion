// ISocialClient.cs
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

using System.Threading.Tasks;

namespace OpenHellion.Social
{
	public interface ISocialClient
	{
		public struct Friend
		{
			public string PlayerId;

			public string DisplayName;
		}

		/// <returns>False when the player has to sign in.</returns>
		Task<bool> RestoreSession();

		Task SignIn(string email, string password);

		Task CreateAccount(string email, string password, string username, string displayName);

		Task<string> GetPlayerId();

		Task<string> GetDisplayName();

		Task<Friend[]> GetOnlineFriends();
	}
}
