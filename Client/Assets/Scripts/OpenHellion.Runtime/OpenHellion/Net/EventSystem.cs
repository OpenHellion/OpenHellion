using System;
using System.Collections.Concurrent;
using OpenHellion.Diagnostics;
using UnityEngine;
using OpenHellion.Network.Messages;

namespace OpenHellion.Net
{
	/// <summary>
	/// 	Registry of listeners and dispatcher for received network data.
	/// </summary>
	public static class EventSystem
	{
		private static readonly ConcurrentDictionary<Type, Action<NetworkData>> _networkDataListeners = new();

		/// <summary>
		/// 	Add listener for custom events.
		/// </summary>
		public static void AddListener(Type group, Action<NetworkData> function)
		{
			if (_networkDataListeners.ContainsKey(group))
			{
				_networkDataListeners[group] += function;
			}
			else
			{
				_networkDataListeners[group] = function;
			}
		}

		/// <summary>
		/// 	Add listener for custom events.
		/// </summary>
		public static void AddListener<T>(Action<NetworkData> function)
		{
			if (_networkDataListeners.ContainsKey(typeof(T)))
			{
				_networkDataListeners[typeof(T)] += function;
			}
			else
			{
				_networkDataListeners[typeof(T)] = function;
			}
		}

		/// <summary>
		/// 	Remove listener for custom events.
		/// </summary>
		public static void RemoveListener(Type group, Action<NetworkData> function)
		{
			if (!_networkDataListeners.TryGetValue(group, out Action<NetworkData> listeners))
			{
				return;
			}

			listeners -= function;
			if (listeners == null)
			{
				_networkDataListeners.TryRemove(group, out _);
			}
			else
			{
				_networkDataListeners[group] = listeners;
			}
		}
		
		public static void RemoveListener<T>(Action<NetworkData> function)
		{
			RemoveListener(typeof(T), function);
		}

		/// <summary>
		/// 	Invoke the listener registered for a received message. Must be called on the main thread.
		/// </summary>
		internal static void Dispatch(NetworkData data)
		{
			FlightRecorder.Record(FlightRecorder.FlightEventKind.MessageDispatched, 0, 0, data.GetType().Name);
			if (_networkDataListeners.TryGetValue(data.GetType(), out Action<NetworkData> listener))
			{
				try
				{
					listener(data);
				}
				catch (Exception ex)
				{
					Debug.LogError($"Listener for {data.GetType().Name} threw, the remaining listeners for this message were skipped: {ex}");
				}
			}
			else
			{
				Debug.LogError("Listener is not registered for data:" + data.GetType() + data);
			}
		}
	}
}
