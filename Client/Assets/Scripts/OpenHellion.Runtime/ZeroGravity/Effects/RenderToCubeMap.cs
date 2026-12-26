using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ZeroGravity.Effects
{
	public class RenderToCubeMap : MonoBehaviour
	{
		[Serializable]
		public class CubemapSettings
		{
			public int Size = 512;

			public int Depth = 16;

			public float UpdateTimeSeconds = 1f;
		}

		private RenderTexture cubeMapTextureReflection;

		public Camera CubemapCamera;

		public List<ReflectionProbe> CubemapProbes = new List<ReflectionProbe>();

		public CubemapSettings ReflectionProbeSettings = new CubemapSettings();

		private float updateTimerReflectionProbe;

		private int nextReflectionFace;

		private void Awake()
		{
			if (CubemapCamera == null)
			{
				CubemapCamera = GetComponent<Camera>();
			}

			cubeMapTextureReflection = new RenderTexture(ReflectionProbeSettings.Size, ReflectionProbeSettings.Size,
				ReflectionProbeSettings.Depth);
			cubeMapTextureReflection.dimension = TextureDimension.Cube;
			cubeMapTextureReflection.hideFlags = HideFlags.HideAndDontSave;
			cubeMapTextureReflection.autoGenerateMips = true;
			CubemapCamera.RenderToCubemap(cubeMapTextureReflection);
			foreach (ReflectionProbe cubemapProbe in CubemapProbes)
			{
				SetProbeData(cubemapProbe);
			}
		}

		private void Update()
		{
			if (CubemapProbes.Count > 0)
			{
				updateTimerReflectionProbe += Time.deltaTime;
				if (updateTimerReflectionProbe >= ReflectionProbeSettings.UpdateTimeSeconds)
				{
					CubemapCamera.RenderToCubemap(cubeMapTextureReflection, 1 << nextReflectionFace);
					nextReflectionFace = (nextReflectionFace + 1) % 6;
					updateTimerReflectionProbe = 0f;
				}
			}
		}

		private void SetProbeData(ReflectionProbe probe)
		{
			probe.mode = ReflectionProbeMode.Custom;
			probe.resolution = ReflectionProbeSettings.Size;
			probe.customBakedTexture = cubeMapTextureReflection;
		}

		public void RenderCubemapForReflectionProbe()
		{
			CubemapCamera.RenderToCubemap(cubeMapTextureReflection);
		}

		public void AddReflectionProbe(ReflectionProbe probe)
		{
			CubemapProbes.Add(probe);
			SetProbeData(probe);
		}

		public void RemoveReflectionProbe(ReflectionProbe probe)
		{
			CubemapProbes.Remove(probe);
			SetProbeData(probe);
		}
	}
}
