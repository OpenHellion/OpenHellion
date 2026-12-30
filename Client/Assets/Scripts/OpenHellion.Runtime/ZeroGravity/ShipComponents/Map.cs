using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using OpenHellion;
using OpenHellion.Map;
using OpenHellion.Network.Messages;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Scripting;
using UnityEngine.Serialization;
using OpenHellion.Data;
using OpenHellion.Math;
using ZeroGravity.Objects;

namespace ZeroGravity.ShipComponents
{
	public class Map : MonoBehaviour
	{
		[NonSerialized] public NavigationPanel NavPanel;

		public Dictionary<IMapMainObject, MapObject> AllMapObjects = new Dictionary<IMapMainObject, MapObject>();

		[NonSerialized] public Ship ParentShip;

		private bool _focusInitialised;

		[Title("Prefabs")] public GameObject MapObjectCelestial;

		public GameObject MapObjectAsteroid;

		public GameObject MapObjectShip;

		public GameObject MapObjectDebrisField;

		public GameObject MapObjectCustomOrbit;

		public GameObject MapObjectWarpEnd;

		[FormerlySerializedAs("MapObjectWarpStart")]
		public GameObject MapObjectWarpStartNear;

		public GameObject MapObjectWarpStartFar;

		public GameObject MapObjectFuzzuScan;

		public GameObject MapManeuverCourse;

		public GameObject ScanEffectPrefab;

		private GameObject _mapScanEffect;

		public Transform MapObjectsRoot;

		public Camera MapCamera;

		[NonSerialized] public MapObject MyShip;

		[NonSerialized] public MapObject Home;

		private MapObject _sun;

		[Title("Zoom")] public AnimationCurve PanCurve;

		public AnimationCurve ZoomCurve;

		public double Scale = 1.0;

		public double zoom = 1.0;

		public float zoomStep = 0.1f;

		public float ClosestSunScale = 10f;

		public bool Focusing;

		public Vector3D Focus;

		public float TransitionDuration = 0.5f;

		public float ZoomLerpSpeed = 1f;

		private float _transitionTimer;

		public MapObject FocusObject;

		private MapObject _oldFocusObject;

		public Collider IndicatorObject;

		public MapObject SelectedObject;

		public MapObject DraggingObject;

		public ManeuverCourse DraggingManeuver;

		public bool Dragging;

		public float MinZoom = 2f;

		public float MaxZoom = 70000f;

		[SerializeField] private float planetMaxZoom = 1f;

		[Title("ROTATE")] public GameObject CameraPitch;

		[SerializeField] private float pitch;

		public GameObject CameraYawn;

		[SerializeField] private float yaw;

		public float minPitch;

		public float maxPitch;

		[Range(1f, 10f)] public float RotationStrenght = 10f;

		public float RotationSmoothness = 10f;

		public List<MapObjectCustomOrbit> AllCustomOrbits = new List<MapObjectCustomOrbit>();

		public ManeuverCourse WarpManeuver;

		private float _doubleClickTimer = 0.5f;

		public Light Sunlight;

		private Ray _ray;

		private readonly Dictionary<(double, double, double), MapObjectFuzzyScan> _unidentifiedContacts =
			new Dictionary<(double, double, double), MapObjectFuzzyScan>();

		[NonSerialized] public HashSet<long> KnownSpawnRuleIDs = new HashSet<long>();

		public bool AllObjectsVisible;

		public bool IsInitializing = true;

		[NonSerialized] public List<MapObject> VesselsGroup = new List<MapObject>();

		[NonSerialized] public List<MapObject> SelectedVesselsGroup = new List<MapObject>();

		[RequiredMember]
		[SerializeField] private World _world;

		private void Start()
		{
			_mapScanEffect = Instantiate(ScanEffectPrefab, MapObjectsRoot);
			_mapScanEffect.name = "ScanEffect";
			_mapScanEffect.SetActive(value: false);
			_mapScanEffect.SetLayerRecursively("Map");
		}

		private void Update()
		{
			if (_doubleClickTimer != 0.5f)
			{
				_doubleClickTimer -= Time.deltaTime;
			}

			if (_doubleClickTimer < 0f)
			{
				_doubleClickTimer = 0.5f;
			}

			if (Focusing)
			{
				Scale = zoom;
			}
			else
			{
				Scale = MathHelper.Lerp(Scale, zoom, Time.deltaTime * ZoomLerpSpeed);
			}

			if (!Focusing && FocusObject != null)
			{
				Focus = FocusObject.TruePosition;
			}

			RaycastHit raycastHit = default;
			_ray = MapCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
			LayerMask layerMask = 8192;
			Debug.DrawRay(_ray.origin, _ray.direction * 100f, Color.magenta);
			if (!Focusing && !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
			{
				RaycastHit[] source = (from m in Physics.RaycastAll(_ray, float.PositiveInfinity, layerMask)
					where m.collider.GetComponentInParent<MapObject>() != null
					select m).ToArray();
				VesselsGroup = (from m in source.Select((Func<RaycastHit, MapObject>)((RaycastHit m) =>
						m.collider.GetComponentInParent<MapObjectVessel>()))
					where m?.MainObject != null
					orderby (m.TruePosition - (MyShip != null ? MyShip.TruePosition : Focus)).SqrMagnitude
					select m).ToList();
				raycastHit = (from m in source
					orderby m.collider.GetComponentInParent<MapObjectFixedPosition>() != null, (m.collider
							.GetComponentInParent<MapObject>().TruePosition - (MyShip != null ? MyShip.TruePosition : Focus))
						.SqrMagnitude
					select m).FirstOrDefault();
				if (raycastHit.collider != null)
				{
					if (IndicatorObject == null)
					{
						IndicatorObject = raycastHit.collider;
						OnHover(IndicatorObject);
					}
					else if (IndicatorObject != raycastHit.collider && !Dragging)
					{
						OnUnhover(IndicatorObject);
						IndicatorObject = raycastHit.collider;
						OnHover(IndicatorObject);
					}

					if (Mouse.current.leftButton.wasPressedThisFrame &&
					    !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
					{
						OnClick(IndicatorObject);
						Dragging = true;
						if (_doubleClickTimer < 0.5f)
						{
							OnDoubleClick(IndicatorObject);
							OnRelease(IndicatorObject);
							Dragging = false;
						}

						_doubleClickTimer -= Time.deltaTime;
					}

					if (Mouse.current.rightButton.wasPressedThisFrame &&
					    !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
					{
						OnRightClick(IndicatorObject);
					}

					if (Mouse.current.leftButton.wasReleasedThisFrame)
					{
						OnRelease(IndicatorObject);
						Dragging = false;
					}
				}
				else
				{
					if (IndicatorObject != null && !Dragging)
					{
						OnUnhover(IndicatorObject);
						IndicatorObject = null;
					}

					if (Mouse.current.leftButton.wasPressedThisFrame &&
					    !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
					{
						OnClick(null);
					}

					if (Mouse.current.leftButton.wasReleasedThisFrame)
					{
						if (IndicatorObject != null)
						{
							OnUnhover(IndicatorObject);
							OnRelease(IndicatorObject);
						}

						Dragging = false;
					}
				}

				if (DraggingObject != null && DraggingObject.IsDragging)
				{
					DraggingObject.Dragging(_ray);
				}

				if (DraggingManeuver != null && DraggingManeuver.IsDragging)
				{
					DraggingManeuver.Dragging(_ray);
				}
			}

			// Map zoom.
			if (Mouse.current.scroll.y.ReadValue().IsNotEpsilonZero() &&
			    !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
			{
				float axis = Mouse.current.scroll.y.ReadValue();
				if (axis > 0f)
				{
					zoom *= 1f + zoomStep;
				}
				else if (axis < 0f)
				{
					zoom /= 1f + zoomStep;
				}

				zoom = MathHelper.Clamp(zoom, MinZoom, Mathf.Clamp(planetMaxZoom, 0f, MaxZoom));
			}

			// Map controls.
			if (Mouse.current.rightButton.isPressed &&
			    !UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
			{
				float horizontalMouse = Mouse.current.delta.x.ReadValue() * 0.1f;
				float verticalMouse = Mouse.current.delta.y.ReadValue() * 0.1f;
				if (horizontalMouse.IsNotEpsilonZero() || verticalMouse.IsNotEpsilonZero())
				{
					if (Keyboard.current.leftCtrlKey.isPressed)
					{
						if (SelectedObject is MapObjectShip)
						{
							MapObjectShip mapObjectShip = SelectedObject as MapObjectShip;
							if (mapObjectShip.ScanningCone != null &&
							    mapObjectShip.ScanningCone.activeInHierarchy == true)
							{
								float scanningConePitch = (NavPanel.PitchAngle - verticalMouse + 360f) % 360f;
								float scanningConeYaw = (NavPanel.YawAngle + horizontalMouse + 360f) % 360f;
								NavPanel.SetScanningConePitch(scanningConePitch);
								NavPanel.SetScanningConeYaw(scanningConeYaw);
							}
						}
					}
					else
					{
						pitch += verticalMouse * RotationStrenght;
						yaw += horizontalMouse * RotationStrenght;
						pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
					}
				}
			}

			// Handle rotation.
			RotateCamera();

			if (_mapScanEffect.activeInHierarchy)
			{
				_mapScanEffect.transform.position = MyShip.Position.transform.position;
				_mapScanEffect.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f) * ((float)Scale / 1500f);
			}

			Sunlight.transform.forward = -_sun.Position.position;
		}

		public void OnHover(Collider collider)
		{
			string empty = string.Empty;
			MapIndicator component = collider.GetComponent<MapIndicator>();
			if (component != null)
			{
				component.SetIndicator(MapIndicator.IndicatorAction.hover);
				empty = component.name;
			}

			MapObject componentInParent = collider.GetComponentInParent<MapObject>();
			if (componentInParent != null)
			{
				if (componentInParent is MapObjectCelestial)
				{
					(componentInParent as MapObjectCelestial).ShowGravityInfluence();
				}

				empty = componentInParent.name;
				if (VesselsGroup.Count == 0)
				{
					NavPanel.ShowHoverInfo(new List<MapObject> { componentInParent });
				}
				else
				{
					NavPanel.ShowHoverInfo(VesselsGroup);
				}
			}
		}

		public void OnUnhover(Collider collider)
		{
			string empty = string.Empty;
			MapIndicator component = collider.GetComponent<MapIndicator>();
			if (component != null)
			{
				component.SetIndicator(MapIndicator.IndicatorAction.unhover);
				empty = component.name;
			}

			MapObject componentInParent = collider.GetComponentInParent<MapObject>();
			if (componentInParent != null)
			{
				if (componentInParent is MapObjectCelestial && componentInParent != SelectedObject)
				{
					(componentInParent as MapObjectCelestial).HideGravityInfluence();
				}

				empty = componentInParent.name;
			}

			NavPanel.HideHoverInfo();
		}

		public void OnClick(Collider collider)
		{
			if (collider == null)
			{
				UnselectMapObject(SelectedObject);
				SelectMapObject(null);
				return;
			}

			MapIndicator component = collider.GetComponent<MapIndicator>();
			if (component != null)
			{
				component.SetIndicator(MapIndicator.IndicatorAction.click);
			}

			MapObject componentInParent = collider.GetComponentInParent<MapObject>();
			if (componentInParent != null && componentInParent.CanBeDragged && !Dragging)
			{
				DraggingObject = componentInParent;
				DraggingObject.StartDragging(IndicatorObject.gameObject, _ray);
			}

			ManeuverCourse componentInParent2 = collider.GetComponentInParent<ManeuverCourse>();
			if (componentInParent2 != null && !Dragging)
			{
				DraggingManeuver = componentInParent2;
				DraggingManeuver.StartDragging(IndicatorObject.gameObject, _ray);
			}
		}

		public void OnRelease(Collider collider)
		{
			MapIndicator component = collider.GetComponent<MapIndicator>();
			if (component != null)
			{
				component.SetIndicator(MapIndicator.IndicatorAction.release);
			}

			MapObject componentInParent = collider.GetComponentInParent<MapObject>();
			if (componentInParent != null)
			{
				SelectMapObject(componentInParent);
			}

			if (DraggingObject != null && DraggingObject.IsDragging)
			{
				DraggingObject.StopDragging();
				DraggingObject = null;
			}

			if (DraggingManeuver != null && DraggingManeuver.IsDragging)
			{
				DraggingManeuver.StopDragging();
				DraggingManeuver = null;
			}
		}

		public void OnDoubleClick(Collider collider)
		{
			MapObject mapObject = collider.GetComponentInParent<MapObject>();
			if (!(mapObject != null))
			{
				return;
			}

			if (mapObject is MapObjectCustomOrbit)
			{
				FocusToObject(AllMapObjects.FirstOrDefault((KeyValuePair<IMapMainObject, MapObject> m) =>
					m.Key == _world.SolarSystem.FindCelestialBody((mapObject as MapObjectCustomOrbit).Orbit.Parent.Guid)).Value);
			}
			else
			{
				FocusToObject(mapObject);
			}
		}

		public void OnRightClick(Collider collider)
		{
			if (collider == null)
			{
				return;
			}

			MapObjectShip mapObjectShip = SelectedObject as MapObjectShip;
			if (collider != null && mapObjectShip?.ScanningCone?.activeInHierarchy == true)
			{
				MapObject componentInParent = collider.GetComponentInParent<MapObject>();
				if (componentInParent != null)
				{
					Quaternion quaternion = Quaternion.FromToRotation(Vector3.forward,
						(componentInParent.TruePosition - mapObjectShip.MainObject.Position).ToVector3());
					NavPanel.SetScanningConePitch(quaternion.eulerAngles.x);
					NavPanel.SetScanningConeYaw(quaternion.eulerAngles.y);
				}
			}
		}

		public void SelectMapObject(MapObject obj)
		{
			if (obj != null)
			{
				obj.UpdateVisibility();
			}

			if (SelectedObject != null)
			{
				UnselectMapObject(SelectedObject);
			}

			SelectedObject = obj;
			if (VesselsGroup.Contains(SelectedObject))
			{
				SelectedVesselsGroup = VesselsGroup;
			}

			if (VesselsGroup.Count > 1 && VesselsGroup.Contains(obj))
			{
				NavPanel.ActivateOther(3);
			}
			else
			{
				NavPanel.ActivateOther(0);
			}

			if (SelectedObject is MapObjectCelestial)
			{
				(SelectedObject as MapObjectCelestial).ShowGravityInfluence();
			}
		}

		public void UnselectMapObject(MapObject obj)
		{
			if (obj is MapObjectCelestial && IndicatorObject != obj)
			{
				(obj as MapObjectCelestial).HideGravityInfluence();
			}
		}

		public void OnInteract(Ship myParentShip)
		{
			ParentShip = myParentShip;
			_focusInitialised = false;
			NavPanel = _world.InWorldPanels.Navigation;
			NavPanel.gameObject.SetActive(value: true);
			gameObject.SetActive(value: true);
			MapCamera.enabled = true;
			MyPlayer.Instance.FpsController.MainCamera.enabled = false;
			MyPlayer.Instance.FpsController.NearCamera.enabled = false;
			MyPlayer.Instance.FpsController.FarCamera.enabled = false;
			MyPlayer.Instance.PlanetsCameraRoot.gameObject.SetActive(value: false);
			MyPlayer.Instance.SunCameraRoot.gameObject.SetActive(value: false);
			_world.InGameGUI.QuestIndicators.ToggleMapIndicators(mapIsOpen: true);
			_world.InGameGUI.QuestIndicators.AddMarkersOnMap();

			foreach (MapObject value2 in AllMapObjects.Values)
			{
				value2.UpdateVisibility();
			}

			NavPanel.OnInteract(myParentShip);
			Globals.ToggleCursor(true);
			_world.InGameGUI.OverlayCanvasIsOn = true;

			InitialiseFocus();
		}

		public void ApplyKnownVessels(Dictionary<long, MapItemData> knownVessels)
		{
			foreach (MapItemData item in AllMapObjects.Keys.OfType<MapItemData>().Where((MapItemData m) => !knownVessels.ContainsKey(m.Guid)).ToList())
			{
				RemoveMapObject(item);
			}

			foreach (MapItemData item in knownVessels.Values)
			{
				if (AllMapObjects.TryGetValue(item, out MapObject mapObject))
				{
					if (mapObject.isActiveAndEnabled)
					{
						mapObject.SetOrbit();
					}
				}
				else
				{
					InitialiseMapObject(item);
				}
			}

			if (gameObject.activeInHierarchy)
			{
				_world.InGameGUI.QuestIndicators.AddMarkersOnMap();
			}

			IsInitializing = false;
			InitialiseFocus();
		}

		/// <summary>
		/// 	Shows the spheres the server sends for echoes too weak to locate. A sphere is created once and fades out on
		/// 	its own over its remaining lifetime; one the server no longer sends is removed.
		/// </summary>
		public void ApplyUnidentifiedContacts(KnownVesselsMessage.UnidentifiedContact[] contacts)
		{
			HashSet<(double, double, double)> receivedCentres = new HashSet<(double, double, double)>();
			foreach (KnownVesselsMessage.UnidentifiedContact contact in contacts)
			{
				(double, double, double) centre = (contact.Centre[0], contact.Centre[1], contact.Centre[2]);
				receivedCentres.Add(centre);
				if (_unidentifiedContacts.ContainsKey(centre))
				{
					continue;
				}

				GameObject sphereObject = Instantiate(MapObjectFuzzuScan, MapObjectsRoot);
				sphereObject.name = Localization.UnidentifiedObject.ToUpper();
				MapObjectFuzzyScan sphere = sphereObject.GetComponent<MapObjectFuzzyScan>();
				sphere.OnCreate(_world, null);
				sphere.FixedPosition = contact.Centre.ToVector3D();
				sphere.MinMaxScale = (contact.Radius * 2.0 - sphere.MinScale) / (sphere.MaxScale - sphere.MinScale);
				sphere.TimeToLive = contact.RemainingLifetimeSeconds;
				sphere.Description = Localization.UnidentifiedObjectDescription;
				sphereObject.Activate(true);
				_unidentifiedContacts[centre] = sphere;
			}

			foreach ((double, double, double) centre in _unidentifiedContacts.Keys.Where(m => !receivedCentres.Contains(m)).ToList())
			{
				if (_unidentifiedContacts[centre] != null)
				{
					Destroy(_unidentifiedContacts[centre].gameObject);
				}

				_unidentifiedContacts.Remove(centre);
			}
		}

		/// <summary>
		/// 	Runs the focus/selection setup that needs the player's own ship to exist on the map. The
		/// 	ship arrives in the first map snapshot, so this is deferred until then.
		/// </summary>
		private void InitialiseFocus()
		{
			if (_focusInitialised || ParentShip == null)
			{
				return;
			}

			MyShip = AllMapObjects.FirstOrDefault((KeyValuePair<IMapMainObject, MapObject> m) =>
				m.Key.Guid == ParentShip.Guid).Value;
			if (MyShip == null)
			{
				return;
			}

			_focusInitialised = true;
			if (FocusObject == null)
			{
				FocusObject = MyShip;
			}

			planetMaxZoom = 8.45228E+09f / FocusObject.Radius * ClosestSunScale;
			SpaceObjectVessel homeVessel = _world.GetSpaceObject<SpaceObjectVessel>(MyPlayer.Instance.HomeStationGUID);
			if (homeVessel != null)
			{
				Home = AllMapObjects.FirstOrDefault((KeyValuePair<IMapMainObject, MapObject> m) =>
					m.Key.Guid == homeVessel.Guid || m.Key.Guid == homeVessel.MainVessel.Guid).Value;
			}

			SelectMapObject(FocusObject);
			_oldFocusObject = SelectedObject;
			if (FocusObject == MyShip && FocusObject.MainObject.ParentCelesitalBody != null)
			{
				zoom = 8452280000.0 / FocusObject.MainObject.ParentCelesitalBody.Radius * ClosestSunScale / 2.0;
			}
		}

		public void OnDetach()
		{
			gameObject.SetActive(value: false);
			MapCamera.enabled = false;
			MyPlayer.Instance.FpsController.MainCamera.enabled = true;
			MyPlayer.Instance.FpsController.NearCamera.enabled = true;
			MyPlayer.Instance.FpsController.FarCamera.enabled = true;
			MyPlayer.Instance.PlanetsCameraRoot.gameObject.SetActive(value: true);
			MyPlayer.Instance.SunCameraRoot.gameObject.SetActive(value: true);
			NavPanel.OnDetach();
			Globals.ToggleCursor(false);
			_world.InGameGUI.OverlayCanvasIsOn = false;
			_world.InGameGUI.QuestIndicators.RemoveMarkersOnMap();
			_world.InGameGUI.QuestIndicators.ToggleMapIndicators(mapIsOpen: false);
		}

		public void InitialiseMapObject(IMapMainObject obj, CelestialBodyData cbd = null)
		{
			if (obj is CelestialBody celestialBody)
			{
				GameObject celestialBodyObject = Instantiate(MapObjectCelestial, MapObjectsRoot);
				celestialBodyObject.name = celestialBody.Name;
				MapObjectCelestial mapObjectCelestial = celestialBodyObject.GetComponent<MapObjectCelestial>();
				mapObjectCelestial.OnCreate(_world, celestialBody);
				mapObjectCelestial.CelestialBodyData = cbd;
				if (celestialBody.Guid == 1)
				{
					_sun = mapObjectCelestial;
				}
				mapObjectCelestial.UpdateVisibility();
				AllMapObjects[celestialBody] = mapObjectCelestial;
			}
			else if (obj is MapItemData item)
			{
				GameObject prefab = item.Type == SpaceObjectType.Asteroid ? MapObjectAsteroid : MapObjectShip;
				GameObject itemObject = Instantiate(prefab, MapObjectsRoot);
				itemObject.name = item.Name;
				MapObject mapObject = itemObject.GetComponent<MapObject>();
				mapObject.OnCreate(_world, item);
				if (item.Guid == MyPlayer.Instance.HomeStationGUID)
				{
					Home = mapObject;
				}

				if (item.Orbit is { Parent: null })
				{
					Debug.LogWarning("Map object orbit has no parent.");
				}

				mapObject.UpdateObject();
				mapObject.UpdateVisibility();
				AllMapObjects[item] = mapObject;
			}
			else if (obj is DebrisField debrisField)
			{
				GameObject debrisFieldObject = Instantiate(MapObjectDebrisField, MapObjectsRoot);
				debrisFieldObject.name = debrisField.Name;
				MapObjectDebrisField mapObjectDebrisField = debrisFieldObject.GetComponent<MapObjectDebrisField>();
				mapObjectDebrisField.OnCreate(_world, debrisField);
				mapObjectDebrisField.UpdateVisibility();
				AllMapObjects[debrisField] = mapObjectDebrisField;
			}
		}

		public void RemoveMapObject(IMapMainObject obj)
		{
			if (AllMapObjects.TryGetValue(obj, out var value) && value != null)
			{
				_world.InGameGUI.QuestIndicators.RemoveMarkersOnMap();
				Destroy(value.gameObject);
			}

			AllMapObjects.Remove(obj);
		}

		private IEnumerator UpdateFocus()
		{
			planetMaxZoom = 8.45228E+09f / FocusObject.Radius * ClosestSunScale;
			if (_oldFocusObject == FocusObject)
			{
				Focus = FocusObject.TruePosition;
			}
			else if (FocusObject != _oldFocusObject && !Focusing)
			{
				Focusing = true;
				Vector3D startPosition = Vector3D.Zero;
				float startZoom = (float)zoom;
				if (_oldFocusObject != null)
				{
					startPosition = _oldFocusObject.TruePosition;
				}

				while (_transitionTimer < TransitionDuration)
				{
					if (zoom > planetMaxZoom)
					{
						zoom = startZoom * Mathf.Pow(planetMaxZoom / startZoom,
							ZoomCurve.Evaluate(_transitionTimer / TransitionDuration));
					}

					Focus = Vector3D.Lerp(startPosition, FocusObject.TruePosition,
						PanCurve.Evaluate(_transitionTimer / TransitionDuration));
					_transitionTimer += Time.deltaTime;
					yield return null;
				}

				_transitionTimer = 0f;
				if (startZoom > planetMaxZoom)
				{
					zoom = planetMaxZoom;
				}

				_oldFocusObject = FocusObject;
				Focus = FocusObject.TruePosition;
				Focusing = false;
			}

			Focusing = false;
		}

		private void RotateCamera()
		{
			if (CameraPitch.transform.localRotation.IsEpsilonEqual(Quaternion.Euler(0f - pitch, 0f, 0f), 1E-05f))
			{
				CameraPitch.transform.localRotation = Quaternion.Euler(0f - pitch, 0f, 0f);
			}
			else
			{
				CameraPitch.transform.localRotation = Quaternion.Lerp(CameraPitch.transform.localRotation,
					Quaternion.Euler(0f - pitch, 0f, 0f), Time.deltaTime * RotationSmoothness);
			}

			if (CameraYawn.transform.localRotation.IsEpsilonEqual(Quaternion.Euler(0f, yaw, 0f), 1E-05f))
			{
				CameraYawn.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
			}
			else
			{
				CameraYawn.transform.localRotation = Quaternion.Lerp(CameraYawn.transform.localRotation,
					Quaternion.Euler(0f, yaw, 0f), Time.deltaTime * RotationSmoothness);
			}
		}

		public void FocusToObject(MapObject obj)
		{
			if (!Focusing)
			{
				obj.UpdateVisibility();
				FocusObject = obj;
				StartCoroutine(UpdateFocus());
			}
		}

		public void FocusToParentVessel()
		{
			FocusObject = MyShip;
			SelectedObject = MyShip;
			StartCoroutine(UpdateFocus());
			MyShip.UpdateVisibility();
		}

		public void FocusToHome()
		{
			if (Home != null)
			{
				SelectedObject = Home;
				FocusObject = Home;
				StartCoroutine(UpdateFocus());
			}
		}

		public void CreateCustomOrbit(bool useParentNameInName = true, string orbitName = "CustomOrbit")
		{
			if (SelectedObject is MapObjectCelestial)
			{
				GameObject customOrbitObject = Instantiate(MapObjectCustomOrbit, MapObjectsRoot);
				if (useParentNameInName)
				{
					customOrbitObject.name = orbitName + " around " + SelectedObject.name;
				}
				else
				{
					customOrbitObject.name = orbitName;
				}

				MapObjectCustomOrbit newCustomOrbit = customOrbitObject.GetComponent<MapObjectCustomOrbit>();
				newCustomOrbit.OnCreate(_world, null);
				customOrbitObject.SetActive(true);
				AllCustomOrbits.Add(newCustomOrbit);
				newCustomOrbit.CreateOrbit(SelectedObject);
				newCustomOrbit.CreateVisual();
				SelectMapObject(newCustomOrbit);
				FocusToObject(AllMapObjects.FirstOrDefault((KeyValuePair<IMapMainObject, MapObject> m) =>
					m.Key == _world.SolarSystem.FindCelestialBody(newCustomOrbit.Orbit.Parent.Guid)).Value);
			}
		}

		public void RemoveCustomOrbit()
		{
			if (SelectedObject is MapObjectCustomOrbit)
			{
				AllCustomOrbits.Remove(SelectedObject as MapObjectCustomOrbit);
				SelectedObject.gameObject.DestroyAll();
				SelectedObject = null;
			}
		}

		public void CreateManeuverCourse()
		{
			if (MyShip != null && MyShip.Orbit != null && SelectedObject != null && SelectedObject != MyShip && !(SelectedObject is MapObjectCelestial))
			{
				RemoveManeuverCourse();
				GameObject gameObject = Instantiate(MapManeuverCourse, MapObjectsRoot);
				gameObject.SetLayerRecursively("Map");
				gameObject.name = "Warp Maneuver";
				WarpManeuver = gameObject.GetComponent<ManeuverCourse>();
				WarpManeuver.MyShipOrbit = MyShip.Orbit;
				WarpManeuver.EndOrbit = SelectedObject.Orbit;
				if (SelectedObject.MainObject is MapItemData targetItem)
				{
					WarpManeuver.TargetGuid = targetItem.Guid;
					WarpManeuver.TargetType = targetItem.Type;
				}

				WarpManeuver.Initialize(_world);
			}
		}

		public void RemoveManeuverCourse()
		{
			if (WarpManeuver != null)
			{
				Destroy(WarpManeuver.gameObject);
				WarpManeuver = null;
			}
		}

		public void InitializeManeuverCourse()
		{
			ParentShip.SendManeuverCourseRequest();
		}

		public ManeuverCourseRequest GetManeuverCourseRequestData(bool lockCourse)
		{
			if (WarpManeuver == null)
			{
				return null;
			}

			ManeuverCourseRequest maneuverCourseRequest = new ManeuverCourseRequest
			{
				CourseGUID = WarpManeuver.GUID,
				CourseItems = new List<CourseItemData>()
			};
			CourseItemData courseItemData = new CourseItemData
			{
				GUID = WarpManeuver.Transfer.GUID,
				Type = WarpManeuver.Transfer.Type,
				WarpIndex = WarpManeuver.Transfer.WarpIndex,
				WarpCells = WarpManeuver.Transfer.WarpCells,
				EndOrbitAngle = WarpManeuver.Transfer.EndOrbitAngle,
				StartOrbitAngle = WarpManeuver.Transfer.StartOrbitAngle,
				StartSolarSystemTime = WarpManeuver.Transfer.StartSolarSystemTime,
				EndSolarSystemTime = WarpManeuver.Transfer.EndSolarSystemTime,
				TravelTime = (WarpManeuver.Transfer.Type != ManeuverType.Transfer)
					? 0f
					: WarpManeuver.Transfer.TravelTime,
				StartOrbit = OrbitData.FromOrbit(WarpManeuver.StartOrbit),
				EndOrbit = OrbitData.FromOrbit(WarpManeuver.EndOrbit)
			};
			if (WarpManeuver.TargetGuid != 0L)
			{
				courseItemData.EndOrbit.GUID = WarpManeuver.TargetGuid;
				courseItemData.EndOrbit.ObjectType = WarpManeuver.TargetType;
			}
			maneuverCourseRequest.CourseItems.Add(courseItemData);
			return maneuverCourseRequest;
		}

		private void OnEnable()
		{
			_world.InGameGUI.HelmetHud.gameObject.Activate(value: false);
		}

		private void OnDisable()
		{
			_world.InGameGUI.HelmetHud.gameObject.Activate(value: true);
		}

		public void ShowScanningEffect()
		{
			if (MyShip is MapObjectShip { ScanningEffectCone: not null } ship)
			{
				ship.ScanningEffectCone.transform.rotation = ship.ScanningCone.transform.rotation;
				ship.ScanningEffectCone.transform.localScale =
					ship.ScanningCone.transform.localScale *
					ship.ScanningEffectConeScaleMultiplier;
				ship.ScanningEffectCone.Activate(value: true);
			}
			else
			{
				Debug.LogWarning("Tried to show scanning effect, but scanning effect cone is null.");
			}
		}

		public void HideScanningEffect()
		{
			if (MyShip is MapObjectShip { ScanningEffectCone: not null } ship)
			{
				ship.ScanningEffectCone.Activate(value: false);
			}
			else
			{
				Debug.LogError("Tried to hide scanning effect, but scanning effect cone is null.");
			}
		}
	}
}
