using UnityEditor;

namespace SectorCrest.FullGame.Editor
{
    sealed class CrestReloadMeshImporter : AssetPostprocessor
    {
        void OnPreprocessModel()
        {
            const string root="Assets/SectorCrest/FullGame/Resources/SectorCrest/FullGame/ReloadParts/";
            if(!assetPath.StartsWith(root,System.StringComparison.Ordinal))return;
            var importer=(ModelImporter)assetImporter;
            importer.preserveHierarchy=true;
            importer.isReadable=true;
            importer.importAnimation=false;
            importer.importCameras=false;
            importer.importLights=false;
            importer.materialImportMode=ModelImporterMaterialImportMode.None;
        }
    }
}
