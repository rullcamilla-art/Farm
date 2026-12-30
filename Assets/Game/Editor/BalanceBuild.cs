using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Farm.Editor
{
    sealed class BalanceBuild : BuildPlayerProcessor
    {
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            string directory = BalanceTables.DirectoryFor(Application.dataPath, true);
            var crops = AssetDatabase.FindAssets("t:Crop", new[] { "Assets/Game" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Crop>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToDictionary(crop => crop.Id, crop => crop.CreateType());
            try
            {
                var tables = BalanceTables.Read(directory, crops, Application.streamingAssetsPath);
                tables.ApplyDefinitions();
                TournamentRules.Read(Path.Combine(Application.streamingAssetsPath, TournamentRules.FileName), crops);
            }
            catch (InvalidDataException ex)
            {
                throw new BuildFailedException(ex.Message);
            }

            foreach (string file in new[] { BalanceTables.Plants, BalanceTables.Levels, BalanceTables.Mutations,
                         BalanceTables.Abilities })
                context.AddAdditionalPathToStreamingAssets(Path.Combine(directory, file), $"{BalanceTables.Folder}/{file}");
        }
    }
}
