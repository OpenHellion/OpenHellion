using System.IO;
using Newtonsoft.Json;

namespace OpenHellion.Data.Utility
{
	public static class JsonSerialiser
	{
		public enum Formatting
		{
			None = 0,
			Indented = 1
		}

		private static readonly JsonConverter[] DataConverters = { new AuxDataJsonConverter(), new AttachPointDataJsonConverter() };

		public static string Serialize(object obj, Formatting format = Formatting.Indented)
		{
			return JsonConvert.SerializeObject(obj, (Newtonsoft.Json.Formatting)format);
		}

		public static void SerializeToFile(object obj, string filePath, Formatting format = Formatting.Indented, JsonSerializerSettings settings = null)
		{
			File.WriteAllText(filePath, JsonConvert.SerializeObject(obj, (Newtonsoft.Json.Formatting)format, settings));
		}

		public static T Deserialize<T>(string jsonString, params JsonConverter[] additionalConverters)
		{
			JsonConverter[] converters = new JsonConverter[DataConverters.Length + additionalConverters.Length];
			DataConverters.CopyTo(converters, 0);
			additionalConverters.CopyTo(converters, DataConverters.Length);
			return JsonConvert.DeserializeObject<T>(jsonString, converters);
		}

		public static T Load<T>(string filePath, params JsonConverter[] additionalConverters)
		{
			return Deserialize<T>(File.ReadAllText(filePath), additionalConverters);
		}
	}
}
