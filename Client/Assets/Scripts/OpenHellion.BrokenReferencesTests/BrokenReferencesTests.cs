using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace OpenHellion.Tests
{
	[TestFixture]
	public class BrokenReferencesTests
	{
		private const BindingFlags AnyDeclaredMethod =
			BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

		private SceneSetup[] _sceneSetupBeforeTests;

		private static IEnumerable<string> AssetPaths()
		{
			return AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scene" })
				.Concat(AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
				.Select(AssetDatabase.GUIDToAssetPath)
				.Where(path => path.EndsWith(".unity") || path.EndsWith(".prefab"))
				.OrderBy(path => path);
		}

		[OneTimeSetUp]
		public void SaveOpenScenes()
		{
			if (Enumerable.Range(0, SceneManager.sceneCount).Any(index => SceneManager.GetSceneAt(index).isDirty))
			{
				Assert.Inconclusive("Save or discard the changes in the open scenes first, these tests open and close every scene.");
			}

			_sceneSetupBeforeTests = EditorSceneManager.GetSceneManagerSetup();
		}

		[OneTimeTearDown]
		public void RestoreOpenScenes()
		{
			if (_sceneSetupBeforeTests is { Length: > 0 })
			{
				EditorSceneManager.RestoreSceneManagerSetup(_sceneSetupBeforeTests);
			}
		}

		[TestCaseSource(nameof(AssetPaths))]
		public void AssetHasNoBrokenReferences(string assetPath)
		{
			bool isScene = assetPath.EndsWith(".unity");
			bool sceneWasAlreadyOpen = isScene && SceneManager.GetSceneByPath(assetPath).isLoaded;
			Scene scene = isScene ? EditorSceneManager.OpenScene(assetPath, OpenSceneMode.Additive) : default;
			GameObject prefabRoot = isScene ? null : PrefabUtility.LoadPrefabContents(assetPath);
			GameObject[] roots = isScene ? scene.GetRootGameObjects() : new[] { prefabRoot };
			List<string> problems = new List<string>();

			try
			{
				foreach (Transform transform in roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)))
				{
					GameObject gameObject = transform.gameObject;
					string hierarchyPath = HierarchyPath(transform);

					int missingScriptCount = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(gameObject);
					if (missingScriptCount > 0)
					{
						problems.Add($"missing script: {hierarchyPath}: {missingScriptCount} component(s)");
					}

					MonoBehaviour[] behaviours = gameObject.GetComponents<MonoBehaviour>().Where(behaviour => behaviour != null).ToArray();

					if (gameObject.TryGetComponent(out Animator _) || gameObject.TryGetComponent(out Animation _))
					{
						foreach (AnimationClip clip in AnimationUtility.GetAnimationClips(gameObject).Where(clip => clip != null).Distinct())
						{
							foreach (AnimationEvent animationEvent in AnimationUtility.GetAnimationEvents(clip))
							{
								if (!behaviours.Any(behaviour => TypeHasMethod(behaviour.GetType(), animationEvent.functionName)))
								{
									problems.Add($"animation event without receiver: {hierarchyPath}: clip '{clip.name}' calls '{animationEvent.functionName}'");
								}
							}
						}
					}

					foreach (MonoBehaviour behaviour in behaviours)
					{
						SerializedProperty property = new SerializedObject(behaviour).GetIterator();
						while (property.Next(true))
						{
							if (property.isArray && property.name == "DelegateObjects")
							{
								for (int index = 0; index < property.arraySize; index++)
								{
									SerializedProperty delegateObject = property.GetArrayElementAtIndex(index);
									string scriptFunctionName = delegateObject.FindPropertyRelative("ScriptFunctionName").stringValue;
									GameObject dependencyObject = delegateObject.FindPropertyRelative("Object").objectReferenceValue as GameObject;
									if (string.IsNullOrEmpty(scriptFunctionName))
									{
										continue;
									}

									string dependencyLocation = $"{hierarchyPath}: {behaviour.GetType().Name}.{property.propertyPath} reads '{scriptFunctionName}'";
									if (dependencyObject == null)
									{
										problems.Add($"dependency without object: {dependencyLocation} on a missing object");
										continue;
									}

									string[] scriptAndMemberName = scriptFunctionName.Split('/');
									if (scriptAndMemberName.Length != 2)
									{
										problems.Add($"dependency with malformed name: {dependencyLocation}, expected 'Script/Member'");
										continue;
									}

									MonoBehaviour dependencyScript = dependencyObject.GetComponents<MonoBehaviour>()
										.FirstOrDefault(component => component != null && component.GetType().Name == scriptAndMemberName[0]);
									if (dependencyScript == null)
									{
										problems.Add($"dependency without script: {dependencyLocation}, which {dependencyObject.name} does not have");
									}
									else if (!TypeHasDependencyMember(dependencyScript.GetType(), scriptAndMemberName[1]))
									{
										problems.Add($"dependency without member: {dependencyLocation}, which {dependencyScript.GetType().Name} does not have as a parameterless bool, int or string method or readable property");
									}
								}

								continue;
							}

							if (!property.isArray || !property.propertyPath.EndsWith("m_PersistentCalls.m_Calls"))
							{
								continue;
							}

							for (int index = 0; index < property.arraySize; index++)
							{
								SerializedProperty persistentCall = property.GetArrayElementAtIndex(index);
								string methodName = persistentCall.FindPropertyRelative("m_MethodName").stringValue;
								Object target = persistentCall.FindPropertyRelative("m_Target").objectReferenceValue;
								if (string.IsNullOrEmpty(methodName))
								{
									continue;
								}

								if (target == null)
								{
									problems.Add($"UnityEvent call without target: {hierarchyPath}: {behaviour.GetType().Name}.{property.propertyPath} calls '{methodName}' on a missing object");
								}
								else if (!TypeHasMethod(target.GetType(), methodName))
								{
									problems.Add($"UnityEvent call without method: {hierarchyPath}: {behaviour.GetType().Name}.{property.propertyPath} calls '{methodName}' which {target.GetType().Name} does not have");
								}
							}
						}
					}
				}
			}
			finally
			{
				if (!isScene)
				{
					PrefabUtility.UnloadPrefabContents(prefabRoot);
				}
				else if (!sceneWasAlreadyOpen)
				{
					EditorSceneManager.CloseScene(scene, removeScene: true);
				}
			}

			Assert.IsEmpty(problems, string.Join("\n", problems));
		}

		private static bool TypeHasMethod(Type type, string methodName)
		{
			for (Type declaringType = type; declaringType != null; declaringType = declaringType.BaseType)
			{
				if (declaringType.GetMethods(AnyDeclaredMethod).Any(method => method.Name == methodName && method.GetParameters().Length <= 1))
				{
					return true;
				}
			}

			return false;
		}

		private static bool TypeHasDependencyMember(Type type, string memberName)
		{
			Type[] dependencyValueTypes = { typeof(bool), typeof(int), typeof(string) };
			IEnumerable<MethodInfo> methodGetters = type.GetMethods(BindingFlags.Instance | BindingFlags.Public)
				.Where(method => method.Name == memberName && method.GetParameters().Length == 0);
			IEnumerable<MethodInfo> propertyGetters = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
				.Where(property => property.Name == memberName)
				.Select(property => property.GetGetMethod())
				.Where(getter => getter != null);
			return methodGetters.Concat(propertyGetters).Any(getter => dependencyValueTypes.Contains(getter.ReturnType));
		}

		private static string HierarchyPath(Transform transform)
		{
			string path = transform.name;
			for (Transform ancestor = transform.parent; ancestor != null; ancestor = ancestor.parent)
			{
				path = ancestor.name + "/" + path;
			}

			return path;
		}
	}
}
