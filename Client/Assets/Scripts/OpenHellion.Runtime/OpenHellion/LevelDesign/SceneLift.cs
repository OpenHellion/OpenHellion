// SceneLift.cs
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

using System.Collections.Generic;
using UnityEngine;
using ZeroGravity.Objects;

namespace OpenHellion.LevelDesign
{
	[RequireComponent(typeof(BoxCollider))]
	public class SceneLift : MonoBehaviour
	{
		private BoxCollider _carryZone;

		private Animator _liftAnimator;

		private void Awake()
		{
			_carryZone = GetComponent<BoxCollider>();
			_liftAnimator = GetComponentInParent<Animator>(includeInactive: true);
			_liftAnimator.enabled = false;
		}

		private void FixedUpdate()
		{
			Vector3 liftPositionBeforeStep = transform.position;
			Vector3 carryZoneCenterBeforeStep = transform.TransformPoint(_carryZone.center);
			_liftAnimator.Update(Time.fixedDeltaTime);
			Vector3 liftMovement = transform.position - liftPositionBeforeStep;
			if (liftMovement == Vector3.zero)
			{
				return;
			}

			Vector3 carryZoneHalfExtents = Vector3.Scale(_carryZone.size, transform.lossyScale) / 2f;
			HashSet<SpaceObjectTransferable> carriedObjects = new HashSet<SpaceObjectTransferable>();
			foreach (Collider touchingCollider in Physics.OverlapBox(carryZoneCenterBeforeStep, carryZoneHalfExtents, transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore))
			{
				if (touchingCollider.TryGetComponent(out SpaceObjectTransferable touchingObject) && carriedObjects.Add(touchingObject))
				{
					touchingObject.transform.position += liftMovement;
				}
			}
		}
	}
}
