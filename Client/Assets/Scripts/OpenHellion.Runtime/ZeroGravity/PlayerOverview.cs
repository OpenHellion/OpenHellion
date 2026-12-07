using System.Collections.Generic;
using UnityEngine;

namespace ZeroGravity
{
	public class PlayerOverview : MonoBehaviour
	{
		public InventoryUI Inventory;

		public QuestSystemUI Quests;

		public BlueprintsUI Blueprints;

		public GlossaryUI Glossary;

		public List<GameObject> Options;

		public void ToggleGlossary(bool val)
		{
			RefreshNav(3);
			Inventory.Toggle(false);
			Quests.Toggle(false);
			Blueprints.Toggle(false);
			Glossary.Toggle(val);
		}

		public void SetScreen(int scr)
		{
			RefreshNav(scr);
			switch (scr)
			{
				case 0:
					Blueprints.Toggle(false);
					Inventory.Toggle(true);
					Quests.Toggle(false);
					Glossary.Toggle(false);
					break;
				case 1:
					Blueprints.Toggle(false);
					Inventory.Toggle(false);
					Glossary.Toggle(false);
					Quests.Toggle(true);
					break;
				case 2:
					Inventory.Toggle(false);
					Quests.Toggle(false);
					Glossary.Toggle(false);
					Blueprints.Toggle(true);
					break;
			}
		}

		private void RefreshNav(int opt)
		{
			foreach (GameObject option in Options)
			{
				option.SetActive(false);
			}

			Options[opt].SetActive(true);
		}
	}
}
