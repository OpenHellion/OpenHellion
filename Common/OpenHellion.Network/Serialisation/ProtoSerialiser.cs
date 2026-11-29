using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ProtoBuf;
using OpenHellion.Network.Messages;

namespace OpenHellion.Network.Serialisation
{
	/// <summary>
	/// 	Class for deserialisation of network messages.
	/// 	Handles safe deserialisation of packets from the server and processes statistics.
	/// </summary>
	public static class ProtoSerialiser
	{
		private class StatisticsHelper
		{
			public long ByteSum;

			public int PacketNumber;

			public long BytesSinceLastCheck;

			public StatisticsHelper(long bytes)
			{
				ByteSum = bytes;
				PacketNumber = 1;
				BytesSinceLastCheck = bytes;
			}
		}

		private static DateTime _statisticUpdateResetTime = DateTime.UtcNow;

		private static DateTime _lastStatisticUpdateTime;

		private static readonly Dictionary<Type, StatisticsHelper> _sentStatistics =
			new Dictionary<Type, StatisticsHelper>();

		private static readonly Dictionary<Type, StatisticsHelper> _receivedStatistics =
			new Dictionary<Type, StatisticsHelper>();

		public static string SentPacketStatistics { get; private set; }

		public static string ReceivedPacketStatistics { get; private set; }

		private const double StatisticsUpdateInterval = 1.0;

		/// <summary>
		/// 	Unpack data sent by the server.
		/// 	Reads the size of the message, then the message itself.
		/// </summary>
		/// <param name="stream">The stream to read from.</param>
		/// <param name="maxMessageSize">Max number of bytes to accept.</param>
		/// <exception cref="ArgumentException">If message is too large.</exception>
		/// <exception cref="InvalidDataException">If the frame arrived whole but could not be deserialised. The stream stays in sync.</exception>
		/// <exception cref="IOException">If the peer closed the connection.</exception>
		public static async Task<NetworkData> Unpack(Stream stream, int maxMessageSize, CancellationToken cancellationToken = default)
		{
			int dataRead = 0;
			int readSize;

			byte[] dataLengthBuffer = new byte[4];
			do
			{
				readSize = await stream.ReadAsync(dataLengthBuffer.AsMemory(dataRead, dataLengthBuffer.Length - dataRead), cancellationToken);
				if (readSize == 0)
				{
					throw new IOException(dataRead == 0
						? "Peer closed the connection between messages."
						: $"Peer closed the connection inside a message header, after {dataRead} of 4 bytes.");
				}

				dataRead += readSize;
			} while (dataRead < dataLengthBuffer.Length);

			uint dataLength = BinaryPrimitives.ReadUInt32LittleEndian(dataLengthBuffer);
			if (dataLength > maxMessageSize)
			{
				await SkipAsync(stream, dataLength, cancellationToken);

				throw new ArgumentException($"Message too large. Declared {dataLength}, maximum allowed is {maxMessageSize}.");
			}

			byte[] buffer = new byte[dataLength];
			dataRead = 0;
			do
			{
				readSize = await stream.ReadAsync(buffer.AsMemory(dataRead, buffer.Length - dataRead), cancellationToken);
				if (readSize == 0)
				{
					throw new IOException(
						$"Peer closed the connection inside a message body, after {dataRead} of {dataLength} bytes.");
				}

				dataRead += readSize;
			} while (dataRead < buffer.Length);

			using MemoryStream ms = new MemoryStream(buffer, 0, buffer.Length);
			NetworkData networkData;
			try
			{
				networkData = Serializer.Deserialize<NetworkData>(ms);
			}
			catch (Exception ex)
			{
				throw new InvalidDataException($"Unreadable {dataLength} byte message: {ex.GetType().Name}: {ex.Message}", ex);
			}

			ProcessStatistics(networkData, ms.Length, _receivedStatistics);
			return networkData;
		}

		/// <summary>
		/// 	Pack NetworkData into a binary array.
		/// </summary>
		public static async Task<byte[]> Pack(NetworkData data, CancellationToken cancellationToken = default)
		{
			await using MemoryStream ms = new MemoryStream();
			Serializer.Serialize(ms, data);
			ProcessStatistics(data, ms.Length, _sentStatistics);

			await using MemoryStream outMs = new MemoryStream();
			await outMs.WriteAsync(BitConverter.GetBytes((uint)ms.Length).AsMemory(0, 4), cancellationToken);
			await outMs.WriteAsync(ms.ToArray().AsMemory(0, (int)ms.Length), cancellationToken);
			await outMs.FlushAsync(cancellationToken);
			return outMs.ToArray();
		}

		/// <summary>
		/// 	Skips a specified number of bytes in the stream asynchronously.
		/// </summary>
		/// <param name="stream">Stream to skip on.</param>
		/// <param name="bytesToSkip">Bytes to skip.</param>
		/// <param name="cancellationToken"></param>
		/// <exception cref="EndOfStreamException">Stream ended unexpectedly.</exception>
		public static async Task SkipAsync(Stream stream, long bytesToSkip, CancellationToken cancellationToken = default)
		{
			if (bytesToSkip <= 0) return;

			if (stream.CanSeek)
			{
				long toSkip = System.Math.Min(stream.Length - stream.Position, bytesToSkip);
				stream.Seek(toSkip, SeekOrigin.Current);
				return;
			}

			const int discardBufferSize = 8192;
			byte[] discardBuffer = new byte[discardBufferSize];
			long remaining = bytesToSkip;
			while (remaining > 0)
			{
				int chunk = (int)System.Math.Min(discardBufferSize, remaining);
				int read = await stream.ReadAsync(discardBuffer.AsMemory(0, chunk), cancellationToken);
				if (read == 0)
				{
					throw new EndOfStreamException(
						$"Stream ended while skipping {bytesToSkip} bytes (skipped {bytesToSkip - remaining}).");
				}
				remaining -= read;
			}
		}

		private static void ProcessStatistics(NetworkData data, long bytes, Dictionary<Type, StatisticsHelper> stat)
		{
			lock (stat)
			{
				Type type = data.GetType();
				if (stat.TryGetValue(type, out var value))
				{
					value.ByteSum += bytes;
					value.PacketNumber++;
					value.BytesSinceLastCheck += bytes;
				}
				else
				{
					stat[type] = new StatisticsHelper(bytes);
				}

				if (!(DateTime.UtcNow.Subtract(_lastStatisticUpdateTime).TotalSeconds >= StatisticsUpdateInterval))
				{
					return;
				}

				TimeSpan timeSpan = DateTime.UtcNow.Subtract(_statisticUpdateResetTime);
				string text = (stat != _sentStatistics)
					? ("Received packets statistics (" + timeSpan.ToString("h':'mm':'ss") + "): \n")
					: ("Sent packets statistics (" + timeSpan.ToString("h':'mm':'ss") + "): \n");
				long num = 0L;
				string text2;
				foreach (KeyValuePair<Type, StatisticsHelper> item in stat
							 .OrderBy((KeyValuePair<Type, StatisticsHelper> m) => m.Value.ByteSum).Reverse())
				{
					text2 = text;
					text = text2 + item.Key.Name + ": " + item.Value.PacketNumber + " (" +
						   (item.Value.ByteSum / 1000f).ToString("##,0") + " kB), \n";
					item.Value.BytesSinceLastCheck = 0L;
					num += item.Value.ByteSum;
				}

				text2 = text;
				text = text2 + "-----------------------------------------\nTotal: " +
					   (num / 1000f).ToString("##,0") + " kB (avg: " +
					   (num / timeSpan.TotalSeconds / 1000.0).ToString("##,0") + " kB/s)";

				if (stat == _sentStatistics)
				{
					SentPacketStatistics = text;
				}
				else
				{
					ReceivedPacketStatistics = text;
				}

				_lastStatisticUpdateTime = DateTime.UtcNow;
			}
		}

		public static void ResetStatistics()
		{
			lock (_sentStatistics)
			lock (_receivedStatistics)
			{
				_sentStatistics.Clear();
				_receivedStatistics.Clear();
				_statisticUpdateResetTime = DateTime.UtcNow;
				_lastStatisticUpdateTime = DateTime.UtcNow;
				SentPacketStatistics = string.Empty;
				ReceivedPacketStatistics = string.Empty;
			}
		}
	}
}
