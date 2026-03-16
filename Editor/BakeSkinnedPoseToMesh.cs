using UnityEditor;
using UnityEngine;
using System.IO;

public class BakeSkinnedPoseToMesh
{
    [MenuItem("Tools/Zombie/Bake Selected Skinned Mesh Pose")]
    private static void BakeSelectedPose()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null)
        {
            Debug.LogWarning("Select a zombie GameObject with a SkinnedMeshRenderer.");
            return;
        }

        SkinnedMeshRenderer smr = selected.GetComponentInChildren<SkinnedMeshRenderer>();
        if (smr == null)
        {
            Debug.LogWarning("No SkinnedMeshRenderer found on selected object.");
            return;
        }

        Mesh bakedMesh = new Mesh();
        smr.BakeMesh(bakedMesh);

        string folder = "Assets/BakedZombiePoses";
        if (!AssetDatabase.IsValidFolder(folder))
        {
            AssetDatabase.CreateFolder("Assets", "BakedZombiePoses");
        }

        string defaultName = selected.name + "_BakedPose.asset";
        string path = EditorUtility.SaveFilePanelInProject(
            "Save Baked Mesh",
            defaultName,
            "asset",
            "Choose where to save the baked mesh.",
            folder
        );

        if (string.IsNullOrEmpty(path))
            return;

        AssetDatabase.CreateAsset(bakedMesh, path);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"Baked mesh saved to: {path}");
    }
}