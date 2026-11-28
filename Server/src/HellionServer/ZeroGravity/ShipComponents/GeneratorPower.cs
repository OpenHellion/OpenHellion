using System.Threading.Tasks;
using OpenHellion.Data;
using OpenHellion.Network.Messages;
using ZeroGravity.Objects;

namespace ZeroGravity.ShipComponents;

public class GeneratorPower : Generator
{
	public override GeneratorType Type => GeneratorType.Power;

	public override DistributionSystemType OutputType => DistributionSystemType.Power;

	public GeneratorPower(SpaceObjectVessel vessel, VesselObjectID id, GeneratorData genData)
		: base(vessel, id, genData)
	{
	}

	public override async Task Update(double duration)
	{
		await base.Update(duration);
	}

	public override void SetAuxData(SystemAuxData auxData)
	{
	}
}
