// CameraImageEffectFeature.cs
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
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace OpenHellion.Graphics
{
	/// <summary>
	/// 	Draws each camera's <see cref="CameraImageEffect"/> components over its image after post-processing, where the
	/// 	built-in render pipeline called OnRenderImage.
	/// </summary>
	public class CameraImageEffectFeature : ScriptableRendererFeature
	{
		private ImageEffectPass _pass;

		public override void Create()
		{
			_pass = new ImageEffectPass();
		}

		public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
		{
			Camera camera = renderingData.cameraData.camera;
			if (camera.cameraType != CameraType.Game || !_pass.Setup(camera))
			{
				return;
			}

			renderer.EnqueuePass(_pass);
		}

		private class ImageEffectPass : ScriptableRenderPass
		{
			private static readonly List<CameraImageEffect> CameraEffects = new();

			private readonly List<Material> _materials = new();

			public ImageEffectPass()
			{
				renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;

				// The camera's colour has to be a texture that can be read, not the screen.
				requiresIntermediateTexture = true;
			}

			public bool Setup(Camera camera)
			{
				_materials.Clear();
				camera.GetComponents(CameraEffects);
				foreach (CameraImageEffect effect in CameraEffects)
				{
					if (!effect.isActiveAndEnabled)
					{
						continue;
					}

					Material material = effect.GetMaterial();
					if (material)
					{
						_materials.Add(material);
					}
				}

				CameraEffects.Clear();
				return _materials.Count > 0;
			}

			public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
			{
				UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
				if (resourceData.isActiveTargetBackBuffer)
				{
					Debug.LogError("CameraImageEffectFeature: the camera renders straight to the screen, so its image " +
						"effects are skipped.");
					return;
				}

				TextureHandle cameraColor = resourceData.activeColorTexture;
				TextureDesc sourceDesc = renderGraph.GetTextureDesc(cameraColor);
				sourceDesc.name = "_CameraImageEffectSource";
				sourceDesc.clearBuffer = false;

				foreach (Material material in _materials)
				{
					TextureHandle source = renderGraph.CreateTexture(sourceDesc);
					renderGraph.AddBlitPass(cameraColor, source, Vector2.one, Vector2.zero,
						passName: "Copy Colour For Camera Image Effect");

					using IUnsafeRenderGraphBuilder builder =
						renderGraph.AddUnsafePass("Camera Image Effect", out PassData passData);
					passData.Source = source;
					passData.Destination = cameraColor;
					passData.Material = material;
					builder.UseTexture(source);
					builder.UseTexture(cameraColor, AccessFlags.Write);

					// CommandBuffer.Blit sets its own render target and matrices.
					builder.AllowGlobalStateModification(true);
					builder.SetRenderFunc(static (PassData data, UnsafeGraphContext context) =>
					{
						CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
						cmd.Blit(((RTHandle)data.Source).nameID, ((RTHandle)data.Destination).nameID, data.Material, 0);
					});
				}
			}

			private class PassData
			{
				public TextureHandle Source;
				public TextureHandle Destination;
				public Material Material;
			}
		}
	}
}
