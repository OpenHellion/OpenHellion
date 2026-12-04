using System.Collections;
using OpenHellion.UI;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class MainMenuSceneController : MonoBehaviour
{
	public VolumeProfile PostProcessProfile;

	public AnimationCurve FadeInCurve;

	public float FadeInTime = 1f;

	public AnimationCurve VolumeFadeInCurve;

	public AnimationCurve FadeOutCurve;

	public float FadeOutTime = 1f;

	public AnimationCurve VolumeFadeOutCurve;

	public AnimationCurve ChangeFocusCurve;

	public float ChangeFocusTime = 1f;

	[ContextMenuItem("ToggleFocus", "ToggleFocus")]
	public bool FocusState = true;

	private void OnEnable()
	{
		Initialize();
	}

	public void Initialize()
	{
		StartCoroutine(FadeIn());
		DepthOfField outSetting;
		PostProcessProfile.TryGet(out outSetting);
		if (FocusState)
		{
			outSetting.focusDistance.value = ChangeFocusCurve.Evaluate(0f);
		}
		else
		{
			outSetting.focusDistance.value = ChangeFocusCurve.Evaluate(1f);
		}
	}

	public void Disable()
	{
		StartCoroutine(FadeOut());
	}

	public void ToggleFocus()
	{
		FocusState = !FocusState;
		OutOfFocus(FocusState);
	}

	public void OutOfFocus(bool state)
	{
		if (state)
		{
			StartCoroutine(Defocus());
		}
		else
		{
			StartCoroutine(Focus());
		}
	}

	public IEnumerator Defocus()
	{
		float focusTime = ChangeFocusTime;
		DepthOfField dof;
		PostProcessProfile.TryGet(out dof);
		while (focusTime > 0f)
		{
			dof.focusDistance.value = ChangeFocusCurve.Evaluate(Mathf.Clamp01(focusTime / ChangeFocusTime));
			focusTime -= Time.deltaTime;
			yield return new WaitForEndOfFrame();
		}

		dof.focusDistance.value = ChangeFocusCurve.Evaluate(0f);
	}

	public IEnumerator Focus()
	{
		float focusTime = ChangeFocusTime;
		DepthOfField dof;
		PostProcessProfile.TryGet(out dof);
		while (focusTime > 0f)
		{
			dof.focusDistance.value = ChangeFocusCurve.Evaluate(1f - Mathf.Clamp01(focusTime / ChangeFocusTime));
			focusTime -= Time.deltaTime;
			yield return new WaitForEndOfFrame();
		}

		dof.focusDistance.value = ChangeFocusCurve.Evaluate(1f);
	}

	public IEnumerator FadeIn()
	{
		ColorAdjustments colorAdjustments;
		PostProcessProfile.TryGet(out colorAdjustments);
		colorAdjustments.postExposure.value = FadeInCurve.Evaluate(0f);
		yield return new WaitUntil(() => !MainMenuGUI.ShowDisclaimer);

		float fadeTime = FadeInTime;
		while (fadeTime > 0f)
		{
			colorAdjustments.postExposure.value = FadeInCurve.Evaluate(1f - Mathf.Clamp01(fadeTime / FadeInTime));
			fadeTime -= Time.deltaTime;
			yield return new WaitForEndOfFrame();
		}

		colorAdjustments.postExposure.value = FadeInCurve.Evaluate(1f);
	}

	public IEnumerator FadeOut()
	{
		float fadeTime = FadeOutTime;
		ColorAdjustments colorAdjustments;
		PostProcessProfile.TryGet(out colorAdjustments);
		while (fadeTime > 0f)
		{
			colorAdjustments.postExposure.value = FadeOutCurve.Evaluate(1f - Mathf.Clamp01(fadeTime / FadeOutTime));
			fadeTime -= Time.deltaTime;
			yield return new WaitForEndOfFrame();
		}

		colorAdjustments.postExposure.value = FadeOutCurve.Evaluate(1f);
		gameObject.SetActive(false);
	}
}
