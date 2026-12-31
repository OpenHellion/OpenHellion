using OpenHellion.Network.Messages;

namespace ZeroGravity.Objects
{
	public class Medpack : Item
	{
		public bool isUsed;

		public override bool PrimaryFunction()
		{
			if (!isUsed)
			{
				MyPlayer.Instance.AnimHelper.SetParameterTrigger(AnimatorHelper.Triggers.UseConsumable);
				SendPackage();
				isUsed = true;
			}

			return false;
		}

		public void SendPackage()
		{
			World.SolarSystem.SendCommand(StateUpdateRequest.CommandType.UseMedpack, GUID);
		}

		public override void ProcesStatsData(DynamicObjectStats dos)
		{
			base.ProcesStatsData(dos);
		}
	}
}
