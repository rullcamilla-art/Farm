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
                BalanceTables.Parse(BalanceSource.Local(directory, Application.streamingAssetsPath), crops);
            }
            catch (InvalidDataException ex)
            {
                throw new BuildFailedException(ex.Message);
            }

            bool url = context.BuildPlayerOptions.target is BuildTarget.Android or BuildTarget.WebGL;
            foreach (var pair in BalanceSource.Markdown)
                context.AddAdditionalPathToStreamingAssets(Path.Combine(directory, pair.Key),
                    $"{BalanceTables.Folder}/{(url ? pair.Value : pair.Key)}");
        }
    }
}
