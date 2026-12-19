using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TransitEmpire.Simulation
{
    /// <summary>
    /// JSON (de)serialisation with an explicit migration step. Each future format change adds a
    /// case to <see cref="Migrate"/> that upgrades the raw JSON one version at a time, so old saves
    /// keep loading forever.
    /// </summary>
    public static class SaveSerializer
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.None,
            MissingMemberHandling = MissingMemberHandling.Ignore,
            NullValueHandling = NullValueHandling.Ignore,
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            FloatFormatHandling = FloatFormatHandling.DefaultValue,
            // Timestamps are stored as round-trip strings and must come back verbatim. Letting the
            // reader turn them into DateTime values drops the zone, and the save then reads as
            // device-local time.
            DateParseHandling = DateParseHandling.None,
        };

        public static string Serialize(SaveData data) => JsonConvert.SerializeObject(data, Settings);

        public static SaveData Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new FormatException("Empty save file.");
            JObject root;
            using (var text = new System.IO.StringReader(json))
            using (var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None })
                root = JObject.Load(reader);
            int version = root.Value<int?>("version") ?? 0;
            if (version > SaveData.CurrentVersion)
                throw new FormatException($"Save version {version} is newer than this build supports ({SaveData.CurrentVersion}).");
            Migrate(root, version);
            SaveData data = root.ToObject<SaveData>(JsonSerializer.Create(Settings));
            if (data == null || data.stations == null || data.stations.Count == 0)
                throw new FormatException("Save file contains no stations.");
            return data;
        }

        private static void Migrate(JObject root, int fromVersion)
        {
            int v = fromVersion;
            while (v < SaveData.CurrentVersion)
            {
                switch (v)
                {
                    case 0:
                        // Pre-release saves had no version field; nothing to transform.
                        break;
                    case 1:
                    {
                        // Version 1 had the first atlas. Every foreign country it opened keeps the
                        // land it was generated with; everything else may use the new generator.
                        var legacy = new JArray();
                        if (root["unlockedRegions"] is JArray opened)
                            foreach (JToken t in opened)
                                if (t.Type == JTokenType.Integer && (int)t > 0) legacy.Add((int)t);
                        root["legacyRegions"] = legacy;
                        break;
                    }
                }
                v++;
            }
            root["version"] = SaveData.CurrentVersion;
        }

        public static string SerializeSettings(SettingsData settings) => JsonConvert.SerializeObject(settings, Settings);

        public static SettingsData DeserializeSettings(string json)
        {
            try { return JsonConvert.DeserializeObject<SettingsData>(json, Settings) ?? new SettingsData(); }
            catch (JsonException) { return new SettingsData(); }
        }
    }
}
