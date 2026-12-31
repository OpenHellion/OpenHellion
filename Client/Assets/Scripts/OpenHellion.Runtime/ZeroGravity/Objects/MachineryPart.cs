using OpenHellion.Data;
using OpenHellion.Network.Messages;

namespace ZeroGravity.Objects
{
	public class MachineryPart : Item
	{
		public MachineryPartType PartType;

		public string PartName => PartType.ToLocalizedString();

		public string PartDescription
		{
			get
			{
				string value;
				if (Localization.MachineryPartsDescriptions.TryGetValue(PartType, out value))
				{
					return value;
				}

				return string.Empty;
			}
		}

		public override void ProcesStatsData(DynamicObjectStats dos)
		{
			base.ProcesStatsData(dos);
			MachineryPartStats machineryPartStats = dos as MachineryPartStats;
			UpdateHealthIndicator(Health, MaxHealth);
		}
	}
}
