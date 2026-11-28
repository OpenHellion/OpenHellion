using System.Collections.Generic;
using OpenHellion.Data;

namespace ZeroGravity.ShipComponents;

public interface IResourceUser
{
	Dictionary<DistributionSystemType, SortedSet<IResourceProvider>> ConnectedProviders { get; }
}
