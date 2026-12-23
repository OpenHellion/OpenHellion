// HellionButton.cs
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

using UnityEngine.UIElements;

namespace OpenHellion.UI
{
	/// <summary>
	///		The game's button, layered like the original one: a frame, a background, and arrows at both ends that spread
	///		out on hover, coloured by <see cref="Colour"/>. The text sits in its own label so that it draws above the arrows.
	/// </summary>
	[UxmlElement]
	public partial class HellionButton : Button
	{
		public enum ButtonColour
		{
			Default,
			Confirm,
			Decline,
			Action
		}

		private const string BackgroundName = "Background";

		private const string HoverArrowsName = "HoverArrows";

		private const string TextLabelName = "TextLabel";

		[UxmlAttribute]
		public ButtonColour Colour
		{
			get
			{
				if (ClassListContains("hellion-button--confirm"))
				{
					return ButtonColour.Confirm;
				}

				if (ClassListContains("hellion-button--decline"))
				{
					return ButtonColour.Decline;
				}

				return ClassListContains("hellion-button--action") ? ButtonColour.Action : ButtonColour.Default;
			}
			set
			{
				EnableInClassList("hellion-button--confirm", value == ButtonColour.Confirm);
				EnableInClassList("hellion-button--decline", value == ButtonColour.Decline);
				EnableInClassList("hellion-button--action", value == ButtonColour.Action);
			}
		}

		public override string text
		{
			get => this.Q<Label>(TextLabelName)?.text ?? string.Empty;
			set
			{
				Label textLabel = this.Q<Label>(TextLabelName);
				if (textLabel != null)
				{
					textLabel.text = value;
				}
			}
		}

		public HellionButton()
		{
			AddToClassList("hellion-button");

			var background = new VisualElement { name = BackgroundName, pickingMode = PickingMode.Ignore };
			background.AddToClassList("hellion-button__background");
			Add(background);

			var hoverArrows = new VisualElement { name = HoverArrowsName, pickingMode = PickingMode.Ignore };
			hoverArrows.AddToClassList("hellion-button__hover-arrows");
			Add(hoverArrows);

			var textLabel = new Label { name = TextLabelName, pickingMode = PickingMode.Ignore };
			textLabel.AddToClassList("hellion-button__text");
			Add(textLabel);

			RegisterCallback<PointerEnterEvent>(_ => Globals.UISoundEffect.Play(0));
			RegisterCallback<ClickEvent>(_ => Globals.UISoundEffect.Play(1));
		}
	}
}
