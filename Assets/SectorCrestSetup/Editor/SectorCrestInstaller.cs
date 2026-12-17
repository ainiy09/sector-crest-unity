using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

public static class SectorCrestInstaller
{
    static AddRequest request;
    [MenuItem("Tools/Sector Crest/1 - Install Netcode 2.7.0")]
    public static void Install()
    {
        if (request != null) return;
        request = Client.Add("com.unity.netcode.gameobjects@2.7.0");
        EditorApplication.update += Poll;
        Debug.Log("Sector Crest: installing Netcode. Wait for Package Manager and compilation, then use step 2.");
    }
    static void Poll()
    {
        if (request == null || !request.IsCompleted) return;
        EditorApplication.update -= Poll;
        if (request.Status == StatusCode.Failure) Debug.LogError(request.Error.message);
        else Debug.Log("Sector Crest: Netcode installed. Run Tools > Sector Crest > 2 - Copy starter files.");
        request = null;
    }
    [MenuItem("Tools/Sector Crest/2 - Copy starter files")]
    public static void Copy()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        if (!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType("Unity.Netcode.NetworkManager") != null))
        { EditorUtility.DisplayDialog("Sector Crest", "Run step 1 and wait until Netcode finishes installing.", "OK"); return; }
        string project = Directory.GetParent(Application.dataPath).FullName;
        string source = Path.Combine(project, "SectorCrestSetup/Payload");
        if (!Directory.Exists(source)) throw new DirectoryNotFoundException("Unpack BOTH Assets and SectorCrestSetup into the project root.");
        string target = Path.Combine(Application.dataPath, "SectorCrest");
        int copied = 0;
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string output = Path.Combine(target, file.Substring(source.Length + 1));
            // Re-running setup must preserve edited scripts and configs.
            if (File.Exists(output)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.Copy(file, output); copied++;
        }
        AssetDatabase.Refresh();
        Debug.Log($"Sector Crest: copied {copied} files. After compilation run step 3 - Create test arena.");
    }
}
