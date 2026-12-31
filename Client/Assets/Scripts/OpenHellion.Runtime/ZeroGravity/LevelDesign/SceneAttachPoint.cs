namespace ZeroGravity.LevelDesign
{
	public class SceneAttachPoint : BaseSceneAttachPoint
	{
		public override string InteractionTip
		{
			get
			{
				if (StandardTip != 0)
				{
					return Localization.SlotFor + ": " + StandardTip.ToLocalizedString();
				}

				return base.InteractionTip;
			}
		}

		public void PickUpItem()
		{
			Item.RequestPickUp();
		}
	}
}
