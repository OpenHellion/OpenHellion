using System.Collections.Generic;
using OpenHellion.Data.Utility;
using OpenHellion.Data;
using UnityEngine;

namespace ZeroGravity
{
	public static class StaticData
	{
		private static Dictionary<short, DynamicObjectData> _DynamicObjectsDataList;

		public static Dictionary<short, DynamicObjectData> DynamicObjectsDataList
		{
			get
			{
				if (_DynamicObjectsDataList == null)
				{
					LoadData();
				}

				return _DynamicObjectsDataList;
			}
		}

		public static void LoadData()
		{
			List<DynamicObjectData> list = JsonSerialiser.Deserialize<List<DynamicObjectData>>(Resources.Load("Data/DynamicObjects").ToString());
			_DynamicObjectsDataList = new Dictionary<short, DynamicObjectData>();
			foreach (DynamicObjectData item in list)
			{
				_DynamicObjectsDataList.Add(item.ItemID, item);
			}
		}
	}
}
