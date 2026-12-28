using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using Conditional = System.Diagnostics.ConditionalAttribute;

namespace OpenHellion.Diagnostics
{
	public static partial class FlightRecorder
	{
		public enum FlightEventKind : byte
		{
			MessageDispatched,
			Spawned,
			Despawned,
			ParentChanged,
			AnchorChanged,
			PlayerStateChanged,
			SlowFrame,
			AssertionFailed
		}

		public struct FlightEvent
		{
			public int Sequence;
			public int Frame;
			public float UnscaledTime;
			public FlightEventKind Kind;
			public long Guid;
			public long OtherGuid;
			public string Detail;
		}

		private const int MessageCapacity = 512;

		private const int EventCapacity = 256;

		private static readonly FlightEvent[] _messages = new FlightEvent[MessageCapacity];

		private static readonly FlightEvent[] _events = new FlightEvent[EventCapacity];

		[AutoStaticsCleanup]
		private static int _recordedMessageCount;

		[AutoStaticsCleanup]
		private static int _recordedEventCount;

		private static IEnumerable<FlightEvent> StoredMessagesAndEvents => _messages.Take(Math.Min(_recordedMessageCount, MessageCapacity))
			.Concat(_events.Take(Math.Min(_recordedEventCount, EventCapacity)));

		[Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
		public static void Record(FlightEventKind kind, long guid, long otherGuid, string detail)
		{
			FlightEvent flightEvent = new FlightEvent
			{
				Sequence = _recordedMessageCount + _recordedEventCount,
				Frame = Time.frameCount,
				UnscaledTime = Time.unscaledTime,
				Kind = kind,
				Guid = guid,
				OtherGuid = otherGuid,
				Detail = detail
			};

			if (kind == FlightEventKind.MessageDispatched)
			{
				_messages[_recordedMessageCount++ % MessageCapacity] = flightEvent;
			}
			else
			{
				_events[_recordedEventCount++ % EventCapacity] = flightEvent;
			}
		}

		public static int CountSince(FlightEventKind kind, long guid, float sinceUnscaledTime)
		{
			return StoredMessagesAndEvents.Count(flightEvent => flightEvent.Kind == kind && flightEvent.Guid == guid && flightEvent.UnscaledTime >= sinceUnscaledTime);
		}

		public static FlightEvent[] LatestEvents(FlightEventKind kind, long guid, int count)
		{
			return StoredMessagesAndEvents.Where(flightEvent => flightEvent.Kind == kind && flightEvent.Guid == guid)
				.OrderBy(flightEvent => flightEvent.Sequence).TakeLast(count).ToArray();
		}

		public static void WriteTo(Action<string> writeLine)
		{
			FlightEvent[] storedMessagesAndEvents = StoredMessagesAndEvents.OrderBy(flightEvent => flightEvent.Sequence).ToArray();
			int oldestStoredMessageFrame = storedMessagesAndEvents.FirstOrDefault(flightEvent => flightEvent.Kind == FlightEventKind.MessageDispatched).Frame;
			int oldestStoredOtherEventFrame = storedMessagesAndEvents.FirstOrDefault(flightEvent => flightEvent.Kind != FlightEventKind.MessageDispatched).Frame;
			writeLine($"dispatched messages are kept from f{oldestStoredMessageFrame}, other events from f{oldestStoredOtherEventFrame}");
			foreach (FlightEvent flightEvent in storedMessagesAndEvents)
			{
				writeLine($"f{flightEvent.Frame} {flightEvent.UnscaledTime:F2}s {flightEvent.Kind} {flightEvent.Guid} {flightEvent.OtherGuid} {flightEvent.Detail}");
			}
		}
	}
}
