using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Unity.Mono;
using Mortal.Core;
using UnityEngine;

namespace LegendOfMortalFlagTools
{
    [BepInPlugin("LegendOfMortal.FlagMappingDumper", "Flag Mapping Dumper", "1.0.0")]
    public sealed class FlagMappingDumper : BaseUnityPlugin
    {
        private const KeyCode DumpKey = KeyCode.F8;
        private static readonly FieldInfo DefaultField =
            typeof(FlagData).GetField("_default", BindingFlags.Instance | BindingFlags.NonPublic);

        private bool autoDumpAttempted;

        private void Update()
        {
            if (!autoDumpAttempted && Time.realtimeSinceStartup > 10f)
            {
                autoDumpAttempted = true;
                DumpFlags(false);
            }

            if (Input.GetKeyDown(DumpKey))
            {
                DumpFlags(true);
            }
        }

        private void DumpFlags(bool reportFailure)
        {
            MissionManagerData manager = MissionManagerData.Instance;
            if (manager == null || manager.FlagsCollection == null)
            {
                if (reportFailure)
                {
                    Logger.LogWarning("Flag data is not ready. Load a save, then press F8 again.");
                }
                return;
            }

            string outputPath = Path.Combine(Paths.PluginPath, "flag_mapping_runtime.csv");
            var rows = new List<FlagRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            FlagCollectionData[] collections = manager.FlagsCollection;
            for (int collectionIndex = 0; collectionIndex < collections.Length; collectionIndex++)
            {
                FlagCollectionData collection = collections[collectionIndex];
                if (collection == null || collection.List == null)
                {
                    continue;
                }

                foreach (FlagData flag in collection.List)
                {
                    if (flag == null || string.IsNullOrEmpty(flag.name) || !seen.Add(flag.name))
                    {
                        continue;
                    }

                    int defaultValue = DefaultField == null ? 0 : (int)DefaultField.GetValue(flag);
                    rows.Add(new FlagRow
                    {
                        Id = flag.name,
                        DevNote = flag.DevNote ?? string.Empty,
                        DefaultValue = defaultValue,
                        CurrentValue = flag.State,
                        CollectionIndex = collectionIndex
                    });
                }
            }

            rows.Sort(delegate(FlagRow left, FlagRow right)
            {
                return string.CompareOrdinal(left.Id, right.Id);
            });

            var csv = new StringBuilder();
            csv.AppendLine("flag_id,dev_note,default_value,current_value,collection_index");
            foreach (FlagRow row in rows)
            {
                csv.Append(Csv(row.Id)).Append(',')
                    .Append(Csv(row.DevNote)).Append(',')
                    .Append(row.DefaultValue).Append(',')
                    .Append(row.CurrentValue).Append(',')
                    .Append(row.CollectionIndex).AppendLine();
            }

            File.WriteAllText(outputPath, csv.ToString(), new UTF8Encoding(true));
            Logger.LogInfo("Exported " + rows.Count + " flags to: " + outputPath);
        }

        private static string Csv(string value)
        {
            value = value ?? string.Empty;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private sealed class FlagRow
        {
            public string Id;
            public string DevNote;
            public int DefaultValue;
            public int CurrentValue;
            public int CollectionIndex;
        }
    }
}
