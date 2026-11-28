using OpenHellion.Data;
using OpenHellion.Network.Messages;
using ZeroGravity.Objects;

namespace ZeroGravity.ShipComponents;

public class SubSystemLights : SubSystem
{
	public override SubSystemType Type => SubSystemType.Light;

	public SubSystemLights(SpaceObjectVessel vessel, VesselObjectID id, SubSystemData ssData)
		: base(vessel, id, ssData)
	{
	}

	public override void SetAuxData(SystemAuxData auxData)
	{
	}
}
