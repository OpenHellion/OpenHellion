using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace OpenHellion.Tests
{
	[TestFixture]
	public class AnimationClipBindingTests
	{
		private static IEnumerable<string> AnimationClipPaths()
		{
			return AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets" })
				.Select(AssetDatabase.GUIDToAssetPath)
				.Where(path => path.EndsWith(".anim"))
				.OrderBy(path => path);
		}

		[TestCaseSource(nameof(AnimationClipPaths))]
		public void AnimationClipHasNoUnresolvedPathHashes(string clipPath)
		{
			AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
			string[] unresolvedPathHashes = AnimationUtility.GetCurveBindings(clip)
				.Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip))
				.Select(binding => binding.path)
				.Where(path => Regex.IsMatch(path, @"^path_\d+$"))
				.Distinct()
				.OrderBy(path => path)
				.ToArray();

			Assert.IsEmpty(unresolvedPathHashes,
				$"{unresolvedPathHashes.Length} curve path(s) are still the crc32 hash of the original path, so they animate nothing: {string.Join(", ", unresolvedPathHashes)}");
		}
	}
}
