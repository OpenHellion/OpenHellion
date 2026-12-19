using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;

namespace OpenHellion.Utility
{
	public class Properties
	{
		private readonly Dictionary<string, string> _properties = new();

		public Properties(string fileName)
		{
			if (!File.Exists(fileName))
			{
				return;
			}

			foreach (string row in File.ReadAllLines(fileName))
			{
				string trimmedRow = row.Trim();
				if (trimmedRow.Length == 0 || trimmedRow.StartsWith("#"))
				{
					continue;
				}

				string[] nameAndValue = trimmedRow.Split(new[] { '=' }, 2);
				if (nameAndValue.Length < 2)
				{
					continue;
				}

				_properties[nameAndValue[0].Trim().ToLowerInvariant()] = nameAndValue[1].Trim();
			}
		}

		public T GetProperty<T>(string propertyName, T defaultValue)
		{
			return TryGetProperty(propertyName, out T value) ? value : defaultValue;
		}

		public bool TryGetProperty<T>(string propertyName, out T value)
		{
			value = default;
			if (!_properties.TryGetValue(propertyName.Trim().ToLowerInvariant(), out string rawValue))
			{
				return false;
			}

			try
			{
				value = (T)TypeDescriptor.GetConverter(typeof(T)).ConvertFromInvariantString(rawValue);
				return true;
			}
			catch (Exception)
			{
				return false;
			}
		}
	}
}
