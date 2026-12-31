using OpenHellion.Network.Messages;

namespace ZeroGravity.Objects
{
	public class DisposableHackingTool : Item
	{
		private new void Start()
		{
			base.Start();
		}

		public override void Special()
		{
			MyPlayer.Instance.animHelper.SetParameterTrigger(AnimatorHelper.Triggers.UseConsumable);
			SendPackage();
		}

		public void SendPackage()
		{
			World.SolarSystem.SendCommand(StateUpdateRequest.CommandType.UseHackingTool, GUID);
		}

		public override string QuantityCheck()
		{
			return FormatHelper.CurrentMax(Health, MaxHealth);
		}
	}
}
