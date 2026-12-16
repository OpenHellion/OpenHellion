using System.Collections.Generic;
using System.Threading.Tasks;
using OpenHellion.Data;
using OpenHellion.Network.Messages;

namespace ZeroGravity.Objects;

public class SceneTriggerExecutor : IPersistantObject
{
	public int InSceneID;

	public Ship ParentShip;

	public int DefaultStateID;

	private int _stateID;

	public Dictionary<int, SceneTriggerExecutorState> States = new Dictionary<int, SceneTriggerExecutorState>();

	public long PlayerThatActivated;

	public ShipSpawnPoint SpawnPoint;

	public SceneTriggerExecutor Child;

	public SceneTriggerExecutor Parent;

	public Dictionary<int, SceneTriggerProximity> ProximityTriggers;

	public int StateID
	{
		get
		{
			return _stateID;
		}
		set
		{
			if (States.ContainsKey(value))
			{
				_stateID = value;
				if (Child != null)
				{
					Child._stateID = value;
				}
				else if (Parent != null)
				{
					Parent._stateID = value;
				}
			}
		}
	}

	public bool IsMerged => Child != null || Parent != null;

	public void MergeWith(SceneTriggerExecutor child)
	{
		if (child == null)
		{
			if (Child != null)
			{
				Child.Parent = null;
				Child = null;
			}
			if (Parent != null)
			{
				Parent.Child = null;
				Parent = null;
			}
		}
		else
		{
			Child = child;
			Child.Parent = this;
			Child.StateID = StateID;
		}
	}

	/// <summary>
	/// 	Populates the executor with states and sets the default state.
	/// </summary>
	/// <param name="states">A list of states to populate.</param>
	/// <param name="defaultStateID">StateID of the default state.</param>
	public void SetStates(List<SceneTriggerExecutorStateData> states, int defaultStateID)
	{
		foreach (SceneTriggerExecutorStateData st in states)
		{
			States.Add(st.StateID, new SceneTriggerExecutorState
			{
				StateID = st.StateID,
				PlayerDisconnectToStateID = st.PlayerDisconnectToStateID,
				PlayerDisconnectToStateImmediate = st.PlayerDisconnectToStateImmediate
			});
		}
		if (States.ContainsKey(defaultStateID))
		{
			DefaultStateID = defaultStateID;
			StateID = defaultStateID;
		}
	}

	/// <summary>
	/// 	Changes this executor's state if the request is valid.
	/// </summary>
	/// <param name="sender">The GUID of the player that activated the trigger.</param>
	/// <param name="request">The state change the client asked for.</param>
	public SceneTriggerExecutorDetails ChangeState(long sender, SceneTriggerExecutorDetails request)
	{
		Player pl = Server.Instance.GetPlayer(sender);
		long senderFakeGuid = pl?.FakeGuid ?? 0L;
		bool isFail = request.IsFail;

		if (request.ProximityTriggerID.HasValue)
		{
			if (ProximityTriggers == null || !ProximityTriggers.TryGetValue(request.ProximityTriggerID.Value, out SceneTriggerProximity value))
			{
				Debug.LogWarning($"SceneTriggerExecutor.ChangeState failed for player {sender} in scene {InSceneID} with state {StateID} to new state {request.NewStateID}. Proximity trigger not found.");
				return new SceneTriggerExecutorDetails
				{
					InSceneID = InSceneID,
					IsFail = true,
					CurrentStateID = StateID,
					NewStateID = request.NewStateID,
					PlayerThatActivated = senderFakeGuid
				};
			}
			bool containsGUID = value.ObjectsInTrigger.Contains(sender);
			if (request.ProximityIsEnter.Value)
			{
				if (!containsGUID)
				{
					value.ObjectsInTrigger.Add(sender);
				}
				if (value.ObjectsInTrigger.Count == 0)
				{
					isFail = true;
				}
			}
			else
			{
				if (containsGUID)
				{
					value.ObjectsInTrigger.Remove(sender);
				}
				if (value.ObjectsInTrigger.Count > 0)
				{
					isFail = true;
				}
			}
		}

		if (StateID == request.NewStateID && request.IsImmediate != true)
		{
			return new SceneTriggerExecutorDetails
			{
				InSceneID = InSceneID,
				IsFail = false,
				CurrentStateID = StateID,
				NewStateID = StateID,
				IsImmediate = true,
				PlayerThatActivated = PlayerThatActivated
			};
		}
		if (!States.ContainsKey(request.NewStateID))
		{
			isFail = true;
		}
		if (SpawnPoint != null && sender != 0 && ((SpawnPoint.Type == SpawnPointType.WithAuthorization && SpawnPoint.State == SpawnPointState.Locked) || (SpawnPoint.Player != null && SpawnPoint.Player != pl) || SpawnPoint.Player == null))
		{
			isFail = true;
		}

		SceneTriggerExecutorDetails reply = new SceneTriggerExecutorDetails
		{
			InSceneID = InSceneID,
			IsFail = isFail,
			CurrentStateID = StateID,
			NewStateID = request.NewStateID,
			IsImmediate = request.IsImmediate,
			PlayerThatActivated = senderFakeGuid
		};

		if (!isFail)
		{
			StateID = request.NewStateID;
			if (SpawnPoint is { Player: not null })
			{
				if (StateID == SpawnPoint.ExecutorStateID || (SpawnPoint.ExecutorOccupiedStateIDs != null && SpawnPoint.ExecutorOccupiedStateIDs.Contains(StateID)))
				{
					SpawnPoint.Player.IsInsideSpawnPoint = true;
					SpawnPoint.IsPlayerInSpawnPoint = true;
				}
				else
				{
					SpawnPoint.Player.IsInsideSpawnPoint = false;
					SpawnPoint.IsPlayerInSpawnPoint = false;
				}
			}
			PlayerThatActivated = senderFakeGuid;
		}
		else
		{
			Debug.LogWarning($"SceneTriggerExecutor.ChangeState failed for player {sender} in scene {InSceneID} with state {StateID} to new state {request.NewStateID}.");
		}

		return reply;
	}

	public SceneTriggerExecutorDetails RemovePlayerFromExecutor(Player pl)
	{
		if (PlayerThatActivated != pl.FakeGuid || !States.TryGetValue(_stateID, out SceneTriggerExecutorState value) || value.PlayerDisconnectToStateID == 0 || !States.ContainsKey(value.PlayerDisconnectToStateID))
		{
			return null;
		}
		return new SceneTriggerExecutorDetails
		{
			InSceneID = InSceneID,
			IsFail = false,
			CurrentStateID = StateID,
			NewStateID = value.PlayerDisconnectToStateID,
			IsImmediate = value.PlayerDisconnectToStateImmediate,
			PlayerThatActivated = 0L
		};
	}

	public SceneTriggerExecutorDetails RemovePlayerFromProximity(Player pl)
	{
		if (ProximityTriggers == null || ProximityTriggers.Count == 0)
		{
			return null;
		}
		SceneTriggerProximity proxEmptied = null;
		bool hasProxWithPlayer = false;
		foreach (KeyValuePair<int, SceneTriggerProximity> prox in ProximityTriggers)
		{
			if (prox.Value.ObjectsInTrigger.Contains(pl.Guid))
			{
				prox.Value.ObjectsInTrigger.Remove(pl.Guid);
				if (prox.Value.ObjectsInTrigger.Count == 0)
				{
					proxEmptied = prox.Value;
				}
			}
			if (prox.Value.ObjectsInTrigger.Count > 0)
			{
				hasProxWithPlayer = true;
			}
		}
		if (hasProxWithPlayer || proxEmptied == null || StateID != proxEmptied.ActiveStateID)
		{
			return null;
		}
		return new SceneTriggerExecutorDetails
		{
			InSceneID = InSceneID,
			IsFail = false,
			CurrentStateID = StateID,
			NewStateID = proxEmptied.InactiveStateID,
			PlayerThatActivated = 0L,
			ProximityTriggerID = proxEmptied.TriggerID,
			ProximityIsEnter = false
		};
	}

	public bool AreStatesEqual(SceneTriggerExecutor other)
	{
		return States.Count == other.States.Count;
	}

	public PersistenceObjectData GetPersistenceData()
	{
		return new PersistenceObjectDataExecutor
		{
			InSceneID = InSceneID,
			StateID = StateID,
			PlayerThatActivated = PlayerThatActivated
		};
	}

	public Task LoadPersistenceData(PersistenceObjectData persistenceData)
	{
		if (persistenceData is not PersistenceObjectDataExecutor data)
		{
			Debug.LogError("PersistenceObjectDataExecutor data is null");
			return Task.CompletedTask;
		}
		StateID = data.StateID;
		PlayerThatActivated = data.PlayerThatActivated;

		return Task.CompletedTask;
	}
}
