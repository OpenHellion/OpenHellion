#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.InputSystem;
using ZeroGravity.Objects;

namespace OpenHellion.Diagnostics
{
	public class DiagnosticsOverlay : MonoBehaviour
	{
		private const float FlashSeconds = 2f;
		private const float StaleSeconds = 1f;
		private const float Margin = 10f;
		private const float ScreenHeightPerFontSize = 54f;

		private bool _visible;
		private WorldDiagnostics.DiagnosticsState _state;
		private readonly string[] _rows = new string[WorldDiagnostics.RowCount];
		private readonly float[] _changedAt = new float[WorldDiagnostics.RowCount];
		private GUIStyle _style;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Create()
		{
			GameObject overlay = new GameObject(nameof(DiagnosticsOverlay));
			DontDestroyOnLoad(overlay);
			overlay.AddComponent<DiagnosticsOverlay>();
		}

		private void Update()
		{
			if (Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
			{
				_visible = !_visible;
			}

			bool hadState = _state != null;
			WorldDiagnostics.TryGather(out _state);
			if (_state == null)
			{
				return;
			}

			float now = Time.unscaledTime;
			for (int row = 0; row < WorldDiagnostics.RowCount; row++)
			{
				string text = WorldDiagnostics.Row(_state, row);
				if (hadState && text == _rows[row])
				{
					continue;
				}

				_rows[row] = text;
				_changedAt[row] = now;
				if (!hadState || WorldDiagnostics.IsLogged(row))
				{
					DiagnosticsLog.Write(text);
				}

				if (row <= WorldDiagnostics.GravityRow)
				{
					FlightRecorder.Record(FlightRecorder.FlightEventKind.PlayerStateChanged, MyPlayer.Instance.Guid, 0, text);
				}
			}
		}

		private void OnGUI()
		{
			if (!_visible || _state == null)
			{
				return;
			}

			_style ??= new GUIStyle(GUI.skin.label) { wordWrap = false, normal = { textColor = Color.white } };
			_style.fontSize = Mathf.RoundToInt(Screen.height / ScreenHeightPerFontSize);
			float line = _style.lineHeight + 2f;
			float now = Time.unscaledTime;

			float systemsTop = DrawGroup("player", WorldDiagnostics.ParentRow, WorldDiagnostics.ParentHealthRow, false, Margin) + line;
			DrawLabel(Margin, systemsTop, Screen.width, "systems", Color.cyan);
			if (_state.SystemProblems.Count == 0)
			{
				DrawLabel(Margin, systemsTop + line, Screen.width, _state.ParentIsVessel ? "no problems" : "not in a module", Color.white);
			}

			for (int problem = 0; problem < _state.SystemProblems.Count; problem++)
			{
				DrawLabel(Margin, systemsTop + (problem + 1) * line, Screen.width, _state.SystemProblems[problem], Color.red);
			}

			float parentTop = DrawGroup("network", WorldDiagnostics.LatencyRow, WorldDiagnostics.ObjectsRow, true, Margin);
			float roomTop = DrawGroup("parent object", WorldDiagnostics.ParentHealthRow, WorldDiagnostics.RoomAirRow, true, parentTop + line);
			DrawGroup("room", WorldDiagnostics.RoomAirRow, WorldDiagnostics.LatencyRow, true, roomTop + line);
			DrawGroup("objects", WorldDiagnostics.ObjectsRow, WorldDiagnostics.RowCount, false, Screen.height - Margin - 2f * line);
			GUI.color = Color.white;
			_style.alignment = TextAnchor.UpperLeft;

			float DrawGroup(string title, int first, int end, bool alignRight, float top)
			{
				float width = _style.CalcSize(new GUIContent(title)).x;
				for (int row = first; row < end; row++)
				{
					width = Mathf.Max(width, _style.CalcSize(new GUIContent(_rows[row])).x);
				}

				_style.alignment = alignRight ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
				float x = alignRight ? Screen.width - Margin - width - 4f : Margin;
				DrawLabel(x, top, width, title, Color.cyan);
				for (int row = first; row < end; row++)
				{
					top += line;
					Color colour = WorldDiagnostics.IsInvalid(_state, row) ? Color.red
						: WorldDiagnostics.IsLogged(row) && now - _changedAt[row] < FlashSeconds && Mathf.Repeat(now * 4f, 1f) < 0.5f ? Color.yellow
						: row == WorldDiagnostics.MessagesRow && now - _changedAt[row] > StaleSeconds ? Color.grey
						: Color.white;
					DrawLabel(x, top, width, _rows[row], colour);
				}

				return top + line;
			}

			void DrawLabel(float x, float y, float width, string text, Color colour)
			{
				GUI.color = Color.black;
				GUI.Label(new Rect(x + 1f, y + 1f, width + 4f, line), text, _style);
				GUI.color = colour;
				GUI.Label(new Rect(x, y, width + 4f, line), text, _style);
			}
		}
	}
}
#endif
