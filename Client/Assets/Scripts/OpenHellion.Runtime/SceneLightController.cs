using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[ExecuteInEditMode]
public class SceneLightController : MonoBehaviour
{
	public enum LightState
	{
		Normal = 0,
		ToxicAtmosphere = 1,
		LowPressure = 2
	}

	private Light light;

	[Space(20f)] public LightState State;

	public bool OnOff = true;

	private bool previousOnOff = true;

	[ContextMenuItem("On", "test")] [ContextMenuItem("Off", "test2")]
	public float LightChangeDuration = 1f;

	public CurveHelper CurveHelper;

	[Space(20f)] [Tooltip("Should the ligth component be disabled when this state is active")]
	public bool OnDisable;

	[Range(0f, 10f)] public float OnIntensity;

	public Color OnColor;

	[Range(0f, 10f)] public float OnVolumetricIntensity;

	[Space(20f)] [Tooltip("Should the ligth component be disabled when this state is active")]
	public bool OffDisable;

	[Range(0f, 10f)] public float OffIntensity;

	public Color OffColor;

	[Range(0f, 10f)] public float OffVolumetricIntensity;

	[Space(20f)] [Tooltip("Should the ligth component be disabled when this state is active")]
	public bool ToxicDisable;

	[Range(0f, 10f)] public float ToxicIntensity;

	public Color ToxicColor;

	[Range(0f, 10f)] public float ToxicVolumetricIntensity;

	[Space(20f)] [Tooltip("Should the ligth component be disabled when this state is active")]
	public bool PressureDisable;

	[Range(0f, 10f)] public float PressureIntensity;

	public Color PressureColor;

	public List<LightEmission> LightEmissions;

	public List<MeshRenderer> EmissionRenderers;

	private void Reset()
	{
		light = GetComponent<Light>();
		OnIntensity = Mathf.LinearToGammaSpace(light.intensity);
		OnColor = light.color;
		OffIntensity = OnIntensity * 0.1f;
		OffColor = Color.blue;
		ToxicIntensity = OnIntensity;
		ToxicColor = new Color(1f, 0.5f, 0f);
		PressureIntensity = OnIntensity;
		PressureColor = Color.red;
	}

	private void OnEnable()
	{
		if (light == null)
		{
			light = GetComponent<Light>();
		}

		if (Application.isPlaying)
		{
			foreach (LightEmission lightEmission in LightEmissions)
			{
				if (lightEmission != null)
				{
					lightEmission.GetDefaultColor();
				}
			}
		}

		light.cullingMask = ~((1 << LayerMask.NameToLayer("Sun")) | (1 << LayerMask.NameToLayer("Planets")) |
		                      (1 << LayerMask.NameToLayer("Map")) | (1 << LayerMask.NameToLayer("InventoryCharacter")));
		if (Application.isPlaying)
		{
			foreach (MeshRenderer emissionRenderer in EmissionRenderers)
			{
				Material[] materials = emissionRenderer.materials;
				foreach (Material material in materials)
				{
					material.SetColor("_ToxicColor", ToxicColor * ToxicIntensity);
					material.SetColor("_LowPressureColor", PressureColor * PressureIntensity);
				}
			}
		}

		CurveHelper = Resources.Load("ScriptableObjects/Helpers/LightCurves") as CurveHelper;
	}

	public void test()
	{
		SwitchOnOff(true);
	}

	public void test2()
	{
		SwitchOnOff(false);
	}

	public void SwitchOnOff(bool onOff)
	{
		OnOff = onOff;
		SwitchStateTo(State);
	}

	public void SwitchStateTo(LightState state)
	{
		State = state;

		float endIntensity;
		Color endColor;
		float emissionState = 0f;
		if (OnOff)
		{
			if (State == LightState.Normal)
			{
				endIntensity = OnIntensity;
				endColor = OnColor;
				emissionState = 0f;
			}
			else if (State == LightState.ToxicAtmosphere)
			{
				endIntensity = ToxicIntensity;
				endColor = ToxicColor;
				emissionState = 1f;
			}
			else
			{
				endIntensity = PressureIntensity;
				endColor = PressureColor;
				emissionState = 2f;
			}
		}
		else
		{
			endIntensity = OffIntensity;
			endColor = OffColor;
		}

		if (gameObject.activeInHierarchy)
		{
			StartCoroutine(LerpLightTo(endIntensity, endColor, emissionState));
			return;
		}

		if (light == null)
		{
			light = GetComponent<Light>();
		}

		light.intensity = Mathf.GammaToLinearSpace(endIntensity);
		light.color = endColor;
		SetEmission(emissionState);
	}

	private IEnumerator LerpLightTo(float endIntensity, Color endColor, float emissionState)
	{
		float startIntensity = Mathf.LinearToGammaSpace(light.intensity);
		Color startColor = light.color;

		int curveIndex = 0;
		if (CurveHelper != null)
		{
			curveIndex = Random.Range(0, CurveHelper.Curves.Count);
		}

		float time = LightChangeDuration;
		while (time > 0f)
		{
			if (CurveHelper != null)
			{
				light.intensity = Mathf.GammaToLinearSpace(Mathf.Lerp(startIntensity, endIntensity,
					CurveHelper.Curves[curveIndex].Evaluate(1f - time / LightChangeDuration)));
				light.color = Color.Lerp(startColor, endColor,
					CurveHelper.Curves[curveIndex].Evaluate(1f - time / LightChangeDuration));
				previousOnOff = OnOff;
			}
			else
			{
				light.intensity =
					Mathf.GammaToLinearSpace(Mathf.Lerp(startIntensity, endIntensity, 1f - time / LightChangeDuration));
				light.color = Color.Lerp(startColor, endColor, 1f - time / LightChangeDuration);
			}

			time -= Time.deltaTime;
			yield return new WaitForEndOfFrame();
		}

		light.intensity = Mathf.GammaToLinearSpace(endIntensity);
		SetEmission(emissionState);
	}

	private void SetEmission(float emissionState)
	{
		foreach (MeshRenderer emissionRenderer in EmissionRenderers)
		{
			foreach (Material material in emissionRenderer.materials)
			{
				material.SetFloat("_EmissionControl", OnOff ? 1f : 0f);
				material.SetFloat("_EmissionState", emissionState);
			}
		}
	}
}
