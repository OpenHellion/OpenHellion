using OpenHellion;
using UnityEngine;

/// <summary>
/// 	Gravitational lensing around a warp's black hole (shader "Gravitation Lensing Shader"). WarpEffect assigns BH
/// 	and enables it on FarCamera while a warp runs.
/// </summary>
/// <remarks>
/// 	Vanilla drew it from FarCamera's OnRenderImage. FarCamera drew after the sun and planets cameras and before
/// 	MainCamera, so only the sun, the planets and objects beyond 10 km were bent. URP never calls OnRenderImage and
/// 	never renders FarCamera, so <see cref="LensRelay"/> on PlanetsCamera draws this into the space background
/// 	instead. The black hole's screen position still comes from FarCamera, which looks the way MainCamera does.
/// </remarks>
public class Lens : MonoBehaviour
{
	public Shader shader;

	public float ratio = 1f;

	public float radius;

	public GameObject BH;

	private Material _material;

	private Camera _camera;

	/// <summary>
	/// 	The enabled lens, if any. WarpEffect enables only the local player's.
	/// </summary>
	public static Lens Active { get; private set; }

	protected Material material
	{
		get
		{
			if (_material == null)
			{
				_material = new Material(shader)
				{
					hideFlags = HideFlags.HideAndDontSave
				};
			}

			return _material;
		}
	}

	private void OnEnable()
	{
		Active = this;
	}

	protected virtual void OnDisable()
	{
		if (Active == this)
		{
			Active = null;
		}

		if ((bool)_material)
		{
			DestroyImmediate(_material);
		}
	}

	/// <summary>
	/// 	The material to draw the image through, set up for this frame, or null when there is nothing to bend.
	/// </summary>
	public Material GetMaterial()
	{
		// Vanilla drew nothing without a black hole; WarpEffect assigns one before enabling this.
		if (!shader || BH == null || !material)
		{
			return null;
		}

		if (_camera == null)
		{
			_camera = GetComponent<Camera>();
		}

		Vector3 vector = _camera.WorldToScreenPoint(BH.transform.position);
		material.SetVector("_Position", new Vector2(vector.x / _camera.pixelWidth, vector.y / _camera.pixelHeight));
		material.SetFloat("_Ratio", ratio);
		float zoomedRadius = 0f;
		if (vector.z > 0f)
		{
			float zoomMagnification = Mathf.Tan(Globals.Instance.DefaultCameraFov * 0.5f * Mathf.Deg2Rad) /
			Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
			zoomedRadius = radius * zoomMagnification * zoomMagnification;
		}
		material.SetFloat("_Rad", zoomedRadius);
		material.SetFloat("_Distance", Vector3.Distance(BH.transform.position, transform.position));
		return material;
	}
}
