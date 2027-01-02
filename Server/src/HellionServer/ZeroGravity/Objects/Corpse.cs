using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using OpenHellion;
using OpenHellion.Network.Messages;
using OpenHellion.Math;
using OpenHellion.Simulation;
using OpenHellion.State;

namespace ZeroGravity.Objects;

public class Corpse : SpaceObjectTransferable, IClientOwnable
{
	public double DestroyTime = 120000.0;

	public static readonly double ArenaTimer = TimeSpan.FromMinutes(30.0).TotalMilliseconds;

	public static readonly double EmptyCorpseTimer = TimeSpan.FromMinutes(5.0).TotalMilliseconds;

	public static readonly double OutsideTimer = TimeSpan.FromHours(3.0).TotalMilliseconds;

	public static readonly double InsideModuleTimer = TimeSpan.FromHours(24.0).TotalMilliseconds;

	public long OwnerId { get; set; }

	public double OwnedSince { get; set; }

	public bool IsSimulated { get; set; }

	public Vector3D LocalVelocity { get; set; }

	public Vector3D AngularVelocity { get; set; }

	public double LastChangeTime { get; set; }

	private double _destroyAt;

	public Gender Gender;

	private SpaceObject _parent;

	public override SpaceObjectType ObjectType => SpaceObjectType.Corpse;

	public Inventory CorpseInventory { get; private set; }

	public override SpaceObject Parent
	{
		get
		{
			return _parent;
		}
		set
		{
			if (_parent != null)
			{
				Parent.Corpses.Remove(Guid);
			}
			_parent = value;
			if (_parent != null)
			{
				Parent.Corpses.Add(Guid);
			}
		}
	}

	public Corpse(Player player)
		: base(GUIDFactory.NextGuid(), player.LocalPosition, player.LocalRotation)
	{
		if (player.Parent is Pivot parent)
		{
			Parent = new Pivot(this, parent);
		}
		else
		{
			Parent = player.Parent;
		}
		LocalPosition = player.LocalPosition;
		LocalRotation = player.LocalRotation;
		CorpseInventory = player.PlayerInventory;
		Server.Instance.Add(this);
		CorpseInventory.ChangeParent(this);
		LastChangeTime = Server.SolarSystemTime;
		IsSimulated = true;
		if (Parent is SpaceObjectVessel)
		{
			DestroyTime = (Parent as SpaceObjectVessel).IsPrefabStationVessel ? ArenaTimer : InsideModuleTimer;
		}
		else
		{
			DestroyTime = OutsideTimer;
		}
		bool isCorpseEmpty = CorpseInventory.ItemInHands == null;
		if (CorpseInventory.CurrentOutfit is { } outfit)
		{
			foreach (InventorySlotRule inventorySlot in Server.Instance.SolarSystem.State.InventorySlots(outfit.GUID))
			{
				if (Inventory.ItemIn(outfit.GUID, inventorySlot.SlotId) != null)
				{
					isCorpseEmpty = false;
				}
			}
		}
		if (isCorpseEmpty)
		{
			DestroyTime = EmptyCorpseTimer;
		}
		if (DestroyTime > -1.0)
		{
			_destroyAt = Server.SolarSystemTime + DestroyTime / 1000.0;
			Server.Instance.SubscribeToTimer(UpdateTimer.TimerStep.Step_1_0_sec, DestroyWhenDue);
		}
		Gender = player.Gender;
	}

	private async Task DestroyWhenDue(double deltaTime)
	{
		if (CorpseInventory.ItemInHands == null && (CorpseInventory.CurrentOutfit is not { } outfit || Server.Instance.SolarSystem.State.InventorySlots(outfit.GUID).All(m => Inventory.ItemIn(outfit.GUID, m.SlotId) == null)))
		{
			_destroyAt = System.Math.Min(_destroyAt, Server.SolarSystemTime + EmptyCorpseTimer / 1000.0);
		}
		if (Server.SolarSystemTime >= _destroyAt)
		{
			await Destroy();
		}
	}

	public ObjectsInfoResponse.CorpseData GetCorpseData(Player pl)
	{
		return new ObjectsInfoResponse.CorpseData
		{
			Guid = Guid,
			Position = LocalPosition.ToFloatArray(),
			Rotation = LocalRotation.ToFloatArray(),
			ParentGUID = Parent == null ? 0 : Parent.Guid,
			Gender = Gender,
			DynamicObjects = DynamicObject.GetCarriedDetails(this, pl)
		};
	}

	public override async Task Destroy()
	{
		Server.Instance.UnsubscribeFromTimer(UpdateTimer.TimerStep.Step_1_0_sec, DestroyWhenDue);
		await base.Destroy();
		Server.Instance.SolarSystem.State.RemoveInventorySlots(Key);
	}
}
