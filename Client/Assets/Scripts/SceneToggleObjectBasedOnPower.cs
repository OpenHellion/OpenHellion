using UnityEngine;
using OpenHellion.Network.Messages;
using ZeroGravity.ShipComponents;
using OpenHellion.Data;

public class SceneToggleObjectBasedOnPower : MonoBehaviour, IVesselSystemAccessory
{
	[SerializeField] private VesselSystem _BaseVesselSystem;

	public bool Reverse;

	public VesselSystem BaseVesselSystem
	{
		get { return _BaseVesselSystem; }
		set { _BaseVesselSystem = value; }
	}

	private void Start()
	{
		_BaseVesselSystem.Accessories.Add(this);
		BaseVesselSystemUpdated();
	}

	public void BaseVesselSystemUpdated()
	{
		if (BaseVesselSystem.Status == SystemStatus.Online)
		{
			gameObject.SetActive(!Reverse);
		}
		else
		{
			gameObject.SetActive(Reverse);
		}
	}
}
