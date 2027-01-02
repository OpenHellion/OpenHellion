using System;
using OpenHellion;
using OpenHellion.Math;
using OpenHellion.Net;
using OpenHellion.Network.Messages;
using OpenHellion.Utility;
using UnityEngine;
using ZeroGravity.CharacterMovement;
using ZeroGravity.LevelDesign;

namespace ZeroGravity.Objects
{
	public abstract class SpaceObjectTransferable : SpaceObject
	{
		protected const float SendMovementInterval = 0.1f;

		protected const float ClaimTimeout = 0.3f;

		[SerializeField] protected TransitionTriggerHelper TransitionTrigger;

		private Vector3 _gravity;

		private SceneTriggerRoom _currentRoomTrigger;

		public SceneTriggerRoom EnterVesselRoomTrigger;

		private bool _gravitySet;

		protected bool IsDestroying;

		protected float SendMovementTime;

		protected float ClaimTime = float.NegativeInfinity;

		public Vector3 Gravity => Parent == null ? _gravity : Parent.transform.rotation * _gravity;

		public Vector3 GravityDirection =>
			Parent == null ? _gravity.normalized : Parent.transform.rotation * _gravity.normalized;

		public SceneTriggerRoom CurrentRoomTrigger
		{
			get => _currentRoomTrigger;
			set
			{
				_currentRoomTrigger = value;
				UpdateGravity();
				SetSoundEnvirontment(value);
				if (this is MyPlayer)
				{
					if (value != null)
					{
						(this as MyPlayer).Pressure = value.AirPressure;
					}
					else
					{
						(this as MyPlayer).Pressure = 0f;
					}

					if (value != null)
					{
						Globals.SoundEffect.SwitchAmbience(value.Ambience);
						Globals.SoundEffect.SetEnvironment(value.EnvironmentReverb);
					}
					else
					{
						Globals.SoundEffect.SwitchAmbience(SoundManager.SpaceAmbience);
						Globals.SoundEffect.SetEnvironment(SoundManager.SpaceEnvironment);
					}

					World.InGameGUI.HelmetHud.WarningsUpdate();
				}
			}
		}

		public bool IsInsideSpaceObject => Parent != null && Parent is SpaceObjectVessel;

		public void SetSoundEnvirontment(SceneTriggerRoom roomTrigger)
		{
			SoundEffect[] componentsInChildren = GetComponentsInChildren<SoundEffect>();
			foreach (SoundEffect soundEffect in componentsInChildren)
			{
				soundEffect.SetEnvironment(roomTrigger != null ? roomTrigger.EnvironmentReverb : string.Empty);
			}
		}

		private void UpdateGravity()
		{
			Vector3 gravity = _currentRoomTrigger != null && _currentRoomTrigger.UseGravity
				? _currentRoomTrigger.GravityForce
				: Vector3.zero;
			SetGravity(gravity);
		}

		public void SetGravity(Vector3 newGravity)
		{
			if (!_gravitySet || !_gravity.IsEpsilonEqual(newGravity, 0.0001f))
			{
				_gravitySet = true;
				Vector3 gravity = _gravity;
				_gravity = newGravity;
				OnGravityChanged(gravity);
			}
		}

		public abstract void EnterVessel(SpaceObjectVessel vessel);

		/// <summary>
		/// 	Trigger response for leaving a vessel's room triggers.
		/// </summary>
		public abstract void ExitVessel(bool forceExit);

		public abstract void DockedVesselParentChanged(SpaceObjectVessel vessel);

		public abstract void OnGravityChanged(Vector3 oldGravity);

		public virtual void RoomChanged(SceneTriggerRoom prevRoomTrigger)
		{
			UpdateGravity();
		}

		public void CheckRoomTrigger(SceneTriggerRoom trigger)
		{
			if (CurrentRoomTrigger != null && (trigger == null || CurrentRoomTrigger == trigger))
			{
				UpdateGravity();
			}
			else if (trigger == null && CurrentRoomTrigger == null)
			{
				UpdateGravity();
			}
		}

		protected void SendMovement(Rigidbody body)
		{
			SendMovementTime = Time.fixedTime;
			NetworkController.Send(new MoveObjectRequest
			{
				Guid = Guid,
				ParentGuid = Parent.Guid,
				Position = transform.localPosition.ToArray(),
				Rotation = transform.localRotation.ToArray(),
				Velocity = transform.parent.InverseTransformDirection(body.linearVelocity).ToArray(),
				AngularVelocity = transform.parent.InverseTransformDirection(body.angularVelocity).ToArray(),
				IsSimulated = !body.isKinematic
			});
		}

		protected void SendLeftVessel(SpaceObjectVessel mainVessel, Rigidbody body)
		{
			NetworkController.Send(new MoveObjectRequest
			{
				Guid = Guid,
				ParentGuid = PivotGuid.FromChildGuid(Guid),
				Position = (transform.position - mainVessel.transform.position).ToArray(),
				Rotation = transform.rotation.ToArray(),
				Velocity = body.linearVelocity.ToArray(),
				AngularVelocity = body.angularVelocity.ToArray(),
				IsSimulated = false
			});
		}

		protected ArtificialBody GetOrCreateReportedParent(long parentGuid, SpaceObjectType pivotType)
		{
			if (World.TryGetSpaceObject(parentGuid, out ArtificialBody reportedParent))
			{
				return reportedParent;
			}

			ArtificialBody bodyWeAreLeaving = Parent is SpaceObjectVessel vessel ? vessel.MainVessel : Parent as ArtificialBody;
			if (bodyWeAreLeaving == null || parentGuid != PivotGuid.FromChildGuid(Guid))
			{
				return null;
			}

			return Pivot.Create(pivotType, Guid, bodyWeAreLeaving, isMainObject: false);
		}

		protected virtual void OnDestroy()
		{
			IsDestroying = true;
		}

		public virtual void SetParentTransferableObjectsRoot()
		{
			transform.parent = Parent.TransferableObjectsRoot.transform;
		}
	}
}
