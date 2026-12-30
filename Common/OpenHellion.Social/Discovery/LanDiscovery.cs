// LanDiscovery.cs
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
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace OpenHellion.Social.Discovery
{
	/// <summary>
	/// 	Send out information about a server on the local network. Lets local clients connect without adding the server to the server list.
	/// </summary>
	public static class LanDiscovery
	{
		public const int ServerExpiryMilliseconds = 5000;

		private const int AnnouncementIntervalMilliseconds = 1500;

		private const int Port = 6003;

		private static readonly IPAddress MulticastGroup = IPAddress.Parse("239.255.60.4");

		private static readonly byte[] Magic = Encoding.ASCII.GetBytes("OpenHellion");

		private static readonly int AnnouncementLength = Magic.Length + 2 * sizeof(ushort);

		public static async Task Announce(int gamePort, int statusPort,
			Action<IPAddress, SocketException> onInterfaceFailed, CancellationToken cancellation)
		{
			if (gamePort is < 1 or > ushort.MaxValue)
			{
				throw new ArgumentOutOfRangeException(nameof(gamePort), gamePort, "Not a port number.");
			}

			if (statusPort is < 1 or > ushort.MaxValue)
			{
				throw new ArgumentOutOfRangeException(nameof(statusPort), statusPort, "Not a port number.");
			}

			byte[] announcement = new byte[AnnouncementLength];
			Magic.CopyTo(announcement, 0);
			BinaryPrimitives.WriteUInt16BigEndian(announcement.AsSpan(Magic.Length), (ushort)gamePort);
			BinaryPrimitives.WriteUInt16BigEndian(announcement.AsSpan(Magic.Length + sizeof(ushort)), (ushort)statusPort);

			IPEndPoint multicastEndPoint = new(MulticastGroup, Port);
			using Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
			socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);

			while (!cancellation.IsCancellationRequested)
			{
				foreach (IPAddress interfaceAddress in FindMulticastAddresses())
				{
					try
					{
						socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface,
							interfaceAddress.GetAddressBytes());
						socket.SendTo(announcement, multicastEndPoint);
					}
					catch (SocketException fault)
					{
						bool nobodyListensOnLoopback = IPAddress.IsLoopback(interfaceAddress) &&
						                               fault.SocketErrorCode == SocketError.NetworkUnreachable;
						if (!nobodyListensOnLoopback)
						{
							onInterfaceFailed(interfaceAddress, fault);
						}
					}
				}

				try
				{
					await Task.Delay(AnnouncementIntervalMilliseconds, cancellation);
				}
				catch (OperationCanceledException)
				{
					return;
				}
			}
		}

		public static async Task Listen(Action<ServerConnectionInfo> onServerAnnounced,
			Action<IPAddress, SocketException> onInterfaceFailed, CancellationToken cancellation)
		{
			using Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
			socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
			socket.Bind(new IPEndPoint(IPAddress.Any, Port));

			foreach (IPAddress interfaceAddress in FindMulticastAddresses())
			{
				try
				{
					socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership,
						new MulticastOption(MulticastGroup, interfaceAddress));
				}
				catch (SocketException fault)
				{
					onInterfaceFailed(interfaceAddress, fault);
				}
			}

			using CancellationTokenRegistration closeSocketOnCancel = cancellation.Register(socket.Dispose);

			byte[] datagram = new byte[ushort.MaxValue];
			EndPoint anySender = new IPEndPoint(IPAddress.Any, 0);

			while (true)
			{
				SocketReceiveFromResult received;
				try
				{
					received = await socket.ReceiveFromAsync(new ArraySegment<byte>(datagram), SocketFlags.None, anySender);
				}
				catch (Exception) when (cancellation.IsCancellationRequested)
				{
					return;
				}

				if (cancellation.IsCancellationRequested)
				{
					return;
				}

				if (received.ReceivedBytes != AnnouncementLength || !datagram.AsSpan(0, Magic.Length).SequenceEqual(Magic))
				{
					continue;
				}

				onServerAnnounced(new ServerConnectionInfo
				{
					IpAddress = ((IPEndPoint)received.RemoteEndPoint).Address.ToString(),
					GamePort = BinaryPrimitives.ReadUInt16BigEndian(datagram.AsSpan(Magic.Length)),
					StatusPort = BinaryPrimitives.ReadUInt16BigEndian(datagram.AsSpan(Magic.Length + sizeof(ushort)))
				});
			}
		}

		private static IEnumerable<IPAddress> FindMulticastAddresses()
		{
			foreach (NetworkInterface networkInterface in NetworkInterface.GetAllNetworkInterfaces())
			{
				if (!networkInterface.SupportsMulticast ||
				    networkInterface.OperationalStatus is not (OperationalStatus.Up or OperationalStatus.Unknown))
				{
					continue;
				}

				foreach (UnicastIPAddressInformation unicastAddress in networkInterface.GetIPProperties().UnicastAddresses)
				{
					if (unicastAddress.Address.AddressFamily == AddressFamily.InterNetwork)
					{
						yield return unicastAddress.Address;
						break;
					}
				}
			}
		}
	}
}
