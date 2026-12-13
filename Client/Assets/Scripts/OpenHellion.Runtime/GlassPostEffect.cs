using OpenHellion.Graphics;
using UnityEngine;
using ZeroGravity.Objects;

public class GlassPostEffect : CameraImageEffect
{
	public Shader shader;

	public Material mat;

	public Texture2D DisplacementTexture;

	public Texture2D DirtTexture;

	public Color GlassTint;

	public float RefractionIntensity;

	public float RefractionStrength;

	public float ReflectionContrast;

	public float ReflectionIntensity;

	public float DirtIntensity;

	public float ReflectionSaturation;

	[Space(20f)] [Range(0f, 1f)]
	public float LowerVisor;

	private void OnEnable()
	{
		if ((bool)shader)
		{
			mat = new Material(shader);
			mat.name = "ImageEffectMaterial";
			mat.hideFlags = HideFlags.HideAndDontSave;
		}
		else
		{
			Debug.LogWarning(gameObject.name + ": Shader is not assigned. Disabling image effect.",
				gameObject);
			enabled = false;
		}

		LowerVisor = IsLocalPlayerVisorDown() ? 1f : 0f;
		AkSoundEngine.SetRTPCValue(SoundManager.HelmetOn, LowerVisor);
	}

	private void Update()
	{
		float targetLowerVisor = IsLocalPlayerVisorDown() ? 1f : 0f;
		if (LowerVisor == targetLowerVisor)
		{
			return;
		}

		LowerVisor = Mathf.MoveTowards(LowerVisor, targetLowerVisor, 5f * Time.deltaTime);
		AkSoundEngine.SetRTPCValue(SoundManager.HelmetOn, LowerVisor);
	}

	private static bool IsLocalPlayerVisorDown()
	{
		Helmet helmet = MyPlayer.Instance != null ? MyPlayer.Instance.CurrentHelmet : null;
		return helmet != null && helmet.IsVisorToggable && helmet.IsVisorActive;
	}

	public override Material GetMaterial()
	{
		if (!shader || !mat || LowerVisor == 0f)
		{
			return null;
		}

		mat.SetTexture("_DisplacementTexture", DisplacementTexture);
		mat.SetTexture("_DirtTexture", DirtTexture);
		mat.SetColor("_GlassTint", GlassTint);
		mat.SetFloat("_RefractionIntensity", RefractionIntensity);
		mat.SetFloat("_RefractionStrength", RefractionStrength);
		mat.SetFloat("_ReflectionCap", ReflectionContrast);
		mat.SetFloat("_ReflectionIntensity", ReflectionIntensity);
		mat.SetFloat("_DirtIntensity", DirtIntensity);
		mat.SetFloat("_ReflectionSaturation", ReflectionSaturation);
		mat.SetFloat("_LowerHelmet", LowerVisor);
		return mat;
	}

	private void OnDisable()
	{
		if ((bool)mat)
		{
			DestroyImmediate(mat);
		}
	}
}
